using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// How far the robot can drive straight ahead before its front reaches something, from the
    /// add-on sensors, measured like the sonar (from the sonar's position on the front face) so the
    /// existing veto rules (slow, then stop) apply unchanged. Only points inside the robot's width
    /// (plus a margin) and ahead of its front count: the LiDAR sees things beside the robot that
    /// aren't in its way.
    /// Pure maths: EditMode-tested.
    /// </summary>
    public static class ForwardClearance
    {
        // Points this far behind the front still count (range noise on something touching the
        // front); anything further back is beside the robot, not in its way (m).
        const float BehindFrontTolerance = 0.01f;

        /// <summary>Nearest LiDAR return in the robot's path, ahead of the front (m), or +∞.</summary>
        public static float FromLidar(LidarScan scan, float halfWidth, float frontOffset)
        {
            float best = float.PositiveInfinity;
            if (scan?.Ranges == null) return best;
            for (int i = 0; i < scan.Ranges.Length; i++)
            {
                float r = scan.Ranges[i];
                if (r <= 0f) continue;
                float a = scan.AngleOf(i);
                float right = r * Mathf.Sin(a), ahead = scan.MountForward + r * Mathf.Cos(a);
                if (ahead < frontOffset - BehindFrontTolerance || Mathf.Abs(right) > halfWidth) continue;
                best = Mathf.Min(best, Mathf.Max(0f, ahead - frontOffset));
            }
            return best;
        }

        /// <summary>Nearest confirmed drop-off (desk edge) in the robot's path, ahead of the front (m), or +∞.</summary>
        public static float DropOffAhead(TofFrame frame, float halfWidth, float frontOffset)
        {
            float best = float.PositiveInfinity;
            if (frame?.DropOffs == null) return best;
            foreach (var p in frame.DropOffs)
            {
                if (p.y < frontOffset - BehindFrontTolerance || Mathf.Abs(p.x) > halfWidth) continue;
                best = Mathf.Min(best, Mathf.Max(0f, p.y - frontOffset));
            }
            return best;
        }

        /// <summary>Nearest confirmed low object in the robot's path, ahead of the front (m), or +∞.</summary>
        public static float FromTof(TofFrame frame, float halfWidth, float frontOffset)
        {
            float best = float.PositiveInfinity;
            if (frame?.LowObjects == null) return best;
            foreach (var p in frame.LowObjects)
            {
                if (p.y < frontOffset - BehindFrontTolerance || Mathf.Abs(p.x) > halfWidth) continue;
                best = Mathf.Min(best, Mathf.Max(0f, p.y - frontOffset));
            }
            return best;
        }
    }
}
