using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>VCNL4040 reflectance maths (spec 6.5): counts = countsAtRef · albedo · (ref / d)², clamped to 16 bits.</summary>
    public static class ProximityMath
    {
        /// <summary>Highest count the 16-bit register holds.</summary>
        public const float MaxCounts = 65535f;

        /// <summary>Noise-free counts for a surface of this albedo at distance <paramref name="d"/> (m); 0 for no target.</summary>
        public static float Counts(float albedo, float d, HardwareConfigD3.ProximitySection p)
        {
            if (float.IsInfinity(d) || d > p.maxRange) return 0f;
            float r = p.refDistance / Mathf.Max(d, 1e-4f);
            return Mathf.Clamp(p.countsAtRef * Mathf.Max(0f, albedo) * r * r, 0f, MaxCounts);
        }

        /// <summary>Distance a reading implies for an assumed albedo (the firmware's rough inverse).</summary>
        public static float DistanceFor(float counts, float albedo, HardwareConfigD3.ProximitySection p)
        {
            if (counts <= 0f) return float.PositiveInfinity;
            return p.refDistance * Mathf.Sqrt(p.countsAtRef * albedo / counts);
        }
    }
}
