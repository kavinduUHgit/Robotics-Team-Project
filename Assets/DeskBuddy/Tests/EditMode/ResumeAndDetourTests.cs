using DeskBuddy.Behaviours;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// The fixes for the "zombie" loop: a task interrupted by a safety stop carries on instead of
    /// starting over, and a spot the robot got stuck at is avoided by the next plan.
    /// </summary>
    public class ResumeAndDetourTests
    {
        // A step that counts how it was started and resumed.
        class Step : BehaviourBase
        {
            public int Entered, Resumed;
            public Step() : base("Step") { }
            public override void OnEnter(BlackBoard bb) { base.OnEnter(bb); Entered++; }
            public override void OnResume(BlackBoard bb) { Status = BehaviourStatus.Running; Resumed++; }
            public override MotorRequest Tick(BlackBoard bb, float dt) => new MotorRequest(0.05f, 0f);
        }

        // A task with one child step, resuming with ResumeHere.
        class Task : BehaviourBase
        {
            public readonly Step Inner = new Step();
            public int Entered;
            public Task() : base("Task") { }
            public override void OnEnter(BlackBoard bb) { base.OnEnter(bb); Entered++; StartChild(Inner, bb); }
            public override void OnResume(BlackBoard bb) => ResumeHere(bb);
            public override MotorRequest Tick(BlackBoard bb, float dt) => TickChild(bb, dt);
            public float Age(BlackBoard bb) => Elapsed(bb);
        }

        [Test]
        public void InterruptedTask_ResumesItsStep_AndKeepsItsClock()
        {
            var bb = new BlackBoard { Time = 0f };
            var task = new Task();
            task.OnEnter(bb);
            bb.Time = 10f;
            task.OnExit(bb);     // a safety behaviour takes over
            bb.Time = 15f;
            task.OnResume(bb);   // and hands back
            Assert.That(task.Entered, Is.EqualTo(1), "the task must not start over");
            Assert.That(task.Inner.Entered, Is.EqualTo(1));
            Assert.That(task.Inner.Resumed, Is.EqualTo(1), "its running step resumes");
            Assert.That(task.Tick(bb, 0.02f).Linear, Is.EqualTo(0.05f), "and is driving again");
            Assert.That(task.Age(bb), Is.EqualTo(15f), "time limits keep counting across the interruption");
        }

        [Test]
        public void ReactionThatWaitedInTheQueue_DoesNotDriveOffTheDock()
        {
            var hop = new DeskBuddy.Motion.MotionPrimitive("hop", 1f, true, t => new DeskBuddy.Motion.PrimitiveFrame { Linear = -0.06f });
            var bb = new BlackBoard { Time = 0f };
            var task = new DeskBuddy.Motion.PrimitiveBehaviour(hop);
            task.OnEnter(bb);
            Assert.That(task.Tick(bb, 0.02f).Linear, Is.LessThan(0f), "off the dock it moves");
            bb.Telemetry.OnDockContacts = true;
            task = new DeskBuddy.Motion.PrimitiveBehaviour(hop);
            task.OnEnter(bb);
            Assert.That(task.Tick(bb, 0.02f).Linear, Is.EqualTo(0f), "on the dock it stays put");
            Assert.That(task.Status, Is.EqualTo(BehaviourStatus.Failed));
        }

        [Test]
        public void SeenObject_IsPlacedFromWhereTheRobotWasWhenTheFrameWasTaken()
        {
            var cfg = ScriptableObject.CreateInstance<DeskBuddyConfig>();
            cfg.robot = ScriptableObject.CreateInstance<RobotConfig>();
            cfg.perception = ScriptableObject.CreateInstance<PerceptionConfig>();
            var bb = new BlackBoard { Config = cfg, Odometry = new Odometry(cfg.robot) };
            // Seen dead ahead, low in the image (a mug on the desk about 20-30 cm away).
            var cup = new Detection { Label = "cup", Confidence = 0.9f, Box = new Rect(0.45f, 0.2f, 0.1f, 0.15f) };

            bb.Odometry.SetPose(new Pose2D(0f, 0f, Mathf.PI * 0.5f));   // it has since turned to face +x
            bb.DetectionsPose = new Pose2D(0f, 0f, 0f);                // but the frame was taken facing +z
            Assert.That(Brain.ObjectMemory.Estimate(bb, cup, out var at, out _), Is.True);
            Assert.That(at.y, Is.GreaterThan(0.1f), "ahead of where the camera was pointing (+z)");
            Assert.That(Mathf.Abs(at.x), Is.LessThan(0.02f), "not where the robot points now");
        }

        [Test]
        public void Undock_KnowsHowFarIsLeft_EvenOnceTheContactsAreOpen()
        {
            var cfg = ScriptableObject.CreateInstance<DeskBuddyConfig>();
            cfg.robot = ScriptableObject.CreateInstance<RobotConfig>();
            cfg.nav = ScriptableObject.CreateInstance<NavConfig>();
            cfg.behaviour = ScriptableObject.CreateInstance<BehaviourConfig>();
            var bb = new BlackBoard { Config = cfg, Odometry = new Odometry(cfg.robot) };
            var dock = bb.DockPose = new Pose2D(0.56f, 0.2f, 0f);
            float full = cfg.behaviour.undockDistance;

            Pose2D Back(float m) => new Pose2D(dock.X - dock.Forward.x * m, dock.Z - dock.Forward.y * m, dock.Heading);
            bb.Odometry.SetPose(Back(0.02f));   // 2 cm out: off the contacts, still between the rails
            Assert.That(UndockBehaviour.DistanceLeft(bb), Is.EqualTo(full - 0.02f).Within(0.002f));
            bb.Odometry.SetPose(Back(full));
            Assert.That(UndockBehaviour.DistanceLeft(bb), Is.EqualTo(0f), "undocked");
            bb.Odometry.SetPose(new Pose2D(dock.X + 0.15f, dock.Z - 0.05f, dock.Heading));
            Assert.That(UndockBehaviour.DistanceLeft(bb), Is.EqualTo(0f), "beside the dock, not in it");
        }

        [Test]
        public void DeskDetectorNames_BecomeTheRobotsLabels()
        {
            Assert.That(Perception.YoloDetector.RobotLabel("phone"), Is.EqualTo("cell phone"));
            Assert.That(Perception.YoloDetector.RobotLabel("mug"), Is.EqualTo("cup"));
            Assert.That(Perception.YoloDetector.RobotLabel("tv monitor"), Is.EqualTo("tv"));
            Assert.That(Perception.YoloDetector.RobotLabel("keyboard"), Is.EqualTo("keyboard"));
        }

        // A trip that fails at once, or moves the robot to its goal.
        class FakeTrip : BehaviourBase
        {
            readonly Vector2 _goal;
            readonly bool _works;
            public FakeTrip(Vector2 goal, bool works) : base("Trip") { _goal = goal; _works = works; }
            public override MotorRequest Tick(BlackBoard bb, float dt)
            {
                if (!_works) return Fail("blocked");
                bb.Odometry.SetPose(new Pose2D(_goal.x, _goal.y, 0f));
                return Succeed("there");
            }
        }

        static GoNearBehaviour GoNear(bool tripsWork, System.Collections.Generic.List<Vector2> goals, out BlackBoard bb)
        {
            var cfg = ScriptableObject.CreateInstance<DeskBuddyConfig>();
            cfg.robot = ScriptableObject.CreateInstance<RobotConfig>();
            cfg.perception = ScriptableObject.CreateInstance<PerceptionConfig>();
            bb = new BlackBoard { Config = cfg, Odometry = new Odometry(cfg.robot) };
            bb.Odometry.SetPose(new Pose2D(0f, 0f, 0f));
            var f = new TaskFactory { MakeTrip = (b, goal, heading) => { goals.Add(goal); return new FakeTrip(goal, tripsWork); } };
            var near = new GoNearBehaviour("cup", new Vector2(0.6f, 0f), f);
            near.OnEnter(bb);
            for (int i = 0; i < 20 && near.Status == BehaviourStatus.Running && !near.Reason.StartsWith("turning"); i++)
            {
                bb.Time += 0.1f;
                near.Tick(bb, 0.1f);
            }
            return near;
        }

        [Test]
        public void GoNear_StopsBesideTheObject_OnTheNearSide()
        {
            var goals = new System.Collections.Generic.List<Vector2>();
            var near = GoNear(true, goals, out var bb);
            Assert.That(goals.Count, Is.EqualTo(1));
            Assert.That(Vector2.Distance(goals[0], new Vector2(0.6f, 0f)), Is.InRange(0.1f, bb.Config.perception.nearDistance), "beside it, not on it");
            Assert.That(goals[0].x, Is.LessThan(0.5f), "the side the robot comes from");
            Assert.That(near.Reason, Does.StartWith("turning to the mug"), "then it faces the object");
        }

        [Test]
        public void GoNear_TriesOtherSides_ThenSaysItCouldNot()
        {
            var goals = new System.Collections.Generic.List<Vector2>();
            var near = GoNear(false, goals, out var bb);
            Assert.That(near.Status, Is.EqualTo(BehaviourStatus.Failed));
            Assert.That(goals.Count, Is.EqualTo(bb.Config.perception.findApproachAttempts));
            Assert.That(Vector2.Distance(goals[0], goals[1]), Is.GreaterThan(0.09f), "a different side");
        }

        static NavConfig Nav()
        {
            var n = ScriptableObject.CreateInstance<NavConfig>();
            n.cellSize = 0.02f;
            n.gridMin = new Vector2(-0.3f, -0.3f);
            n.gridMax = new Vector2(0.3f, 0.3f);
            return n;
        }

        [Test]
        public void StuckSpot_SendsTheNextPlanAnotherWay_ButIsNoWall()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            Vector2 from = new Vector2(-0.2f, 0f), to = new Vector2(0.2f, 0f), stuck = Vector2.zero;

            var straight = planner.Plan(from, to);
            Assert.That(MinDistance(from, straight, stuck), Is.LessThan(0.02f), "with nothing known, the route goes straight through");

            costs.AddDetour(stuck);
            Assert.That(costs.IsBlocked(stuck), Is.False, "if there is no other way it may still go there");
            var round = planner.Plan(from, to);
            Assert.That(round, Is.Not.Null);
            Assert.That(MinDistance(from, round, stuck), Is.GreaterThan(n.detourRadius - n.cellSize), "the replan goes round the stuck spot");

            costs.ClearDetours();
            Assert.That(MinDistance(from, planner.Plan(from, to), stuck), Is.LessThan(0.02f), "a new command starts clean");
        }

        [Test]
        public void StuckSpots_AreCapped_OldestDropped()
        {
            var n = Nav();
            var costs = new CostMap(new OccupancyGrid(n), n);
            for (int i = 0; i < n.maxDetours + 3; i++) costs.AddDetour(new Vector2(-0.25f + 0.05f * i, 0.2f));
            Assert.That(costs.DetourCount, Is.EqualTo(n.maxDetours));
        }

        // Closest the route (start, then the planner's waypoints) passes to p.
        static float MinDistance(Vector2 start, System.Collections.Generic.List<Vector2> waypoints, Vector2 p)
        {
            var path = new System.Collections.Generic.List<Vector2> { start };
            path.AddRange(waypoints);
            float best = float.PositiveInfinity;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector2 a = path[i], b = path[i + 1], ab = b - a;
                float t = ab.sqrMagnitude < 1e-9f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
