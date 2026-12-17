using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Sensor simulator for the z-axis gyro of an MPU-6050: the robot's turn rate plus white noise
    /// and a small bias left over from the start-up calibration that wanders slowly. The firmware
    /// integrates it into a heading. Unlike wheel odometry it is not fooled when a wheel slips
    /// against something, which is what made the heading jump by tens of degrees in T6. The same
    /// chip's accelerometer gives the body's tilt (gravity's direction), which the ToF needs: a
    /// tilted view makes the desk look further away or nearer. Ground truth (the body's real
    /// rotation and velocity) is used only to simulate the measurements.
    /// </summary>
    public class GyroMPU6050 : ConfiguredBehaviour, ISensor
    {
        /// <inheritdoc/>
        public string SensorName => "MPU-6050 IMU";

        /// <summary>Last measured turn rate (rad/s, + = clockwise seen from above, like the heading).</summary>
        public float Rate { get; private set; }

        /// <summary>
        /// Accelerometer: the specific force in the robot frame (x right, y up, z ahead), in g. At
        /// rest it points straight up out of the desk, so it gives the body's tilt; braking and
        /// speeding up add to it, as on the real chip.
        /// </summary>
        public Vector3 Accel { get; private set; } = Vector3.up;

        // Standard gravity (m/s²): converts the acceleration to g, the chip's unit.
        const float StandardGravity = 9.81f;

        Vector3 _lastVelocity;
        bool _hasVelocity;
        System.Random _rng;
        ArticulationBody _body;
        float _bias;   // rad/s
        float _lastYaw = float.NaN;

        void Awake()
        {
            _rng = SimRandom.CreateStream("gyro");
            _body = GetComponentInParent<ArticulationBody>();
            while (_body != null && !_body.isRoot) _body = _body.transform.parent.GetComponentInParent<ArticulationBody>();
            _bias = Gaussian() * Cfg.sensors.gyroBias * Mathf.Deg2Rad;
        }

        /// <summary>After a teleport: the jump is not a turn.</summary>
        public void ResetSensor()
        {
            _lastYaw = float.NaN;
            _hasVelocity = false;
        }

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            if (!Cfg.robot.hasGyro || _body == null) { Rate = 0f; return; }
            var c = Cfg.sensors;
            _bias += Gaussian() * c.gyroBiasWalk * Mathf.Deg2Rad * Mathf.Sqrt(Mathf.Max(dt, 0f));
            // Ground truth (sensor simulation): the chassis' real yaw change since the last sample.
            // The real chip samples at 1 kHz behind a low-pass filter, so a reading is the average
            // rate over the interval, not the rate at one instant. Unity's +y rotation is clockwise
            // seen from above, the same sense as the robot's heading.
            var f = _body.transform.forward;
            float yaw = Mathf.Atan2(f.x, f.z);
            float truth = float.IsNaN(_lastYaw) || dt <= 0f ? 0f : Mathf.DeltaAngle(_lastYaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt;
            _lastYaw = yaw;
            Rate = truth + _bias + Gaussian() * c.gyroNoise * Mathf.Deg2Rad;

            // Ground truth (sensor simulation): the chassis' real acceleration and orientation make
            // the specific force the accelerometer feels.
            var v = _body.linearVelocity;
            var accel = _hasVelocity && dt > 0f ? (v - _lastVelocity) / dt : Vector3.zero;
            _lastVelocity = v;
            _hasVelocity = true;
            var force = _body.transform.InverseTransformDirection(accel / StandardGravity + Vector3.up);
            Accel = force + new Vector3(Gaussian(), Gaussian(), Gaussian()) * c.accelNoise;
        }

        float Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }
    }
}
