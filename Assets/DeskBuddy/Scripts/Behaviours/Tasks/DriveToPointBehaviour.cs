using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Drive straight to a point on the pose estimate (no planning), then optionally turn to a
    /// final heading. Obstacles are left to the safety layer: the veto stops the robot and
    /// SafetyRecover turns it away, after which this restarts from wherever the robot is.
    /// </summary>
    public class DriveToPointBehaviour : BehaviourBase
    {
        readonly Vector2 _target;
        readonly float _tolerance;
        readonly float _speed;
        readonly float? _finalHeading;
        readonly DriveMode _mode;
        bool _turning;

        /// <summary>Create a trip.</summary>
        /// <param name="target">Goal in the map frame (m).</param>
        /// <param name="tolerance">Arrival radius (m).</param>
        /// <param name="speed">Cruise speed (m/s).</param>
        /// <param name="finalHeading">Heading to face on arrival (rad), or null.</param>
        /// <param name="name">Name for the log.</param>
        /// <param name="mode">Drive mode.</param>
        public DriveToPointBehaviour(Vector2 target, float tolerance, float speed, float? finalHeading = null,
            string name = "DriveTo", DriveMode mode = DriveMode.Normal) : base(name)
        {
            _target = target;
            _tolerance = tolerance;
            _speed = speed;
            _finalHeading = finalHeading;
            _mode = mode;
        }

        /// <summary>The goal.</summary>
        public Vector2 Target => _target;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _turning = false;
            Reason = $"driving to ({_target.x:F2}, {_target.y:F2})";
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            if (_turning)
            {
                var r = TickChild(bb, dt);
                if (Child.Status == BehaviourStatus.Running) return r;
                return Child.Status == BehaviourStatus.Succeeded
                    ? Succeed($"arrived at ({_target.x:F2}, {_target.y:F2})")
                    : Fail("final turn failed: " + Child.Reason);
            }
            if (Elapsed(bb) > bb.Config.behaviour.gotoTimeout) return Fail("took too long");

            float dist = Vector2.Distance(bb.Pose.Position, _target);
            if (dist < _tolerance)
            {
                if (_finalHeading == null) return Succeed($"arrived at ({_target.x:F2}, {_target.y:F2})");
                _turning = true;
                StartChild(SpinBehaviour.ToHeading(_finalHeading.Value), bb);
                return MotorRequest.Stop;
            }
            return PointController.Steer(bb.Pose, _target, _speed, bb.Config.nav, _mode);
        }
    }
}
