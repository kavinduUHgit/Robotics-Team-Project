using DeskBuddy.Firmware;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Connects the brain's look requests (<see cref="BlackBoard.LookRequest"/>) to the neck firmware, the way the Pi
    /// sends "look at" to the RP2040 over UART. The firmware clamps to the soft limits and rate-limits; nothing here
    /// can move a servo directly.
    /// </summary>
    public class NeckLink : MonoBehaviour
    {
        [Tooltip("The brain.")] public RobotBrain brain;
        [Tooltip("The neck firmware on the robot.")] public NeckFirmware neck;
        [Tooltip("Speed of brain look requests (deg/s).")] public float lookSpeedDps = 120f;
        [Tooltip("D3: route look requests through the look-at controller, so tasks and attention share the neck.")]
        public DeskBuddy.Attention.LookAtController lookAt;

        void Update()
        {
            if (brain == null || neck == null || !brain.Ready || brain.BlackBoard.LookRequest != null) return;
            // The neck's own commanded angles (what the RP2040 reports), for placing what the head camera sees.
            brain.BlackBoard.NeckAngles = () => new Vector2(neck.PanCommand, neck.TiltCommand);
            if (lookAt != null) brain.BlackBoard.LookRequest = lookAt.TaskHold;
            else brain.BlackBoard.LookRequest = (pan, tilt) => neck.RequestPose(pan, tilt, lookSpeedDps);
        }
    }
}
