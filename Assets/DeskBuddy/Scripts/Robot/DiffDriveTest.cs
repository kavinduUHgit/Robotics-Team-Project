// =====================================================================================
//  TEST SCRIPT. NOT THE REAL ROBOT CONTROLLER.
//  DiffDriveTest: drive PerceptBot by hand to check the physics set-up.
//
//  W / Up arrow      forward        S / Down arrow    backward
//  A / Left arrow    turn left      D / Right arrow   turn right
//  Space             stop
//
//  It writes the target velocity of the two wheel ArticulationBody xDrives
//  (stiffness 0 + damping = velocity control). Max wheel surface speed is
//  ~0.3 m/s = 537 deg/s for a 0.032 m wheel radius.
//  Replace this with the real command / motor model later (Scripts/Commands, Scripts/Robot).
// =====================================================================================
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Testing
{
    [DisallowMultipleComponent]
    public class DiffDriveTest : MonoBehaviour
    {
        [Header("Wheels (assigned by the scene builder)")]
        public ArticulationBody wheelL;
        public ArticulationBody wheelR;

        [Header("Limits")]
        [Tooltip("Wheel radius in metres.")]
        public float wheelRadius = 0.032f;
        [Tooltip("Maximum wheel surface speed in m/s (0.3 m/s = ~537 deg/s).")]
        public float maxWheelSpeed = 0.3f;
        [Tooltip("How much of the max speed a full turn command uses on each wheel.")]
        [Range(0f, 1f)] public float turnShare = 0.5f;

        [Header("Input")]
        public bool useKeyboard = true;
        public bool showLabel = true;

        [Header("Command (-1..1). Set from code for automated tests.")]
        [Range(-1f, 1f)] public float forward;
        [Range(-1f, 1f)] public float turn;

        float _scriptedUntil = -1f;
        ArticulationBody _root;
        GUIStyle _style;

        public float MaxWheelDegPerSec => maxWheelSpeed / wheelRadius * Mathf.Rad2Deg;
        public float TargetLeftDegPerSec { get; private set; }
        public float TargetRightDegPerSec { get; private set; }

        void Awake()
        {
            _root = GetComponent<ArticulationBody>();
            if (wheelL == null) wheelL = FindWheel("Wheel_L");
            if (wheelR == null) wheelR = FindWheel("Wheel_R");
        }

        ArticulationBody FindWheel(string n)
        {
            var t = transform.Find(n);
            return t ? t.GetComponent<ArticulationBody>() : null;
        }

        /// <summary>TEST helper: drive with a fixed command for some seconds (keyboard is ignored meanwhile).</summary>
        public void DriveFor(float fwd, float trn, float seconds)
        {
            forward = Mathf.Clamp(fwd, -1f, 1f);
            turn = Mathf.Clamp(trn, -1f, 1f);
            _scriptedUntil = Time.time + seconds;
        }

        void Update()
        {
            bool scripted = Time.time < _scriptedUntil;
            if (_scriptedUntil > 0f && !scripted)
            {
                // scripted run just ended: stop
                forward = 0f; turn = 0f; _scriptedUntil = -1f;
            }

            if (useKeyboard && !scripted && Keyboard.current != null)
            {
                var kb = Keyboard.current;
                float f = 0f, t = 0f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) f += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) f -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) t += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) t -= 1f;
                if (kb.spaceKey.isPressed) { f = 0f; t = 0f; }
                forward = f; turn = t;
            }
        }

        void FixedUpdate()
        {
            if (wheelL == null || wheelR == null) return;

            // differential drive mix: +turn = turn right (left wheel faster)
            float l = forward + turn * turnShare;
            float r = forward - turn * turnShare;
            float m = Mathf.Max(1f, Mathf.Max(Mathf.Abs(l), Mathf.Abs(r)));
            l /= m; r /= m;

            TargetLeftDegPerSec = l * MaxWheelDegPerSec;
            TargetRightDegPerSec = r * MaxWheelDegPerSec;
            SetTarget(wheelL, TargetLeftDegPerSec);
            SetTarget(wheelR, TargetRightDegPerSec);
        }

        static void SetTarget(ArticulationBody wheel, float degPerSec)
        {
            var d = wheel.xDrive;
            if (Mathf.Approximately(d.targetVelocity, degPerSec)) return;
            d.targetVelocity = degPerSec;
            wheel.xDrive = d;
            wheel.WakeUp();
        }

        /// <summary>Forward speed of the robot body in m/s.</summary>
        public float ForwardSpeed => _root ? Vector3.Dot(_root.linearVelocity, transform.forward) : 0f;

        void OnGUI()
        {
            if (!showLabel) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft };
                _style.normal.textColor = Color.white;
            }
            string txt = "TEST DRIVE (WASD / arrows, Space = stop)\n" +
                         $"speed {ForwardSpeed:+0.000;-0.000} m/s\n" +
                         $"wheel target L {TargetLeftDegPerSec:0} / R {TargetRightDegPerSec:0} deg/s";
            GUI.Box(new Rect(10, 10, 270, 52), txt, _style);
        }
    }
}
