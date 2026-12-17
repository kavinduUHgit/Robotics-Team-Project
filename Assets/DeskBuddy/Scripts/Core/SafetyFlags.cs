namespace DeskBuddy.Core
{
    /// <summary>What the firmware SafetyVeto is currently doing (several can be on at once).</summary>
    [System.Flags]
    public enum SafetyFlags
    {
        /// <summary>Nothing restricted.</summary>
        None = 0,
        /// <summary>Emergency stop latched.</summary>
        EStop = 1 << 0,
        /// <summary>A front cliff sensor sees no desk.</summary>
        CliffFront = 1 << 1,
        /// <summary>The back cliff sensor sees no desk: reversing is blocked.</summary>
        CliffBack = 1 << 2,
        /// <summary>Obstacle closer than the stop distance: forward blocked.</summary>
        SonarBlock = 1 << 3,
        /// <summary>Obstacle closer than the slow distance: forward speed capped.</summary>
        SonarSlow = 1 << 4,
        /// <summary>Wheels driven hard but not turning (or slipping against something).</summary>
        Stalled = 1 << 5,
        /// <summary>Battery below cut-off: everything off.</summary>
        Shutdown = 1 << 6,
        /// <summary>Doing the forced reverse after a cliff.</summary>
        Reversing = 1 << 7,
        /// <summary>Forward motion locked until the robot turns away from a cliff.</summary>
        ForwardLocked = 1 << 8,
        /// <summary>No command from the brain recently: stopped (link watchdog).</summary>
        LinkTimeout = 1 << 9,
        /// <summary>The requested speed was above the mode's cap.</summary>
        SpeedCapped = 1 << 10,
        /// <summary>D3: the ToF bottom row sees a drop-off ahead: slowed, cliff check requested.</summary>
        DropOffAhead = 1 << 11,
        /// <summary>D3: an IR proximity sensor sees something close: forward blocked/capped.</summary>
        ProximityBlock = 1 << 12,
        /// <summary>D3: picked up or tilted past the limit: motors off, servos relaxed.</summary>
        PickedUp = 1 << 13,
        /// <summary>D3: battery below the warning voltage.</summary>
        BatteryLow = 1 << 14,
        /// <summary>D3: SoC above the thermal limit: the brain should go to laptop_low.</summary>
        Hot = 1 << 15,
        /// <summary>D3: the brain's heartbeat is lost while it owns an action: decelerated, Offline mode.</summary>
        BrainLost = 1 << 16,
        /// <summary>D3: forced forward after a rear cliff.</summary>
        ForcedForward = 1 << 17,
        /// <summary>D3: reversing is locked after a rear cliff until the robot turns away.</summary>
        ReverseLocked = 1 << 18
    }
}
