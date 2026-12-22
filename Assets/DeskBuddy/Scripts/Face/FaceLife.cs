using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// The face's own life, brain or no brain (spec F10, F21, F29, F38–F40): pet reactions to touch, IMU and edge
    /// events within one frame; standby clock when docked and idle; brightness from the lux sensor and sleep in the
    /// dark; a privacy icon while the camera shutter is closed; battery and heat cues.
    /// Reads only the robot's own sensors (touch, IMU, firmware telemetry, the room sensor reading).
    /// </summary>
    public partial class FaceLife : MonoBehaviour
    {
        public FaceController face;
        public FirmwareLoop firmware;
        public TouchPads touch;
        public ImuIcm42688 imu;
        public RobotCamera robotCamera;
        public ThermalDevice thermal;

        [Header("Standby clock (F10)")]
        [Tooltip("Docked and idle this long → clock face (s).")] public float standbyAfterS = 60f;
        [Header("Auto-brightness (F21)")]
        [Tooltip("Lux mapped to minimum / full brightness.")] public Vector2 luxRange = new Vector2(5f, 300f);
        [Tooltip("Brightness range.")] public Vector2 brightnessRange = new Vector2(0.25f, 1f);
        [Tooltip("Below this lux for sleepAfterS → sleep face.")] public float darkLux = 5f;
        [Tooltip("Dark this long → sleep (s).")] public float sleepAfterS = 120f;
        [Header("Cues")]
        [Tooltip("Battery % that triggers the low-battery face once.")] public float lowBatteryPct = 20f;

        float _lastActivity, _darkSince = -1f, _lastBrightness = -1f;
        bool _standby, _sleeping, _lowBatteryShown, _hotShown, _wasCharging;
        SafetyFlags _prevFlags;

        void OnEnable()
        {
            if (touch != null) touch.OnTouch += OnTouch;
            if (imu != null) imu.OnEvent += OnImu;
            _lastActivity = Time.time;
        }

        void OnDisable()
        {
            if (touch != null) touch.OnTouch -= OnTouch;
            if (imu != null) imu.OnEvent -= OnImu;
        }

        /// <summary>Something happened (input, motion, speech): leave standby / sleep.</summary>
        public void Activity()
        {
            _lastActivity = Time.time;
            if (_standby || _sleeping) { _standby = _sleeping = false; face.SetMode(FaceMode.Eyes); }
        }

        void OnTouch(TouchEvent e)
        {
            Activity();
            switch (e.Gesture)
            {
                case TouchGesture.Pat: face.PlayClip("react_pat"); break;
                case TouchGesture.Stroke: face.PlayClip("react_stroke_purr"); break;
                case TouchGesture.DoubleTap: face.PlayClip("react_poke_annoyed"); break;
                case TouchGesture.Hold: face.PlayClip("love"); break;
            }
        }

        void OnImu(ImuEvent e)
        {
            Activity();
            if (e == ImuEvent.PickedUp) face.PlayClip("react_pickup_wee");
            else if (e == ImuEvent.Shake) face.PlayClip("react_shake_dizzy");
            else if (e == ImuEvent.Bump) face.SetEmotion("surprised", 0.8f, 1f);
        }

        void Update()
        {
            if (face == null || firmware == null) return;
            // An alert owns the screen: count it as activity so standby or sleep neither covers it nor resumes stale.
            if (face.Engine.Mode == FaceMode.Alert) { _lastActivity = Time.time; _standby = _sleeping = false; }
            var t = firmware.Latest;
            EdgeAndSafetyCues(t);
            BatteryAndHeat(t);
            Privacy();
            Faults();
            if (Mathf.Abs(t.WheelSpeedLeft) + Mathf.Abs(t.WheelSpeedRight) > 0.01f || (face.speaker != null && face.speaker.Playing)) Activity();
            Brightness();
            Standby(t);
        }

        void EdgeAndSafetyCues(Telemetry t)
        {
            var rising = t.Safety & ~_prevFlags;
            _prevFlags = t.Safety;
            // The dock sits at the desk edge: a rear "edge" while charging is expected, not scary.
            if (t.Charging) return;
            if ((rising & (SafetyFlags.CliffFront | SafetyFlags.CliffBack | SafetyFlags.DropOffAhead)) != 0) { Activity(); face.PlayClip("react_edge_scared"); }
        }

        void BatteryAndHeat(Telemetry t)
        {
            if (!_lowBatteryShown && !t.Charging && t.BatteryPercent < lowBatteryPct) { _lowBatteryShown = true; face.PlayClip("low_battery"); }
            if (t.BatteryPercent > lowBatteryPct + 10f) _lowBatteryShown = false;
            if (t.Charging && !_wasCharging) face.PlayClip("charging_content");
            _wasCharging = t.Charging;
            bool hot = thermal != null && thermal.Model != null && thermal.Model.Throttled;
            if (hot && !_hotShown) face.PlayClip("hot_overheat");
            _hotShown = hot;
        }
    }
}
