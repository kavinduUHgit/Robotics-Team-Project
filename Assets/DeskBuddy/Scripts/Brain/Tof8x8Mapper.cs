using DeskBuddy.Core;
using DeskBuddy.Navigation;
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

        static readonly float[] Nearest = new float[8];   // scratch, filled afresh for every frame

        // For the map only (the firmware has its own thresholds): never less strict than the spec's, stricter far out.
        static float MarkDelta(TofFloorModel floor, int zone, NavConfig nav) =>
            Mathf.Min(ObstacleDelta, -floor.DeskMargin(zone, nav.tofMapNoise, nav.tofMapSigmas, nav.tofMapWobbleDeg));

        static Vector3 ZoneDirection(TofFloorModel floor, int zone, int per, Quaternion pitch)
        {
            var dir = Vector3.zero;
            for (int i = 0; i < per; i++) dir += floor.Directions[zone * per + i];
            return pitch * dir.normalized;
        }

        // Where this beam runs at the height of the head's top without hitting anything, there is no overhang.
        static void ClearHeadBand(OccupancyGrid map, NavConfig nav, float mount, Vector2 origin, Vector2 ahead, float slope, float reach)
        {
            if (nav.headClearHeight <= 0f || slope <= 1e-3f) return;
            float from = (nav.headClearHeight - nav.headTopBand - mount) / slope, to = (nav.headClearHeight - mount) / slope;
            to = Mathf.Min(to, reach - 2f * map.CellSize);   // not up to the thing it did hit
            if (to > from) map.ClearOverhang(origin + ahead * from, origin + ahead * to);
        }

        // A lower zone of the same column sees past this distance (m), so whatever is up here doesn't stand on the desk.
        static bool ClearUnder(TofFrame8x8 f, TofFloorModel floor, int row, int col, float beyond)
        {
            for (int r = row + 1; r < floor.Zones; r++)
            {
                int z = floor.Index(r, col);
                if (f.Status[z] == TofZoneStatus.Valid && f.RangeMm[z] * 0.001f > beyond) return true;
            }
            return false;
        }

        /// <summary>Add one frame to the map.</summary>
        public static void Add(BlackBoard bb, TofFrame8x8 f, TofFloorModel floor, float mountForward)
        {
            var map = bb.Map;
            var pose = bb.Pose;
            var origin = bb.RobotToMap(mountForward, 0f);
            int n = floor.Zones, per = floor.SubRays * floor.SubRays;
            float pitchDeg = bb.Config.sensors.tofTiltDown;
            var pitch = Quaternion.Euler(pitchDeg, 0f, 0f);
            var nav = bb.Config.nav;
            // The nearest thing standing in each column: a higher zone that looks over a low object (or a lower one that
            // looks under an overhang) says nothing about the floor beyond it, and must not wipe it off the map.
            for (int c = 0; c < n; c++)
            {
                Nearest[c] = float.PositiveInfinity;
                for (int r = 0; r < n; r++)
                {
                    int z = floor.Index(r, c);
                    float range = f.RangeMm[z] * 0.001f;
                    if (f.Status[z] != TofZoneStatus.Valid || range > MaxUse || !floor.IsObstacle(z, range, f.Status[z], MarkDelta(floor, z, nav))) continue;
                    var dir = ZoneDirection(floor, z, per, pitch);
                    Nearest[c] = Mathf.Min(Nearest[c], range * new Vector2(dir.x, dir.z).magnitude);
                }
            }
            for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                int z = floor.Index(r, c);
                var dir = ZoneDirection(floor, z, per, pitch);
                float horiz = new Vector2(dir.x, dir.z).magnitude;
                if (horiz < 1e-3f) continue;
                float angle = pose.Heading + Mathf.Atan2(dir.x, dir.z);
                var status = f.Status[z];
                float range = f.RangeMm[z] * 0.001f;
                if (status == TofZoneStatus.Valid && range > MaxUse) continue;
                float delta = floor.Delta(z, range, status);
                var ahead = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                if (status == TofZoneStatus.Valid) ClearHeadBand(map, nav, floor.MountHeight, origin, ahead, dir.y / horiz, range * horiz);
                if (status == TofZoneStatus.Valid && !float.IsNaN(delta) && Mathf.Abs(delta) < DeskBand)
                    map.ClearSeenDesk(origin + ahead * range * horiz);
                else if (floor.IsObstacle(z, range, status, MarkDelta(floor, z, nav)))
                {
                    bool atDock = MapBuilder.NearDock(bb, origin + ahead * range * horiz);
                    map.UpdateBeam(origin, angle, range * horiz, range * horiz, !atDock, Nearest[c]);
                    float height = floor.MountHeight + range * dir.y;
                    if (!atDock && height > nav.bodyHeight && height < nav.headClearHeight && ClearUnder(f, floor, r, c, range * horiz + nav.overhangGap))
                        map.MarkOverhang(origin + ahead * range * horiz);
                }
                else if (floor.IsDropOff(z, range, status, DropDelta) && !float.IsInfinity(floor.Expected[z]))
                    map.MarkSeenEdge(origin + ahead * floor.Expected[z] * horiz);
            }
        }
    }
}
