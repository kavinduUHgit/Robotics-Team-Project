using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Drive straight forward or back by an exact distance, closed loop on encoder distance,
    /// holding the start heading. Fails if the safety veto keeps blocking it.
    /// </summary>
    public class MoveExactBehaviour : BehaviourBase
    {
        const float SpeedFilter = 0.3f;   // EMA weight per tick for the odometry speed

        readonly float _distance;
        readonly DriveMode _mode;
        float _startDist;
        float _startHeading;
        float _settleStart;
        float _blockedTime;
        float _lastMoved, _speed;

        /// <summary>Move by a distance (m, negative = backwards).</summary>
        public MoveExactBehaviour(float metres, DriveMode mode = DriveMode.Normal, string name = "Move") : base(name)
        {
            _distance = metres;
            _mode = mode;
        }

        /// <summary>Distance driven minus distance asked for (m), from odometry. Valid after success.</summary>
        public float FinalError { get; private set; }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _startDist = bb.Odometry.SignedDistance;
            _startHeading = bb.Pose.Heading;
            _settleStart = -1f;
            _blockedTime = 0f;
            _lastMoved = 0f;
            _speed = 0f;
            Reason = $"moving {_distance * 100f:F1} cm";
        }

        /// <summary>Interrupted moves are not resumed (the start point is lost).</summary>
        public override void OnResume(BlackBoard bb) => Fail("interrupted");

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            float moved = bb.Odometry.SignedDistance - _startDist;
            float rem = _distance - moved;
            // Speed from odometry (the robot's own estimate), lightly filtered: the encoders tick in steps.
            if (dt > 0f) _speed = Mathf.Lerp(_speed, (moved - _lastMoved) / dt, SpeedFilter);
            _lastMoved = moved;

            if (_settleStart >= 0f)
            {
                if (bb.Time - _settleStart < c.settleTime) return MotorRequest.Stop;
                FinalError = moved - _distance;
                return Succeed($"moved {moved * 100f:F1} of {_distance * 100f:F1} cm (error {FinalError * 1000f:+0;-0} mm)");
            }
            // Stop early by the distance the drive still rolls after the stop request (only while closing in).
            float lead = Mathf.Sign(rem) == Mathf.Sign(_speed) ? Mathf.Abs(_speed) * c.moveStopLead : 0f;
            if (Mathf.Abs(rem) < c.moveTolerance + lead)
            {
                _settleStart = bb.Time;
                return MotorRequest.Stop;
            }
            if (Elapsed(bb) > c.motionTimeout) return Fail($"timed out after {moved * 100f:F1} cm");

            // Is the veto holding us back (cliff, sonar, stall)? Count the total time: stall holds
            // come and go, so a "continuous" test would never fire.
            bool blocked = bb.Telemetry.Requested.Linear != 0f && Mathf.Abs(bb.Telemetry.Applied.Linear) < 1e-4f;
            if (blocked) _blockedTime += dt;
            if (_blockedTime > c.moveBlockedTimeout) return Fail($"blocked by the safety veto after {moved * 100f:F1} cm");

            float speed = Mathf.Clamp(c.moveKp * Mathf.Abs(rem), c.moveMinSpeed, c.moveSpeed);
            // As with Spin: never ask for more than is left in one tick, but stay above the deadband.
            speed = Mathf.Max(Mathf.Min(speed, Mathf.Abs(rem) / Mathf.Max(dt, 1e-3f)), 0.5f * c.moveMinSpeed);
            float w = c.headingHoldKp * Pose2D.WrapAngle(_startHeading - bb.Pose.Heading);
            return new MotorRequest(Mathf.Sign(rem) * speed, w, _mode);
        }
    }
}
