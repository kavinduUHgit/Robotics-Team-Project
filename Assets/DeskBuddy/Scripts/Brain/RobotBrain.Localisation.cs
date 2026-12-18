using DeskBuddy.Core;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Brain part: keeping the pose estimate honest. Odometry drifts (and jumps when the wheels slip
    /// against something), so its uncertainty is tracked, and every sighting of the dock's marker
    /// pulls the estimate back towards the truth (<see cref="MarkerLocaliser"/>).
    /// </summary>
    public partial class RobotBrain
    {
        // A sighting older than this (s) is too stale to fuse; also how much pose history is kept.
        const float MaxSightingAge = 0.5f;

        // Odometry poses of the last MaxSightingAge seconds (time, pose): a camera frame is fused
        // against the pose the robot had when the frame was taken, not the pose a tick or two later.
        readonly System.Collections.Generic.List<(float time, Pose2D pose)> _poseHistory =
            new System.Collections.Generic.List<(float, Pose2D)>();

        MarkerLocaliser _localiser;
        float _lastLocaliserDistance;
        bool _wasStalledForLocaliser;

        /// <summary>The pose-correction filter (for the HUD and tests).</summary>
        public MarkerLocaliser Localiser => _localiser;

        void InitLocalisation()
        {
            _localiser = new MarkerLocaliser(Cfg.nav, Cfg.robot.cameraForward);
            _lastLocaliserDistance = Odometry.TotalDistance;
        }

        void UpdateLocalisation(BlackBoard bb)
        {
            _localiser.HasGyro = !float.IsNaN(bb.Telemetry.GyroHeading);
            _localiser.Elapsed(bb.Dt);
            _localiser.Moved(Odometry.TotalDistance - _lastLocaliserDistance);
            _lastLocaliserDistance = Odometry.TotalDistance;
            bool stalled = ((bb.RecentFlags | bb.Telemetry.Safety) & SafetyFlags.Stalled) != 0;
            if (stalled && !_wasStalledForLocaliser) _localiser.Stalled();
            _wasStalledForLocaliser = stalled;

            _poseHistory.Add((bb.Time, Odometry.Pose));
            while (_poseHistory.Count > 1 && bb.Time - _poseHistory[0].time > MaxSightingAge) _poseHistory.RemoveAt(0);

            var s = bb.PendingMarker;
            bb.PendingMarker = null;
            if (s.HasValue) bb.LastMarker = s;
            if (s.HasValue && !bb.OnDock && bb.Time - s.Value.Time <= MaxSightingAge && _localiser.Knows(s.Value.Id))
            {
                var before = Odometry.Pose;
                var then = PoseAt(s.Value.Time);
                var fixedThen = _localiser.Fuse(then, s.Value, bb.DockPose);
                var after = CarryForward(fixedThen, then, before);
                Odometry.SetPose(after);
                RebaseHistory(then, fixedThen);
                bb.LastFixTime = bb.Time;
                bb.LastFixRange = s.Value.Range;
                float moved = Vector2.Distance(before.Position, after.Position);
                if (moved >= Cfg.nav.relocaliseReportDistance)
                    EventBus.Publish(RobotEventType.Navigation, "RELOCALISED",
                        $"Saw the dock marker {s.Value.Range * 100f:F0} cm away: pose corrected by {moved * 1000f:F0} mm / " +
                        $"{Pose2D.WrapAngle(after.Heading - before.Heading) * Mathf.Rad2Deg:F1}°");
            }
            bb.PoseSigma = _localiser.PositionSigma;
        }

        /// <summary>The odometry pose at sim time <paramref name="t"/> (the latest one not after it).</summary>
        Pose2D PoseAt(float t)
        {
            var best = _poseHistory.Count > 0 ? _poseHistory[0].pose : Odometry.Pose;
            foreach (var h in _poseHistory)
            {
                if (h.time > t) break;
                best = h.pose;
            }
            return best;
        }

        /// <summary>
        /// The motion from <paramref name="then"/> to <paramref name="now"/> (as odometry measured it, in the
        /// robot's own frame), replayed from the corrected <paramref name="fixedThen"/>.
        /// </summary>
        static Pose2D CarryForward(Pose2D fixedThen, Pose2D then, Pose2D now)
        {
            var d = now.Position - then.Position;
            var rightThen = new Vector2(Mathf.Cos(then.Heading), -Mathf.Sin(then.Heading));
            float ahead = Vector2.Dot(d, then.Forward), right = Vector2.Dot(d, rightThen);
            var rightFixed = new Vector2(Mathf.Cos(fixedThen.Heading), -Mathf.Sin(fixedThen.Heading));
            var p = fixedThen.Position + fixedThen.Forward * ahead + rightFixed * right;
            return new Pose2D(p.x, p.y, Pose2D.WrapAngle(fixedThen.Heading + Pose2D.WrapAngle(now.Heading - then.Heading)));
        }

        /// <summary>Shift the kept history by the same correction, so the next sighting starts from it.</summary>
        void RebaseHistory(Pose2D then, Pose2D fixedThen)
        {
            for (int i = 0; i < _poseHistory.Count; i++)
                _poseHistory[i] = (_poseHistory[i].time, CarryForward(fixedThen, then, _poseHistory[i].pose));
        }
    }
}
