using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Bridge;
using DeskBuddy.Commands;
using DeskBuddy.Face;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.Perception;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Control panel v2 (spec 17), UI Toolkit: top bar, sensors (left), face + neck + mood + action (centre-left),
    /// robot camera with detections (centre-right), brain conversation + latency (right), timers / event log /
    /// minimap (bottom), and the <c>`</c> command palette. <c>Tab</c> cycles Full → Debug → Minimal → Off.
    /// Text and bars refresh at ≤ 15 Hz, each view on its own staggered schedule (at most one view per frame, so the
    /// work never lands in one spike frame); the face mirror and camera are live render textures.
    /// Everything shown comes from the robot's own sensors and estimates, except the true pose on the Debug minimap
    /// (SimulationOracle, marked there).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ControlPanelV2 : MonoBehaviour
    {
        [Header("Robot")]
        public RobotBrain brain;
        public FirmwareLoop firmware;
        public PbpBridge bridge;
        public FaceController face;
        public ActionServer actions;
        public AttentionManager attention;
        public LookAtController lookAt;
        [Header("Devices")]
        public Tof8x8 tof;
        public IrProximity irLeft, irRight;
        public ImuIcm42688 imu;
        public TouchPads touch;
        public MicArray mics;
        public NeckServos neck;
        public RobotCamera robotCamera;
        public ThermalDevice thermal;
        public RoomEnvironment room;
        [Tooltip("The robot's own object detector (camera boxes while the brain sends none). Found in the scene if not set.")]
        public PerceptionSystem perception;
        [Header("Panel")]
        [Tooltip("The legacy uGUI HUD, hidden while the full panel is showing.")] public HudToggle legacyHud;
        [Tooltip("The uGUI quick-control pad (E-STOP, talk, action tabs): hidden while the full panel shows its own Control " +
                 "section, which it would otherwise cover; back in Minimal and Off. Found in the scene if not set.")]
        public ControlPanel controlPad;
        [Tooltip("Text refresh rate (Hz, spec ≤ 15).")] public float refreshHz = 15f;
        [Tooltip("Start mode (Hud: the slim HUD; the web control panel does the rest).")] public PanelMode mode = PanelMode.Hud;
        [Tooltip("Where the full control panel lives (the brain's web app), shown on the HUD.")] public string webPanelUrl = "http://localhost:8081";
        [Tooltip("IR counts shown as a full bar (VCNL4040 counts at 2 cm on white).")] public float irFullScaleCounts = 4000f;

        /// <summary>Current mode.</summary>
        public PanelMode Mode => mode;

        VisualElement _root, _columns, _bottom;
        TopBarView _top;
        SensorView _sensors;
        FaceView _face;
        CameraView _camera;
        BrainView _brainView;
        BottomView _bottomView;
        CommandPalette _palette;
        CommandBarView _commandBar;
        HudView _hud;
        readonly float[] _due = new float[Views];
        int _slot;
        float _frameMs = 16.7f;
        const int Views = 6;
        const float FrameSmoothing = 0.05f;

        /// <summary>Smoothed frame time (ms, unscaled): the panel's fps readout.</summary>
        public float FrameMs => _frameMs;

        void OnEnable()
        {
            var doc = GetComponent<UIDocument>();
            _root = doc.rootVisualElement?.Q("root");
            if (_root == null) { Debug.LogWarning("[ControlPanelV2] UIDocument has no 'root' element (assign ControlPanelV2.uxml)."); enabled = false; return; }
            _columns = _root.Q("columns");
            _bottom = _root.Q("bottom");
            _top = new TopBarView(this, _root.Q("top-bar"));
            _sensors = new SensorView(this, _root.Q("left"));
            _face = new FaceView(this, _root.Q("centre-left"));
            _camera = new CameraView(this, _root.Q("centre-right"));
            _brainView = new BrainView(this, _root.Q("right"));
            _commandBar = new CommandBarView(this, _root.Q("right"));
            _bottomView = new BottomView(this, _bottom);
            _palette = new CommandPalette(_root.Q("palette"));
            if (perception == null) perception = FindFirstObjectByType<PerceptionSystem>();   // once, at enable
            _hud = new HudView(this, _root.Q("hud"));
            if (bridge != null)
            {
                bridge.SensorViewRequested += OnSensorViewRequested;
                bridge.OnlineChanged += OnBrainOnline;
            }
            if (controlPad == null) controlPad = FindFirstObjectByType<ControlPanel>(FindObjectsInactive.Include);   // once, at enable
            Apply(false);
        }

        void OnDisable()
        {
            _palette?.Close();
            if (bridge == null) return;
            bridge.SensorViewRequested -= OnSensorViewRequested;
            bridge.OnlineChanged -= OnBrainOnline;
        }

        void OnBrainOnline(bool online) { if (online) _hud.ReportSensors(); }

        void OnSensorViewRequested(bool on)
        {
            if (on && mode != PanelMode.Hud) { mode = PanelMode.Hud; Apply(false); }
            _hud.ShowSensors(on);
        }

        void Update()
        {
            if (_root == null) return;
            var kb = Keyboard.current;
            if (kb != null && !InputGate.TextInputActive)
            {
                if (kb.tabKey.wasPressedThisFrame) { mode = Next(mode); Apply(); }
                if (kb.backquoteKey.wasPressedThisFrame) _palette.Toggle();
            }
            else if (kb != null && _palette.IsOpen && kb.escapeKey.wasPressedThisFrame) _palette.Close();
            _palette.Update();
            _frameMs = Mathf.Lerp(_frameMs, Time.unscaledDeltaTime * 1000f, FrameSmoothing);
            if (mode == PanelMode.Off) return;
            // One due view per frame, round-robin; each view refreshes at refreshHz.
            float now = Time.unscaledTime, period = 1f / Mathf.Max(1f, refreshHz);
            if (mode == PanelMode.Hud)
            {
                if (now >= _due[0]) { _due[0] = now + period; _hud.Refresh(); }
                else _hud.RefreshSensors(now, period);
                return;
            }
            int views = mode == PanelMode.Minimal ? 1 : Views;
            for (int k = 0; k < views; k++)
            {
                int i = (_slot + k) % views;
                if (now < _due[i]) continue;
                _due[i] = Mathf.Max(now + period * 0.5f, _due[i] + period);
                RefreshView(i);
                _slot = (i + 1) % views;
                break;
            }
        }

        void RefreshView(int i)
        {
            bool debug = mode == PanelMode.Debug;
            switch (i)
            {
                case 0: _top.Refresh(); break;
                case 1: _sensors.Refresh(); break;
                case 2: _face.Refresh(debug); break;
                case 3: _camera.Refresh(); break;
                case 4: _brainView.Refresh(debug); break;
                case 5: _bottomView.Refresh(debug); break;
            }
        }

        /// <summary>Tab order: HUD → Full → Debug → Minimal → Off → HUD.</summary>
        static PanelMode Next(PanelMode m) => m switch
        {
            PanelMode.Hud => PanelMode.Full,
            PanelMode.Full => PanelMode.Debug,
            PanelMode.Debug => PanelMode.Minimal,
            PanelMode.Minimal => PanelMode.Off,
            _ => PanelMode.Hud,
        };

        /// <summary>Show / hide regions for the current mode.</summary>
        CameraSwitcher _cameras;

        public void Apply(bool toast = true)
        {
            if (_root == null) return;
            bool full = mode == PanelMode.Full || mode == PanelMode.Debug, hud = mode == PanelMode.Hud;
            _root.style.display = mode == PanelMode.Off ? DisplayStyle.None : DisplayStyle.Flex;
            _root.Q("top-bar").style.display = hud ? DisplayStyle.None : DisplayStyle.Flex;
            _hud.SetVisible(hud);
            _columns.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            _bottom.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            // The old uGUI HUD and pad only come back in Minimal and Off (the slim HUD replaces them).
            if (legacyHud != null) legacyHud.SetVisible(!full && !hud);
            if (controlPad != null) controlPad.gameObject.SetActive(!full && !hud);
            // The corner debug labels (attention target, camera keys) belong to the developer views, not the clean HUD.
            if (attention != null) attention.showHud = !hud;
            if (_cameras == null) _cameras = FindFirstObjectByType<CameraSwitcher>();   // once, on a mode change: not a hot path
            if (_cameras != null) _cameras.showHint = !hud;
            if (toast) Core.Toasts.Show($"Panel: {mode}", Core.ToastKind.Info);
        }
    }
}
