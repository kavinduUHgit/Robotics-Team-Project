using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Physical robot and drive-train values (N20 gear motors driven by an L298N from a 2S LiPo).
    /// All values are approximate data-sheet numbers; see README for sources.
    /// </summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Robot", fileName = "RobotConfig")]
    public class RobotConfig : ScriptableObject
    {
        [Header("Body")]
        [Tooltip("Total mass (kg).")] public float mass = 0.31f;
        [Tooltip("Wheel radius (m).")] public float wheelRadius = 0.032f;
        [Tooltip("Distance between the wheel centres (m), from the CAD.")] public float trackWidth = 0.084f;
        [Tooltip("Effective track width for kinematics and odometry (m), calibrated with a 360° spin test " +
                 "(UMBmark style). Slightly wider than the geometric value because the rubber tyres scrub when pivoting.")]
        public float effectiveTrackWidth = 0.086f;
        [Tooltip("How far the IR receiver sits ahead of the wheel axle (m). Known robot geometry, used by docking.")]
        public float irReceiverForward = 0.05f;

        [Header("Known sensor geometry (robot frame: +forward, +right; m). The brain may use these.")]
        [Tooltip("Sonar transducers ahead of the axle centre.")] public float sonarForward = 0.057f;
        [Tooltip("Front cliff sensors ahead of the centre.")] public float cliffFrontForward = 0.05f;
        [Tooltip("Front cliff sensors either side of the centre line.")] public float cliffFrontLateral = 0.032f;
        [Tooltip("Back cliff sensor behind the centre.")] public float cliffBackForward = -0.05f;
        [Tooltip("Front/back bumper (body end) distance from the centre, where an unseen obstacle was hit.")]
        public float bumperForward = 0.065f;
        [Tooltip("Radius of the robot's footprint marked as visited in the map.")] public float footprintRadius = 0.03f;
        [Tooltip("Robot camera: vertical field of view (deg).")] public float cameraVerticalFov = 62f;
        [Tooltip("Robot camera: image aspect ratio (width / height).")] public float cameraAspect = 4f / 3f;
        [Tooltip("Robot camera: distance ahead of the robot centre (m).")] public float cameraForward = 0.053f;
        [Tooltip("Robot camera: lens height above the desk (m), from the CAD model. The camera looks level.")] public float cameraHeight = 0.062f;
        [Tooltip("Camera pitch above level (deg): the robot sits nose-up on its skids. Calibrated once, like a real camera.")] public float cameraPitchUpDeg = 2f;

        [Header("Encoders")]
        [Tooltip("Encoder counts per wheel revolution.")] public int encoderCPR = 360;
        [Tooltip("Std-dev of wheel slip as a fraction of the distance rolled (adds odometry drift).")]
        public float encoderSlipNoise = 0.01f;

        [Header("N20 motor (values at the wheel)")]
        [Tooltip("No-load wheel speed (RPM) at the rated voltage.")] public float maxWheelRPM = 100f;
        [Tooltip("Voltage the RPM and torque are rated at (V).")] public float ratedVoltage = 6f;
        [Tooltip("Stall torque at the wheel at rated voltage (N·m).")] public float stallTorque = 0.15f;
        [Tooltip("Stall current at rated voltage (A).")] public float stallCurrent = 0.4f;
        [Tooltip("Current drawn by one motor running free (A).")] public float noLoadCurrent = 0.04f;
        [Tooltip("PWM fraction below which the motor does not turn (static friction).")]
        [Range(0f, 0.5f)] public float pwmDeadband = 0.15f;

        [Tooltip("Torque the N20's 1:150 gearbox friction can hold when the motor is stopped (N·m at the wheel). " +
                 "Keeps the robot parked on the dock ramp.")]
        public float gearboxHoldTorque = 0.05f;
        [Tooltip("Stiffness of that hold (N·m per rad of wheel creep).")] public float gearboxHoldStiffness = 2f;

        [Header("L298N driver")]
        [Tooltip("Voltage lost across the L298N's bipolar transistors (V).")] public float l298nDrop = 2.0f;

        [Header("Motion limits")]
        [Tooltip("Max change of each wheel's speed (m/s²). Emergency brakes ignore it.")]
        public float accelLimit = 0.6f;
        [Tooltip("Largest turn rate the brain may ask for (rad/s).")] public float maxAngularSpeed = 3.0f;

        [Header("Speed caps (m/s), applied by the SafetyVeto")]
        public float speedNormal = 0.15f;
        public float speedCareful = 0.08f;
        public float speedDockFinal = 0.04f;

        [Header("Firmware wheel-speed controller")]
        [Tooltip("Integral gain of the per-wheel speed loop (PWM per (m/s · s)).")]
        public float wheelSpeedKi = 3f;
        [Tooltip("Clamp on the integral term (PWM fraction).")] public float wheelSpeedIntegralLimit = 0.3f;

        /// <summary>Volts available to the motors for a given battery voltage.</summary>
        public float MotorVoltage(float batteryVolts) => Mathf.Max(0f, batteryVolts - l298nDrop);

        /// <summary>No-load wheel surface speed (m/s) at full PWM for a battery voltage.</summary>
        public float MaxWheelSpeed(float batteryVolts)
        {
            float rpm = maxWheelRPM * MotorVoltage(batteryVolts) / ratedVoltage;
            return rpm * 2f * Mathf.PI / 60f * wheelRadius;
        }
    }
}
