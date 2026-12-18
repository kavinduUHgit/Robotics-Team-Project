namespace DeskBuddy.Brain
{
    /// <summary>
    /// The arbiter's priority ladder (highest wins). Fixed by design, not tuning, so these are
    /// constants rather than config values.
    /// </summary>
    public static class BehaviourPriority
    {
        /// <summary>E-STOP latched: nothing moves.</summary>
        public const int EStop = 100;
        /// <summary>Back off and turn away after a cliff/stall/blocked veto.</summary>
        public const int SafetyRecover = 90;
        /// <summary>Battery below the critical level: abort everything and dock.</summary>
        public const int CriticalBattery = 80;
        /// <summary>The person's command (or WASD).</summary>
        public const int UserCommand = 70;
        /// <summary>The robot's own schedule (focus/break, phone notification).</summary>
        public const int Scheduled = 60;
        /// <summary>D3: an action from the Python brain (PBP) or the action server: below safety, the battery
        /// guard and the user at the keyboard, above scheduled and autonomous behaviour.</summary>
        public const int BrainAction = 65;
        /// <summary>Battery low: dock once nothing more important is going on.</summary>
        public const int LowBattery = 50;
        /// <summary>Personality-driven activity (Phase 6).</summary>
        public const int Autonomous = 40;
        /// <summary>Nothing else to do.</summary>
        public const int Idle = 0;
    }
}
