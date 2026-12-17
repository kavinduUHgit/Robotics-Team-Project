using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Navigation;
using DeskBuddy.Sensors;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// The add-on sensors' maths: the ToF desk-plane interpretation (low objects, drop-offs, noise
    /// rejection), the forward clearance the veto gets, the gyro in odometry, and LiDAR / ToF map marks.
    /// Synthetic frames are built from the same mounting geometry the firmware assumes.
    /// </summary>
    public class AddOnSensorTests
    {
        static SensorConfig Sensors() => ScriptableObject.CreateInstance<SensorConfig>();
        static RobotConfig Robot() => ScriptableObject.CreateInstance<RobotConfig>();

        /// <summary>
        /// One noise-free ToF frame on a flat desk, with an optional box (height <paramref name="boxHeight"/>,
        /// from <paramref name="boxFrom"/> m ahead of the robot centre) and an optional desk edge at
        /// <paramref name="deskEnds"/> m ahead (nothing in range beyond it).
        /// </summary>
        static TofFrame Frame(SensorConfig s, RobotConfig r, float boxHeight = 0f, float boxFrom = float.PositiveInfinity,
                              float deskEnds = float.PositiveInfinity, float extraNoseUpDeg = 0f)
        {
            int n = s.tofZones;
            var frame = new TofFrame { Ranges = new float[n * n] };
            var tilt = Quaternion.Euler(s.tofTiltDown - r.restPitchUpDeg - extraNoseUpDeg, 0f, 0f);
            float h = r.tofHeight;
            for (int i = 0; i < n * n; i++)
            {
                var d = tilt * TofVL53L5CX.ZoneDirection(i / n, i % n, n, s.tofFov);
                float range = 0f;
                // The box's front face, then its top, then the desk.
                float rFace = (boxFrom - r.tofForward) / d.z;
                float yFace = h + d.y * rFace;
                if (boxHeight > 0f && rFace > 0f && yFace >= 0f && yFace <= boxHeight) range = rFace;
                else if (boxHeight > 0f && d.y < 0f && h > boxHeight && r.tofForward + d.z * (boxHeight - h) / d.y >= boxFrom)
                    range = (boxHeight - h) / d.y;
                else if (d.y < 0f)
                {
                    float rDesk = h / -d.y;
                    if (r.tofForward + d.z * rDesk < deskEnds) range = rDesk;
                }
                frame.Ranges[i] = range <= s.tofMaxRange ? range : 0f;
            }
            return frame;
        }

        /// <summary>Feed the same frame enough times for the averaging to give a verdict.</summary>
        static TofFrame Settle(TofInterpreter tof, SensorConfig s, System.Func<TofFrame> make)
        {
            TofFrame f = null;
            for (int k = 0; k < s.tofConfirmFrames; k++) { f = make(); tof.Process(f); }
            return f;
        }

        [Test]
        public void Tof_FlatDesk_IsClear()
        {
            var s = Sensors(); var r = Robot();
            var f = Settle(new TofInterpreter(s, r), s, () => Frame(s, r));
            Assert.AreEqual(0, f.LowObjects.Length, "low objects on a bare desk");
            Assert.AreEqual(0, f.DropOffs.Length, "drop-offs on a bare desk");
            Assert.Greater(f.ClearDesk.Length, 20, "most zones should see clear desk");
        }

        [Test]
        public void Tof_Notebook8mm_IsALowObject()
        {
            var s = Sensors(); var r = Robot();
            float from = r.tofForward + 0.05f;
            var f = Settle(new TofInterpreter(s, r), s, () => Frame(s, r, 0.008f, from));
            Assert.Greater(f.LowObjects.Length, 0, "an 8 mm notebook 5 cm ahead must be seen");
            foreach (var p in f.LowObjects) Assert.GreaterOrEqual(p.y, from - 0.01f, "low object placed in front of the notebook edge");
        }

        [Test]
        public void Tof_MousePad3mm_IsNotALowObject()
        {
            var s = Sensors(); var r = Robot();
            var f = Settle(new TofInterpreter(s, r), s, () => Frame(s, r, 0.003f, r.tofForward + 0.04f));
            Assert.AreEqual(0, f.LowObjects.Length, "a 3 mm pad is drivable and must not block the robot");
        }

        [Test]
        public void Tof_DeskEdge_IsADropOff()
        {
            var s = Sensors(); var r = Robot();
            float edge = r.tofForward + 0.08f;
            var f = Settle(new TofInterpreter(s, r), s, () => Frame(s, r, deskEnds: edge));
            Assert.Greater(f.DropOffs.Length, 0, "the desk edge 8 cm ahead must be seen");
            foreach (var p in f.DropOffs) Assert.GreaterOrEqual(p.y, edge - 0.005f, "drop-off marked before the real edge");
            Assert.AreEqual(0, f.LowObjects.Length);
        }

        [Test]
        public void Tof_OneOddZone_IsIgnored()
        {
            var s = Sensors(); var r = Robot();
            var tof = new TofInterpreter(s, r);
            var f = Settle(tof, s, () =>
            {
                var frame = Frame(s, r);
                frame.Ranges[5 * s.tofZones + 3] *= 0.5f;   // one zone reads half the distance: a glitch
                return frame;
            });
            Assert.AreEqual(0, f.LowObjects.Length, "a lone zone with no neighbour agreeing is noise");
        }

        /// <summary>"Up" in the body frame with the nose up by this much in all (deg).</summary>
        static Vector3 UpNoseUp(float deg) => new Vector3(0f, Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        [Test]
        public void Tof_NoseUpBody_WithImuTilt_SeesNoFalseDropOff()
        {
            // Spinning on the spot tips the nose up ~1° more than at rest: the desk ahead reads
            // further away. With the accelerometer's "up" the firmware expects that and sees desk.
            var s = Sensors(); var r = Robot();
            float extra = 1.5f;
            var tof = new TofInterpreter(s, r);
            TofFrame f = null;
            for (int k = 0; k < s.tofConfirmFrames; k++) { f = Frame(s, r, extraNoseUpDeg: extra); tof.Process(f, UpNoseUp(r.restPitchUpDeg + extra)); }
            Assert.AreEqual(0, f.DropOffs.Length, "a bare desk seen nose-up is still desk");
            Assert.AreEqual(0, f.LowObjects.Length);
            Assert.Greater(f.ClearDesk.Length, 20);
        }

        [Test]
        public void Tof_TippedOverSomething_GivesNoVerdict()
        {
            // A wheel up on the phone tips the body 4–6°: no zone is judged, nothing gets mapped.
            var s = Sensors(); var r = Robot();
            var tof = new TofInterpreter(s, r);
            TofFrame f = null;
            for (int k = 0; k < s.tofConfirmFrames + 1; k++) { f = Frame(s, r, extraNoseUpDeg: 5f); tof.Process(f, UpNoseUp(r.restPitchUpDeg + 5f)); }
            Assert.AreEqual(0, f.DropOffs.Length + f.LowObjects.Length + f.ClearDesk.Length, "a tipped frame must not be judged");
        }

        [Test]
        public void Tof_OneFrame_GivesNoVerdictYet()
        {
            var s = Sensors(); var r = Robot();
            var f = Frame(s, r, 0.008f, r.tofForward + 0.05f);
            new TofInterpreter(s, r).Process(f);
            Assert.AreEqual(0, f.LowObjects.Length, "needs a few frames to average");
        }

        [Test]
        public void Clearance_LidarReturnAhead_CountsOnlyInThePath()
        {
            var scan = new LidarScan { Ranges = new float[360], Step = Mathf.Deg2Rad, MountForward = 0.006f };
            scan.Ranges[0] = 0.30f;          // straight ahead
            scan.Ranges[90] = 0.05f;         // right beside the robot: not in its way
            float c = ForwardClearance.FromLidar(scan, 0.065f, 0.057f);
            Assert.AreEqual(0.30f + 0.006f - 0.057f, c, 1e-4f);
            scan.Ranges[0] = 0f;
            Assert.IsTrue(float.IsPositiveInfinity(ForwardClearance.FromLidar(scan, 0.065f, 0.057f)));
        }

        [Test]
        public void Odometry_WithGyro_IgnoresWheelSlipTurn()
        {
            var odo = new Odometry(0.032f, 1400, 0.084f);
            odo.Update(0, 0, 0f);
            // One wheel spins against an obstacle: encoders say a sharp turn, the gyro says none.
            odo.Update(300, -300, 0f);
            Assert.AreEqual(0f, odo.Pose.Heading, 1e-5f, "heading must follow the gyro");
            var noGyro = new Odometry(0.032f, 1400, 0.084f);
            noGyro.Update(0, 0);
            noGyro.Update(300, -300);
            Assert.Greater(Mathf.Abs(noGyro.Pose.Heading), 0.5f, "without the gyro the slip shows up as a turn");
        }

        [Test]
        public void Grid_LidarBeam_FreesThePathAndMarksTheHit()
        {
            var nav = ScriptableObject.CreateInstance<NavConfig>();
            var grid = new OccupancyGrid(nav);
            var origin = new Vector2(0f, 0f);
            for (int k = 0; k < 4; k++) grid.UpdateBeam(origin, 0f, 0.4f, 1.2f);
            var hit = grid.ToCell(new Vector2(0f, 0.4f));
            var mid = grid.ToCell(new Vector2(0f, 0.2f));
            Assert.AreEqual(CellState.Occupied, grid.Get(hit.x, hit.y));
            Assert.AreEqual(CellState.Free, grid.Get(mid.x, mid.y));
            int before = grid.Version;
            grid.UpdateBeam(origin, 0f, 0f, 1.2f);   // no return: no information
            Assert.AreEqual(before, grid.Version);
        }

        [Test]
        public void Grid_LowMark_IsSoftAndClearsWhenSeenBare()
        {
            var nav = ScriptableObject.CreateInstance<NavConfig>();
            var grid = new OccupancyGrid(nav);
            var p = new Vector2(0.1f, 0.1f);
            var c = grid.ToCell(p);
            grid.MarkLow(p);
            Assert.AreEqual(CellState.Occupied, grid.Get(c.x, c.y));
            Assert.IsTrue(grid.IsBumpOnly(c.x, c.y), "low marks are avoided, never walls");
            grid.ClearSeenDesk(p);
            Assert.AreNotEqual(CellState.Occupied, grid.Get(c.x, c.y));
        }

        [Test]
        public void Grid_ToFEdge_ClearsWhenSeenAsDesk_CliffEdgeStays()
        {
            var nav = ScriptableObject.CreateInstance<NavConfig>();
            var grid = new OccupancyGrid(nav);
            var seen = new Vector2(0.1f, 0.1f);
            var felt = new Vector2(-0.1f, 0.1f);
            grid.MarkSeenEdge(seen);
            grid.MarkEdge(felt);
            var cs = grid.ToCell(seen); var cf = grid.ToCell(felt);
            Assert.AreEqual(CellState.Edge, grid.Get(cs.x, cs.y));
            grid.ClearSeenDesk(seen);
            grid.ClearSeenDesk(felt);
            Assert.AreNotEqual(CellState.Edge, grid.Get(cs.x, cs.y), "an edge the ToF inferred is undone by a clear view");
            Assert.AreEqual(CellState.Edge, grid.Get(cf.x, cf.y), "an edge a cliff sensor felt stays");
        }
    }
}
