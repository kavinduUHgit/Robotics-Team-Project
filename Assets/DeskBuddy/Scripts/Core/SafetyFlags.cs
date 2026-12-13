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
        SpeedCapped = 1 << 10
    }
}
