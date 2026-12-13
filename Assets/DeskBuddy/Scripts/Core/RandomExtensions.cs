using System;

namespace DeskBuddy.Core
{
    /// <summary>Helpers for System.Random used by the noise models.</summary>
    public static class RandomExtensions
    {
        /// <summary>Uniform float in [0, 1).</summary>
        public static float NextFloat(this Random r) => (float)r.NextDouble();

        /// <summary>Uniform float in [min, max).</summary>
        public static float Range(this Random r, float min, float max) => min + (max - min) * (float)r.NextDouble();

        /// <summary>True with the given probability (0..1).</summary>
        public static bool Chance(this Random r, float probability) => r.NextDouble() < probability;

        /// <summary>Normally distributed value (Box-Muller transform).</summary>
        public static float NextGaussian(this Random r, float mean = 0f, float stdDev = 1f)
        {
            // 1 - NextDouble() is in (0, 1], so Log never sees 0.
            double u1 = 1.0 - r.NextDouble();
            double u2 = r.NextDouble();
            double n = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return mean + stdDev * (float)n;
        }
    }
}
