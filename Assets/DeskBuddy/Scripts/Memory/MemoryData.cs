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
        /// <summary>
        /// Map format: 0 = before remembered edges, 2 = remembered ToF edges too. Both recorded false
        /// edges (tilt and dock-rail cliffs; tipped-ToF drop-offs) that were then kept, so their edges
        /// are dropped once on load. 3: only cliff-sensor edges felt while level are kept. 4 = current:
        /// objects on a stand (the monitor) are placed only from whole views; older files can hold them
        /// placed from cut-off ones (the monitor 31 cm off, at the pen cup), so those are dropped once.
        /// </summary>
        public int mapFormat;

        /// <summary>The map format this version writes.</summary>
        public const int CurrentMapFormat = 4;

        /// <summary>First format whose remembered edges can be trusted.</summary>
        public const int TrustedEdgesFormat = 3;

        /// <summary>Labels of objects on a stand, re-learnt once by files older than format 4.</summary>
        public static readonly string[] OnAStand = { "tv" };
    }
}
