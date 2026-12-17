using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// IR homing onto the dock, using only the IR receiver, contacts, odometry and the remembered
    /// dock position:
    /// SEARCH (rotate, find the strongest beam) → SEEK (no beam: go to the remembered approach
    /// point, else explore) → ALIGN (only L or only R: turn out, cross into the centre band, turn
    /// back) → APPROACH (both codes: drive in, steering on the codes, slow in the near field) →
    /// CONTACT. No contact within the timeout after the near field: back off and retry (max 3).
    /// </summary>
    public partial class DockBehaviour : BehaviourBase
    {
        DockState _state;
        float _stateStart;
        float _lastSignal;
        float _nearSince;
        float _lastStrong = float.NegativeInfinity;
        // decide after facing the beacon: listen for a moment, codes can be missed
        bool _listening;
        int _listenTicks, _heardLeft, _heardRight;
        // align
        int _alignSide, _alignStep;
        float _alignFrom, _alignTarget;
        // approach
        float _approachHeading, _holdHeading;
        readonly sbyte[] _codes = new sbyte[5];   // last few code readings: +1 left only, -1 right only
        int _codeIndex;

        /// <summary>Create the dock behaviour.</summary>
        /// <param name="factory">Builds trips (planned on the map) and explore runs for SEEK and HOME-IN.</param>
        public DockBehaviour(TaskFactory factory) : base("Dock") { _factory = factory; }

        readonly TaskFactory _factory;

        /// <summary>Current state (for the HUD and tests).</summary>
        public DockState State => _state;

        /// <summary>Back-off-and-retry count this run.</summary>
        public int Retries { get; private set; }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            Retries = 0;
            _seekScanned = false;
            _lastSignal = _lastStrong = float.NegativeInfinity;
            _peakStrength = 0f;
            _blind = false;
            if (bb.OnDock) SetState(DockState.Contact, bb);
            // Pose trusted (e.g. resuming after a bump, marker seen moments ago): no need to look round first.
            else if (ShouldPlanTrip(bb)) BeginSeek(bb, $"pose known to ±{bb.PoseSigma * 1000f:F0} mm: planning a route to the approach point");
            else BeginScan(bb, true);
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            bb.LookRequest?.Invoke(0f, 0f);   // head back to level after docking (or giving up)
            base.OnExit(bb);
            bb.SuppressSafetyRecover = false;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            var ir = bb.Telemetry.Ir;
            if (ir.Any) _lastSignal = bb.Time;
            if (ir.Any && ir.Strength >= c.dockNearStrength) _lastStrong = bb.Time;

            // Close to the dock, bumps are rails, flares and the ramp: handle them here with a straight
            // back-off and a retry, instead of SafetyRecover's big random turn right in front of the dock.
            bb.SuppressSafetyRecover = NearDock(bb);
            bool bumped = ((bb.RecentFlags | bb.Telemetry.Safety) & SafetyFlags.Stalled) != 0;
            if (bumped && bb.SuppressSafetyRecover && _state != DockState.Backoff && _state != DockState.Contact
                && _state != DockState.Approach)
                return BeginBackoff(bb, $"bumped near the dock: retry {Retries + 1}");

            if (bb.OnDock && _state != DockState.Contact)
            {
                StopChild(bb);
                SetState(DockState.Contact, bb);
            }
            if (_state != DockState.Contact && Elapsed(bb) > c.dockTimeout)
                return Failed(bb, $"gave up after {c.dockTimeout:F0} s");

            switch (_state)
            {
                case DockState.Search: return TickSearch(bb, dt, ir);
                case DockState.FaceBeacon: return TickFace(bb, dt, ir);
                case DockState.Seek: return TickSeek(bb, dt, ir);
                case DockState.HomeIn: return TickHomeIn(bb, dt, ir);
                case DockState.Align: return TickAlign(bb, dt, ir);
                case DockState.Approach: return _blind ? TickBlind(bb) : TickApproach(bb, ir);
                case DockState.Backoff:
                {
                    var r = TickChild(bb, dt);
                    if (ChildRunning) return r;
                    BeginScan(bb, false);
                    return MotorRequest.Stop;
                }
                case DockState.Contact:
                    if (!bb.OnDock) { BeginScan(bb, false); return MotorRequest.Stop; }
                    if (bb.Time - _stateStart >= c.settleTime)
                    {
                        EventBus.Publish(RobotEventType.Dock, "DOCKED", $"Docked after {Elapsed(bb):F1} s, {Retries} retries");
                        return Succeed($"docked ({Retries} retries)");
                    }
                    return new MotorRequest(0f, 0f, DriveMode.DockFinal);
            }
            return MotorRequest.Stop;
        }

        // ---------------------------------------------------------------- SEARCH

        // ---------------------------------------------------------------- ALIGN

        void BeginAlign(BlackBoard bb, int side)
        {
            _alignSide = side;
            _alignStep = 0;
            StartChild(SpinBehaviour.By(side * bb.Config.behaviour.dockAlignTurnDeg, "TurnOut", DriveMode.Careful), bb);
            SetState(DockState.Align, bb, side > 0 ? "only LEFT code: crossing to the right" : "only RIGHT code: crossing to the left");
        }

        MotorRequest TickAlign(BlackBoard bb, float dt, IrReading ir)
        {
            var c = bb.Config.behaviour;
            bool crossed = _alignSide > 0 ? ir.SeesRight : ir.SeesLeft;
            float driven = bb.Odometry.SignedDistance - _alignFrom;
            switch (_alignStep)
            {
                case 1:
                    // The IR receiver sits ahead of the axle, so turning out already swings it sideways.
                    // If that alone crossed the band we are close: take one small step. Otherwise drive
                    // until the code flips, then one receiver-offset more (the swing back on turning).
                    _alignFrom = bb.Odometry.SignedDistance;
                    // Closer = narrower band, so a smaller step (scaled by 1/sqrt(strength) ~ distance).
                    float scale = Mathf.Sqrt(c.dockAlignMinStrength / Mathf.Max(_peakStrength, c.dockAlignMinStrength));
                    _alignTarget = crossed ? c.dockAlignSmallStep * scale : float.PositiveInfinity;
                    _alignStep = 2;
                    return MotorRequest.Stop;
                case 2:
                {
                    bool lost = bb.Time - _lastSignal > c.dockLostSignalTime;
                    if (float.IsPositiveInfinity(_alignTarget) && crossed)
                        _alignTarget = driven + bb.Config.robot.irReceiverForward;
                    if (driven >= _alignTarget || lost || bb.Time - _stateStart > c.dockAlignTimeout)
                    {
                        _alignStep = 3;
                        StartChild(SpinBehaviour.By(-_alignSide * c.dockAlignTurnDeg, "TurnBack", DriveMode.Careful), bb);
                        return MotorRequest.Stop;
                    }
                    return new MotorRequest(c.dockAlignSpeed, 0f, DriveMode.Careful);
                }
            }
            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            if (_alignStep == 0) { _alignStep = 1; _stateStart = bb.Time; return MotorRequest.Stop; }
            BeginScan(bb, false);     // re-face the beacon precisely
            return MotorRequest.Stop;
        }

        // ---------------------------------------------------------------- APPROACH

        /// <summary>
        /// Steering on the approach. Far out: proportional to which code dominated the last few readings
        /// (single readings miss codes, and bang-bang on them makes the robot weave). Close in: hold a
        /// straight heading, so both tyres meet the ramp together and the guide rails do the rest; a
        /// skewed robot climbs the ramp with one wheel and pivots. Heading comes from short-term odometry.
        /// </summary>
        float ApproachSteer(BlackBoard bb, IrReading ir)
        {
            var c = bb.Config.behaviour;
            float heading = bb.Odometry.Pose.Heading;
            float swing = Pose2D.WrapAngle(heading - _approachHeading);
            float maxSwing = c.dockApproachMaxSwing * Mathf.Deg2Rad;

            if (float.IsNaN(_holdHeading) && ir.Strength >= c.dockHoldHeadingStrength && ir.SeesLeft && ir.SeesRight)
                _holdHeading = _approachHeading + Mathf.Clamp(swing, -c.dockHoldMaxOffset * Mathf.Deg2Rad,
                                                                    c.dockHoldMaxOffset * Mathf.Deg2Rad);
            if (!float.IsNaN(_holdHeading))
                return Mathf.Clamp(-Pose2D.WrapAngle(heading - _holdHeading) * c.dockSteerReturnGain, -c.dockSteer, c.dockSteer);

            _codes[_codeIndex] = (sbyte)(ir.SeesLeft && !ir.SeesRight ? 1 : ir.SeesRight && !ir.SeesLeft ? -1 : 0);
            _codeIndex = (_codeIndex + 1) % _codes.Length;
            float score = 0f;
            foreach (var k in _codes) score += k;
            score /= _codes.Length;                        // +1: left of the axis → steer right
            float w = c.dockSteer * score;

            // Cap the swing from the start heading (which faced the beacon) so we cross the band at a
            // shallow angle instead of driving into a rail sideways; with no side preference, return to it.
            if (w > 0f && swing >= maxSwing || w < 0f && swing <= -maxSwing) w = 0f;
            else if (Mathf.Approximately(score, 0f))
                w = Mathf.Clamp(-swing * c.dockSteerReturnGain, -c.dockSteer, c.dockSteer);
            return w;
        }

        MotorRequest TickApproach(BlackBoard bb, IrReading ir)
        {
            var c = bb.Config.behaviour;
            if (bb.Time - _lastSignal > c.dockLostSignalTime)
            {
                bb.SuppressSafetyRecover = false;
                BeginScan(bb, false);
                return MotorRequest.Stop;
            }
            float w = ApproachSteer(bb, ir);

            // On the approach a bump means a rail or the ramp lip: the dock handles it itself (back off
            // and retry), rather than SafetyRecover's big random turn-away.
            bb.SuppressSafetyRecover = true;
            bool bumped = ((bb.RecentFlags | bb.Telemetry.Safety) & SafetyFlags.Stalled) != 0;
            if (!ir.SeesNear && !bumped) return new MotorRequest(c.dockApproachSpeed, w, DriveMode.Careful);

            // Near field: the dock wall is the target now, so the sonar rule stands down too.
            if (_nearSince < 0f) { _nearSince = bb.Time; Reason = "near field: final approach"; }
            if (bumped || bb.Time - _nearSince > c.dockContactTimeout)
                return BeginBackoff(bb, bumped ? $"bumped on the way in: retry {Retries + 1}"
                                               : $"no contact within {c.dockContactTimeout:F0} s: retry {Retries + 1}");
            return new MotorRequest(bb.Config.robot.speedDockFinal, w, DriveMode.DockFinal);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>True while the beam was strong recently: we are right in front of the dock.</summary>
        bool NearDock(BlackBoard bb) => bb.Time - _lastStrong < bb.Config.behaviour.dockLostSignalTime ||
                                        (_blind && _state == DockState.Approach);

        /// <summary>Back off straight, then scan again; fail after the retry limit (spec: 3).</summary>
        MotorRequest BeginBackoff(BlackBoard bb, string why)
        {
            var c = bb.Config.behaviour;
            StopChild(bb);
            Retries++;
            if (Retries > c.dockMaxRetries)
                return Failed(bb, $"no contact after {c.dockMaxRetries} retries");
            StartChild(new MoveExactBehaviour(-c.dockBackoff, DriveMode.Careful, "DockBackoff"), bb);
            SetState(DockState.Backoff, bb, why);
            return MotorRequest.Stop;
        }

        void SetState(DockState s, BlackBoard bb, string why = null)
        {
            if (s != _state || why != null)
                EventBus.Publish(RobotEventType.Dock, "DOCK_" + s.ToString().ToUpperInvariant(), why ?? s.ToString());
            _state = s;
            _stateStart = bb.Time;
            Reason = s.ToString().ToUpperInvariant() + (why != null ? ": " + why : "");
            if (s == DockState.Approach)
            {
                _nearSince = -1f;
                _approachHeading = bb.Odometry.Pose.Heading;
                _holdHeading = float.NaN;
                System.Array.Clear(_codes, 0, _codes.Length);
            }
        }

        MotorRequest Failed(BlackBoard bb, string why)
        {
            EventBus.Publish(RobotEventType.Dock, "DOCK_FAILED", why);
            return Fail(why);
        }
    }
}
