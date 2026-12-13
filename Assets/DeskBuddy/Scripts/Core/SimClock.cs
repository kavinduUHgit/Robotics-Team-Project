using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Simulation time helpers. "Demo mode" compresses slow real-world processes so they can be
    /// shown in a viva: the battery drains faster and focus/break minutes become seconds.
    /// It deliberately never touches Time.fixedDeltaTime: physics always runs at 200 Hz, so
    /// demo mode cannot change how the robot drives, only how fast slow processes happen.
    /// </summary>
    public static class SimClock
    {
        static SimConfig s_config;
        static float s_batteryMultiplier = 1f;

        /// <summary>True while demo mode (fast battery, minutes → seconds) is on.</summary>
        public static bool DemoMode { get; set; }

        /// <summary>Current simulation time in seconds (scaled by Time.timeScale for fast tests).</summary>
        public static float Now => Time.time;

        /// <summary>The active simulation config (null before Initialise).</summary>
        public static SimConfig Config => s_config;

        /// <summary>Factor applied to battery drain/charge. 1 normally, BatteryConfig.demoDrainMultiplier in demo mode.</summary>
        public static float BatteryMultiplier => DemoMode ? s_batteryMultiplier : 1f;

        /// <summary>Set up from the configs. Called once by DeskBuddyBootstrap.</summary>
        public static void Initialise(SimConfig sim, BatteryConfig battery)
        {
            s_config = sim;
            s_batteryMultiplier = battery != null ? battery.demoDrainMultiplier : 1f;
            DemoMode = sim != null && sim.demoModeOnStart;
        }

        /// <summary>
        /// How many simulated seconds a number of "user minutes" lasts.
        /// 60 s per minute normally; SimConfig.demoSecondsPerMinute in demo mode.
        /// </summary>
        public static float MinutesToSeconds(float minutes)
        {
            float perMinute = DemoMode && s_config != null ? s_config.demoSecondsPerMinute : 60f;
            return minutes * perMinute;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_config = null;
            s_batteryMultiplier = 1f;
            DemoMode = false;
        }
    }
}
