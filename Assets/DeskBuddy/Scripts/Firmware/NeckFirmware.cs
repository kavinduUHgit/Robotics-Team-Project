using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// The neck part of the RP2040 firmware: the only path to the servos. Requests (from the manual keys,
    /// the motion stack's look-at controller or a brain action) go through <see cref="ServoController"/>
    /// (soft limits, rate limit, pose guard) before reaching <see cref="NeckServos"/>. While the E-STOP is
    /// latched the servos hold their pose; when the robot is picked up they are relaxed (no torque).
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class NeckFirmware : MonoBehaviour
    {
        [Tooltip("D3 hardware numbers.")] public HardwareConfigD3 hardware;
        [Tooltip("The servo devices.")] public NeckServos servos;
        [Tooltip("Main firmware loop (E-STOP state).")] public FirmwareLoop firmware;

        ServoController _ctrl;
        bool _relaxedBySafety;
        float _wantPan, _wantTilt, _speed;

        /// <summary>Last pan command sent to the servo (deg, + = right). This is what telemetry reports.</summary>
        public float PanCommand => _ctrl != null ? _ctrl.Pan : 0f;

        /// <summary>Last tilt command sent to the servo (deg, + = up).</summary>
        public float TiltCommand => _ctrl != null ? _ctrl.Tilt : 0f;

        /// <summary>The requested pose (before limits).</summary>
        public Vector2 Requested => new Vector2(_wantPan, _wantTilt);

        /// <summary>The controller (tests and the PoseGuard table).</summary>
        public ServoController Controller => _ctrl;

        /// <summary>True when the servos are unpowered (picked up / shutdown).</summary>
        public bool Relaxed => servos != null && servos.Relaxed;

        void Awake()
        {
            if (hardware == null) hardware = servos != null ? servos.hardware : ScriptableObject.CreateInstance<HardwareConfigD3>();
            _ctrl = new ServoController(hardware.neck);
            _speed = hardware.neck.maxSpeedDps;
        }

        /// <summary>Ask for a neck pose (deg). Limits are applied by the firmware, so any value is safe to send.</summary>
        /// <param name="panDeg">Pan, + = look right.</param>
        /// <param name="tiltDeg">Tilt, + = look up.</param>
        /// <param name="speedDps">Speed limit for this move (clamped to the configured maximum).</param>
        public void RequestPose(float panDeg, float tiltDeg, float speedDps = float.PositiveInfinity)
        {
            // A non-finite request (a diverged controller upstream) is ignored: Clamp passes NaN straight through.
            if (float.IsNaN(panDeg) || float.IsInfinity(panDeg) || float.IsNaN(tiltDeg) || float.IsInfinity(tiltDeg)) return;
            if (float.IsNaN(speedDps)) return;
            _wantPan = _ctrl.ClampPan(panDeg);
            _wantTilt = _ctrl.ClampTilt(tiltDeg);
            _speed = Mathf.Min(speedDps, hardware.neck.maxSpeedDps);
        }

        /// <summary>Move the requested pose by a delta (manual jogging).</summary>
        public void Jog(float dPanDeg, float dTiltDeg) => RequestPose(_wantPan + dPanDeg, _wantTilt + dTiltDeg);

        /// <summary>Relax (true) or power (false) the servos. Used by the safety layer only.</summary>
        public void SetRelaxed(bool relaxed)
        {
            if (servos != null) servos.SetRelaxed(relaxed);
        }

        void FixedUpdate()
        {
            if (servos == null || _ctrl == null) return;
            // Picked up: the safety layer wants the servos limp (fingers near the neck). Power back when put down.
            bool relax = firmware != null && firmware.LastSafety.RelaxServos;
            if (relax != _relaxedBySafety)
            {
                _relaxedBySafety = relax;
                SetRelaxed(relax);
            }
            // E-STOP: servos hold where they are (no new commands). Relaxed: nothing to command.
            if (firmware != null && firmware.EStopLatched || servos.Relaxed) return;
            _ctrl.Update(_wantPan, _wantTilt, _speed, Time.fixedDeltaTime);
            servos.Command(_ctrl.Pan, _ctrl.Tilt);
        }
    }
}
