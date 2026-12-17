using System;
using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// THE safety layer (v2). Runs on the robot every firmware tick and can always override the brain,
    /// even a human holding W. Nothing outside the firmware can switch a rule off: the config is read-only
    /// here and <c>config.set</c> excludes SafetyConfig. Rules, in priority order:
    ///  1. E-STOP latched → motors off, servos hold. (Battery cut-off is checked alongside: both stop.)
    ///  2. Brain heartbeat lost while the brain owns an action → decelerate to 0 (ramp), Offline mode.
    ///     The motion-stack watchdog (no MotorRequest for linkTimeout) is applied by FirmwareLoop.
    ///  3. Cliffs (see SafetyVeto.Cliffs.cs): front → stop, forced reverse if the rear is clear, forward
    ///     locked until turned away; rear → stop, forced forward if the fronts are clear, reverse locked.
    ///  4. ToF drop-off ahead → slow, cliff check requested.
    ///  5. Obstacle (ToF/sonar range or IR proximity) → forward blocked / capped.
    ///  6. Picked up / tilted → motors off, servos relaxed.
    ///  7. Stall → motors off for a moment.
    ///  8. Battery low → warning (cut-off is rule 1).
    ///  9. SoC hot → warning (the brain moves to laptop_low).
    /// 10. Speed caps per drive mode, and a separate reverse cap.
    /// Every intervention is reported (rate-limited per rule) and kept in a small event log. Pure C#
    /// (no Unity objects), so the rules are unit tested with tables.
    /// </summary>
    public partial class SafetyVeto
    {
        readonly SafetyConfig _safety;
        readonly RobotConfig _robot;
        readonly Action<string, string> _report;
        readonly Dictionary<string, float> _lastReport = new Dictionary<string, float>();
        readonly Queue<SafetyEvent> _log = new Queue<SafetyEvent>();

        float _stallHoldUntil = float.NegativeInfinity;
        bool _brainLost, _pickedUp, _batteryLow, _hot;

        /// <summary>Create a veto. report(code, message) is called for every intervention.</summary>
        public SafetyVeto(SafetyConfig safety, RobotConfig robot, Action<string, string> report = null)
        {
            _safety = safety;
            _robot = robot;
            _report = report;
        }

        /// <summary>E-STOP state. Latched by Space, the "estop" command or the panel, released by pressing again.</summary>
        public bool EStopLatched { get; private set; }

        /// <summary>Raised for every reported safety event.</summary>
        public event Action<SafetyEvent> EventRaised;

        /// <summary>The most recent safety events, oldest first.</summary>
        public IEnumerable<SafetyEvent> RecentEvents => _log;

        /// <summary>Latch or release the emergency stop.</summary>
        public void SetEStop(bool latched, float time)
        {
            if (latched == EStopLatched) return;
            EStopLatched = latched;
            Report(latched ? "ESTOP" : "ESTOP_RELEASED", latched ? "Emergency stop latched" : "Emergency stop released", time, true);
        }

        /// <summary>Decide what the motors get this tick.</summary>
        public SafetyOutput Evaluate(in SafetyInputs s, float time)
        {
            var o = new SafetyOutput { Applied = s.Request };

            // 1. E-STOP and battery cut-off: nothing moves.
            if (s.BatteryShutdown)
            {
                o.Flags |= SafetyFlags.Shutdown;
                return StopNow(o, "SHUTDOWN", "Battery below cut-off voltage: motors off", time);
            }
            if (EStopLatched)
            {
                o.Flags |= SafetyFlags.EStop;
                o.HoldServos = true;
                return StopNow(o, null, null, time);
            }

            // 2. Brain watchdog: a lost brain must not leave its last command running. Ramp down (no hard brake).
            bool brainLost = s.BrainOwnsMotion && s.BrainHeartbeatAge > _safety.brainHeartbeatTimeout;
            if (brainLost != _brainLost)
            {
                _brainLost = brainLost;
                if (brainLost) Report("BRAIN_LOST", $"No brain heartbeat for {s.BrainHeartbeatAge:F1} s: stopping, Offline mode", time, true);
            }
            if (brainLost)
            {
                o.Flags |= SafetyFlags.BrainLost;
                o.Applied = new MotorRequest(0f, 0f, o.Applied.Mode);
            }

            // 3. Cliffs: the most important motion rules. Brake first, think later.
            if (EvaluateCliffs(s, time, ref o)) return o;

            // 4. ToF drop-off ahead: creep so the cliff sensors make the call.
            if (s.DropOffAhead && o.Applied.Linear > 0f)
            {
                o.Flags |= SafetyFlags.DropOffAhead;
                o.CliffCheckRequested = true;
                if (o.Applied.Linear > _safety.dropOffSlowSpeed)
                {
                    o.Applied.Linear = _safety.dropOffSlowSpeed;
                    Report("DROPOFF_AHEAD", "Drop-off ahead (ToF bottom row): slowing for a cliff check", time);
                }
            }

            // 5. Obstacles. Skipped on the final dock approach, where the dock wall IS the target.
            EvaluateObstacles(s, time, ref o);

            // 6. Picked up / tilted over: wheels off and servos limp, so fingers are safe.
            bool tilted = _safety.tiltLimitDeg > 0f && !float.IsNaN(s.TiltDeg) && s.TiltDeg > _safety.tiltLimitDeg;
            bool lifted = s.PickedUp || tilted;
            if (lifted != _pickedUp)
            {
                _pickedUp = lifted;
                if (lifted) Report("PICKED_UP", s.PickedUp ? "Picked up: motors off, servos relaxed" : $"Tilted {s.TiltDeg:F0}°: motors off, servos relaxed", time, true);
            }
            if (lifted)
            {
                o.Flags |= SafetyFlags.PickedUp;
                o.RelaxServos = true;
                o.Applied = new MotorRequest(0f, 0f, o.Applied.Mode);
                return o;
            }

            // 7. Stall: stop the motors for a moment so they do not cook, and tell the brain.
            if (s.StallDetected)
            {
                _stallHoldUntil = time + _safety.stallHoldTime;
                Report("STALLED", "Wheels pushing but not moving (low obstacle?): motors off", time, true);
            }
            if (time < _stallHoldUntil)
            {
                o.Flags |= SafetyFlags.Stalled;
                o.Applied = new MotorRequest(0f, 0f, o.Applied.Mode);
                return o;
            }

            // 8./9. Warnings: the brain decides what to do (go home, laptop_low).
            Warn(_safety.batteryWarnVolts > 0f && s.BatteryVolts > 0f && s.BatteryVolts < _safety.batteryWarnVolts,
                ref _batteryLow, SafetyFlags.BatteryLow, "BATTERY_LOW", $"Battery {s.BatteryVolts:F2} V: time to dock", time, ref o);
            Warn(_safety.socTempLimitC > 0f && s.SocTempC > _safety.socTempLimitC,
                ref _hot, SafetyFlags.Hot, "SOC_HOT", $"SoC {s.SocTempC:F0} °C: asking the brain for laptop_low", time, ref o);

            // 10. Speed caps by mode, and the reverse cap.
            float cap = SpeedCap(o.Applied.Mode);
            float reverseCap = _safety.reverseSpeedCap > 0f ? Mathf.Min(cap, _safety.reverseSpeedCap) : cap;
            if (o.Applied.Linear > cap + 1e-4f || o.Applied.Linear < -reverseCap - 1e-4f)
            {
                o.Applied.Linear = Mathf.Clamp(o.Applied.Linear, -reverseCap, cap);
                o.Flags |= SafetyFlags.SpeedCapped;
            }
            o.Applied.Angular = Mathf.Clamp(o.Applied.Angular, -_robot.maxAngularSpeed, _robot.maxAngularSpeed);
            return o;
        }

        void EvaluateObstacles(in SafetyInputs s, float time, ref SafetyOutput o)
        {
            if (o.Applied.Mode == DriveMode.DockFinal || o.Applied.Linear <= 0f) return;
            if (s.SonarEcho)
            {
                if (s.SonarDistance < _safety.stopDistance)
                {
                    o.Applied.Linear = 0f;
                    o.Flags |= SafetyFlags.SonarBlock;
                    Report("SONAR_BLOCK", $"Obstacle at {s.SonarDistance * 100f:F1} cm: forward blocked", time);
                    return;
                }
                if (s.SonarDistance < _safety.slowDistance && o.Applied.Linear > _safety.slowSpeed)
                {
                    o.Applied.Linear = _safety.slowSpeed;
                    o.Flags |= SafetyFlags.SonarSlow;
                }
            }
            if (s.ProximityNear)
            {
                o.Applied.Linear = 0f;
                o.Flags |= SafetyFlags.ProximityBlock;
                Report("PROXIMITY_BLOCK", "IR proximity: something right in front: forward blocked", time);
            }
        }

        void Warn(bool active, ref bool state, SafetyFlags flag, string code, string message, float time, ref SafetyOutput o)
        {
            if (active && !state) Report(code, message, time, true);
            state = active;
            if (active) o.Flags |= flag;
        }

        /// <summary>Speed cap for a drive mode (m/s).</summary>
        public float SpeedCap(DriveMode mode)
        {
            switch (mode)
            {
                case DriveMode.Careful: return _robot.speedCareful;
                case DriveMode.DockFinal: return _robot.speedDockFinal;
                default: return _robot.speedNormal;
            }
        }

        SafetyOutput StopNow(SafetyOutput o, string code, string message, float time)
        {
            o.Applied = new MotorRequest(0f, 0f, o.Applied.Mode);
            o.Brake = true;
            if (code != null) Report(code, message, time);
            return o;
        }

        /// <summary>Publish a veto event, rate-limited per code so holding W does not flood the log.</summary>
        void Report(string code, string message, float time, bool always = false)
        {
            if (!always && _lastReport.TryGetValue(code, out float last) && time - last < _safety.eventRepeatInterval) return;
            _lastReport[code] = time;
            var e = new SafetyEvent(code, message, time);
            _log.Enqueue(e);
            while (_log.Count > Mathf.Max(1, _safety.eventLogSize)) _log.Dequeue();
            _report?.Invoke(code, message);
            EventRaised?.Invoke(e);
        }

        /// <summary>Clear all latched state except the E-STOP (used when the robot is teleported in tests).</summary>
        public void ResetState()
        {
            ResetCliffs();
            _stallHoldUntil = float.NegativeInfinity;
            _brainLost = _pickedUp = _batteryLow = _hot = false;
            _lastReport.Clear();
        }
    }
}
