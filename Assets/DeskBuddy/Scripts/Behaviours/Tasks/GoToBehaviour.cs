using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Go to a point on the robot's own map: plan with A*, follow with pure pursuit, and replan
    /// when the map shows the path blocked (new sonar echoes, a bump, an edge), when progress
    /// stalls, or after SafetyRecover has had to step in. Optionally turn to a final heading.
    /// </summary>
    public class GoToBehaviour : BehaviourBase
    {
        readonly Vector2 _target;
        readonly float? _finalHeading;
        readonly float _speed;
        readonly DriveMode _mode;
        readonly PathFollower _follower = new PathFollower();
        bool _needPlan, _turning;
        int _replans;
        string _replanWhy;

        /// <summary>Create a trip.</summary>
        /// <param name="target">Goal in the map frame (m).</param>
        /// <param name="finalHeading">Heading to face on arrival (rad), or null.</param>
        /// <param name="speed">Cruise speed (m/s).</param>
        /// <param name="name">Name for the log.</param>
        /// <param name="mode">Drive mode.</param>
        public GoToBehaviour(Vector2 target, float? finalHeading, float speed, string name = "GoTo",
            DriveMode mode = DriveMode.Normal) : base(name)
        {
            _target = target;
            _finalHeading = finalHeading;
            _speed = speed;
            _mode = mode;
        }

        /// <summary>The goal.</summary>
        public Vector2 Target => _target;

        /// <summary>Times the path was replanned.</summary>
        public int Replans => _replans;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _replans = 0;
            _turning = false;
            _needPlan = true;
            _replanWhy = null;
        }

        /// <inheritdoc/>
        public override void OnResume(BlackBoard bb)
        {
            // Something (usually SafetyRecover) moved the robot: plan again from where it is now.
            if (_turning) { StartChild(SpinBehaviour.ToHeading(_finalHeading.GetValueOrDefault()), bb); return; }
            RequestReplan("resumed after an interruption");
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            base.OnExit(bb);
            bb.CurrentPath = null;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var nav = bb.Config.nav;
            if (_turning)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) return r;
                return Child.Status == BehaviourStatus.Succeeded ? Arrive() : Fail("final turn failed: " + Child.Reason);
            }
            if (Elapsed(bb) > bb.Config.behaviour.gotoTimeout) return Fail("took too long");
            if (bb.Planner == null) return Fail("no map");

            if (_needPlan && !Plan(bb))
                return Fail(_replans > bb.Config.nav.maxReplans
                    ? $"gave up after {bb.Config.nav.maxReplans} replans"
                    : $"no path to ({_target.x:F2}, {_target.y:F2}): {bb.Planner.LastResult}");

            if (_follower.Arrived(bb.Pose, nav))
            {
                bb.CurrentPath = null;
                if (_finalHeading == null) return Arrive();
                _turning = true;
                StartChild(SpinBehaviour.ToHeading(_finalHeading.Value), bb);
                return MotorRequest.Stop;
            }
            if (_follower.BlockedAhead(bb.Costs, nav.replanLookahead, out var where, nav.robotRadius + nav.edgeMargin))
            {
                RequestReplan($"path blocked at ({where.x:F2}, {where.y:F2})");
                return MotorRequest.Stop;
            }
            if (_follower.Stuck(bb.Time, nav))
            {
                RequestReplan("no progress");
                return MotorRequest.Stop;
            }
            Reason = $"following a {_follower.Length:F2} m path to ({_target.x:F2}, {_target.y:F2})";
            return _follower.Tick(bb.Pose, _speed, nav, dt, bb.Time, _mode);
        }

        void RequestReplan(string why)
        {
            _needPlan = true;
            _replanWhy = why;
        }

        bool Plan(BlackBoard bb)
        {
            _needPlan = false;
            if (_replanWhy != null && ++_replans > bb.Config.nav.maxReplans) return false;
            var path = bb.Planner.Plan(bb.Pose.Position, _target);
            if (path == null) return false;
            _follower.SetPath(bb.Pose.Position, path, bb.Time);
            bb.CurrentPath = _follower.Points;
            EventBus.Publish(RobotEventType.Navigation, _replanWhy == null ? "PATH" : "REPLAN",
                $"{Name}: {_follower.Length:F2} m, {path.Count} waypoints" + (_replanWhy == null ? "" : $" ({_replanWhy})"));
            _replanWhy = null;
            return true;
        }

        MotorRequest Arrive() => Succeed($"arrived at ({_target.x:F2}, {_target.y:F2})");
    }
}
