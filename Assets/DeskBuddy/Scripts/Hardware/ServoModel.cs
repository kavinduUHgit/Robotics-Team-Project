using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// One hobby micro servo (ES9051 class), as maths only so it can be unit-tested.
    /// The firmware sends a pulse width (the commanded angle); the servo's own controller moves the
    /// horn there with a trapezoidal profile (speed and acceleration limits), ignoring commands that
    /// differ by less than its dead band, and with a PWM resolution. A hobby servo has **no position
    /// feedback**: only <see cref="CommandedAngle"/> is visible to the robot software.
    /// </summary>
    public class ServoModel
    {
        readonly HardwareConfigD3.NeckSection _cfg;
        readonly Vector2 _hard;
        float _velocity;
        float _blockedTime;

        /// <summary>Create a servo with hard (mechanical) limits in degrees.</summary>
        public ServoModel(HardwareConfigD3.NeckSection cfg, Vector2 hardLimitsDeg, float startDeg = 0f)
        {
            _cfg = cfg;
            _hard = hardLimitsDeg;
            CommandedAngle = ProfileAngle = Mathf.Clamp(startDeg, hardLimitsDeg.x, hardLimitsDeg.y);
        }

        /// <summary>Angle the firmware last commanded (after dead band and PWM quantisation), deg.</summary>
        public float CommandedAngle { get; private set; }

        /// <summary>Where the servo's internal profile is now (deg): the drive target.</summary>
        public float ProfileAngle { get; private set; }

        /// <summary>Profile speed (deg/s).</summary>
        public float Velocity => _velocity;

        /// <summary>True while the profile is moving.</summary>
        public bool Moving => Mathf.Abs(_velocity) > 1e-3f || Mathf.Abs(CommandedAngle - ProfileAngle) > 1e-3f;

        /// <summary>True when the horn has been held away from its target for longer than the stall time.</summary>
        public bool Stalled { get; private set; }

        /// <summary>Speed limit for the next moves (deg/s); clamped to the servo's own maximum.</summary>
        public float SpeedLimit { get; set; } = float.PositiveInfinity;

        /// <summary>
        /// Send a new command (deg). Commands within the dead band of the current one are ignored; the
        /// rest are quantised to the PWM resolution and clamped to the hard limits.
        /// </summary>
        /// <returns>True if the command changed the servo's target.</returns>
        public bool Command(float angleDeg)
        {
            // Mathf.Clamp lets NaN through: a non-finite command is rejected outright (the servo holds its last angle).
            if (float.IsNaN(angleDeg) || float.IsInfinity(angleDeg)) return false;
            float q = Quantise(Mathf.Clamp(angleDeg, _hard.x, _hard.y), _cfg.pwmResolutionDeg);
            bool atStop = q == _hard.x || q == _hard.y;   // the end stops are always reachable
            if (q == CommandedAngle || (Mathf.Abs(q - CommandedAngle) < _cfg.deadbandDeg && !atStop)) return false;
            CommandedAngle = q;
            return true;
        }

        /// <summary>Advance the profile by dt seconds.</summary>
        /// <param name="dt">Step (s).</param>
        /// <param name="trueAngleDeg">Measured horn angle (physics), only used for the stall detector.</param>
        public void Step(float dt, float trueAngleDeg = float.NaN)
        {
            float vmax = Mathf.Min(SpeedLimit, _cfg.maxSpeedDps, _cfg.servoMaxSpeedDps);
            float a = _cfg.accelDps2;
            float err = CommandedAngle - ProfileAngle;
            float dist = Mathf.Abs(err);
            // Braking curve of a discrete trapezoid: the fastest speed from which decelerating at a, one tick
            // at a time, still stops exactly on the target (sqrt(2·a·d) corrected for the step), and never
            // more than the remaining distance in one tick. Keeps |dv| ≤ a·dt right up to arrival.
            float half = 0.5f * a * dt;
            float brake = Mathf.Max(0f, Mathf.Sqrt(2f * a * dist + half * half) - half);
            float want = Mathf.Sign(err) * Mathf.Min(vmax, brake, dt > 0f ? dist / dt : 0f);
            _velocity = Mathf.MoveTowards(_velocity, want, a * dt);
            float next = ProfileAngle + _velocity * dt;
            if (dist < 1e-4f && Mathf.Abs(_velocity) <= a * dt)
            {
                next = CommandedAngle;
                _velocity = 0f;
            }
            ProfileAngle = Mathf.Clamp(next, _hard.x, _hard.y);

            if (!float.IsNaN(trueAngleDeg))
            {
                bool held = Mathf.Abs(trueAngleDeg - ProfileAngle) > StallErrorDeg;
                _blockedTime = held ? _blockedTime + dt : 0f;
                Stalled = _blockedTime > _cfg.stallTimeS;
            }
        }

        /// <summary>Error between the profile and the horn that counts as "blocked" (deg).</summary>
        public const float StallErrorDeg = 8f;

        /// <summary>Snap to a resolution step.</summary>
        public static float Quantise(float value, float step) => step > 0f ? Mathf.Round(value / step) * step : value;
    }
}
