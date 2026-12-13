using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Layer masks shared by the sensor simulators.</summary>
    public static class PhysicsLayers
    {
        /// <summary>Name of the layer the robot's colliders are on.</summary>
        public const string RobotLayerName = "Robot";

        /// <summary>Layer index of the robot (-1 if missing).</summary>
        public static int Robot => LayerMask.NameToLayer(RobotLayerName);

        /// <summary>
        /// Everything a sensor ray may hit: all layers except the robot itself (so a sensor never
        /// sees its own body) and "Ignore Raycast" (trigger volumes such as the FallZone).
        /// </summary>
        public static int SensorMask
        {
            get
            {
                int mask = Physics.DefaultRaycastLayers;
                int robot = Robot;
                if (robot >= 0) mask &= ~(1 << robot);
                mask &= ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
                return mask;
            }
        }
    }
}
