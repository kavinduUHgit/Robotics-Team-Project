using System;
using DeskBuddy.Core;
using DeskBuddy.Sensors;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// ICM-42688 6-axis IMU at Mount_IMU (spec 6.7): accelerometer from the mount point's velocity derivative minus gravity,
    /// gyro from how far the body really turned since the last sample, white noise, a bias random walk and temperature drift. Raises picked-up,
    /// shake and bump events (the RP2040 does this in firmware; the maths is in <see cref="ImuEventDetector"/>).
    /// </summary>
    /// <remarks>Ground truth (the body's motion) is allowed here: this is the sensor's physics.</remarks>
    public class ImuIcm42688 : DeviceBehaviour, ISensorDevice<ImuSample>
    {
        [Tooltip("The robot's root body.")] public ArticulationBody body;
        [Tooltip("Cliff sensors: picked-up needs all of them to see no desk.")] public CliffSensor[] cliffs;
        [Tooltip("Board temperature source (optional).")] public ThermalDevice thermal;

        ImuEventDetector _events;
        Vector3 _lastVel, _bias;
        Quaternion _lastRot;
        bool _hasLast;
        int _skip;   // samples to sit out after a teleport
        const int TeleportSkip = 3;
        float _accum;

        /// <inheritdoc/>
        protected override string DefaultId => "imu";

        /// <inheritdoc/>
        public ImuSample Latest { get; private set; } = new ImuSample { AccelG = Vector3.up };

        /// <inheritdoc/>
        public float Timestamp { get; private set; }

        /// <inheritdoc/>
        public event Action<ImuSample> OnReading;

        /// <summary>Raised for picked-up, shake and bump.</summary>
        public event Action<ImuEvent> OnEvent;

        /// <summary>The event detector (tuning, tests).</summary>
        public ImuEventDetector Events => _events;

        /// <summary>Robot is currently lifted.</summary>
        public bool PickedUp => _events != null && _events.PickedUp;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _events = new ImuEventDetector(Hw.imu);
            var g = Hw.imu.gyroBias;
            _bias = new Vector3(Rng.NextGaussian(0f, g), Rng.NextGaussian(0f, g), Rng.NextGaussian(0f, g));
            if (body == null) body = GetComponentInParent<ArticulationBody>();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _accum += dt;
            float period = 1f / Hw.imu.hz;
            if (_accum + 1e-6f < period) return;
            Step(_accum);
            _accum = 0f;
        }

        void Step(float dt)
        {
            if (body == null || Health == DeviceHealth.Failed) return;
            var c = Hw.imu;
            // Ground truth: this IS the sensor's measurement physics.
            var vel = body.GetPointVelocity(transform.position);
            var accel = _hasLast ? (vel - _lastVel) / dt : Vector3.zero;
            var rot = transform.rotation;
            // Not body.angularVelocity: with the tracks turning against something, the physics engine keeps reporting the
            // turn that contact has just cancelled, so the gyro "turned" by up to 4°/s on a robot standing still.
            var turned = _hasLast && _skip <= 0 ? MeasuredRate(_lastRot, rot, dt) : Vector3.zero;
            if (_skip > 0) _skip--;
            _lastVel = vel;
            _lastRot = rot;
            _hasLast = true;
            var inv = Quaternion.Inverse(rot);
            Vector3 f = inv * ((accel - Physics.gravity) / -Physics.gravity.y);
            float an = c.accelNoiseDensity * Mathf.Sqrt(c.hz);
            f += new Vector3(Rng.NextGaussian(0f, an), Rng.NextGaussian(0f, an), Rng.NextGaussian(0f, an));

            float walk = c.gyroBiasWalk * Mathf.Sqrt(dt);
            _bias += new Vector3(Rng.NextGaussian(0f, walk), Rng.NextGaussian(0f, walk), Rng.NextGaussian(0f, walk));
            float temp = thermal != null ? thermal.Model.TempC : Hw.thermal.ambientC;
            float drift = c.tempDrift * (temp - Hw.thermal.ambientC);
            float gn = c.gyroNoiseDensity * Mathf.Sqrt(c.hz);
            Vector3 w = turned * Mathf.Rad2Deg + _bias + Vector3.one * drift
                        + new Vector3(Rng.NextGaussian(0f, gn), Rng.NextGaussian(0f, gn), Rng.NextGaussian(0f, gn));

            var ev = _events.Step(f, dt, AllCliffsFar(), w);
            var s = new ImuSample { AccelG = f, GyroDps = w, TempC = temp, TiltDeg = _events.TiltDeg, Time = SimClock.Now };
            Latest = s;
            Timestamp = s.Time;
            OnReading?.Invoke(s);
            if (ev != ImuEvent.None)
            {
                OnEvent?.Invoke(ev);
                EventBus.Publish(RobotEventType.System, "IMU", "IMU event: " + ev);
            }
        }

        /// <summary>Angular rate (rad/s, body frame) that turns <paramref name="from"/> into <paramref name="to"/> in <paramref name="dt"/>.</summary>
        public static Vector3 MeasuredRate(Quaternion from, Quaternion to, float dt)
        {
            var d = Quaternion.Inverse(from) * to;
            // Small steps: the vector part is half the angle (an arccos of w would lose them to rounding).
            float sign = d.w < 0f ? -1f : 1f;
            var v = new Vector3(d.x, d.y, d.z) * sign;
            float s = v.magnitude;
            return s < 1e-9f ? Vector3.zero : v * (2f * Mathf.Asin(Mathf.Min(1f, s)) / (s * dt));
        }

        /// <summary>The body was put somewhere else (test set-up): that jump is not a motion to measure.</summary>
        public void ResetMotion()
        {
            _hasLast = false;
            _skip = TeleportSkip;
        }

        bool AllCliffsFar()
        {
            if (cliffs == null || cliffs.Length == 0) return false;
            foreach (var cl in cliffs) if (cl == null || !float.IsInfinity(cl.Range) && cl.Range < Hw.cliff.threshold * 2f) return false;
            return true;
        }
    }
}
