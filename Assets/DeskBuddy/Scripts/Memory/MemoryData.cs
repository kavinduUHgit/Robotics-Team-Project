using System;
using System.Collections.Generic;
using DeskBuddy.Navigation;

namespace DeskBuddy.Memory
{
    /// <summary>Everything saved in deskbuddy_memory.json (JsonUtility-friendly).</summary>
    [Serializable]
    public class MemoryData
    {
        /// <summary>File format version.</summary>
        public int version = 1;
        /// <summary>The robot's name.</summary>
        public string robotName;
        /// <summary>Overall mood, -1 (sad) .. +1 (happy). The personality (Phase 6) drives it.</summary>
        public float mood;
        /// <summary>Lifetime counters.</summary>
        public MemoryStats stats = new MemoryStats();
        /// <summary>Objects and where they were last seen.</summary>
        public List<RememberedObject> objects = new List<RememberedObject>();
        /// <summary>The occupancy grid.</summary>
        public GridData grid;
    }
}
