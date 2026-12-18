using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.World
{
    /// <summary>
    /// The seated user (spec 10.2): a low-poly person at the front of the desk. <c>U</c> present/away (hides the body),
    /// <c>,</c>/<c>.</c> slide it sideways (driven by <see cref="VoiceSourceSim"/>, whose transform is the mouth),
    /// <c>T</c> speaking. Robot software never reads this component: it is what the cameras and mics simulate.
    /// </summary>
    public class UserAvatar : MonoBehaviour
    {
        [Tooltip("The body (hidden when away).")] public GameObject body;
        [Tooltip("The talker (mouth); the avatar follows its sideways offset.")] public VoiceSourceSim voice;
        [Tooltip("Head transform (webcam mode moves it).")] public Transform head;
        [Tooltip("Bind U for present/away.")] public bool bindKey = true;

        /// <summary>The user is at the desk (world state).</summary>
        public bool Present { get; private set; } = true;
        /// <summary>Head position offset from webcam tracking (metres, x/y), applied in webcam mode.</summary>
        public Vector2 WebcamHeadOffset { get; set; }

        Vector3 _home, _voiceHome, _headHome;

        void Start()
        {
            _home = transform.position;
            if (voice != null) _voiceHome = voice.transform.position;
            if (head != null) _headHome = head.localPosition;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (bindKey && kb != null && !DeskBuddy.Commands.InputGate.TextInputActive && kb.uKey.wasPressedThisFrame) SetPresent(!Present);
            if (voice != null)
            {
                var p = _home;
                p.x += voice.transform.position.x - _voiceHome.x;
                transform.position = p;
            }
            if (head != null) head.localPosition = _headHome + (Vector3)WebcamHeadOffset;
        }

        /// <summary>Present at the desk or away.</summary>
        public void SetPresent(bool present)
        {
            Present = present;
            if (body != null) body.SetActive(present);
            if (!present && voice != null) voice.Speaking = false;
            Toasts.Show(present ? "User is at the desk" : "User went away");
        }
    }
}
