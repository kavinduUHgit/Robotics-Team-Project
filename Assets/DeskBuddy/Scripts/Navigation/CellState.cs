namespace DeskBuddy.Navigation
{
    /// <summary>What the robot believes about one map cell.</summary>
    public enum CellState
    {
        /// <summary>Never sensed.</summary>
        Unknown,
        /// <summary>Sonar saw through it, or the robot drove over it.</summary>
        Free,
        /// <summary>Sonar echoes put something here, or the robot bumped into something here.</summary>
        Occupied,
        /// <summary>A cliff sensor saw the desk end here.</summary>
        Edge
    }
}
