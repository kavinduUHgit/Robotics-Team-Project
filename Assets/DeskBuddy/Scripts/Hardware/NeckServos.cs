using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The two neck servos as devices: pan (about the neck's Y axis, + = look right) and tilt (about the
    /// head's X axis, + = look up). Each runs a <see cref="ServoModel"/> every physics step and writes its
    /// profile into the ArticulationBody joint drive. Only the firmware's servo controller may command
    /// them (servo targets never come from anywhere else, spec 5.4).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class NeckServos : MonoBehaviour, IFaultable
    {
        [Tooltip("D3 hardware numbers.")] public HardwareConfigD3 hardware;
        [Tooltip("Neck_Pan link (revolute, joint axis mapped to local Y).")] public ArticulationBody panJoint;
        [Tooltip("Head_Tilt link (revolute about local X).")] public ArticulationBody tiltJoint;

        /// <inheritdoc/>
        public string Id => "neck";

        /// <inheritdoc/>
        public DeviceHealth Health { get; private set; } = DeviceHealth.Ok;

        /// <summary>Pan servo (deg, + = right).</summary>
        public ServoModel Pan { get; private set; }

        /// <summary>Tilt servo (deg, + = up).</summary>
        public ServoModel Tilt { get; private set; }

        /// <summary>Servos unpowered (picked up, shutdown): the head goes limp.</summary>
        public bool Relaxed { get; private set; }

        /// <summary>Fault injection: the pan servo is blocked (spec 6.16 "fault servo_pan stall").</summary>
        public bool PanFaultStalled { get; set; }

        /// <summary>Electrical power drawn right now by the moving servos (W).</summary>
        public float PowerW => hardware == null ? 0f :
            ((Pan != null && Pan.Moving ? 1 : 0) + (Tilt != null && Tilt.Moving ? 1 : 0)) * hardware.neck.movingPowerW;

        /// <summary>
        /// Ground truth: the real horn angles from the joints. For the SimulationOracle, tests and gizmos only;
        /// a hobby servo cannot report them to the robot.
        /// </summary>
        public Vector2 TrueAnglesDeg => new Vector2(JointDeg(panJoint, 1f), JointDeg(tiltJoint, -1f));

        /// <inheritdoc/>
        public string[] FaultModes => new[] { "pan_stall", "clear" };

        /// <inheritdoc/>
        public bool InjectFault(string mode)
        {
            if (mode == "pan_stall" || mode == "stall") { PanFaultStalled = true; return true; }
            if (mode == "clear") { PanFaultStalled = false; return true; }
            return false;
        }

        void OnEnable() => DeviceRegistry.Register(this);
        void OnDisable() => DeviceRegistry.Unregister(this);

        void Awake()
        {
            if (hardware == null) hardware = ScriptableObject.CreateInstance<HardwareConfigD3>();
            Pan = new ServoModel(hardware.neck, hardware.neck.panHardDeg);
            Tilt = new ServoModel(hardware.neck, hardware.neck.tiltHardDeg);
            ConfigureDrive(panJoint);
            ConfigureDrive(tiltJoint);
        }

        /// <summary>Send pulse widths to both servos (deg). Called by the firmware's servo controller only.</summary>
        public void Command(float panDeg, float tiltDeg)
        {
            Pan.Command(panDeg);
            Tilt.Command(tiltDeg);
        }

        /// <summary>Cut (true) or restore (false) servo power.</summary>
        public void SetRelaxed(bool relaxed)
        {
            if (relaxed == Relaxed) return;
            Relaxed = relaxed;
            ConfigureDrive(panJoint);
            ConfigureDrive(tiltJoint);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var truth = TrueAnglesDeg;   // ground truth used only by the servo's own stall physics
            if (PanFaultStalled) Pan.Command(Pan.ProfileAngle);   // a jammed horn: the profile stops where it is
            Pan.Step(dt, PanFaultStalled ? Pan.ProfileAngle + ServoModel.StallErrorDeg * 2f : truth.x);
            Tilt.Step(dt, truth.y);
            Health = Pan.Stalled || Tilt.Stalled ? DeviceHealth.Degraded : DeviceHealth.Ok;
            if (Relaxed) return;
            SetTarget(panJoint, Pan.ProfileAngle);
            SetTarget(tiltJoint, -Tilt.ProfileAngle);   // + tilt = look up = negative rotation about +X
        }

        void ConfigureDrive(ArticulationBody joint)
        {
            if (joint == null || hardware == null) return;
            var n = hardware.neck;
            var d = joint.xDrive;
            d.driveType = ArticulationDriveType.Force;
            d.stiffness = Relaxed ? 0f : n.driveStiffness;
            d.damping = Relaxed ? n.driveDamping * 0.01f : n.driveDamping;
            d.forceLimit = Relaxed ? 0f : n.forceLimit;
            joint.xDrive = d;
        }

        static void SetTarget(ArticulationBody joint, float deg)
        {
            if (joint == null) return;
            var d = joint.xDrive;
            d.target = deg;
            joint.xDrive = d;
        }

        static float JointDeg(ArticulationBody joint, float sign) =>
            joint != null && joint.dofCount > 0 ? sign * joint.jointPosition[0] * Mathf.Rad2Deg : 0f;
    }
}
