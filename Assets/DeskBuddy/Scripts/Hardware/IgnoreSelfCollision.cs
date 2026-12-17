using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The robot's links overlap (road wheels sit 24 mm apart with 16 mm radii; the hull wraps the tracks),
    /// so every collider pair inside the robot is told to ignore each other at start.
    /// Spec 5.4: "self-collision ignored".
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class IgnoreSelfCollision : MonoBehaviour
    {
        void Awake()
        {
            var cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                for (int j = i + 1; j < cols.Length; j++)
                    Physics.IgnoreCollision(cols[i], cols[j], true);
        }
    }
}
