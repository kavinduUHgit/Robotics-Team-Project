namespace DeskBuddy.Core
{
    /// <summary>Category of a RobotEvent. The HUD colours the event log by type.</summary>
    public enum RobotEventType
    {
        /// <summary>The firmware SafetyVeto changed or blocked a motor request.</summary>
        Veto,
        /// <summary>The behaviour arbiter switched behaviour.</summary>
        Behaviour,
        /// <summary>A command was accepted, rejected, completed or failed.</summary>
        Command,
        /// <summary>Battery level changes (low, critical, charging, shutdown).</summary>
        Battery,
        /// <summary>Mapping and path planning.</summary>
        Navigation,
        /// <summary>Object detection and memory.</summary>
        Perception,
        /// <summary>Microphone and speech recognition.</summary>
        Voice,
        /// <summary>Mood, presence, focus timer, expressions.</summary>
        Personality,
        /// <summary>Docking state machine.</summary>
        Dock,
        /// <summary>Start-up, memory, demo director and other system messages.</summary>
        System,
        /// <summary>Automated test runner.</summary>
        Test,
        /// <summary>Long-term memory loaded, saved or forgotten.</summary>
        Memory
    }
}
