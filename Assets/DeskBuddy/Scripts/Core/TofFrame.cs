namespace DeskBuddy.Core
{
    /// <summary>
    /// One frame of the front multizone ToF (VL53L5CX, 8×8), already interpreted by the firmware
    /// against the desk plane it expects to see. Each zone is a ray from the sensor; comparing its
    /// range with where that ray would meet the desk tells "low object here" (shorter) from "the desk
    /// ends here" (longer or nothing). Points are in the robot frame: x to the right, y ahead of the
    /// robot centre (m).
    /// </summary>
    public class TofFrame
    {
        /// <summary>Range per zone (m), row-major from the top-left; 0 = no return.</summary>
        public float[] Ranges;
        /// <summary>Confirmed low objects this frame: (right, ahead, height above desk) in metres.</summary>
        public UnityEngine.Vector3[] LowObjects = new UnityEngine.Vector3[0];
        /// <summary>Confirmed drop-offs: where the desk plane should have been but isn't (right, ahead).</summary>
        public UnityEngine.Vector2[] DropOffs = new UnityEngine.Vector2[0];
        /// <summary>Desk-plane points seen clear this frame (right, ahead): low marks there can go.</summary>
        public UnityEngine.Vector2[] ClearDesk = new UnityEngine.Vector2[0];
        /// <summary>Sim time of the frame (s).</summary>
        public float Time;
        /// <summary>Frame counter.</summary>
        public int Sequence;
    }
}
