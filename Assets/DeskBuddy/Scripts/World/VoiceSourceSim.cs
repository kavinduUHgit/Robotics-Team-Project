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
        [Tooltip("Bind T (speaking) and , / . (step left / right).")] public bool bindKey = true;
        [Tooltip("How far one , or . step moves the talker sideways (m).")] public float step = 0.15f;
        [Tooltip("Furthest the talker may step from where it started (m).")] public float maxOffset = 0.6f;

        Vector3 _home;

        /// <summary>The talker is speaking.</summary>
        public bool Speaking { get; set; }

        /// <summary>The single voice source in the scene (null if none).</summary>
        public static VoiceSourceSim Active { get; private set; }

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            _home = transform.position;
            if (keyboard == null || !bindKey) return;
            keyboard.Bind(Key.T, "avatar speaking on/off (mic DoA)", () => Speaking = !Speaking);
            keyboard.Bind(Key.Comma, "avatar steps left", () => Step(-1f));
            keyboard.Bind(Key.Period, "avatar steps right", () => Step(1f));
        }

        /// <summary>Move the talker sideways (−1 = left, +1 = right as seen from the robot's start pose).</summary>
        public void Step(float dir)
        {
            var p = transform.position + Vector3.right * dir * step;
            p.x = Mathf.Clamp(p.x, _home.x - maxOffset, _home.x + maxOffset);
            transform.position = p;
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
