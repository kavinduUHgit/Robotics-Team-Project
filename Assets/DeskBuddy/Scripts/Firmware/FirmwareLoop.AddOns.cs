using DeskBuddy.Core;
using DeskBuddy.Sensors;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Firmware part: the add-on sensors (LiDAR, front ToF, gyro). Each can be switched off in
    /// RobotConfig, which gives back the original robot exactly: nothing here changes the sonar,
    /// cliff, IR, encoder or motor paths.
    /// - Gyro: integrated into a heading at the firmware rate.
    /// - ToF: zones interpreted against the desk plane (low objects, drop-offs).
    /// - LiDAR + ToF: the nearest thing in the robot's path joins the sonar in the forward veto, so
    ///   the same slow/stop rules now see beside the sonar's narrow cone and below it. A desk edge
    ///   seen ahead only slows the robot; the cliff sensors still make the stop.
    /// </summary>
    public partial class FirmwareLoop
    {
        [Header("Add-on sensors")]
        public LidarLD06 lidar;
        public TofVL53L5CX tof;
        public GyroMPU6050 gyro;

        // Keeps a drop-off's distance just above the stop distance, so it can only ever slow (m).
        const float EdgeSlowOnlyMargin = 0.001f;

        TofInterpreter _tofInterpreter;
        int _lastTofSequence;
        float _gyroHeading;
        Vector3 _up = Vector3.zero;   // filtered accelerometer: "up" in the robot frame (zero = not yet)

        /// <summary>
        /// Body tilt from the resting pose (deg) as the IMU's accelerometer sees it, or NaN without
        /// the IMU. Used to drop ToF frames taken while riding over something.
        /// </summary>
        public float TiltDeg => _up == Vector3.zero || _tofInterpreter == null ? float.NaN : Vector3.Angle(_up, _tofInterpreter.RestUp);

        /// <summary>Gyro-integrated heading (rad), or NaN without the gyro.</summary>
        public float GyroHeading => imu != null ? ImuHeading : Cfg.robot.hasGyro && gyro != null ? _gyroHeading : float.NaN;

        /// <summary>Battery current the fitted add-ons draw (A): the price of better senses, in run time.</summary>
        public float AddOnCurrent
        {
            get
            {
                var r = Cfg.robot;
                var s = Cfg.sensors;
                return (r.hasLidar && lidar != null ? s.lidarCurrent : 0f) + (r.hasTof && tof != null ? s.tofCurrent : 0f) +
                       (r.hasGyro && gyro != null ? s.gyroCurrent : 0f);
            }
        }

        /// <summary>Fitted add-ons' mass (kg).</summary>
        public float AddOnMass
        {
            get
            {
                var r = Cfg.robot;
                return (r.hasLidar && lidar != null ? r.addOnMass.x : 0f) + (r.hasTof && tof != null ? r.addOnMass.y : 0f) +
                       (r.hasGyro && gyro != null ? r.addOnMass.z : 0f);
            }
        }

        void InitAddOns()
        {
            _tofInterpreter = new TofInterpreter(Cfg.sensors, Cfg.robot);
            // The add-ons are real parts: the body gets their weight (the base mass is the original robot's).
            var body = GetComponent<ArticulationBody>();
            if (body != null) body.mass = Cfg.robot.mass + AddOnMass;
        }

        void UpdateAddOns(float dt)
        {
            UpdateImuHeading(dt);
            bool imu = gyro != null && Cfg.robot.hasGyro;
            if (imu)
            {
                _gyroHeading = Pose2D.WrapAngle(_gyroHeading + gyro.Rate * dt);
                // Low-pass the accelerometer: speeding up and braking come and go, the tilt stays.
                float k = dt / (Cfg.sensors.tiltFilterTime + dt);
                _up = _up == Vector3.zero ? gyro.Accel : Vector3.Lerp(_up, gyro.Accel, k);
            }
            var frame = tof != null && Cfg.robot.hasTof ? tof.Latest : null;
            if (frame != null && frame.Sequence != _lastTofSequence)
            {
                _lastTofSequence = frame.Sequence;
                // Without the IMU, assume the resting tilt (the original add-on behaviour).
                _tofInterpreter.Process(frame, imu && _up != Vector3.zero ? _up.normalized : _tofInterpreter.RestUp);
            }
        }

        /// <summary>
        /// Combine the sonar with the add-ons for the forward veto: the nearest of them counts. Near
        /// the dock (strong IR beam) only the sonar, as before: what the ToF sees there is the ramp.
        /// </summary>
        void ForwardRange(ref float distance, ref bool echo)
        {
            var c = Cfg;
            var ir = irReceiver != null ? irReceiver.Reading : default;
            if (ir.Any && ir.Strength >= c.safety.addOnVetoIgnoreIrStrength) return;
            float halfWidth = c.robot.trackWidth * 0.5f + c.robot.tyreWidth * 0.5f + c.safety.pathMargin;
            float best = float.PositiveInfinity;
            if (c.robot.hasLidar && lidar != null) best = Mathf.Min(best, ForwardClearance.FromLidar(lidar.Latest, halfWidth, c.robot.sonarForward));
            if (c.robot.hasTof && tof != null)
            {
                best = Mathf.Min(best, ForwardClearance.FromTof(tof.Latest, halfWidth, c.robot.sonarForward));
                // A desk edge ahead only slows the robot: stopping at the edge stays the cliff
                // sensors' job (as on the original robot), but it now arrives there slowly.
                float edge = ForwardClearance.DropOffAhead(tof.Latest, halfWidth, c.robot.sonarForward);
                if (!float.IsPositiveInfinity(edge)) best = Mathf.Min(best, Mathf.Max(edge, c.safety.stopDistance + EdgeSlowOnlyMargin));
            }
            if (float.IsPositiveInfinity(best)) return;
            if (!echo || best < distance) { distance = best; echo = true; }
        }

        void ResetAddOns()
        {
            _tofInterpreter?.Reset();
            _up = Vector3.zero;
            lidar?.ResetSensor();
            tof?.ResetSensor();
            gyro?.ResetSensor();
            if (imu != null) imu.ResetMotion();
        }
    }
}
