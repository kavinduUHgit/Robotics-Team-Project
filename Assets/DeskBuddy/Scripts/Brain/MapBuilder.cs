using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Feeds the robot's own sensor readings into its map every brain tick, placed with the
    /// odometry pose estimate: sonar (free along the beam, occupied at the echo), cliff sensors
    /// (desk edge), stalls while driving (an obstacle the sonar can't see, at the bumper), and
    /// the footprint (visited).
    /// </summary>
    public class MapBuilder
    {
        // Sonar readings are skipped while turning faster than this (rad/s): the median filter lags
        // a few readings, which would smear echoes sideways.
        const float MaxTurnRateForSonar = 0.6f;

        bool _cliffL, _cliffR, _cliffB, _stalled;
        int _lastLidar, _lastTof;
        float _tippedUntil = float.NegativeInfinity;
        // ToF drop-offs seen once, not yet edges: map cell index -> time first seen.
        readonly System.Collections.Generic.Dictionary<int, float> _dropSeen = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>Update the map from this tick's telemetry.</summary>
        public void Update(BlackBoard bb)
        {
            if (bb.Map == null) return;
            var t = bb.Telemetry;
            var rc = bb.Config.robot;
            var pose = bb.Pose;

            bb.Map.MarkVisited(pose.Position, rc.footprintRadius);

            // On the dock the sonar faces the dock wall from inside; nothing useful for the map.
            if (!bb.OnDock && Mathf.Abs(t.Applied.Angular) < MaxTurnRateForSonar)
                bb.Map.UpdateSonar(bb.RobotToMap(rc.sonarForward, 0f), pose.Heading, t.SonarFiltered, t.SonarEcho);

            // Cliffs: mark the spot each sensor looked at when it first saw no desk. Not at the dock:
            // there a "cliff" is a wheel riding up a rail, and the planner keeps out of the dock anyway.
            // Not while tipped (IMU): riding over something lifts the sensors off the desk. The firmware's
            // cliff stop still fires; only the map mark is skipped.
            if (!float.IsNaN(t.TiltDeg) && t.TiltDeg > bb.Config.nav.cliffMarkMaxTiltDeg)
                _tippedUntil = bb.Time + bb.Config.nav.cliffMarkTiltHold;
            bool level = bb.Time >= _tippedUntil;
            if (level && t.CliffLeft && !_cliffL) MarkCliff(bb, rc.cliffFrontForward, -rc.cliffFrontLateral);
            if (level && t.CliffRight && !_cliffR) MarkCliff(bb, rc.cliffFrontForward, rc.cliffFrontLateral);
            if (level && t.CliffBack && !_cliffB) MarkCliff(bb, rc.cliffBackForward, 0f);
            _cliffL = t.CliffLeft;
            _cliffR = t.CliffRight;
            _cliffB = t.CliffBack;

            // Stalled while driving straight-ish: something low is at the bumper (front or back).
            // Not on or near the dock: there, bumps are the ramp lip and rails, which the planner already
            // keeps out of from the dock's drawing; a mark there would block the way home.
            bool stalled = ((bb.RecentFlags | t.Safety) & SafetyFlags.Stalled) != 0;
            float v = t.Requested.Linear;
            var at = bb.RobotToMap(Mathf.Sign(v) * rc.bumperForward, 0f);
            if (stalled && !_stalled && !bb.SuppressSafetyRecover && !bb.OnDock && Mathf.Abs(v) > 0.01f && !NearDock(bb, at))
            {
                bb.Map.MarkBump(at, bb.Config.nav.bumpMarkRadius);
                EventBus.Publish(RobotEventType.Navigation, "MAP_BUMP",
                    $"Marked an unseen obstacle at ({at.x:F2}, {at.y:F2})");
            }
            _stalled = stalled;

            bool steady = !bb.OnDock && !stalled && Mathf.Abs(t.Applied.Angular) < MaxTurnRateForSonar;
            if (t.Lidar != null && t.Lidar.Sequence != _lastLidar)
            {
                _lastLidar = t.Lidar.Sequence;
                if (steady) AddLidar(bb, t.Lidar);
            }
            if (t.Tof != null && t.Tof.Sequence != _lastTof)
            {
                _lastTof = t.Tof.Sequence;
                if (steady) AddTof(bb, t.Tof, level);
            }
            if (t.Tof8 != null && t.Tof8Floor != null && t.Tof8.Sequence != _lastTof8)
            {
                _lastTof8 = t.Tof8.Sequence;
                if (steady && level) Tof8x8Mapper.Add(bb, t.Tof8, t.Tof8Floor, t.Tof8Forward);
            }
        }

        int _lastTof8 = -1;

        /// <summary>
        /// LiDAR: free along each beam, occupied at the return. Returns at the robot's own dock (it
        /// knows where that is) only clear space: the dock is where it goes, not an obstacle.
        /// </summary>
        static void AddLidar(BlackBoard bb, LidarScan scan)
        {
            var nav = bb.Config.nav;
            var pose = bb.Pose;
            var origin = bb.RobotToMap(scan.MountForward, 0f);
            int stride = Mathf.Max(1, nav.lidarMapStride);
            for (int i = 0; i < scan.Ranges.Length; i += stride)
            {
                float r = scan.Ranges[i];
                if (r <= 0f) continue;
                float a = pose.Heading + scan.AngleOf(i);
                var hit = origin + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                bb.Map.UpdateBeam(origin, a, r, nav.lidarMaxFreeRange, !NearDock(bb, hit));
            }
        }

        /// <summary>
        /// ToF: low objects (soft marks, like bumps), drop-offs (edges a later clear view can undo), and
        /// clear desk. Low objects at the dock are its ramp and rails, so none are marked there; drop-offs
        /// are kept everywhere, because the ToF is the only sensor that sees where the desk ends before
        /// the robot gets there (LiDAR beams fly past the edge), and the dock sits near the desk's edge.
        /// A drop-off becomes an edge only when confirmed (<see cref="NavConfig.tofEdgeConfirmTime"/>) and
        /// never while the body is tipped (<paramref name="level"/> false): a tipped view of flat desk
        /// looks like a drop-off, and those false edges walled off the middle of the desk.
        /// </summary>
        void AddTof(BlackBoard bb, TofFrame f, bool level)
        {
            foreach (var p in f.LowObjects)
            {
                var at = bb.RobotToMap(p.y, p.x);
                if (!NearDock(bb, at)) bb.Map.MarkLow(at);
            }
            if (level)
                foreach (var p in f.DropOffs) ConfirmDropOff(bb, bb.RobotToMap(p.y, p.x));
            foreach (var p in f.ClearDesk) bb.Map.ClearSeenDesk(bb.RobotToMap(p.y, p.x));
        }

        void ConfirmDropOff(BlackBoard bb, Vector2 at)
        {
            var n = bb.Config.nav;
            var c = bb.Map.ToCell(at);
            int key = c.x + c.y * bb.Map.Width;
            if (!_dropSeen.TryGetValue(key, out float first) || bb.Time - first > n.tofEdgeConfirmWindow)
            {
                _dropSeen[key] = bb.Time;
                return;
            }
            if (bb.Time - first >= n.tofEdgeConfirmTime) bb.Map.MarkSeenEdge(at);
        }

        static void MarkCliff(BlackBoard bb, float forward, float right)
        {
            var p = bb.RobotToMap(forward, right);
            if (!NearDock(bb, p)) bb.Map.MarkEdge(p);
        }

        /// <summary>At the robot's own dock: where it goes, not an obstacle (its rails are fixed keep-outs already).</summary>
        internal static bool NearDock(BlackBoard bb, Vector2 p) =>
            Vector2.Distance(p, bb.DockPose.Position) < bb.Config.nav.dockClearRadius;
    }
}
