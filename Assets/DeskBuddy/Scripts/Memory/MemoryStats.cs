using System;

namespace DeskBuddy.Memory
{
    /// <summary>Lifetime counters kept in memory (shown on the HUD, used by the personality).</summary>
    [Serializable]
    public class MemoryStats
    {
        /// <summary>Total distance driven, by odometry (m).</summary>
        public float distanceDriven;
        /// <summary>Successful dockings.</summary>
        public int docks;
        /// <summary>Commands accepted.</summary>
        public int commands;
        /// <summary>Times a cliff sensor stopped the robot at an edge.</summary>
        public int fallsPrevented;
        /// <summary>When the robot first woke up (ISO 8601, UTC).</summary>
        public string firstMet;
        /// <summary>When memory was last saved (ISO 8601, UTC).</summary>
        public string lastSaved;
    }
}
