using System;

namespace DeskBuddy.Navigation
{
    /// <summary>The occupancy grid in a JSON-friendly form (for RobotMemory).</summary>
    [Serializable]
    public class GridData
    {
        /// <summary>Grid size in cells.</summary>
        public int width, height;
        /// <summary>Cell size (m) and minimum corner (m), so a changed config can be detected.</summary>
        public float cellSize, minX, minZ;
        /// <summary>Log-odds quantised to sbyte (× <see cref="OccupancyGrid.LogOddsScale"/>), base64.</summary>
        public string logOdds;
        /// <summary>Per-cell flags (edge, bump, visited), base64.</summary>
        public string flags;
    }
}
