using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Seeded random numbers for the whole simulation. Every noisy part (each sensor, the
    /// encoders, RandomDesk...) gets its own stream derived from one global seed, so a test run
    /// with the same seed is repeatable, and adding a new noise source does not change the others.
    /// </summary>
    public static class SimRandom
    {
        /// <summary>The global seed used by the current run.</summary>
        public static int Seed { get; private set; } = 12345;

        /// <summary>Change the global seed. Streams created afterwards use it.</summary>
        public static void SetSeed(int seed) => Seed = seed;

        /// <summary>Create a repeatable random stream for a named noise source.</summary>
        public static System.Random CreateStream(string name)
        {
            return new System.Random(unchecked(Seed * 486187739 + StableHash(name)));
        }

        /// <summary>
        /// String hash that is the same on every run and platform
        /// (string.GetHashCode is randomised per process in .NET).
        /// </summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                if (s != null)
                    foreach (char c in s) h = h * 31 + c;
                return h;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Seed = 12345;
    }
}
