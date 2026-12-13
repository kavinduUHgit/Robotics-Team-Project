namespace DeskBuddy.Core
{
    /// <summary>
    /// How carefully the robot should drive. The SafetyVeto uses it to pick the speed cap
    /// (RobotConfig.speedNormal / speedCareful / speedDockFinal).
    /// </summary>
    public enum DriveMode
    {
        /// <summary>Everyday driving on known floor.</summary>
        Normal,
        /// <summary>Unknown map area or close to a remembered edge: slower.</summary>
        Careful,
        /// <summary>Last few cm into the dock: very slow, and the sonar may "see" the dock wall.</summary>
        DockFinal,
        /// <summary>Human driving with WASD. Same caps as Normal; the veto still applies.</summary>
        Manual
    }
}
