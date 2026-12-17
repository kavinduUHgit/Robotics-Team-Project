using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using DeskBuddy.Personality;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>A* on small grids, arbiter priority and pre-emption, mood and focus timer.</summary>
    public class PlannerArbiterTests
    {
        static NavConfig SmallNav()
        {
            var n = ScriptableObject.CreateInstance<NavConfig>();
            n.cellSize = 0.02f;
            n.gridMin = new Vector2(-0.3f, -0.3f);
            n.gridMax = new Vector2(0.3f, 0.3f);
            return n;
        }

        static (OccupancyGrid grid, CostMap costs, AStarPlanner planner) Map(NavConfig n)
        {
            var g = new OccupancyGrid(n);
            g.AddKnownBounds(n.gridMin + Vector2.one * 0.04f, n.gridMax - Vector2.one * 0.04f);
            var c = new CostMap(g, n);
            return (g, c, new AStarPlanner(c, n));
        }

        [Test]
        public void AStar_OpenGrid_FindsARoughlyStraightPath()
        {
            var n = SmallNav();
            var m = Map(n);
            var path = m.planner.Plan(new Vector2(-0.15f, 0f), new Vector2(0.15f, 0f));
            Assert.That(path, Is.Not.Null, m.planner.LastResult);
            Assert.That(Vector2.Distance(path[path.Count - 1], new Vector2(0.15f, 0f)), Is.LessThan(0.03f));
            float len = 0f; var prev = new Vector2(-0.15f, 0f);
            foreach (var p in path) { len += Vector2.Distance(prev, p); prev = p; }
            Assert.That(len, Is.LessThan(0.36f));
        }

        [Test]
        public void AStar_GoesRoundAnObstacle()
        {
            var n = SmallNav();
            var m = Map(n);
            m.grid.MarkBump(Vector2.zero, 0.03f);
            var path = m.planner.Plan(new Vector2(-0.15f, 0f), new Vector2(0.15f, 0f));
            Assert.That(path, Is.Not.Null);
            foreach (var p in path) Assert.That(m.costs.IsBlocked(p), Is.False);
            var prev = new Vector2(-0.15f, 0f);
            foreach (var p in path)
            {
                Assert.That(m.costs.LineClear(prev, p), Is.True, $"segment to {p}");
                prev = p;
            }
        }

        [Test]
        public void AStar_WalledOffGoal_HasNoPath()
        {
            var n = SmallNav();
            var m = Map(n);
            // A real wall (learnt edges). Bump marks alone are deliberately passable at a high cost:
            // see LocalisationTests.BumpMark_IsAvoidedButNeverAWall.
            for (float z = -0.3f; z <= 0.3f; z += 0.01f) m.grid.MarkEdge(new Vector2(0.05f, z));
            Assert.That(m.planner.Plan(new Vector2(-0.15f, 0f), new Vector2(0.15f, 0f)), Is.Null);
        }

        [Test]
        public void AStar_GoalInsideAnObstacle_StopsNextToIt()
        {
            var n = SmallNav();
            var m = Map(n);
            m.grid.MarkBump(new Vector2(0.15f, 0f), 0.02f);
            var path = m.planner.Plan(new Vector2(-0.15f, 0f), new Vector2(0.15f, 0f));
            Assert.That(path, Is.Not.Null, m.planner.LastResult);
            Assert.That(m.costs.IsBlocked(path[path.Count - 1]), Is.False);
        }

        [Test]
        public void CostMap_KeepOutBlocksAndClears()
        {
            var n = SmallNav();
            var m = Map(n);
            m.costs.SetKeepOuts(new[] { new Vector4(0f, 0f, 0.05f, 0.05f) });
            Assert.That(m.costs.IsBlocked(Vector2.zero), Is.True);
            m.costs.SetKeepOuts(new Vector4[0]);
            Assert.That(m.costs.IsBlocked(Vector2.zero), Is.False);
        }

        // A scripted behaviour for the arbiter tests.
        class Fake : Behaviours.BehaviourBase
        {
            public bool Wants;
            public int Entered, Exited;
            readonly float _v;
            public Fake(string name, int priority, float v) : base(name, priority) { _v = v; }
            public override bool WantsControl(BlackBoard bb) => Wants;
            public override void OnEnter(BlackBoard bb) { base.OnEnter(bb); Entered++; }
            public override void OnExit(BlackBoard bb) { base.OnExit(bb); Exited++; }
            public override MotorRequest Tick(BlackBoard bb, float dt) => new MotorRequest(_v, 0f);
        }

        [Test]
        public void Arbiter_HighestWantingPriorityWins()
        {
            var a = new BehaviourArbiter();
            var low = new Fake("low", 10, 0.01f) { Wants = true };
            var high = new Fake("high", 90, 0.09f) { Wants = true };
            a.Add(low); a.Add(high);
            var bb = new BlackBoard();
            Assert.That(a.Tick(bb, 0.1f).Linear, Is.EqualTo(0.09f));
            Assert.That(a.Current, Is.SameAs(high));
        }

        [Test]
        public void Arbiter_PreemptsAndHandsBack()
        {
            var a = new BehaviourArbiter();
            var task = new Fake("task", 40, 0.04f) { Wants = true };
            var safety = new Fake("safety", 90, -0.02f);
            a.Add(task); a.Add(safety);
            var bb = new BlackBoard();
            a.Tick(bb, 0.1f);
            safety.Wants = true;
            Assert.That(a.Tick(bb, 0.1f).Linear, Is.EqualTo(-0.02f));
            Assert.That(task.Exited, Is.EqualTo(1));
            safety.Wants = false;
            Assert.That(a.Tick(bb, 0.1f).Linear, Is.EqualTo(0.04f));
            Assert.That(task.Entered, Is.EqualTo(2));
        }

        [Test]
        public void Arbiter_EqualPrioritiesKeepTheirOrder()
        {
            var a = new BehaviourArbiter();
            var first = new Fake("first", 50, 0.1f) { Wants = true };
            var second = new Fake("second", 50, 0.2f) { Wants = true };
            a.Add(first); a.Add(second);
            Assert.That(a.Tick(new BlackBoard(), 0.1f).Linear, Is.EqualTo(0.1f));
        }

        [Test]
        public void Arbiter_NothingWanting_Stops()
        {
            var a = new BehaviourArbiter();
            a.Add(new Fake("idle", 0, 0.1f));
            Assert.That(a.Tick(new BlackBoard(), 0.1f).IsStop, Is.True);
        }

        [Test]
        public void Mood_IdleMakesItCurious_FocusOverridesEverything()
        {
            var m = new MoodModel(ScriptableObject.CreateInstance<PersonalityConfig>());
            for (int i = 0; i < 100; i++) m.Tick(i, 1f, new MoodModel.Inputs { BatteryPercent = 100f, Idle = true });
            Assert.That(m.Mood, Is.EqualTo(Mood.Curious));
            m.Tick(101f, 1f, new MoodModel.Inputs { BatteryPercent = 100f, Focusing = true });
            Assert.That(m.Mood, Is.EqualTo(Mood.Focused));
        }

        [Test]
        public void Mood_LowBatteryIsSleepy()
        {
            var m = new MoodModel(ScriptableObject.CreateInstance<PersonalityConfig>());
            for (int i = 0; i < 600; i++) m.Tick(i, 1f, new MoodModel.Inputs { BatteryPercent = 5f, Moving = true });
            Assert.That(m.Mood, Is.EqualTo(Mood.Sleepy));
        }

        [Test]
        public void Focus_RunsThenBreaksThenEnds()
        {
            var f = new FocusTimer(min => min * 60f);
            bool brk = false, end = false;
            f.BreakStarted += () => brk = true;
            f.BreakEnded += () => end = true;
            f.StartFocus(1f, 0f);
            f.Tick(59f, 5f);
            Assert.That(f.State, Is.EqualTo(FocusState.Focus));
            f.Tick(61f, 5f);
            Assert.That(brk, Is.True);
            Assert.That(f.State, Is.EqualTo(FocusState.Break));
            f.Tick(61f + 299f, 5f);
            Assert.That(end, Is.False);
            f.Tick(61f + 301f, 5f);
            Assert.That(end, Is.True);
        }

        [Test]
        public void Focus_HeldBreakWaitsForTheReminder()
        {
            var f = new FocusTimer(min => min * 60f);
            f.StartBreak(5f, 0f);
            f.Hold();
            f.Tick(10000f, 5f);
            Assert.That(f.State, Is.EqualTo(FocusState.Break));
            f.RestartClock(5f, 10000f);
            f.Tick(10301f, 5f);
            Assert.That(f.State, Is.EqualTo(FocusState.Off));
        }
    }
}
