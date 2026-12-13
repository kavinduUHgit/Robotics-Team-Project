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

            // Cliffs: mark the spot each sensor looked at when it first saw no desk.
            if (t.CliffLeft && !_cliffL) bb.Map.MarkEdge(bb.RobotToMap(rc.cliffFrontForward, -rc.cliffFrontLateral));
            if (t.CliffRight && !_cliffR) bb.Map.MarkEdge(bb.RobotToMap(rc.cliffFrontForward, rc.cliffFrontLateral));
            if (t.CliffBack && !_cliffB) bb.Map.MarkEdge(bb.RobotToMap(rc.cliffBackForward, 0f));
            _cliffL = t.CliffLeft;
            _cliffR = t.CliffRight;
            _cliffB = t.CliffBack;

            // Stalled while driving straight-ish: something low is at the bumper (front or back).
            // Not near the dock: there, bumps are the ramp and rails, and the dock is not an obstacle.
            bool stalled = ((bb.RecentFlags | t.Safety) & SafetyFlags.Stalled) != 0;
            float v = t.Requested.Linear;
            if (stalled && !_stalled && !bb.SuppressSafetyRecover && !bb.OnDock && Mathf.Abs(v) > 0.01f)
            {
                var at = bb.RobotToMap(Mathf.Sign(v) * rc.bumperForward, 0f);
                bb.Map.MarkBump(at, bb.Config.nav.bumpMarkRadius);
                EventBus.Publish(RobotEventType.Navigation, "MAP_BUMP",
                    $"Marked an unseen obstacle at ({at.x:F2}, {at.y:F2})");
            }
            _stalled = stalled;
        }
    }
}
