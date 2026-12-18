using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Motion;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>Docking v2 states (spec 8.6).</summary>
    public enum DockV2State { Search, Acquire, Align, Approach, Final, Backoff, Contact }

    /// <summary>
    /// D3 docking with the AprilTag on the dock's back wall: SEARCH (head sweeps ±90°, then the body turns) →
    /// ACQUIRE (a few sightings; the localiser fuses each into the pose) → ALIGN (point 0.18 m out on the dock axis,
    /// face the dock) → APPROACH (0.06 m/s, head tilted down, steering out the lateral offset as tag fixes arrive) →
    /// FINAL (tag too close to see: odometry + heading hold, 0.03 m/s) → CONTACT (pogo pins). Each state has a
    /// timeout; a miss backs off 0.08 m and retries (≤ 3). Uses only the robot's estimate and its own sightings.
    /// </summary>
    public partial class DockV2Behaviour : BehaviourBase
    {
        const float StaleSightingS = 0.3f;   // a sighting this much older than the dock command still counts

        readonly MotionConfigD3.DockSection _c;
        DockV2State _state;
        float _stateStart, _sweepPhase;
        int _sightings, _turns, _retries;
        float _lastSighting = float.NegativeInfinity;
        bool _turning, _travelling;
        int _viewpointTrips;
        const int MaxViewpointTrips = 3;   // a trip a safety stop interrupted is tried again
        bool CanTryViewpoint => _viewpointTrips < MaxViewpointTrips;

        /// <summary>Create the behaviour.</summary>
        public DockV2Behaviour(MotionConfigD3 cfg) : base("DockV2") =>
            _c = (cfg != null ? cfg : ScriptableObject.CreateInstance<MotionConfigD3>()).dock;

        /// <summary>Current state.</summary>
        public DockV2State State => _state;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _retries = _turns = 0;
            _travelling = false;
            _viewpointTrips = 0;
            // Only sightings from now on count: an old one (from before a teleport or a long drive) has a stale bearing.
            _lastSighting = bb.Time - StaleSightingS;
            // A recent tag fix: the pose is good enough to go straight to the align point.
            Go(bb, bb.Time - bb.LastFixTime < 2f ? DockV2State.Align : DockV2State.Search);
            if (_state == DockV2State.Search && TagHardToSee(bb)) GoToViewpoint(bb);
        }

        /// <summary>
        /// After a safety recovery: carry on with the same retry count and viewpoint flag (a full restart reset them, so a
        /// trial could loop through recoveries until the test timed out), from Align if a tag fix is fresh, else Search.
        /// </summary>
        public override void OnResume(BlackBoard bb)
        {
            bool wasTravelling = _travelling;
            ResumeHere(bb);
            StopChild(bb);
            _turning = _travelling = false;
            Go(bb, bb.Time - bb.LastFixTime < 2f ? DockV2State.Align : DockV2State.Search);
            if (_state == DockV2State.Search && CanTryViewpoint && (wasTravelling || TagHardToSee(bb))) GoToViewpoint(bb);
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            base.OnExit(bb);
            bb.LookRequest?.Invoke(0f, 0f);
        }

        void Go(BlackBoard bb, DockV2State s)
        {
            _state = s;
            _stateStart = bb.Time;
            _sightings = 0;
            _sweepPhase = 0f;
            EventBus.Publish(RobotEventType.Dock, "DOCKV2_" + s.ToString().ToUpperInvariant(), $"Docking: {s}");
        }

        float InState(BlackBoard bb) => bb.Time - _stateStart;

        bool FreshSighting(BlackBoard bb)
        {
            var m = bb.LastMarker;
            if (!m.HasValue || m.Value.Time <= _lastSighting) return false;
            _lastSighting = m.Value.Time;
            return true;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (bb.OnDock) return Contact(bb);
            bool seen = FreshSighting(bb);
            if (seen) _sightings++;
            switch (_state)
            {
                case DockV2State.Search: return Search(bb, dt, seen);
                case DockV2State.Acquire: return Acquire(bb);
                case DockV2State.Align: return Align(bb, dt);
                case DockV2State.Approach: return Approach(bb);
                case DockV2State.Final: return Final(bb);
                case DockV2State.Backoff: return Backoff(bb, dt);
            }
            return MotorRequest.Stop;
        }

        MotorRequest Search(BlackBoard bb, float dt, bool seen)
        {
            // A glimpse on the way to the viewpoint, from where (by the robot's estimate) the tag is hard to read, still
            // fixes the pose but doesn't end the trip: stopping there looped Acquire → timeout → Search.
            if (seen && !(_travelling && TagHardToSee(bb)))
            {
                StopChild(bb); _turning = _travelling = false; Go(bb, DockV2State.Acquire); return MotorRequest.Stop;
            }
            if (_travelling)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) { Reason = "driving to the dock viewpoint"; return r; }
                // Arrived (or the trip gave up): search afresh from here.
                if (Child != null && Child.Status == BehaviourStatus.Failed)
                    EventBus.Publish(RobotEventType.Dock, "DOCKV2_VIEWPOINT_FAILED", $"Docking: viewpoint trip failed: {Child.Reason}");
                _travelling = false;
                _turns = 0;
                Go(bb, DockV2State.Search);
                return MotorRequest.Stop;
            }
            if (InState(bb) > _c.stateTimeouts.x)
            {
                if (CanTryViewpoint) { GoToViewpoint(bb); return MotorRequest.Stop; }
                return FailDock("no dock tag found");
            }
            if (_turning)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) { Reason = "turning to search"; return r; }
                _turning = false;
                _sweepPhase = 0f;
            }
            // One sweep: 0 → +sweep → −sweep → 0, at sweepDps.
            float period = 4f * _c.sweepDeg / Mathf.Max(1f, _c.sweepDps);
            _sweepPhase += dt / period;
            if (_sweepPhase >= 1f)
            {
                if (++_turns > _c.searchTurns)
                {
                    if (CanTryViewpoint) { GoToViewpoint(bb); return MotorRequest.Stop; }
                    return FailDock("no dock tag in any direction");
                }
                bb.LookRequest?.Invoke(0f, -5f);
                StartChild(SpinBehaviour.By(_c.searchTurnDeg, "SearchTurn", DriveMode.Careful), bb);
                _turning = true;
                return MotorRequest.Stop;
            }
            // Triangle wave at a constant sweepDps: a sine with the same period peaked at 1.6× that, past the camera's
            // motion-blur limit, so the tag was only seen near the ends of the sweep.
            float tri = _sweepPhase < 0.25f ? 4f * _sweepPhase : _sweepPhase < 0.75f ? 2f - 4f * _sweepPhase : 4f * _sweepPhase - 4f;
            bb.LookRequest?.Invoke(_c.sweepDeg * tri, -5f);
            Reason = $"looking for the dock tag (sweep {_turns + 1})";
            return MotorRequest.Stop;
        }

        MotorRequest Acquire(BlackBoard bb)
        {
            // Keep the head on the tag: the sweep found it off to one side, and snapping the head back to centre lost
            // it again (Search → Acquire → timeout → Search, seen in the final test pass). The bearing is relative to
            // the body (the detector adds the robot's own pan command), + = right like the pan.
            float pan = bb.LastMarker.HasValue ? Mathf.Clamp(bb.LastMarker.Value.Bearing * Mathf.Rad2Deg, -_c.sweepDeg, _c.sweepDeg) : 0f;
            bb.LookRequest?.Invoke(pan, -5f);
            if (_sightings >= _c.acquireSightings) { Go(bb, DockV2State.Align); return MotorRequest.Stop; }
            if (InState(bb) > _c.stateTimeouts.y)
            {
                Go(bb, bb.Time - bb.LastFixTime < 3f ? DockV2State.Align : DockV2State.Search);
                if (_state == DockV2State.Search && CanTryViewpoint) GoToViewpoint(bb);
                return MotorRequest.Stop;
            }
            Reason = $"tag seen {_sightings}/{_c.acquireSightings}";
            return MotorRequest.Stop;
        }

        const float AlignPlanDistance = 0.08f;   // beyond this from the align point, plan a path (m)

        Vector2 AlignPoint(BlackBoard bb) => bb.DockPose.Position - bb.DockPose.Forward * _c.alignDistance;

        MotorRequest Align(BlackBoard bb, float dt)
        {
            bb.LookRequest?.Invoke(0f, -5f);
            if (InState(bb) > _c.stateTimeouts.z) { StopChild(bb); _travelling = false; return Retry(bb, "could not reach the align point"); }
            var nav = bb.Config.nav;
            var pose = bb.Pose;
            var target = AlignPoint(bb);
            // Far from it: a planned path (map clearance) gets there around things; straight steering sat blocked by
            // a mouse in front for the whole trial. Close to it: fine steering for the precision the approach needs.
            if (!_travelling && Vector2.Distance(pose.Position, target) > AlignPlanDistance)
            {
                _travelling = true;
                StartChild(new GoToBehaviour(target, bb.DockPose.Heading, bb.Config.robot.speedCareful, "DockAlign", DriveMode.Careful), bb);
            }
            if (_travelling)
            {
                var r = TickChild(bb, dt);
                if (ChildRunning) { Reason = "planned path to the align point"; return r; }
                _travelling = false;
                if (Vector2.Distance(bb.Pose.Position, target) > AlignPlanDistance) return Retry(bb, "no way to the align point");
            }
            if (Vector2.Distance(pose.Position, target) > _c.alignTolerance)
            {
                Reason = $"to the align point ({Vector2.Distance(pose.Position, target) * 100f:F0} cm)";
                return PointController.Steer(pose, target, bb.Config.robot.speedCareful, nav, DriveMode.Careful);
            }
            float err = Pose2D.WrapAngle(bb.DockPose.Heading - pose.Heading);
            if (Mathf.Abs(err) * Mathf.Rad2Deg > _c.alignHeadingDeg)
            {
                Reason = "facing the dock";
                return new MotorRequest(0f, PointController.TurnToward(pose.Heading, bb.DockPose.Heading, nav.headingKp, 0.3f, nav.maxTurnRate), DriveMode.Careful);
            }
            Go(bb, DockV2State.Approach);
            return MotorRequest.Stop;
        }

        /// <summary>Steering that holds the dock axis: heading toward a point ahead on the axis.</summary>
        float AxisTurn(BlackBoard bb, out float remaining)
        {
            var pose = bb.Pose;
            var dock = bb.DockPose;
            Vector2 to = dock.Position - pose.Position;
            remaining = Vector2.Dot(to, dock.Forward);
            float lateral = to.x * Mathf.Cos(dock.Heading) - to.y * Mathf.Sin(dock.Heading);
            float target = dock.Heading + Mathf.Atan2(lateral * _c.lateralGain * 0.05f, Mathf.Max(remaining, 0.06f));
            var nav = bb.Config.nav;
            return Mathf.Clamp(nav.headingKp * Pose2D.WrapAngle(target - pose.Heading), -nav.maxTurnRate, nav.maxTurnRate);
        }

        MotorRequest Approach(BlackBoard bb)
        {
            bb.LookRequest?.Invoke(0f, _c.approachTiltDeg);
            if (InState(bb) > _c.stateTimeouts.w) return Retry(bb, "approach took too long");
            float w = AxisTurn(bb, out float remaining);
            bool tagLost = bb.Time - _lastSighting > 1f;
            if (remaining < _c.finalDistance || tagLost && remaining < 0.15f) { Go(bb, DockV2State.Final); return MotorRequest.Stop; }
            if (!tagLost && bb.LastMarker.HasValue) w += _c.bearingGain * 0.1f * bb.LastMarker.Value.Bearing;
            Reason = $"approach, {remaining * 100f:F0} cm to go";
            return new MotorRequest(_c.approachSpeed, w, DriveMode.Careful);
        }

        MotorRequest Final(BlackBoard bb)
        {
            bb.LookRequest?.Invoke(0f, _c.approachTiltDeg);
            bool stalled = (bb.Telemetry.Safety & SafetyFlags.Stalled) != 0;
            float w = AxisTurn(bb, out float remaining);
            if (InState(bb) > _c.finalTimeoutS || stalled || remaining < -0.04f)
                return Retry(bb, stalled ? "stalled on the ramp" : "no contact");
            Reason = $"final, {remaining * 100f:F0} cm to go";
            return new MotorRequest(_c.finalSpeed, w * 0.5f, DriveMode.DockFinal);
        }

        MotorRequest Retry(BlackBoard bb, string why)
        {
            if (++_retries > _c.retries) return FailDock($"{why} after {_c.retries} retries");
            EventBus.Publish(RobotEventType.Dock, "DOCKV2_BACKOFF", $"{why}: backing off (retry {_retries})");
            StartChild(new MoveExactBehaviour(-_c.backoff, DriveMode.Careful, "DockBackoff"), bb);
            Go(bb, DockV2State.Backoff);
            return MotorRequest.Stop;
        }

        MotorRequest Backoff(BlackBoard bb, float dt)
        {
            var r = TickChild(bb, dt);
            if (ChildRunning) { Reason = "backing off"; return r; }
            Go(bb, DockV2State.Align);
            return MotorRequest.Stop;
        }

        MotorRequest Contact(BlackBoard bb)
        {
            _state = DockV2State.Contact;
            // Ground truth for the metrics only (Oracle): how far off the docked pose really is.
            var oracle = SimulationOracle.Instance;
            if (oracle != null)
            {
                var t = oracle.TruePose;
                var d = bb.DockPose;
                Vector2 off = t.Position - d.Position;
                float lateral = off.x * Mathf.Cos(d.Heading) - off.y * Mathf.Sin(d.Heading);
                float yaw = Pose2D.WrapAngle(t.Heading - d.Heading) * Mathf.Rad2Deg;
                EventBus.Publish(RobotEventType.Test, "DOCKV2_ERROR", $"lateral {lateral * 1000f:F1} mm, yaw {yaw:F1}° (retries {_retries})");
            }
            // Same events as the D2 dock behaviour: tests, the expression chirp and the memory stats listen for them.
            EventBus.Publish(RobotEventType.Dock, "DOCKED", $"Docked after {Elapsed(bb):F1} s, {_retries} retries");
            return Succeed("docked");
        }

        MotorRequest FailDock(string why)
        {
            EventBus.Publish(RobotEventType.Dock, "DOCK_FAILED", why);
            return Fail(why);
        }
    }
}
