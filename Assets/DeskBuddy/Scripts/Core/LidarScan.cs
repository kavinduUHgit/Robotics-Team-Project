namespace DeskBuddy.Core
{
    /// <summary>
    /// One full LiDAR revolution, as the LD06 streams it: a range per beam, beams evenly spaced
    /// clockwise from the robot's forward direction (the robot's heading convention). Ranges are in
    /// metres; 0 means no return (nothing in range, a dark or shiny surface, or a glancing hit).
    /// Over the robot's link the companion app gets 1° steps (360 × 2 bytes at 10 Hz ≈ 58 kbit/s).
    /// </summary>
    public class LidarScan
    {
        /// <summary>Range per beam (m), 0 = no return.</summary>
        public float[] Ranges;
        /// <summary>Angle between beams (rad).</summary>
        public float Step;
        /// <summary>Sim time the scan finished (s).</summary>
        public float Time;
        /// <summary>Scan counter, so a consumer can tell a new scan from the last one.</summary>
        public int Sequence;
        /// <summary>Scan centre ahead of the robot centre (m).</summary>
        public float MountForward;

        /// <summary>Beam angle from the robot's forward direction (rad, + = clockwise / to the right).</summary>
        public float AngleOf(int beam) => beam * Step;
    }
}
