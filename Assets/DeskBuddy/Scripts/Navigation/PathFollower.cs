using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Pure pursuit along a polyline: aim at the point one look-ahead distance further along the
    /// path than the robot's closest point, with a PID on the heading error. Turns on the spot
    /// when the aim point is far to the side; slows near the goal. Tracks progress so the caller
    /// can replan when the robot stops getting anywhere.
    /// </summary>
    public class PathFollower
    {
        const float ProgressEpsilon = 0.01f;     // m of path progress that counts as "getting somewhere"

        readonly List<Vector2> _pts = new List<Vector2>();
        readonly List<float> _arc = new List<float>();     // arc length at each point
        int _segment;
        float _integral, _lastError, _bestProgress, _lastProgressTime;
        bool _hasLastError;

        /// <summary>The path being followed (start first).</summary>
        public IReadOnlyList<Vector2> Points => _pts;

        /// <summary>Distance along the path to the robot's closest point (m).</summary>
        public float Progress { get; private set; }

        /// <summary>Total path length (m).</summary>
        public float Length => _arc.Count > 0 ? _arc[_arc.Count - 1] : 0f;

        /// <summary>The point being aimed at.</summary>
        public Vector2 AimPoint { get; private set; }

        /// <summary>Goal (last point).</summary>
        public Vector2 Goal => _pts.Count > 0 ? _pts[_pts.Count - 1] : Vector2.zero;

        /// <summary>Start following a new path from <paramref name="start"/> through <paramref name="waypoints"/>.</summary>
        public void SetPath(Vector2 start, IList<Vector2> waypoints, float time)
        {
            _pts.Clear();
            _arc.Clear();
            _pts.Add(start);
            _arc.Add(0f);
            foreach (var p in waypoints)
            {
                _arc.Add(_arc[_arc.Count - 1] + Vector2.Distance(_pts[_pts.Count - 1], p));
                _pts.Add(p);
            }
            _segment = 0;
            _integral = 0f;
            _hasLastError = false;
            Progress = _bestProgress = 0f;
            _lastProgressTime = time;
        }

        /// <summary>True when the robot is within the goal tolerance.</summary>
        public bool Arrived(Pose2D pose, NavConfig nav) => _pts.Count > 0 && Vector2.Distance(pose.Position, Goal) < nav.goalTolerance;

        /// <summary>True if path progress hasn't improved for <see cref="NavConfig.replanAfterStuck"/>.</summary>
        public bool Stuck(float time, NavConfig nav) => time - _lastProgressTime > nav.replanAfterStuck;

        /// <summary>Motor request for this tick.</summary>
        public MotorRequest Tick(Pose2D pose, float maxSpeed, NavConfig nav, float dt, float time, DriveMode mode)
        {
            if (_pts.Count < 2) return MotorRequest.Stop;
            UpdateProgress(pose.Position);
            if (Progress > _bestProgress + ProgressEpsilon) { _bestProgress = Progress; _lastProgressTime = time; }

            float remaining = Length - Progress;
            AimPoint = remaining <= nav.lookahead ? Goal : PointAt(Progress + nav.lookahead);
            float err = pose.RelativeBearingTo(AimPoint);
            float deriv = _hasLastError && dt > 0f ? Pose2D.WrapAngle(err - _lastError) / dt : 0f;
            _lastError = err;
            _hasLastError = true;
            _integral = Mathf.Clamp(_integral + err * dt, -1f, 1f);
            float w = Mathf.Clamp(nav.headingKp * err + nav.headingKi * _integral + nav.headingKd * deriv,
                -nav.maxTurnRate, nav.maxTurnRate);
            if (Mathf.Abs(err) * Mathf.Rad2Deg > nav.turnInPlaceAngle) return new MotorRequest(0f, w, mode);

            float distGoal = Vector2.Distance(pose.Position, Goal);
            float speed = Mathf.Min(maxSpeed, nav.minDriveSpeed + distGoal * nav.approachSlowGain) * Mathf.Cos(err);
            return new MotorRequest(Mathf.Max(0f, speed), w, mode);
        }

        /// <summary>The first path point (after the robot) whose cell is blocked, if any, within <paramref name="ahead"/> metres.</summary>
        public bool BlockedAhead(CostMap map, float ahead, out Vector2 where, float skip = 0f)
        {
            // Cells within `skip` of the robot are ignored: if it is standing inside an inflated
            // zone (it just bumped into something), the planner's escape step crosses them on purpose.
            float from = Progress + Mathf.Max(skip, map.Grid.CellSize);
            for (float s = from; s <= Mathf.Min(Length, Progress + ahead); s += map.Grid.CellSize)
            {
                var p = PointAt(s);
                if (map.IsBlocked(p)) { where = p; return true; }
            }
            where = default;
            return false;
        }

        void UpdateProgress(Vector2 p)
        {
            // Closest point, searching forward from the current segment (and one back) so the robot
            // can't jump to a later part of a path that loops back near itself.
            float best = float.MaxValue;
            int bestSeg = _segment;
            float bestS = Progress;
            for (int i = Mathf.Max(0, _segment - 1); i < _pts.Count - 1 && i <= _segment + 3; i++)
            {
                Vector2 a = _pts[i], b = _pts[i + 1];
                float len = _arc[i + 1] - _arc[i];
                float t = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (len * len)) : 0f;
                float d = Vector2.Distance(p, a + (b - a) * t);
                if (d < best) { best = d; bestSeg = i; bestS = _arc[i] + t * len; }
            }
            _segment = bestSeg;
            Progress = Mathf.Max(Progress, bestS);
        }

        Vector2 PointAt(float s)
        {
            s = Mathf.Clamp(s, 0f, Length);
            for (int i = 0; i < _pts.Count - 1; i++)
            {
                if (s > _arc[i + 1]) continue;
                float len = _arc[i + 1] - _arc[i];
                return len > 0f ? Vector2.Lerp(_pts[i], _pts[i + 1], (s - _arc[i]) / len) : _pts[i];
            }
            return Goal;
        }
    }
}
