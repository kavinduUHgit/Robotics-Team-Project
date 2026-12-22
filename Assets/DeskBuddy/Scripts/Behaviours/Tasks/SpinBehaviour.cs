using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Turn on the spot by an exact angle, closed loop on the encoder heading (odometry).
    /// Slows down near the target and never asks for more than the remaining angle in one tick,
    /// then waits for the robot to settle and reports the final error.
    /// </summary>
    public class SpinBehaviour : BehaviourBase
    {
        readonly float _requested;       // rad, + = right (clockwise from above)
        readonly bool _absolute;         // _requested is a heading, not a relative turn
        readonly DriveMode _mode;
        float _angle;                    // rad to turn this run
        float _startTurn;
        float _settleStart;
        float _blockedTime;

        /// <summary>Turn by a relative angle (deg, + = right).</summary>
        public static SpinBehaviour By(float degrees, string name = "Spin", DriveMode mode = DriveMode.Normal) =>
            new SpinBehaviour(degrees * Mathf.Deg2Rad, false, name, mode);

        /// <summary>Turn to face an absolute heading in the map frame (rad), the short way round.</summary>
        public static SpinBehaviour ToHeading(float headingRad, string name = "Turn", DriveMode mode = DriveMode.Normal) =>
            new SpinBehaviour(headingRad, true, name, mode);

        SpinBehaviour(float value, bool absolute, string name, DriveMode mode) : base(name)
        {
            _requested = value;
            _absolute = absolute;
            _mode = mode;
        }

        /// <summary>Angle actually turned minus the angle asked for (deg), from odometry. Valid after success.</summary>
        public float FinalErrorDeg { get; private set; }

        /// <summary>Angle asked for this run (deg).</summary>
        public float TargetDeg => _angle * Mathf.Rad2Deg;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _angle = _absolute ? Pose2D.WrapAngle(_requested - bb.Pose.Heading) : _requested;
            _startTurn = bb.Odometry.TotalTurn;
            _settleStart = -1f;
            _blockedTime = 0f;
            Reason = $"turning {TargetDeg:F0}°";
        }

        /// <summary>Interrupted relative turns are not resumed: the start heading is lost.</summary>
        public override void OnResume(BlackBoard bb)
        {
            if (_absolute) OnEnter(bb);
            else Fail("interrupted");
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            float turned = bb.Odometry.TotalTurn - _startTurn;
            float rem = _angle - turned;

            if (_settleStart < 0f)
            {
                if (Mathf.Abs(rem) < c.spinTolerance * Mathf.Deg2Rad)
                {
                    _settleStart = bb.Time;
                    return MotorRequest.Stop;
                }
                if (Elapsed(bb) > c.motionTimeout)
                    return Fail($"timed out after {turned * Mathf.Rad2Deg:F0}° of {TargetDeg:F0}°");
                // Total time the veto (stall, E-STOP...) has held the turn back.
                // So does slipping in place against something.
                if (bb.Odometry.Slipping || (bb.Telemetry.Requested.Angular != 0f && Mathf.Abs(bb.Telemetry.Applied.Angular) < 1e-4f)) _blockedTime += dt;
                if (_blockedTime > c.moveBlockedTimeout)
                    return Fail($"blocked after {turned * Mathf.Rad2Deg:F0}° of {TargetDeg:F0}°");

                float w = Mathf.Clamp(c.spinKp * Mathf.Abs(rem), c.spinMinSpeed, c.spinSpeed);
                // Never ask for more than is left in one brain tick, so 10 Hz control doesn't overshoot,
                // but keep at least half the minimum rate so the motors beat their deadband.
                w = Mathf.Max(Mathf.Min(w, Mathf.Abs(rem) / Mathf.Max(dt, 1e-3f)), 0.5f * c.spinMinSpeed);
                return new MotorRequest(0f, Mathf.Sign(rem) * w, _mode);
            }

            if (bb.Time - _settleStart < c.settleTime) return MotorRequest.Stop;
            FinalErrorDeg = (turned - _angle) * Mathf.Rad2Deg;
            return Succeed($"turned {turned * Mathf.Rad2Deg:F1}° of {TargetDeg:F0}° (error {FinalErrorDeg:+0.0;-0.0}°)");
        }
    }
}
