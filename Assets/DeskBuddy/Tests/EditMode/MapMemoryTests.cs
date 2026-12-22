using DeskBuddy.Core;
using DeskBuddy.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// The map across sessions (what is kept, what must be sensed again), the fallback route through
    /// remembered edges, the narrow-gap band of the cost map, and the dock's fixed keep-outs.
    /// </summary>
    public class MapMemoryTests
    {
        static NavConfig Nav()
        {
            var n = ScriptableObject.CreateInstance<NavConfig>();
            n.cellSize = 0.02f;
            n.gridMin = new Vector2(-0.4f, -0.4f);
            n.gridMax = new Vector2(0.4f, 0.4f);
            return n;
        }

        static Vector2Int Cell(OccupancyGrid g, Vector2 p) => g.ToCell(p);

        [Test]
        public void NewSession_DropsObstacles_RemembersEdges()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var bump = new Vector2(0.1f, 0.1f);
            var edge = new Vector2(-0.2f, 0f);
            g.MarkBump(bump, 0.02f);
            g.MarkEdge(edge);
            for (int i = 0; i < 10; i++) g.UpdateBeam(new Vector2(0f, -0.3f), 0f, 0.2f, 1f);   // an obstacle at (0, -0.1)
            var obstacle = g.ToCell(new Vector2(0f, -0.1f));
            Assert.That(g.Get(obstacle.x, obstacle.y), Is.EqualTo(CellState.Occupied), "set-up");

            var counts = g.StartNewSession();

            var b = Cell(g, bump);
            Assert.That(g.Get(b.x, b.y), Is.Not.EqualTo(CellState.Occupied), "bump marks are sensed again, not remembered");
            Assert.That(g.Get(obstacle.x, obstacle.y), Is.Not.EqualTo(CellState.Occupied), "LiDAR obstacles are sensed again");
            var e = Cell(g, edge);
            Assert.That(g.Get(e.x, e.y), Is.EqualTo(CellState.Edge), "edges are remembered");
            Assert.That(g.IsRememberedEdge(e.x, e.y), Is.True);
            Assert.That(counts.x, Is.GreaterThan(0));
            Assert.That(counts.y, Is.EqualTo(1));
        }

        [Test]
        public void NewSession_DropsToFEdges_KeepsFeltOnes()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var felt = new Vector2(-0.2f, 0f);
            var inferred = new Vector2(0.2f, 0f);
            g.MarkEdge(felt);
            g.MarkSeenEdge(inferred);
            g.StartNewSession();
            var f = Cell(g, felt);
            var i = Cell(g, inferred);
            Assert.That(g.IsRememberedEdge(f.x, f.y), Is.True, "a cliff sensor felt it");
            Assert.That(g.Get(i.x, i.y), Is.Not.EqualTo(CellState.Edge), "the ToF sees a real edge again; a false one must not stay");
        }

        [Test]
        public void NewSession_FromAnOlderMap_DropsEdgesToo()
        {
            var g = new OccupancyGrid(Nav());
            var edge = new Vector2(-0.2f, 0f);
            g.MarkEdge(edge);
            g.StartNewSession(dropEdges: true);
            var e = Cell(g, edge);
            Assert.That(g.Get(e.x, e.y), Is.Not.EqualTo(CellState.Edge));
        }

        [Test]
        public void RememberedEdge_ErasedByAClearView_ButThisSessionsCliffStays()
        {
            var g = new OccupancyGrid(Nav());
            var old = new Vector2(-0.2f, 0f);
            var felt = new Vector2(0.2f, 0f);
            g.MarkEdge(old);
            g.StartNewSession();
            g.MarkEdge(felt);
            g.ClearSeenDesk(old);
            g.ClearSeenDesk(felt);
            var o = Cell(g, old);
            var f = Cell(g, felt);
            Assert.That(g.Get(o.x, o.y), Is.Not.EqualTo(CellState.Edge), "the ToF saw desk where an old edge was");
            Assert.That(g.Get(f.x, f.y), Is.EqualTo(CellState.Edge), "a cliff felt this session is not taken back");
        }

        [Test]
        public void Planner_BoxedInByRememberedEdges_FallsBackThroughThem()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            // A ring of edges round the start, as a drifted pose left them last session.
            for (float a = 0f; a < 360f; a += 3f)
            {
                float r = a * Mathf.Deg2Rad;
                g.MarkEdge(new Vector2(-0.2f, 0f) + 0.15f * new Vector2(Mathf.Sin(r), Mathf.Cos(r)));
            }
            var start = new Vector2(-0.2f, 0f);
            var goal = new Vector2(0.25f, 0f);
            Assert.That(planner.Plan(start, goal), Is.Null, "set-up: this session's edges are walls");

            g.StartNewSession();
            var path = planner.Plan(start, goal);
            Assert.That(path, Is.Not.Null, planner.LastResult);
            StringAssert.Contains("remembered", planner.LastResult);
            Assert.That(costs.FallbackMode, Is.False, "the soft mode is only for the fallback plan");
        }

        [Test]
        public void ToFEdge_NotMarkedWhereTheRobotHasDriven()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var driven = new Vector2(0.1f, 0f);
            var elsewhere = new Vector2(-0.1f, 0f);
            g.MarkVisited(driven, 0.05f);
            g.MarkSeenEdge(driven);
            g.MarkSeenEdge(elsewhere);
            var d = Cell(g, driven);
            var e = Cell(g, elsewhere);
            Assert.That(g.Get(d.x, d.y), Is.EqualTo(CellState.Free), "the robot stood there: it is desk");
            Assert.That(g.Get(e.x, e.y), Is.EqualTo(CellState.Edge), "a ToF edge elsewhere still counts");
            g.MarkEdge(driven);
            Assert.That(g.Get(d.x, d.y), Is.EqualTo(CellState.Edge), "a cliff sensor's edge always counts");
        }

        [Test]
        public void Planner_ThisSessionsToFEdges_StayWalls_EvenInTheFallback()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            var start = new Vector2(-0.2f, 0f);
            for (float a = 0f; a < 360f; a += 3f)
            {
                float r = a * Mathf.Deg2Rad;
                g.MarkSeenEdge(start + 0.15f * new Vector2(Mathf.Sin(r), Mathf.Cos(r)));
            }
            Assert.That(planner.Plan(start, new Vector2(0.25f, 0f)), Is.Null, planner.LastResult);
        }

        [Test]
        public void Planner_RememberedEdgesStillWalls_WhenThereIsAnotherWay()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            for (float z = -0.05f; z <= 0.05f; z += 0.01f) g.MarkEdge(new Vector2(0f, z));   // a short wall across the direct line
            g.StartNewSession();
            var path = planner.Plan(new Vector2(-0.25f, 0f), new Vector2(0.25f, 0f));
            Assert.That(path, Is.Not.Null);
            Assert.That(planner.LastResult, Is.EqualTo("ok"), "went round, not through");
            foreach (var p in path) Assert.That(costs.IsBlocked(p), Is.False);
        }

        [Test]
        public void CostMap_GapWiderThanTheRobotButNarrowerThanItsCircle_IsPassableAtACost()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            // Two walls with a 0.12 m gap: wider than the robot (2 × inscribed = 0.092) but narrower than
            // its circle (2 × radius = 0.12 plus a cell either side).
            for (float x = -0.4f; x <= 0.4f; x += 0.01f)
            {
                if (Mathf.Abs(x) < 0.06f) continue;
                for (int k = 0; k < 8; k++) g.UpdateBeam(new Vector2(x, -0.3f), 0f, 0.3f, 1f);
            }
            var gap = new Vector2(0f, 0f);
            var c = g.ToCell(gap);
            Assert.That(costs.IsBlocked(c.x, c.y), Is.False, "the middle of the gap is not a wall");
            Assert.That(costs.Cost(c.x, c.y), Is.GreaterThanOrEqualTo(n.clearanceCost), "but it costs extra");
            var path = planner.Plan(new Vector2(0f, -0.25f), new Vector2(0f, 0.25f));
            Assert.That(path, Is.Not.Null, planner.LastResult);
        }

        [Test]
        public void CostMap_ObjectCore_IsAWall_ItsPossibleExtent_Avoided()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var phone = new Vector2(0f, 0f);
            const float core = 0.035f, extent = 0.0725f;
            costs.SetKeepOuts(new[] { new Vector4(phone.x, phone.y, core, core) },
                              new[] { new Vector4(phone.x, phone.y, extent, extent) });
            var inCore = g.ToCell(phone + new Vector2(core + n.inscribedRadius - 0.01f, 0f));
            Assert.That(costs.IsBlocked(inCore.x, inCore.y), Is.True, "the certain part is a wall");
            var inExtent = g.ToCell(phone + new Vector2(extent + n.inscribedRadius - 0.01f, 0f));
            Assert.That(costs.IsBlocked(inExtent.x, inExtent.y), Is.False, "where it may reach is not");
            Assert.That(costs.Cost(inExtent.x, inExtent.y), Is.GreaterThanOrEqualTo(n.bumpCost),
                        "but avoided if there is any other way: tight cost alone still sent routes over a phone's end");
        }

        [Test]
        public void CostMap_SeenLowObject_AndRepeatBump_AreWalls_ASingleBumpIsNot()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var seen = new Vector2(-0.2f, 0f);
            var once = new Vector2(0f, 0f);
            var twice = new Vector2(0.2f, 0f);
            g.MarkLow(seen);
            g.MarkBump(once, 0f);
            g.MarkBump(twice, 0f);
            g.MarkBump(twice, 0f);
            Assert.That(costs.IsBlocked(seen), Is.True, "the ToF saw it");
            Assert.That(costs.IsBlocked(twice), Is.True, "bumped there twice");
            Assert.That(costs.IsBlocked(once), Is.False, "one bump may be a drifted pose");
            Assert.That(costs.Cost(g.ToCell(once).x, g.ToCell(once).y), Is.GreaterThanOrEqualTo(n.bumpCost));
            costs.FallbackMode = true;
            Assert.That(costs.IsBlocked(seen), Is.False, "the fallback plan may cross it");
            costs.FallbackMode = false;
            g.StartNewSession();
            Assert.That(costs.IsBlocked(twice), Is.False, "a new session forgets bumps");
        }

        [Test]
        public void Planner_BoxedInByLowObjectMarks_FallsBackThroughThem()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var planner = new AStarPlanner(costs, n);
            var start = new Vector2(-0.2f, 0f);
            for (float a = 0f; a < 360f; a += 3f)
            {
                float r = a * Mathf.Deg2Rad;
                g.MarkLow(start + 0.15f * new Vector2(Mathf.Sin(r), Mathf.Cos(r)));
            }
            var path = planner.Plan(start, new Vector2(0.25f, 0f));
            Assert.That(path, Is.Not.Null, planner.LastResult);
            StringAssert.Contains("no other way", planner.LastResult);
        }

        [Test]
        public void CostMap_DockFootprint_KeepsTheRobotOffTheRails()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            var costs = new CostMap(g, n);
            var dock = new Pose2D(0f, 0.2f, 0f);
            foreach (var box in n.dockFootprint) costs.AddFixedKeepOut(dock, box);
            var rail = dock.Position + new Vector2(n.dockFootprint[0].y, n.dockFootprint[0].x);
            var r = g.ToCell(rail);
            Assert.That(costs.IsBlocked(r.x, r.y), Is.True, "the rail is a wall");
            var approach = dock.Position + new Vector2(0f, -0.2f);
            var a = g.ToCell(approach);
            Assert.That(costs.IsBlocked(a.x, a.y), Is.False, "the approach in front of the dock is open");
            costs.SetKeepOuts(new System.Collections.Generic.List<Vector4>());
            Assert.That(costs.IsBlocked(r.x, r.y), Is.True, "clearing the object keep-outs leaves the dock's");
        }

        [Test]
        public void Overhang_SurvivesBeamsThatPassUnderIt()
        {
            var g = new OccupancyGrid(Nav());
            var at = new Vector2(0f, 0.2f);
            g.MarkOverhang(at);
            for (int i = 0; i < 50; i++) g.UpdateBeam(Vector2.zero, 0f, 0.4f, 0.4f, false);
            var c = g.ToCell(at);
            Assert.That(g.Get(c.x, c.y), Is.EqualTo(CellState.Occupied));
            g.ClearOverhang(Vector2.zero, new Vector2(0f, 0.4f));
            Assert.That(g.Get(c.x, c.y), Is.Not.EqualTo(CellState.Occupied), "a beam at head height went through");
            g.MarkOverhang(at);
            g.StartNewSession();
            Assert.That(g.Get(c.x, c.y), Is.Not.EqualTo(CellState.Occupied), "furniture may move between sessions");
        }

        [Test]
        public void LowObject_SurvivesBeamsOverIt_ButGoesWhenTheDeskIsSeen()
        {
            var g = new OccupancyGrid(Nav());
            var at = new Vector2(0f, 0.2f);
            var c = g.ToCell(at);
            for (int i = 0; i < 5; i++) g.UpdateBeam(Vector2.zero, 0f, 0.2f, 0.2f);
            Assert.That(g.Get(c.x, c.y), Is.EqualTo(CellState.Occupied));
            for (int i = 0; i < 50; i++) g.UpdateBeam(Vector2.zero, 0f, 0.4f, 0.4f, true, 0.19f);   // looks over it at a wall
            Assert.That(g.Get(c.x, c.y), Is.EqualTo(CellState.Occupied));
            for (int i = 0; i < 20; i++) g.ClearSeenDesk(at);
            Assert.That(g.Get(c.x, c.y), Is.Not.EqualTo(CellState.Occupied), "bare desk seen: a mark from a drifted pose must go");
        }

        [Test]
        public void TurnOnTheSpot_EasesAwayFirst_ButNotForEver()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            g.MarkLow(new Vector2(0f, 0.06f));   // right in front, inside the circle the corners sweep
            var costs = new CostMap(g, n);
            var follower = new PathFollower();
            var here = new Pose2D(0f, 0f, 0f);
            follower.SetPath(here.Position, new[] { new Vector2(0.3f, 0f) }, 0f);   // the way on is to the side
            var first = follower.Tick(here, 0.1f, n, 0.1f, 0f, DriveMode.Normal, costs);
            Assert.That(first.Linear, Is.LessThan(0f), "backs away from it");
            MotorRequest last = first;
            for (float t = 0.1f; t < n.turnEaseMaxTime + 0.3f; t += 0.1f)
            {
                if (t > 0.5f && t < 0.65f) follower.SetPath(here.Position, new[] { new Vector2(0.3f, 0f) }, t);   // a replan is no fresh start
                last = follower.Tick(here, 0.1f, n, 0.1f, t, DriveMode.Normal, costs);
            }
            Assert.That(last.Linear, Is.EqualTo(0f));
            Assert.That(last.Angular, Is.GreaterThan(0f), "held in place: turn anyway");
        }

        [Test]
        public void Planner_TakesATightGap_RatherThanAnAbsurdDetour()
        {
            var n = Nav();
            n.robotRadius = 0.083f;
            n.inscribedRadius = 0.063f;
            var g = new OccupancyGrid(n);
            // A wall across the map with a 12 cm gap in the middle (marks included) and a wide way round at the far right.
            for (float x = -0.4f; x < 0.22f; x += 0.01f)
                if (Mathf.Abs(x) > 0.06f) for (int i = 0; i < 5; i++) g.UpdateBeam(new Vector2(x, -0.1f), 0f, 0.1f, 0.1f);
            var costs = new CostMap(g, n);
            Vector2 from = new Vector2(0f, -0.12f), to = new Vector2(0f, 0.12f);
            Assert.That(costs.IsBlocked(Vector2.zero), Is.True, "set-up: too tight for the normal plan");
            var path = new AStarPlanner(costs, n).Plan(from, to);
            Assert.That(path, Is.Not.Null);
            float length = 0f;
            var at = from;
            foreach (var p in path) { length += Vector2.Distance(at, p); at = p; }
            Assert.That(length, Is.LessThan(0.35f), "straight through the gap");
            Assert.That(costs.Squeeze, Is.False, "only for that plan");
        }

        [Test]
        public void ClearestHeading_PointsAwayFromAWall()
        {
            var n = Nav();
            var g = new OccupancyGrid(n);
            for (float x = -0.3f; x <= 0.3f; x += 0.01f) g.MarkLow(new Vector2(x, 0.15f));
            float? h = FrontierPicker.ClearestHeading(new Pose2D(0f, 0f, 0f), new CostMap(g, n), n);
            Assert.That(h.HasValue, Is.True);
            Assert.That(Mathf.Cos(h.Value), Is.LessThan(0.3f), "not towards the wall ahead");
        }
    }
}
