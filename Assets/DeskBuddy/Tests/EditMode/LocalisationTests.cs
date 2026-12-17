using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// Dock-marker re-localisation (geometry and fusion), soft bump marks that wipe when driven over,
    /// and the firmware slip check.
    /// </summary>
    public class LocalisationTests
    {
        const float CameraForward = 0.053f;   // RobotConfig default
        const float FootprintRadius = 0.03f;  // RobotConfig default
        static readonly Pose2D Dock = new Pose2D(0.56f, 0.195f, 0f);

        static NavConfig Nav() => ScriptableObject.CreateInstance<NavConfig>();

        /// <summary>The noise-free sighting a robot at <paramref name="robot"/> would get.</summary>
        static MarkerSighting Exact(MarkerLocaliser loc, Pose2D robot, int id = 0)
        {
            loc.MarkerPose(Dock, id, out var marker, out float facing);
            var camera = robot.Position + robot.Forward * CameraForward;
            var flat = marker - camera;
            float sight = Mathf.Atan2(flat.x, flat.y);
            return new MarkerSighting
            {
                Id = id,
                Range = flat.magnitude,
                Bearing = Pose2D.WrapAngle(sight - robot.Heading),
                RelativeYaw = Pose2D.WrapAngle(facing - sight - Mathf.PI)
            };
        }

        [TestCase(0.3f, -0.2f, 20f, 0)]
        [TestCase(0.56f, 0.0f, 0f, 0)]
        [TestCase(0.8f, -0.1f, -35f, 0)]
        [TestCase(-0.4f, 0.1f, 80f, 1)]     // left half of the desk: the left face
        [TestCase(0.75f, 0.25f, -100f, 2)]  // beside the dock on the right: the right face
        public void Sighting_GivesBackTheTruePose(float x, float z, float headingDeg, int id)
        {
            var loc = new MarkerLocaliser(Nav(), CameraForward);
            var truth = new Pose2D(x, z, headingDeg * Mathf.Deg2Rad);
            var s = Exact(loc, truth, id);
            float heading = loc.HeadingFrom(s, Dock);
            Assert.That(Mathf.Abs(Pose2D.WrapAngle(heading - truth.Heading)), Is.LessThan(1e-4f));
            var pose = loc.PoseFrom(s, Dock, heading);
            Assert.That(Vector2.Distance(pose.Position, truth.Position), Is.LessThan(1e-4f));
        }

        [Test]
        public void Fuse_AfterALongBumpyDrive_SnapsMostOfTheWayToTheTruth()
        {
            var loc = new MarkerLocaliser(Nav(), CameraForward);
            loc.Moved(3f);
            loc.Stalled(); loc.Stalled();
            var truth = new Pose2D(0.3f, -0.15f, 25f * Mathf.Deg2Rad);
            var drifted = new Pose2D(0.42f, -0.05f, 40f * Mathf.Deg2Rad);   // 16 cm and 15° off
            var fused = loc.Fuse(drifted, Exact(loc, truth), Dock);
            Assert.That(Vector2.Distance(fused.Position, truth.Position), Is.LessThan(0.03f));
            Assert.That(Mathf.Abs(Pose2D.WrapAngle(fused.Heading - truth.Heading)) * Mathf.Rad2Deg, Is.LessThan(4f));
            Assert.That(loc.PositionSigma, Is.LessThan(0.05f), "one good sighting makes the pose trusted again");
        }

        [Test]
        public void Fuse_RightAfterTheDock_TrustsOdometryOverAFarSighting()
        {
            var loc = new MarkerLocaliser(Nav(), CameraForward);   // just left the dock: σ = 3 mm
            var truth = new Pose2D(0.0f, -0.2f, 50f * Mathf.Deg2Rad);
            var s = Exact(loc, truth);
            s.RelativeYaw += 6f * Mathf.Deg2Rad;                   // a noisy tilt at 0.7 m
            var fused = loc.Fuse(truth, s, Dock);
            Assert.That(Vector2.Distance(fused.Position, truth.Position), Is.LessThan(0.005f));
        }

        [Test]
        public void Stall_AndDistance_GrowTheUncertainty()
        {
            var loc = new MarkerLocaliser(Nav(), CameraForward);
            float s0 = loc.PositionSigma;
            loc.Moved(0.5f);
            float s1 = loc.PositionSigma;
            loc.Stalled();
            Assert.That(s1, Is.GreaterThan(s0));
            Assert.That(loc.PositionSigma, Is.GreaterThan(s1));
            loc.PoseKnown();
            Assert.That(loc.PositionSigma, Is.LessThan(0.005f));
        }

        static (OccupancyGrid grid, CostMap costs, AStarPlanner planner) Map(NavConfig n)
        {
            n.gridMin = new Vector2(-0.3f, -0.3f);
            n.gridMax = new Vector2(0.3f, 0.3f);
            var g = new OccupancyGrid(n);
            var c = new CostMap(g, n);
            return (g, c, new AStarPlanner(c, n));
        }

        [Test]
        public void BumpMarks_AreAvoided_ButNeverCutTheRobotOff()
        {
            var n = Nav();
            var m = Map(n);
            // One bump: dear, not a wall.
            m.grid.MarkBump(new Vector2(0.15f, 0.2f), n.bumpMarkRadius);
            Assert.That(m.costs.IsBlocked(new Vector2(0.15f, 0.2f)), Is.False);
            Assert.That(m.costs.IsAvoided(new Vector2(0.15f, 0.2f)), Is.True);
            // A wall of overlapping bump marks right across the grid (bumped again and again, so walls):
            // a drifted pose could have put them anywhere, so the fallback plan still gets through.
            for (float z = -0.3f; z <= 0.3f; z += 0.01f) m.grid.MarkBump(new Vector2(0f, z), n.bumpMarkRadius);
            Assert.That(m.costs.IsAvoided(new Vector2(0f, 0f)), Is.True);
            Assert.That(m.costs.LineSafe(new Vector2(-0.2f, 0f), new Vector2(0.2f, 0f)), Is.False);
            Assert.That(m.planner.Plan(new Vector2(-0.2f, 0f), new Vector2(0.2f, 0f)), Is.Not.Null, "bump marks alone must not cut the robot off");
        }

        [Test]
        public void BumpMark_UnderTheRobotCentre_IsWiped()
        {
            var n = Nav();
            var m = Map(n);
            var c = new Vector2Int(20, 20);
            var spot = m.grid.CellCentre(c.x, c.y);
            m.grid.MarkBump(spot, 0f);
            Assert.That(m.grid.IsBumpOnly(c.x, c.y), Is.True);
            m.grid.MarkVisited(spot, FootprintRadius);
            Assert.That(m.grid.IsBumpOnly(c.x, c.y), Is.False);
        }

        static SlipDetector Slip(out SafetyConfig cfg)
        {
            cfg = ScriptableObject.CreateInstance<SafetyConfig>();
            return new SlipDetector(cfg, 50f);
        }

        [Test]
        public void Slip_WheelsRollButSonarStaysPut_IsFlagged()
        {
            var slip = Slip(out var cfg);
            bool flagged = false;
            for (int i = 0; i < 60 && !flagged; i++) flagged = slip.Update(i * 0.002f, 0.12f, true);   // 10 cm/s, echo fixed
            Assert.That(flagged, Is.True);
        }

        [Test]
        public void Slip_RealMotionTowardsAWall_IsNotFlagged()
        {
            var slip = Slip(out var cfg);
            for (int i = 0; i < 100; i++)
                Assert.That(slip.Update(i * 0.002f, 0.4f - i * 0.002f, true), Is.False);
        }

        [Test]
        public void Slip_NoEcho_StaysQuiet()
        {
            var slip = Slip(out var cfg);
            for (int i = 0; i < 100; i++)
                Assert.That(slip.Update(i * 0.002f, cfg.slipMaxRange + 0.5f, false), Is.False);
        }
    }
}
