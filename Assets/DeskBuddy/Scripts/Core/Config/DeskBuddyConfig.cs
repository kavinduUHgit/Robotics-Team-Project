using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// One asset that points at every config, so a component needs a single reference.
    /// </summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/DeskBuddy (all)", fileName = "DeskBuddyConfig")]
    public class DeskBuddyConfig : ScriptableObject
    {
        public RobotConfig robot;
        public BatteryConfig battery;
        public SensorConfig sensors;
        public SafetyConfig safety;
        public NavConfig nav;
        public BehaviourConfig behaviour;
        public PersonalityConfig personality;
        public VoiceConfig voice;
        public SimConfig sim;
        /// <summary>HUD layout and colours.</summary>
        public HudConfig hud;
        /// <summary>Object detection, object memory and find.</summary>
        public PerceptionConfig perception;
        /// <summary>Demo and test pacing.</summary>
        public DemoConfig demo;

        /// <summary>True when every sub-config is assigned.</summary>
        public bool IsComplete =>
            robot && battery && sensors && safety && nav && behaviour && personality && voice && sim && hud && perception && demo;

        /// <summary>
        /// Build a config with default values in memory (no assets). Used by unit tests and as a
        /// fallback so the code never crashes because an asset reference is missing.
        /// </summary>
        public static DeskBuddyConfig CreateDefault()
        {
            var c = CreateInstance<DeskBuddyConfig>();
            c.FillMissingWithDefaults();
            return c;
        }

        /// <summary>Create in-memory defaults for any missing sub-config.</summary>
        public void FillMissingWithDefaults()
        {
            if (!robot) robot = CreateInstance<RobotConfig>();
            if (!battery) battery = CreateInstance<BatteryConfig>();
            if (!sensors) sensors = CreateInstance<SensorConfig>();
            if (!safety) safety = CreateInstance<SafetyConfig>();
            if (!nav) nav = CreateInstance<NavConfig>();
            if (!behaviour) behaviour = CreateInstance<BehaviourConfig>();
            if (!personality) personality = CreateInstance<PersonalityConfig>();
            if (!voice) voice = CreateInstance<VoiceConfig>();
            if (!sim) sim = CreateInstance<SimConfig>();
            if (!hud) hud = CreateInstance<HudConfig>();
            if (!perception) perception = CreateInstance<PerceptionConfig>();
            if (!demo) demo = CreateInstance<DemoConfig>();
        }
    }
}
