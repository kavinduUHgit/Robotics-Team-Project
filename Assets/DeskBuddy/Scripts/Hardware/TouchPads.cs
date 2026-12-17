using System;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DeskBuddy.Hardware
{
    /// <summary>A touch event from one pad (spec 6.9).</summary>
    public struct TouchEvent
    {
        /// <summary>Pad name: head, top, left, right.</summary>
        public string Pad;
        /// <summary>Gesture.</summary>
        public TouchGesture Gesture;
        /// <summary>Stroke direction in the pad's plane (unit), zero otherwise.</summary>
        public Vector2 Direction;
    }

    /// <summary>
    /// MPR121 capacitive pads (spec 6.9). The mouse plays the finger: press on a TouchZone (left button), release to
    /// classify pat / hold / stroke / double tap. A boolean per pad (20 ms debounce). The console can touch too:
    /// <c>touch head pat</c>.
    /// </summary>
    public class TouchPads : DeviceBehaviour
    {
        [Tooltip("Pad colliders (triggers): TouchZone_Head, _Top, _Left, _Right.")] public BoxCollider[] zones;
        [Tooltip("Camera switcher (for the camera under the mouse). Falls back to Camera.main.")] public DeskBuddy.UI.CameraSwitcher cameras;

        TouchGestureClassifier[] _cls;
        bool[] _down;
        int _active = -1;
        Vector3 _pressPoint;
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <inheritdoc/>
        protected override string DefaultId => "touch";

        /// <summary>Raised for every gesture.</summary>
        public event Action<TouchEvent> OnTouch;

        /// <summary>Last gesture (for the HUD and tests).</summary>
        public TouchEvent Last { get; private set; }

        /// <summary>Pad name of a zone index.</summary>
        public string PadName(int i) => zones[i] == null ? "?" : zones[i].name.Replace("TouchZone_", "").ToLowerInvariant();

        /// <summary>Is a pad touched right now?</summary>
        public bool IsTouched(string pad)
        {
            for (int i = 0; i < Count; i++) if (PadName(i) == pad) return _down[i];
            return false;
        }

        int Count => zones == null ? 0 : zones.Length;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _cls = new TouchGestureClassifier[Count];
            _down = new bool[Count];
            for (int i = 0; i < Count; i++) _cls[i] = new TouchGestureClassifier(Hw.touch);
        }

        void Update()
        {
            if (Health == DeviceHealth.Failed) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            float now = Time.time;
            if (mouse.leftButton.wasPressedThisFrame && !OverUi() && TryHitZone(mouse.position.ReadValue(), out int zone, out var point))
            {
                _active = zone;
                _pressPoint = point;
                _down[zone] = true;
                _cls[zone].Press(now);
            }
            if (_active < 0) return;
            if (_cls[_active].Tick(now) == TouchGesture.Hold) Raise(_active, TouchGesture.Hold, Vector2.zero);
            if (!mouse.leftButton.wasReleasedThisFrame) return;
            Vector2 travel = Vector2.zero;
            if (TryHitPlane(mouse.position.ReadValue(), _active, out var end)) travel = InPadPlane(_active, end - _pressPoint);
            var g = _cls[_active].Release(now, travel);
            if (g != TouchGesture.None) Raise(_active, g, g == TouchGesture.Stroke ? _cls[_active].StrokeDirection : Vector2.zero);
            _down[_active] = false;
            _active = -1;
        }

        /// <summary>Inject a gesture (console, tests, brain-less demos).</summary>
        public bool Simulate(string pad, TouchGesture g, Vector2 direction = default)
        {
            for (int i = 0; i < Count; i++)
                if (PadName(i) == pad) { Raise(i, g, direction); return true; }
            return false;
        }

        void Raise(int zone, TouchGesture g, Vector2 dir)
        {
            var e = new TouchEvent { Pad = PadName(zone), Gesture = g, Direction = dir };
            Last = e;
            OnTouch?.Invoke(e);
            EventBus.Publish(RobotEventType.Personality, "TOUCH", $"Touch: {e.Pad} {g}" + (g == TouchGesture.Stroke ? $" ({dir.x:0.0},{dir.y:0.0})" : ""));
        }

        Camera ActiveCamera()
        {
            if (cameras != null && cameras.Current >= 0 && cameras.Current < cameras.views.Length && cameras.views[cameras.Current] != null
                && cameras.Current != cameras.robotCamIndex)
                return cameras.views[cameras.Current];
            return Camera.main;
        }

        static bool OverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        bool TryHitZone(Vector2 screen, out int zone, out Vector3 point)
        {
            zone = -1;
            point = default;
            var cam = ActiveCamera();
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screen);
            int n = Physics.RaycastNonAlloc(ray, Hits, 5f, Physics.AllLayers, QueryTriggerInteraction.Collide);
            float best = float.PositiveInfinity;
            for (int h = 0; h < n; h++)
                for (int i = 0; i < Count; i++)
                    if (Hits[h].collider == zones[i] && Hits[h].distance < best) { best = Hits[h].distance; zone = i; point = Hits[h].point; }
            return zone >= 0;
        }

        bool TryHitPlane(Vector2 screen, int zone, out Vector3 point)
        {
            point = default;
            var cam = ActiveCamera();
            if (cam == null) return false;
            var z = zones[zone].transform;
            var plane = new Plane(z.TransformDirection(ThinAxis(zone)), _pressPoint);
            var ray = cam.ScreenPointToRay(screen);
            if (!plane.Raycast(ray, out float d)) return false;
            point = ray.GetPoint(d);
            return true;
        }

        Vector3 ThinAxis(int zone)
        {
            var s = Vector3.Scale(zones[zone].size, zones[zone].transform.lossyScale);
            return s.x <= s.y && s.x <= s.z ? Vector3.right : s.y <= s.z ? Vector3.up : Vector3.forward;
        }

        Vector2 InPadPlane(int zone, Vector3 worldDelta)
        {
            var l = zones[zone].transform.InverseTransformVector(worldDelta);
            l = Vector3.Scale(l, zones[zone].transform.lossyScale);
            var thin = ThinAxis(zone);
            return thin == Vector3.right ? new Vector2(l.z, l.y) : thin == Vector3.up ? new Vector2(l.x, l.z) : new Vector2(l.x, l.y);
        }
    }
}
