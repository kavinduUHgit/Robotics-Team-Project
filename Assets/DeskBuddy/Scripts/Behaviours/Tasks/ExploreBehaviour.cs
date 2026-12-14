using DeskBuddy.Brain;
using DeskBuddy.Core;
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
        enum Phase { Cruise, LookLeft, SettleLeft, LookRight, SettleRight, Turn }

        readonly float _duration;
        float _runStart = float.NaN;
        Phase _phase;
        bool _mapTurnReady = true;     // one map-based turn, then drive clear before the next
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
                        StartChild(SpinBehaviour.By(-c.lookAngle, "LookLeft"), bb);
                        SetPhase(Phase.LookLeft, bb);
                        return MotorRequest.Stop;
                    }
                    // A desk edge or a bumped obstacle already on the map just ahead: turn away now
                    // rather than meet it again (the cliff sensors would stop us, but that is the last resort).
                    if (bb.Costs != null && !bb.Costs.LineClear(bb.Pose.Position,
                            bb.RobotToMap(bb.Config.nav.robotRadius + bb.Config.nav.edgeMargin, 0f)) && _mapTurnReady)
                    {
                        _mapTurnReady = false;
                        float? away = PickWanderHeading?.Invoke(bb);
                        Reason = "known edge or obstacle ahead on the map: turning away";
                        StartChild(away.HasValue ? SpinBehaviour.ToHeading(away.Value, "AvoidMapped")
                                                 : SpinBehaviour.By(c.exploreTurnMaxDeg, "AvoidMapped"), bb);
                        SetPhase(Phase.Turn, bb);
                        return MotorRequest.Stop;
                    }
                    if (bb.Costs != null && bb.Costs.LineClear(bb.Pose.Position, bb.RobotToMap(bb.Config.nav.robotRadius, 0f)))
                        _mapTurnReady = true;
                    if (bb.Time >= _nextWander)
                    {
                        _nextWander = bb.Time + c.exploreGoalTimeout;
                        float? heading = PickWanderHeading?.Invoke(bb);
                        var turn = heading.HasValue
                            ? SpinBehaviour.ToHeading(heading.Value, "Wander")
                            : SpinBehaviour.By(bb.Random.Range(-c.exploreWanderDeg, c.exploreWanderDeg), "Wander");
                        Reason = "wandering";
                        StartChild(turn, bb);
                        SetPhase(Phase.Turn, bb);
                        return MotorRequest.Stop;
                    }
                    Reason = "exploring";
                    return new MotorRequest(c.exploreSpeed, 0f);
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
                    StartChild(SpinBehaviour.By(spin, "TurnAway"), bb);
                    SetPhase(Phase.Turn, bb);
                    return MotorRequest.Stop;
                }
                case Phase.Turn:
                    return RunTurn(bb, dt, Phase.Cruise);
            }
            return MotorRequest.Stop;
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
