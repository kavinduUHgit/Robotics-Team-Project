using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Wander with obstacle avoidance: drive forward; when the sonar reads below the avoid
    /// distance, stop and take a quick look ±30° to find the more open side, then turn that way.
    /// Desk edges and low obstacles are handled by the firmware veto plus SafetyRecover.
    /// Runs until stopped, or for a set time if one was given.
    /// </summary>
    public class ExploreBehaviour : BehaviourBase
    {
        enum Phase { Cruise, Ease, LookLeft, SettleLeft, LookRight, SettleRight, Turn }

        readonly float _duration;
        float _runStart = float.NaN;
        Phase _phase;
        Phase _afterEase;
        IBehaviour _nextTurn;
        int _turnsWithoutRoom, _eases;
        float _phaseStart;
        float _leftRange;
        float _nextWander;

        /// <summary>Explore for a time (s), or forever if duration ≤ 0.</summary>
        public ExploreBehaviour(float duration = 0f, string name = "Explore") : base(name)
        {
            _duration = duration;
        }

        /// <summary>
        /// Optional goal picker (Phase 3: prefer unvisited map cells). Returns a heading (rad) to
        /// head for, or null to just keep going straight.
        /// </summary>
        public System.Func<BlackBoard, float?> PickWanderHeading;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            // The run length counts from the first start: a safety recovery that interrupts
            // and resumes it must not restart "explore for 20 seconds".
            if (float.IsNaN(_runStart)) _runStart = bb.Time;
            SetPhase(Phase.Cruise, bb);
            _nextWander = bb.Time + bb.Config.behaviour.exploreGoalTimeout;
            Reason = "exploring";
        }

        void SetPhase(Phase p, BlackBoard bb)
        {
            _phase = p;
            _phaseStart = bb.Time;
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            bb.Exploring = true;
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            if (_duration > 0f && bb.Time - _runStart >= _duration) return Succeed($"explored for {_duration:F0} s");

            switch (_phase)
            {
                case Phase.Cruise:
                {
                    float d = bb.SonarDistance;
                    if (d < c.avoidDistance)
                    {
                        Reason = $"obstacle at {d * 100f:F0} cm: looking for the open side";
                        StartTurn(SpinBehaviour.By(-c.lookAngle, "LookLeft"), Phase.LookLeft, bb);
                        return MotorRequest.Stop;
                    }
                    // Something on the map leaves no room for the whole body just ahead: turn away now rather than
                    // meet it again (the cliff sensors and the ToF would stop us, but a corner outside the ToF's
                    // view would not). If a few turns find no room, drive on carefully: the map may be wrong.
                    bool roomy = RoomAhead(bb);
                    if (roomy) _turnsWithoutRoom = 0;
                    else if (_turnsWithoutRoom < c.exploreMaxTurns && !LeavingTightSpot(bb))
                    {
                        _turnsWithoutRoom++;
                        float? away = PickWanderHeading?.Invoke(bb) ?? FrontierPicker.ClearestHeading(bb.Pose, bb.Costs, bb.Config.nav);
                        Reason = "known edge or obstacle ahead on the map: turning away";
                        StartTurn(away.HasValue ? SpinBehaviour.ToHeading(away.Value, "AvoidMapped")
                                                : SpinBehaviour.By(c.exploreTurnMaxDeg, "AvoidMapped"), Phase.Turn, bb);
                        return MotorRequest.Stop;
                    }
                    // Still no room after turning. Creep on only where the map has nothing solid; else back out and look again.
                    if (!roomy && !bb.Costs.LineSafe(AheadFrom(bb), AheadTo(bb)))
                    {
                        _turnsWithoutRoom = 0;
                        _nextTurn = SpinBehaviour.By((bb.Random.Chance(0.5f) ? 1f : -1f) * c.exploreTurnMaxDeg, "TurnAway");
                        _afterEase = Phase.Turn;
                        Reason = "no room ahead: backing out";
                        StartChild(new MoveExactBehaviour(-c.recoverBackoff, DriveMode.Careful, "BackOut"), bb);
                        SetPhase(Phase.Ease, bb);
                        return MotorRequest.Stop;
                    }
                    if (bb.Time >= _nextWander)
                    {
                        _nextWander = bb.Time + c.exploreGoalTimeout;
                        float? heading = PickWanderHeading?.Invoke(bb);
                        var turn = heading.HasValue
                            ? SpinBehaviour.ToHeading(heading.Value, "Wander")
                            : SpinBehaviour.By(bb.Random.Range(-c.exploreWanderDeg, c.exploreWanderDeg), "Wander");
                        Reason = "wandering";
                        StartTurn(turn, Phase.Turn, bb);
                        return MotorRequest.Stop;
                    }
                    Reason = "exploring";
                    return roomy ? new MotorRequest(c.exploreSpeed, 0f) : new MotorRequest(c.exploreSpeed * 0.5f, 0f, DriveMode.Careful);
                }
                case Phase.LookLeft:
                    return RunTurn(bb, dt, Phase.SettleLeft);
                case Phase.SettleLeft:
                    if (bb.Time - _phaseStart < c.exploreLookSettle) return MotorRequest.Stop;
                    _leftRange = bb.SonarDistance;
                    StartChild(SpinBehaviour.By(2f * c.lookAngle, "LookRight"), bb);
                    SetPhase(Phase.LookRight, bb);
                    return MotorRequest.Stop;
                case Phase.LookRight:
                    return RunTurn(bb, dt, Phase.SettleRight);
                case Phase.SettleRight:
                {
                    if (bb.Time - _phaseStart < c.exploreLookSettle) return MotorRequest.Stop;
                    float right = bb.SonarDistance;
                    float extra = bb.Random.Range(c.exploreTurnMinDeg, c.exploreTurnMaxDeg);
                    float spin;   // relative to where we are now (looking +lookAngle to the right)
                    if (_leftRange < c.avoidDistance && right < c.avoidDistance)
                    {
                        spin = 180f - c.lookAngle;           // boxed in: turn round
                        Reason = "both sides blocked: turning round";
                    }
                    else if (right >= _leftRange)
                    {
                        spin = extra - c.lookAngle;
                        Reason = $"right is more open ({Fmt(right)} vs {Fmt(_leftRange)})";
                    }
                    else
                    {
                        spin = -extra - c.lookAngle;
                        Reason = $"left is more open ({Fmt(_leftRange)} vs {Fmt(right)})";
                    }
                    StartTurn(SpinBehaviour.By(spin, "TurnAway"), Phase.Turn, bb);
                    return MotorRequest.Stop;
                }
                case Phase.Turn:
                    return RunTurn(bb, dt, Phase.Cruise);
                case Phase.Ease:
                {
                    var r = TickChild(bb, dt);
                    if (ChildRunning) return r;
                    if (++_eases < bb.Config.behaviour.exploreMaxEases) StartTurn(_nextTurn, _afterEase, bb);   // clear yet?
                    else { _eases = 0; StartChild(_nextTurn, bb); SetPhase(_afterEase, bb); }
                    return MotorRequest.Stop;
                }
            }
            return MotorRequest.Stop;
        }

        // Turn on the spot, first easing a little away from anything the corners would catch.
        void StartTurn(IBehaviour turn, Phase phase, BlackBoard bb)
        {
            float away = PathFollower.EaseDirection(bb.Pose, bb.Config.nav, bb.Costs);
            if (away == 0f) { _eases = 0; StartChild(turn, bb); SetPhase(phase, bb); return; }
            _nextTurn = turn;
            _afterEase = phase;
            StartChild(new MoveExactBehaviour(away * bb.Config.behaviour.exploreEaseStep, DriveMode.Careful, "EaseAway"), bb);
            SetPhase(Phase.Ease, bb);
        }

        // Room for the whole body from just ahead of the centre (the centre itself may still be beside something).
        static bool RoomAhead(BlackBoard bb) => bb.Costs == null ||
            bb.Costs.LineRoomy(AheadFrom(bb), AheadTo(bb));

        static Vector2 AheadFrom(BlackBoard bb) => bb.RobotToMap(bb.Config.nav.lookahead, 0f);
        static Vector2 AheadTo(BlackBoard bb) => bb.RobotToMap(bb.Config.behaviour.exploreRoomAhead, 0f);

        // In a tight cell with cheaper ground ahead: driving on is the way out.
        static bool LeavingTightSpot(BlackBoard bb)
        {
            var here = bb.Map.ToCell(bb.Pose.Position);
            float cost = bb.Costs.Cost(here.x, here.y);
            return cost >= bb.Config.nav.tightCost && bb.Costs.LineClear(AheadFrom(bb), AheadTo(bb), Mathf.Min(cost, bb.Config.nav.bumpCost) - 0.01f);
        }

        MotorRequest RunTurn(BlackBoard bb, float dt, Phase next)
        {
            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            SetPhase(next, bb);
            return MotorRequest.Stop;
        }

        static string Fmt(float d) => float.IsInfinity(d) ? "clear" : $"{d * 100f:F0} cm";

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            bb.Exploring = false;
            base.OnExit(bb);
        }
    }
}
