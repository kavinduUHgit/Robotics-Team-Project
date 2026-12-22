using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Reverse off the dock (the robot faces the dock wall). A scripted move over known ground,
    /// like a robot vacuum leaving its base: a snag on the way (the front skid catching in the
    /// crease where the ramp meets the base plate) is expected, so it is handled here, not by
    /// the general recovery, which would back off, turn and mark an obstacle at the dock. On a
    /// stall: roll forward a centimetre and reverse again at full drive power, a few times.
    /// </summary>
    public class UndockBehaviour : BehaviourBase
    {
        float _startDist;
        int _attempt;
        bool _nudging, _wasStalled;

        readonly float _distance;   // m to back off; NaN = the configured undock distance

        /// <summary>Create the behaviour (<paramref name="distance"/>: only this far, when it is already part of the way out).</summary>
        public UndockBehaviour(float distance = float.NaN) : base("Undock") => _distance = distance;

        /// <summary>
        /// How far the robot still has to back off before it may turn or drive elsewhere (m), 0 = clear of the dock.
        /// The charge contacts open after the first centimetre, so "not charging" isn't "off the dock": a command given
        /// in the middle of undocking used to skip the rest of it and wedge the robot between the rails.
        /// </summary>
        public static float DistanceLeft(BlackBoard bb)
        {
            float full = bb.Config.behaviour.undockDistance;
            if (bb.OnDock) return full;
            var toDock = bb.DockPose.Position - bb.Pose.Position;
            var fwd = bb.DockPose.Forward;
            float ahead = Vector2.Dot(toDock, fwd), side = Mathf.Abs(toDock.x * fwd.y - toDock.y * fwd.x);
            float turned = Mathf.Abs(Pose2D.WrapAngle(bb.Pose.Heading - bb.DockPose.Heading)) * Mathf.Rad2Deg;
            bool between = side < bb.Config.nav.dockLaneHalfWidth && turned < bb.Config.nav.dockLaneMaxTurnDeg;
            return between && ahead > -bb.Config.nav.dockLaneHalfWidth && ahead < full - bb.Config.nav.goalTolerance
                ? full - Mathf.Max(0f, ahead) : 0f;
        }

        float Distance(BlackBoard bb) => float.IsNaN(_distance) ? bb.Config.behaviour.undockDistance : _distance;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _startDist = bb.Odometry.SignedDistance;
            _attempt = 0;
            _wasStalled = false;
            bb.SuppressSafetyRecover = true;
            Reverse(bb);
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            base.OnExit(bb);
            bb.SuppressSafetyRecover = false;
        }

        /// <summary>Interrupted (E-STOP, a human driving): the start point is lost, as for MoveExact.</summary>
        public override void OnResume(BlackBoard bb) => Fail("interrupted");

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            float moved = _startDist - bb.Odometry.SignedDistance;   // backwards = positive
            // The firmware holds the stall flag while the motors are held off: act on its rising edge.
            bool stalledNow = (bb.Telemetry.Safety & SafetyFlags.Stalled) != 0;
            bool stalled = stalledNow && !_wasStalled;
            _wasStalled = stalledNow;

            if (stalled && !_nudging)
            {
                if (_attempt >= c.undockAttempts) return Fail($"stuck {moved * 100f:F0} cm off the dock after {_attempt} tries");
                StopChild(bb);
                StartChild(new MoveExactBehaviour(c.undockNudge, DriveMode.Normal, "UndockNudge"), bb);
                _nudging = true;
                Reason = $"snagged {moved * 100f:F0} cm out: rolling forward to free it (try {_attempt + 1})";
                return MotorRequest.Stop;
            }

            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            if (_nudging) { Reverse(bb); return MotorRequest.Stop; }
            if (Child.Status == BehaviourStatus.Succeeded || moved >= Distance(bb) - c.moveTolerance)
                return Succeed($"off the dock ({moved * 100f:F0} cm)");
            if (_attempt >= c.undockAttempts) return Fail($"couldn't get off the dock: {Child.Reason}");
            Reverse(bb);
            return MotorRequest.Stop;
        }

        // Reverse whatever is left; the first try gently, retries at full drive power.
        void Reverse(BlackBoard bb)
        {
            var c = bb.Config.behaviour;
            float moved = _startDist - bb.Odometry.SignedDistance;
            float left = Mathf.Max(c.moveTolerance * 2f, Distance(bb) - moved);
            _nudging = false;
            StartChild(new MoveExactBehaviour(-left, _attempt == 0 ? DriveMode.Careful : DriveMode.Normal, "UndockReverse"), bb);
            _attempt++;
            Reason = $"backing off the dock ({left * 100f:F0} cm to go{(_attempt > 1 ? $", try {_attempt}" : "")})";
        }
    }
}
