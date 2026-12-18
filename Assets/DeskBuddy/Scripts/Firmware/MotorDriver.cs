using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Firmware motor controller (runs on the Arduino). Turns a body-velocity MotorRequest into a
    /// PWM duty for each wheel:
    ///  1. differential-drive kinematics (track 0.084 m),
    ///  2. acceleration limit (0.6 m/s² per wheel, skipped for emergency braking),
    ///  3. feed-forward from the battery voltage + integral correction from the encoders,
    ///  4. dead-band compensation (the N20 needs about 15 % PWM before it moves).
    /// Pure C#, so it can be unit tested.
    /// </summary>
    public class MotorDriver
    {
        readonly RobotConfig _cfg;
        float _setLeft, _setRight;      // accel-limited wheel speed set-points (m/s)
        float _intLeft, _intRight;      // integral terms (PWM)
        float _accLeft, _accRight;      // set-point acceleration (m/s²), jerk-limited
        bool _fastStop;                 // a watchdog stop is ramping the set-points down
        float _stopRateLeft, _stopRateRight;   // its fixed deceleration per wheel (m/s²)

        /// <summary>Create a driver.</summary>
        public MotorDriver(RobotConfig cfg) => _cfg = cfg;

        /// <summary>Left wheel speed set-point after the acceleration limit (m/s).</summary>
        public float SetPointLeft => _setLeft;

        /// <summary>Right wheel speed set-point after the acceleration limit (m/s).</summary>
        public float SetPointRight => _setRight;

        /// <summary>Last left PWM (-1..1).</summary>
        public float PwmLeft { get; private set; }

        /// <summary>Last right PWM (-1..1).</summary>
        public float PwmRight { get; private set; }

        /// <summary>
        /// Wheel surface speeds (m/s) for a body velocity. Turning right (angular &gt; 0) needs the
        /// LEFT wheel to go faster.
        /// </summary>
        public static void Kinematics(float linear, float angular, float track, out float left, out float right)
        {
            left = linear + angular * track * 0.5f;
            right = linear - angular * track * 0.5f;
        }

        /// <summary>Compute both PWMs for one firmware tick.</summary>
        /// <param name="request">Request after the SafetyVeto.</param>
        /// <param name="brake">Emergency stop: PWM 0 at once, no acceleration ramp.</param>
        /// <param name="batteryVolts">Measured battery voltage.</param>
        /// <param name="measuredLeft">Left encoder speed (m/s).</param>
        /// <param name="measuredRight">Right encoder speed (m/s).</param>
        /// <param name="dt">Tick length (s).</param>
        /// <param name="stopWithinS">&gt; 0: a watchdog stop: ramp both set-points linearly to 0 within this time
        /// (like the RP2040's STOP_DECEL_S), however fast the normal acceleration limit is. 0 = normal ramp.</param>
        /// <param name="plugPwm">Watchdog stop only: once the ramp is done, drive against any remaining wheel motion with
        /// at most this PWM (active braking; the shorted-winding brake alone fades with speed). 0 = brake only.</param>
        public void Update(MotorRequest request, bool brake, float batteryVolts,
                           float measuredLeft, float measuredRight, float dt, float stopWithinS = 0f, float plugPwm = 0f)
        {
            if (brake)
            {
                // Hard stop: the L298N shorts the motor windings (both inputs low) which brakes hard.
                _setLeft = _setRight = 0f;
                _intLeft = _intRight = 0f;
                _accLeft = _accRight = 0f;
                PwmLeft = PwmRight = 0f;
                return;
            }

            Kinematics(request.Linear, request.Angular, _cfg.effectiveTrackWidth, out float wantLeft, out float wantRight);

            if (stopWithinS > 0f)
            {
                if (!_fastStop)
                {
                    // Fix the deceleration at onset so both wheels reach 0 together within stopWithinS.
                    _fastStop = true;
                    _stopRateLeft = Mathf.Max(_cfg.accelLimit, Mathf.Abs(_setLeft) / stopWithinS);
                    _stopRateRight = Mathf.Max(_cfg.accelLimit, Mathf.Abs(_setRight) / stopWithinS);
                    _accLeft = _accRight = 0f;
                }
                _setLeft = Mathf.MoveTowards(_setLeft, 0f, _stopRateLeft * dt);
                _setRight = Mathf.MoveTowards(_setRight, 0f, _stopRateRight * dt);
                // Feed-forward only: the integral was built up to push the robot along, and kept on pushing it through
                // the stop (wind-up). Without it the motor's back-EMF brakes the wheels down the ramp.
                _intLeft = _intRight = 0f;
                float vMaxStop = Mathf.Max(0.05f, _cfg.MaxWheelSpeed(batteryVolts));
                PwmLeft = StopPwm(_setLeft, measuredLeft, vMaxStop, plugPwm);
                PwmRight = StopPwm(_setRight, measuredRight, vMaxStop, plugPwm);
                return;
            }
            _fastStop = false;

            // Acceleration limit: wheels cannot change speed faster than accelLimit (avoids slip and tipping).
            _setLeft = Ramp(_setLeft, wantLeft, ref _accLeft, dt);
            _setRight = Ramp(_setRight, wantRight, ref _accRight, dt);

            float vMax = Mathf.Max(0.05f, _cfg.MaxWheelSpeed(batteryVolts));
            PwmLeft = WheelPwm(_setLeft, measuredLeft, vMax, dt, ref _intLeft);
            PwmRight = WheelPwm(_setRight, measuredRight, vMax, dt, ref _intRight);
        }

        /// <summary>
        /// Acceleration-limited set-point ramp; with jerkLimit &gt; 0 the acceleration itself changes smoothly
        /// (no step in force on start/stop, so the head does not nod). Never overshoots the target.
        /// </summary>
        float Ramp(float set, float want, ref float acc, float dt)
        {
            float maxStep = _cfg.accelLimit * dt;
            if (_cfg.jerkLimit <= 0f) return Mathf.MoveTowards(set, want, maxStep);
            float err = want - set;
            // Accel that still lets us stop at the target: a = sqrt(2·j·|err|) braking profile, capped.
            float wantAcc = Mathf.Sign(err) * Mathf.Min(_cfg.accelLimit, Mathf.Sqrt(2f * _cfg.jerkLimit * Mathf.Abs(err)));
            acc = Mathf.MoveTowards(acc, wantAcc, _cfg.jerkLimit * dt);
            float next = set + acc * dt;
            if ((want - next) * err <= 0f) { acc = 0f; return want; }
            return next;
        }

        /// <summary>
        /// Watchdog-stop PWM: feed-forward down the ramp; at 0, push against what the encoder still sees, proportional
        /// to it and capped, until it is below <see cref="PlugStopMps"/> (then 0, and the driver brakes and parks).
        /// </summary>
        float StopPwm(float setPoint, float measured, float vMax, float plugPwm)
        {
            if (Mathf.Abs(setPoint) >= 1e-4f) return CompensateDeadband(Mathf.Clamp(setPoint / vMax, -1f, 1f), _cfg.pwmDeadband);
            if (plugPwm <= 0f || Mathf.Abs(measured) < PlugStopMps) return 0f;
            float u = Mathf.Clamp(-measured / vMax * PlugGain, -plugPwm, plugPwm);
            return CompensateDeadband(u, _cfg.pwmDeadband);
        }

        const float PlugStopMps = 0.008f;   // below one encoder count per window-ish: let the brake and gearbox finish
        const float PlugGain = 4f;          // PWM per (m/s ÷ max speed): full plug at a quarter of top speed

        float WheelPwm(float setPoint, float measured, float vMax, float dt, ref float integral)
        {
            if (Mathf.Abs(setPoint) < 1e-4f)
            {
                integral = 0f;
                return 0f;
            }
            // Feed-forward: the duty that would give this speed with no load at this battery voltage.
            float ff = setPoint / vMax;
            // Integral on the encoder error fixes load, slope and battery-estimate errors.
            integral += _cfg.wheelSpeedKi * (setPoint - measured) * dt;
            integral = Mathf.Clamp(integral, -_cfg.wheelSpeedIntegralLimit, _cfg.wheelSpeedIntegralLimit);
            float u = Mathf.Clamp(ff + integral, -1f, 1f);
            return CompensateDeadband(u, _cfg.pwmDeadband);
        }

        /// <summary>
        /// Map a wanted effort (0..1) onto PWM so that any non-zero effort clears the motor's
        /// dead band: effort 0.01 becomes PWM 0.1585 instead of a PWM that would not move the wheel.
        /// </summary>
        public static float CompensateDeadband(float effort, float deadband)
        {
            if (Mathf.Abs(effort) < 1e-4f) return 0f;
            return Mathf.Sign(effort) * Mathf.Min(1f, deadband + (1f - deadband) * Mathf.Abs(effort));
        }

        /// <summary>Forget ramps and integrals (e.g. after an E-STOP).</summary>
        public void Reset()
        {
            _setLeft = _setRight = _intLeft = _intRight = 0f;
            _accLeft = _accRight = 0f;
            _fastStop = false;
            PwmLeft = PwmRight = 0f;
        }
    }
}
