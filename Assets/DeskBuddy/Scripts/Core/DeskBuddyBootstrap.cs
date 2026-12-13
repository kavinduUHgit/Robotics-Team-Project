using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Runs before every other DeskBuddy script when Play starts. It sets up the global helpers
    /// (SimClock, SimRandom, EventBus) from the config and checks that physics runs at 200 Hz.
    /// It is the only place other scripts can get the config from if their own reference is empty.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class DeskBuddyBootstrap : MonoBehaviour
    {
        [Tooltip("The DeskBuddyConfig asset (Assets/DeskBuddy/Config).")]
        public DeskBuddyConfig config;

        static DeskBuddyConfig s_active;

        /// <summary>The config used by this Play session (never null after Awake).</summary>
        public static DeskBuddyConfig Active
        {
            get
            {
                // Fallback for tests and scenes without a bootstrap: in-memory defaults.
                if (s_active == null) s_active = DeskBuddyConfig.CreateDefault();
                return s_active;
            }
        }

        void Awake()
        {
            if (config == null) config = DeskBuddyConfig.CreateDefault();
            config.FillMissingWithDefaults();
            s_active = config;

            SimRandom.SetSeed(config.sim.seed);
            SimClock.Initialise(config.sim, config.battery);
            EventBus.ClearHistory();

            // Physics rate is a project setting; we only check it (changing it at runtime would
            // make the motor and sensor models behave differently between runs).
            float expected = 1f / config.sim.physicsHz;
            if (Mathf.Abs(Time.fixedDeltaTime - expected) > 1e-5f)
                Debug.LogWarning($"[DeskBuddy] Fixed Timestep is {Time.fixedDeltaTime} s, expected {expected} s " +
                                 "(Project Settings > Time).", this);

            EventBus.Publish(RobotEventType.System, "BOOT",
                $"DeskBuddy started (seed {SimRandom.Seed}, demo mode {(SimClock.DemoMode ? "on" : "off")})");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_active = null;
    }
}
