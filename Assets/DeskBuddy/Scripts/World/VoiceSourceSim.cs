using DeskBuddy.Commands;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.World
{
    /// <summary>
    /// Where a talker's voice comes from (spec 6.10): sits at the avatar's mouth. <c>T</c> toggles speaking; the brain's
    /// VAD can drive it too. The mic array reads its position (ground truth, sensor physics only).
    /// </summary>
    public class VoiceSourceSim : MonoBehaviour
    {
        [Tooltip("Hotkeys (T toggles speaking).")] public KeyboardCommandSource keyboard;
        [Tooltip("Bind T.")] public bool bindKey = true;

        /// <summary>The talker is speaking.</summary>
        public bool Speaking { get; set; }

        /// <summary>The single voice source in the scene (null if none).</summary>
        public static VoiceSourceSim Active { get; private set; }

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            if (keyboard != null && bindKey) keyboard.Bind(Key.T, "avatar speaking on/off (mic DoA)", () => Speaking = !Speaking);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        void OnDrawGizmos()
        {
            Gizmos.color = Speaking ? Color.magenta : new Color(0.6f, 0.3f, 0.6f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, 0.03f);
        }
    }
}
