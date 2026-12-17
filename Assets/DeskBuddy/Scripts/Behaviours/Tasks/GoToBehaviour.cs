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
    /// Each place it got stuck is avoided for the rest of the command (<see cref="CostMap.AddDetour"/>),
    /// so a replan really tries another way, and a trip that stops getting closer gives up (a
    /// progress checker, as in ROS 2 Nav2) so the task above can choose something else.
    /// </summary>
    public class GoToBehaviour : BehaviourBase
    {
        readonly Vector2 _target;
        readonly float? _finalHeading;
        readonly float _speed;
        readonly DriveMode _mode;
        readonly PathFollower _follower = new PathFollower();
        bool _needPlan, _turning, _turnInterrupted;
        int _replans;
        string _replanWhy;
        bool _drove;
        Vector2 _lastDrivePos, _lastDriveFwd;
        float _bestDistance, _bestTime;
        int _strikes;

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
            _turning = _turnInterrupted = false;
            _needPlan = true;
            _replanWhy = null;
            _drove = false;
            _bestDistance = float.PositiveInfinity;
            _bestTime = bb.Time;
            _strikes = 0;
        }

        /// <inheritdoc/>
        public override void OnResume(BlackBoard bb)
        {
            // Something (usually SafetyRecover) moved the robot: plan again from where it is now.
            // During the final turn, though, the robot is already there and something low beside it
            // (an eraser, a mouse) stopped the turn: turning again from the same spot only hits it
            // again, so the turn is best effort and the trip ends here.
            if (_turning) { _turnInterrupted = true; return; }
            MarkStuck(bb, "interrupted");
            RequestReplan("resumed after an interruption");
        }

        // Where the robot was driving when it got stopped: avoid it from now on in this command.
        void MarkStuck(BlackBoard bb, string why)
        {
            if (!_drove) return;
            _drove = false;
            var at = _lastDrivePos + _lastDriveFwd * bb.Config.nav.robotRadius;
            bb.Costs?.AddDetour(at);
            EventBus.Publish(RobotEventType.Navigation, "DETOUR", $"{Name}: {why} at ({at.x:F2}, {at.y:F2}): trying another way");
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
                if (_turnInterrupted) return Succeed($"arrived at ({_target.x:F2}, {_target.y:F2}); " +
                                                     "something beside me stopped the final turn");
                var r = TickChild(bb, dt);
                if (ChildRunning) return r;
                return Child.Status == BehaviourStatus.Succeeded ? Arrive()
                    : Succeed($"arrived at ({_target.x:F2}, {_target.y:F2}); final turn incomplete ({Child.Reason})");
            }
            if (Elapsed(bb) > bb.Config.behaviour.gotoTimeout) return Fail("took too long");
            if (bb.Planner == null) return Fail("no map");

            if (_needPlan && !Plan(bb))
                return Fail(_replans > bb.Config.nav.maxReplans
                    ? $"gave up after {bb.Config.nav.maxReplans} replans"
                    : $"no path to ({_target.x:F2}, {_target.y:F2}): {bb.Planner.LastResult}");

            // Something solid right at the goal (the front spot is just behind the keyboard): the
            // sonar stops the robot short of it, and waiting would only hand over to the hazard
            // recovery, which backs off and drives round, then comes back to the same place. This
            // close, the spot is reached as far as it can be.
            bool sonarHeld = (bb.Telemetry.Safety & SafetyFlags.SonarBlock) != 0;
            bool nearGoal = Vector2.Distance(bb.Pose.Position, _target) <= nav.blockedArrivalDistance;
            if (_follower.Arrived(bb.Pose, nav) || (sonarHeld && nearGoal))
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
                MarkStuck(bb, "no progress");
                RequestReplan("no progress");
                return MotorRequest.Stop;
            }
            float left = Vector2.Distance(bb.Pose.Position, _target);
            if (left < _bestDistance - nav.progressDistance) { _bestDistance = left; _bestTime = bb.Time; }
            else if (bb.Time - _bestTime > nav.progressTimeout)
            {
                if (++_strikes >= nav.progressStrikes)
                    return Fail($"not getting any closer ({left:F2} m to go, {_strikes} × {nav.progressTimeout:0} s)");
                _bestTime = bb.Time;   // one more chance, from a different way
                MarkStuck(bb, "not getting closer");
                RequestReplan("not getting closer");
                return MotorRequest.Stop;
            }
            _drove = true;
            bb.PlannedDriveTime = bb.Time;
            _lastDrivePos = bb.Pose.Position;
            _lastDriveFwd = bb.Pose.Forward;
            Reason = $"following a {_follower.Length:F2} m path to ({_target.x:F2}, {_target.y:F2})";
            return _follower.Tick(bb.Pose, _speed, nav, dt, bb.Time, _mode, bb.Costs);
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
            _follower.NotePlannedCosts(bb.Costs);
            bb.CurrentPath = _follower.Points;
            EventBus.Publish(RobotEventType.Navigation, _replanWhy == null ? "PATH" : "REPLAN",
                $"{Name}: {_follower.Length:F2} m, {path.Count} waypoints" + (_replanWhy == null ? "" : $" ({_replanWhy})"));
            _replanWhy = null;
            return true;
        }

        MotorRequest Arrive() => Succeed($"arrived at ({_target.x:F2}, {_target.y:F2})");
    }
}
