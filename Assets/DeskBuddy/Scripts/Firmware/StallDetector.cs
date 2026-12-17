using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Detects a wheel pushing hard without getting anywhere, e.g. the robot driving into the
    /// 3 cm keyboard that the sonar beam passes over. A wheel counts as stalled when its PWM is
    /// above 40 % AND either
    ///   (a) its encoder speed is below 10 % of what that PWM should give, or
    ///   (b) its winding current is high (the tyre is slipping against the obstacle; a rubber
    ///       tyre on wood can spin before the motor stalls, so (a) alone would miss it).
    /// The condition must hold for 0.4 s, which ignores normal acceleration.
    /// Turning on the spot (wheels driven in opposite directions) only (a) counts: the tyres scrub
    /// sideways across the desk, which loads both motors past the current limit while the robot is
    /// still turning (seen in testing: 40 % current, heading going round, nothing touching but the
    /// desk), and each such false stall cost a back-off-and-detour. A spin that something really
    /// blocks stops the wheels, which (a) sees.
    /// Pure C#, so it can be unit tested.
    /// </summary>
    public class StallDetector
    {
        readonly SafetyConfig _cfg;
        float _timer;

        /// <summary>Create a detector.</summary>
        public StallDetector(SafetyConfig cfg) => _cfg = cfg;

        /// <summary>True while the stall condition has lasted long enough.</summary>
        public bool IsStalled { get; private set; }

        /// <summary>Seconds the condition has lasted.</summary>
        public float ConditionTime => _timer;

        /// <summary>Update; returns true only on the tick a stall is first detected.</summary>
        /// <param name="pwm">Per-wheel PWM (left, right).</param>
        /// <param name="speed">Per-wheel encoder speed (m/s).</param>
        /// <param name="currentFraction">Per-wheel winding current / rated stall current.</param>
        /// <param name="maxWheelSpeed">No-load speed at full PWM for the present battery voltage (m/s).</param>
        /// <param name="dt">Tick length (s).</param>
        public bool Update(Vector2 pwm, Vector2 speed, Vector2 currentFraction, float maxWheelSpeed, float dt)
        {
            bool spinning = pwm.x * pwm.y < 0f;
            bool condition = WheelStalled(pwm.x, speed.x, currentFraction.x, maxWheelSpeed, !spinning) ||
                             WheelStalled(pwm.y, speed.y, currentFraction.y, maxWheelSpeed, !spinning);
            _timer = condition ? _timer + dt : 0f;
            bool was = IsStalled;
            IsStalled = _timer >= _cfg.stallTime;
            return IsStalled && !was;
        }

        bool WheelStalled(float pwm, float speed, float currentFraction, float maxWheelSpeed, bool useCurrent)
        {
            if (Mathf.Abs(pwm) <= _cfg.stallPwm) return false;
            float expected = Mathf.Abs(pwm) * maxWheelSpeed;
            bool tooSlow = Mathf.Abs(speed) < _cfg.stallSpeedFraction * expected ||
                           Mathf.Sign(speed) != Mathf.Sign(pwm) && Mathf.Abs(speed) > 0.01f;
            bool overCurrent = useCurrent && currentFraction > _cfg.stallCurrentFraction;
            return tooSlow || overCurrent;
        }

        /// <summary>Clear the timer (after the motors have been stopped).</summary>
        public void Reset()
        {
            _timer = 0f;
            IsStalled = false;
        }
    }
}
