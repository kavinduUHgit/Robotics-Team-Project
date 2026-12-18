using UnityEngine;
using UnityEngine.InputSystem;
using DeskBuddy.Commands;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Switches between the view cameras with keys 1-9:
    /// 1 PersonView, 2 TopDown, 3 FollowCam, 4 RobotCam (the robot's RenderTexture, full screen), 5 FaceCam (D3).
    /// </summary>
    public class CameraSwitcher : MonoBehaviour
    {
        [Tooltip("Cameras in key order 1..4. The 4th one only clears the screen; the RenderTexture is drawn on top.")]
        public Camera[] views = new Camera[4];
        public string[] labels = { "Person", "Top-down", "Follow", "Robot cam" };
        [Tooltip("Texture shown full screen for the RobotCam view (key 4).")]
        public RenderTexture robotCamTexture;
        [Tooltip("Index of the view that shows robotCamTexture.")]
        public int robotCamIndex = 3;
        public int startIndex = 0;
        public bool showHint = true;

        public int Current { get; private set; } = -1;

        /// <summary>The full-screen robot-camera image (for the detection overlay), once built.</summary>
        public RawImage FeedImage { get; private set; }

        static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] NumpadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        GUIStyle _hint;
        GameObject _robotCamOverlay;

        void Start()
        {
            BuildRobotCamOverlay();
            Select(startIndex);
        }

        /// <summary>
        /// Full-screen uGUI RawImage for the RobotCam view. uGUI is used rather than GUI.DrawTexture
        /// because IMGUI double-applies gamma in a linear-colour-space project (the feed looked washed out).
        /// </summary>
        void BuildRobotCamOverlay()
        {
            if (robotCamTexture == null) return;
            _robotCamOverlay = new GameObject("RobotCamOverlay", typeof(Canvas), typeof(CanvasScaler));
            _robotCamOverlay.transform.SetParent(transform, false);
            var canvas = _robotCamOverlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;

            var img = new GameObject("Feed", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            img.transform.SetParent(_robotCamOverlay.transform, false);
            img.GetComponent<RawImage>().texture = robotCamTexture;
            img.GetComponent<RawImage>().raycastTarget = false;
            FeedImage = img.GetComponent<RawImage>();
            var fit = img.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)robotCamTexture.width / robotCamTexture.height;
            _robotCamOverlay.SetActive(false);
        }

        public void Select(int index)
        {
            if (views == null || views.Length == 0) return;
            index = Mathf.Clamp(index, 0, views.Length - 1);
            for (int i = 0; i < views.Length; i++)
                if (views[i]) views[i].enabled = i == index;
            Current = index;
            if (_robotCamOverlay) _robotCamOverlay.SetActive(index == robotCamIndex);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (InputGate.TextInputActive || kb.shiftKey.isPressed) return;   // Shift+digit = emotions (control panel)
            int n = Mathf.Min(views.Length, DigitKeys.Length);
            for (int i = 0; i < n; i++)
                if (kb[DigitKeys[i]].wasPressedThisFrame || kb[NumpadKeys[i]].wasPressedThisFrame) Select(i);
        }

        void OnGUI()
        {
            if (!showHint) return;
            if (_hint == null)
            {
                _hint = new GUIStyle(GUI.skin.label) { fontSize = 11 };
                _hint.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }
            var sb = new System.Text.StringBuilder("Cameras: ");
            for (int i = 0; i < labels.Length && i < views.Length; i++)
            {
                if (i > 0) sb.Append("   ");
                sb.Append(i == Current ? $"[{i + 1}] {labels[i]}" : $"{i + 1} {labels[i]}");
            }
            var r = new Rect(10, Screen.height - 22, 520, 18);
            var shadow = new Rect(r.x + 1, r.y + 1, r.width, r.height);
            var c = _hint.normal.textColor;
            _hint.normal.textColor = new Color(0, 0, 0, 0.6f);
            GUI.Label(shadow, sb.ToString(), _hint);
            _hint.normal.textColor = c;
            GUI.Label(r, sb.ToString(), _hint);
        }
    }
}
