using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// D3 mapping from the 8×8 ToF (spec 8.2): each zone's centre ray, levelled with the mount pitch, against the
    /// flat-desk model. Desk returns (|δ| small) clear the cells they hit; obstacle zones mark a hit with free space
    /// before it; a bottom-row drop-off marks a seen edge (confirmed later by the cliff sensors / MapBuilder rules).
    /// Uses only the frame, the robot's own mount geometry and its pose estimate.
    /// </summary>
    public static class Tof8x8Mapper
    {
        const float DeskBand = 0.012f;      // |δ| below this: the zone sees the desk (m)
        const float ObstacleDelta = -0.015f; // spec obstacle threshold (m)
        const float DropDelta = 0.040f;      // spec drop-off threshold (m)
        const float MaxUse = 0.6f;           // ignore returns beyond this (m)

        /// <summary>Add one frame to the map.</summary>
        public static void Add(BlackBoard bb, TofFrame8x8 f, TofFloorModel floor, float mountForward)
        {
            var map = bb.Map;
            var pose = bb.Pose;
            var origin = bb.RobotToMap(mountForward, 0f);
            int n = floor.Zones, per = floor.SubRays * floor.SubRays;
            float pitchDeg = bb.Config.sensors.tofTiltDown;
            var pitch = Quaternion.Euler(pitchDeg, 0f, 0f);
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                int z = floor.Index(r, c);
                Vector3 dir = Vector3.zero;
                for (int i = 0; i < per; i++) dir += floor.Directions[z * per + i];
                dir = pitch * dir.normalized;
                float horiz = new Vector2(dir.x, dir.z).magnitude;
                if (horiz < 1e-3f) continue;
                float angle = pose.Heading + Mathf.Atan2(dir.x, dir.z);
                var status = f.Status[z];
                float range = f.RangeMm[z] * 0.001f;
                if (status == TofZoneStatus.Valid && range > MaxUse) continue;
                float delta = floor.Delta(z, range, status);
                var ahead = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                if (status == TofZoneStatus.Valid && !float.IsNaN(delta) && Mathf.Abs(delta) < DeskBand)
                    map.ClearSeenDesk(origin + ahead * range * horiz);
                else if (floor.IsObstacle(z, range, status, ObstacleDelta))
                    map.UpdateBeam(origin, angle, range * horiz, range * horiz, true);
                else if (floor.IsDropOff(z, range, status, DropDelta) && !float.IsInfinity(floor.Expected[z]))
                    map.MarkSeenEdge(origin + ahead * floor.Expected[z] * horiz);
            }
        }
    }
}
