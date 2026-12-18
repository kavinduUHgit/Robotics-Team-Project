using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>IMU events the RP2040 raises (spec 6.7).</summary>
    public enum ImuEvent
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>|a| off 1 g for long enough while every cliff sensor sees no desk.</summary>
        PickedUp,
        /// <summary>More than N acceleration reversals within the window.</summary>
        Shake,
        /// <summary>Jerk spike (something hit the robot, or it hit something).</summary>
        Bump
    }

    /// <summary>
    /// Turns accelerometer samples (g, body frame) into pick-up, shake and bump events and a tilt angle.
    /// Pure maths: unit-tested; the IMU device feeds it at its sample rate.
    /// </summary>
    public class ImuEventDetector
    {
        readonly HardwareConfigD3.ImuSection _cfg;
        float _offTime, _lastA = 1f, _bumpCooldown, _shakeCooldown;
        int _lastSign;
        readonly float[] _reversals = new float[16];
        int _revCount;
        float _clock;
        bool _pickedUp;
        Vector3 _lp = Vector3.up;
        Vector3 _up = Vector3.up;

        /// <summary>
        /// Tilt from vertical (deg): gyro-propagated gravity direction, corrected by the accelerometer while it reads
        /// close to 1 g (complementary filter, <see cref="HardwareConfigD3.ImuSection.tiltFilterTauS"/>). Without a gyro
        /// (unit tests) it follows the accelerometer through the same slow correction.
        /// </summary>
        public float TiltDeg { get; private set; }

        /// <summary>Largest jerk seen since the last <see cref="ResetPeak"/> (g/s), for tuning.</summary>
        public float PeakJerk { get; private set; }

        void UpdateTilt(Vector3 accelG, float dt, Vector3? gyroDps)
        {
            if (gyroDps.HasValue)
            {
                // The body turned by ω·dt: a world-fixed direction turns the other way in the body frame.
                var w = gyroDps.Value;
                float deg = w.magnitude * dt;
                if (deg > 1e-6f) _up = Quaternion.Inverse(Quaternion.AngleAxis(deg, w / w.magnitude)) * _up;
            }
            float a = accelG.magnitude;
            if (a > 1e-3f && Mathf.Abs(a - 1f) < _cfg.tiltAccelTrustG)
            {
                float k = _cfg.tiltFilterTauS > 0f ? Mathf.Clamp01(dt / _cfg.tiltFilterTauS) : 1f;
                _up = Vector3.Lerp(_up, accelG / a, k);
            }
            _up = _up.sqrMagnitude > 1e-8f ? _up.normalized : Vector3.up;
            TiltDeg = Vector3.Angle(_up, Vector3.up);
        }

        /// <summary>Clear <see cref="PeakJerk"/>.</summary>
        public void ResetPeak() => PeakJerk = 0f;

        /// <summary>The robot is currently considered lifted.</summary>
        public bool PickedUp => _pickedUp;

        /// <summary>Make a detector.</summary>
        public ImuEventDetector(HardwareConfigD3.ImuSection cfg) => _cfg = cfg;

        /// <summary>Feed one sample; returns an event at most once per occurrence.</summary>
        /// <param name="accelG">Specific force (g), body frame, +Y up (1 g at rest).</param>
        /// <param name="dt">Sample period (s).</param>
        /// <param name="allCliffsFar">Every cliff sensor reads no desk below.</param>
        /// <param name="gyroDps">Angular rate (deg/s, body frame), if the gyro is available.</param>
        public ImuEvent Step(Vector3 accelG, float dt, bool allCliffsFar, Vector3? gyroDps = null)
        {
            _clock += dt;
            // Track vibration is high-frequency: events use a first-order low-pass of the acceleration.
            float alpha = _cfg.eventLpfHz > 0f ? 1f - Mathf.Exp(-2f * Mathf.PI * _cfg.eventLpfHz * dt) : 1f;
            _lp += (accelG - _lp) * alpha;
            accelG = _lp;
            UpdateTilt(accelG, dt, gyroDps);
            float a = accelG.magnitude;
            var result = ImuEvent.None;

            // Picked up: lifting shows as |a| away from 1 g; the cliffs confirm (no desk under any of them).
            bool off = Mathf.Abs(a - 1f) > _cfg.pickupG;
            _offTime = off && allCliffsFar ? _offTime + dt : 0f;
            if (!_pickedUp && _offTime > _cfg.pickupTimeS)
            { _pickedUp = true; result = ImuEvent.PickedUp; }
            if (_pickedUp && !allCliffsFar) _pickedUp = false;

            // Bump: jerk spike.
            float jerk = Mathf.Abs(a - _lastA) / Mathf.Max(dt, 1e-4f);
            _lastA = a;
            if (_clock > 0.1f && jerk > PeakJerk) PeakJerk = jerk;
            _bumpCooldown -= dt;
            if (result == ImuEvent.None && jerk > _cfg.bumpJerk && _bumpCooldown <= 0f) { _bumpCooldown = 0.3f; result = ImuEvent.Bump; }

            // Shake: sign reversals of the horizontal acceleration above 0.3 g.
            float h = Mathf.Abs(accelG.x) > Mathf.Abs(accelG.z) ? accelG.x : accelG.z;
            int sign = h > 0.3f ? 1 : h < -0.3f ? -1 : 0;
            if (sign != 0 && _lastSign != 0 && sign != _lastSign) _reversals[_revCount++ % _reversals.Length] = _clock;
            if (sign != 0) _lastSign = sign;
            int recent = 0;
            for (int i = 0; i < Mathf.Min(_revCount, _reversals.Length); i++)
                if (_clock - _reversals[i] <= _cfg.shakeWindowS) recent++;
            _shakeCooldown -= dt;
            if (result == ImuEvent.None && recent > _cfg.shakeReversals && _shakeCooldown <= 0f) { _shakeCooldown = 1f; result = ImuEvent.Shake; }
            return result;
        }
    }
}
