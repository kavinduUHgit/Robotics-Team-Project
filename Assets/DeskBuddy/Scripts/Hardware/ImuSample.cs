using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>One ICM-42688 sample in the body frame (+X right, +Y up, +Z forward).</summary>
    public struct ImuSample
    {
        /// <summary>Specific force (g); (0, 1, 0) at rest.</summary>
        public Vector3 AccelG;
        /// <summary>Angular rate (deg/s).</summary>
        public Vector3 GyroDps;
        /// <summary>Die temperature (°C).</summary>
        public float TempC;
        /// <summary>Tilt from upright (deg).</summary>
        public float TiltDeg;
        /// <summary>Sim time (s).</summary>
        public float Time;
    }
}
