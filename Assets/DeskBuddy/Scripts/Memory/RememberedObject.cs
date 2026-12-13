using System;

namespace DeskBuddy.Memory
{
    /// <summary>Where the robot last saw an object, and when.</summary>
    [Serializable]
    public class RememberedObject
    {
        /// <summary>Object label, lower case ("phone", "mug").</summary>
        public string name;
        /// <summary>Map position (m).</summary>
        public float x, z;
        /// <summary>When it was last seen (ISO 8601, UTC).</summary>
        public string lastSeen;
        /// <summary>Detector confidence of that sighting (0..1).</summary>
        public float confidence;
    }
}
