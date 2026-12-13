using DeskBuddy.Core;
using DeskBuddy.Memory;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Turns a place name into a map point: the fixed places (dock, front, centre) from the
    /// navigation config, or any object the robot remembers seeing.
    /// </summary>
    public static class NamedPlaces
    {
        /// <summary>Kinds of place.</summary>
        public enum Kind
        {
            /// <summary>Not a known place.</summary>
            Unknown,
            /// <summary>The dock (go home: dock and charge).</summary>
            Dock,
            /// <summary>A fixed spot on the desk.</summary>
            Spot,
            /// <summary>A remembered object's last-seen position.</summary>
            Object
        }

        /// <summary>Resolve a name. Returns the kind; position and heading are set for Spot and Object.</summary>
        public static Kind Resolve(string name, NavConfig nav, RobotMemory memory, out Vector2 position, out float? heading)
        {
            position = default;
            heading = null;
            if (string.IsNullOrWhiteSpace(name)) return Kind.Unknown;
            string n = name.Trim().ToLowerInvariant();
            if (n.StartsWith("the ")) n = n.Substring(4);
            switch (n)
            {
                case "dock":
                case "home":
                case "charger":
                    position = nav.dockApproach;
                    return Kind.Dock;
                case "front":
                case "me":
                case "you":
                case "user":
                    position = nav.frontSpot;
                    heading = nav.frontHeadingDeg * Mathf.Deg2Rad;
                    return Kind.Spot;
                case "centre":
                case "center":
                case "middle":
                    position = nav.centre;
                    return Kind.Spot;
            }
            // "x, z" in metres (console and tests).
            var parts = n.Split(new[] { ',', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2
                && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
            {
                position = new Vector2(x, z);
                return Kind.Spot;
            }
            if (memory != null && memory.TryRecall(n, out var obj))
            {
                position = new Vector2(obj.x, obj.z);
                return Kind.Object;
            }
            return Kind.Unknown;
        }
    }
}
