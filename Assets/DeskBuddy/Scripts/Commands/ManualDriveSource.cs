using DeskBuddy.Core;
using DeskBuddy.Firmware;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// WASD / arrow-key driving. It only produces a MotorRequest (mode Manual); the brain sends
    /// it to the robot, so the firmware SafetyVeto still applies: holding W at the desk edge does
    /// not drive the robot off. Before the brain exists (or if it is disabled) it can talk to
    /// the robot directly, which still goes through the veto.
    /// </summary>
    public class ManualDriveSource : ConfiguredBehaviour
    {
        [Tooltip("The robot's firmware (end of the Bluetooth link).")]
        public FirmwareLoop robot;

        [Tooltip("Send straight to the robot. The brain turns this off when it takes over.")]
        public bool sendDirectlyToRobot = true;

        /// <summary>True while any drive key is held.</summary>
        public bool IsActive { get; private set; }

        /// <summary>The request made from the keys held right now.</summary>
        public MotorRequest Request { get; private set; }

        /// <summary>Time (s) of the last drive key press.</summary>
        public float LastInputTime { get; private set; } = float.NegativeInfinity;

        void Update()
        {
            ReadKeys();
            if (sendDirectlyToRobot && robot != null) robot.SendMotorRequest(Request);
        }

        /// <summary>
        /// Scripted stick input (forward, turn), each −1..1, used by the demo and tests instead
        /// of the keys: it goes through exactly the same path, veto included. Null = use keys.
        /// </summary>
        public Vector2? Injected { get; set; }

        void ReadKeys()
        {
            if (Injected.HasValue)
            {
                var v = Injected.Value;
                IsActive = v != Vector2.zero;
                if (IsActive) LastInputTime = SimClock.Now;
                Request = new MotorRequest(v.x * Cfg.robot.speedNormal, v.y * Cfg.behaviour.manualTurnRate, DriveMode.Manual);
                return;
            }
            var kb = Keyboard.current;
            if (kb == null || InputGate.Blocked)
            {
                IsActive = false;
                Request = new MotorRequest(0f, 0f, DriveMode.Manual);
                return;
            }

            float fwd = 0f, turn = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) fwd += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) fwd -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turn += 1f;  // + = turn right
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turn -= 1f;

            IsActive = fwd != 0f || turn != 0f;
            if (IsActive) LastInputTime = SimClock.Now;
            // Ask for the normal speed cap; the veto lowers it further when it must.
            Request = new MotorRequest(fwd * Cfg.robot.speedNormal, turn * Cfg.behaviour.manualTurnRate, DriveMode.Manual);
        }
    }
}
