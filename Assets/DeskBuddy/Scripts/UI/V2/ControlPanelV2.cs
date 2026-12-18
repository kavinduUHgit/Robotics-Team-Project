using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Bridge;
using DeskBuddy.Commands;
using DeskBuddy.Face;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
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
    /// Text and bars refresh at ≤ 15 Hz; the face mirror and camera are live render textures.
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
        [Header("Panel")]
        [Tooltip("The legacy uGUI HUD, hidden while the full panel is showing.")] public HudToggle legacyHud;
        [Tooltip("Text refresh rate (Hz, spec ≤ 15).")] public float refreshHz = 15f;
        [Tooltip("Start mode.")] public PanelMode mode = PanelMode.Full;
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
        float _next;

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
            _bottomView = new BottomView(this, _bottom);
            _palette = new CommandPalette(_root.Q("palette"));
            Apply(false);
        }

        void OnDisable() => _palette?.Close();

        void Update()
        {
            if (_root == null) return;
            var kb = Keyboard.current;
            if (kb != null && !InputGate.TextInputActive)
            {
                if (kb.tabKey.wasPressedThisFrame) { mode = (PanelMode)(((int)mode + 1) % 4); Apply(); }
                if (kb.backquoteKey.wasPressedThisFrame) _palette.Toggle();
            }
            else if (kb != null && _palette.IsOpen && kb.escapeKey.wasPressedThisFrame) _palette.Close();
            _palette.Update();
            if (mode == PanelMode.Off || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f / Mathf.Max(1f, refreshHz);
            _top.Refresh();
            if (mode == PanelMode.Minimal) return;
            _sensors.Refresh();
            _face.Refresh(mode == PanelMode.Debug);
            _camera.Refresh();
            _brainView.Refresh(mode == PanelMode.Debug);
            _bottomView.Refresh(mode == PanelMode.Debug);
        }

        /// <summary>Show / hide regions for the current mode.</summary>
        public void Apply(bool toast = true)
        {
            if (_root == null) return;
            bool full = mode == PanelMode.Full || mode == PanelMode.Debug;
            _root.style.display = mode == PanelMode.Off ? DisplayStyle.None : DisplayStyle.Flex;
            _columns.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            _bottom.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            if (legacyHud != null) legacyHud.SetVisible(!full);
            if (toast) Core.Toasts.Show($"Panel: {mode}", Core.ToastKind.Info);
        }
    }
}
