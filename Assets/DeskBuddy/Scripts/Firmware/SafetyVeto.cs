using System;
using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// THE safety layer. Runs on the robot every firmware tick and can always override the
    /// brain, even a human holding W. Rules, in order of priority:
    ///  1. Battery below cut-off → everything off ("SHUTDOWN").
    ///  2. E-STOP latched → motors off until released.
    ///  3. Front cliff → brake now, reverse 3 cm (only if the back sensor sees desk), then block
    ///     forward motion until the robot has turned 45° away.
    ///  4. Back cliff → no reversing.
    ///  5. Sonar &lt; 6 cm → no forward; &lt; 12 cm → forward capped at 0.05 m/s.
    ///  6. Stall (wheels pushing but not turning) → motors off for 0.5 s ("STALLED").
    ///  7. Speed caps per drive mode (0.15 normal, 0.08 careful, 0.04 docking).
    /// Every intervention publishes a RobotEvent with a reason. Pure C# (no Unity objects), so the
    /// rules are unit tested with a table of inputs and expected outputs.
    /// </summary>
    public class SafetyVeto
    {
        readonly SafetyConfig _safety;
        readonly RobotConfig _robot;
        readonly Action<string, string> _report;
        readonly Dictionary<string, float> _lastReport = new Dictionary<string, float>();

        bool _cliffEpisode;
        bool _reversing;
        float _reverseStartDistance;
        float _reverseStartTime;
        bool _forwardLocked;
        float _lockHeading;
        float _stallHoldUntil = float.NegativeInfinity;

        /// <summary>Create a veto. report(code, message) is called for every intervention.</summary>
        public SafetyVeto(SafetyConfig safety, RobotConfig robot, Action<string, string> report = null)
        {
            _safety = safety;
            _robot = robot;
            _report = report;
        }

        /// <summary>E-STOP state. Latched by Space or the "stop" command, released by pressing again.</summary>
        public bool EStopLatched { get; private set; }

        /// <summary>Forward motion is locked after a cliff.</summary>
        public bool ForwardLocked => _forwardLocked;

        /// <summary>Count of front-cliff episodes stopped (a "fall prevented").</summary>
        public int CliffStops { get; private set; }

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

            // 1. Battery cut-off: protect the LiPo from over-discharge.
            if (s.BatteryShutdown)
            {
                o.Flags |= SafetyFlags.Shutdown;
                return StopNow(o, "SHUTDOWN", "Battery below cut-off voltage: motors off", time);
            }

            // 2. Emergency stop beats everything the brain wants.
            if (EStopLatched)
            {
                o.Flags |= SafetyFlags.EStop;
                return StopNow(o, null, null, time);
            }

            // 3. Front cliff: the most important rule. Brake first, think later.
            bool frontCliff = s.CliffLeft || s.CliffRight;
            if (frontCliff)
            {
                o.Flags |= SafetyFlags.CliffFront;
                if (!_cliffEpisode)
                {
                    _cliffEpisode = true;
                    CliffStops++;
                    _forwardLocked = true;
                    _lockHeading = s.EncoderHeading;
                    string side = s.CliffLeft && s.CliffRight ? "both" : s.CliffLeft ? "left" : "right";
                    Report("CLIFF_FRONT", $"Edge detected ({side} sensor): emergency stop", time, true);
                    // Reverse only if there is desk behind us.
                    if (!s.CliffBack)
                    {
                        _reversing = true;
                        _reverseStartDistance = s.EncoderDistance;
                        _reverseStartTime = time;
                    }
                    return StopNow(o, null, null, time); // brake hard on the first tick
                }
            }
            else _cliffEpisode = false;

            // 3b. The forced reverse away from the edge (ignores the brain until done).
            if (_reversing)
            {
                float backed = _reverseStartDistance - s.EncoderDistance;
                bool done = backed >= _safety.reverseOnCliff || s.CliffBack || time - _reverseStartTime > _safety.reverseTimeout;
                if (!done)
                {
                    o.Flags |= SafetyFlags.Reversing;
                    o.Applied = new MotorRequest(-_safety.reverseSpeed, 0f, DriveMode.Careful);
                    return o;
                }
                _reversing = false;
                Report("CLIFF_REVERSED", $"Backed off {backed * 1000f:F0} mm from the edge", time, true);
            }

            // 4. Back cliff: never reverse off the desk.
            if (s.CliffBack)
            {
                o.Flags |= SafetyFlags.CliffBack;
                if (o.Applied.Linear < 0f)
                {
                    o.Applied.Linear = 0f;
                    Report("CLIFF_BACK", "Edge behind: reversing blocked", time);
                }
            }

            // 3c. Forward stays locked until the brain has turned away from the edge.
            if (_forwardLocked)
            {
                float turned = Mathf.Abs(Mathf.DeltaAngle(_lockHeading * Mathf.Rad2Deg, s.EncoderHeading * Mathf.Rad2Deg));
                if (turned >= _safety.forwardUnlockTurnDeg && !frontCliff)
                {
                    _forwardLocked = false;
                    Report("FORWARD_UNLOCKED", $"Turned {turned:F0}° away from the edge", time, true);
                }
                else if (o.Applied.Linear > 0f)
                {
                    o.Applied.Linear = 0f;
                    o.Flags |= SafetyFlags.ForwardLocked;
                    Report("FORWARD_LOCKED", $"Forward refused near the edge: turn away first ({turned:F0}° of {_safety.forwardUnlockTurnDeg:F0}°)", time);
                }
            }

            // 5. Sonar. Skipped on the final dock approach, where the dock wall IS the target.
            if (s.SonarEcho && o.Applied.Mode != DriveMode.DockFinal && o.Applied.Linear > 0f)
            {
                if (s.SonarDistance < _safety.stopDistance)
                {
                    o.Applied.Linear = 0f;
                    o.Flags |= SafetyFlags.SonarBlock;
                    Report("SONAR_BLOCK", $"Obstacle at {s.SonarDistance * 100f:F1} cm: forward blocked", time);
                }
                else if (s.SonarDistance < _safety.slowDistance && o.Applied.Linear > _safety.slowSpeed)
                {
                    o.Applied.Linear = _safety.slowSpeed;
                    o.Flags |= SafetyFlags.SonarSlow;
                }
            }

            // 6. Stall: stop the motors for a moment so they do not cook, and tell the brain.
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

            // 7. Speed caps by mode.
            float cap = SpeedCap(o.Applied.Mode);
            if (Mathf.Abs(o.Applied.Linear) > cap + 1e-4f)
            {
                o.Applied.Linear = Mathf.Clamp(o.Applied.Linear, -cap, cap);
                o.Flags |= SafetyFlags.SpeedCapped;
            }
            o.Applied.Angular = Mathf.Clamp(o.Applied.Angular, -_robot.maxAngularSpeed, _robot.maxAngularSpeed);
            return o;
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
            _report?.Invoke(code, message);
        }

        /// <summary>Clear all latched state except the E-STOP (used when the robot is teleported in tests).</summary>
        public void ResetState()
        {
            _cliffEpisode = _reversing = _forwardLocked = false;
            _stallHoldUntil = float.NegativeInfinity;
            _lastReport.Clear();
        }
    }
}
