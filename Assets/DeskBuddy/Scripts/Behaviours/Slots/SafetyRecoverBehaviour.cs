using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// After the firmware vetoes a hazard (cliff, stall, persistently blocked): wait for the
    /// firmware's own reflex to finish, back off, then turn away from the hazard by a random
    /// 90–150°, then drive a few cm to get round it. A one-sided cliff turns away from that side;
    /// otherwise the side is random (or reversed if the last recovery didn't free the robot).
    /// During a planned trip it only backs off: the trip marks the spot and plans another way,
    /// which beats a blind turn (see <see cref="BehaviourConfig.recoverPlannedWindow"/>).
    /// Stands down while a human drives (WASD) or during the final dock approach.
    /// </summary>
    public class SafetyRecoverBehaviour : BehaviourBase
    {
        bool _active;
        SequenceBehaviour _plan;
        int _streak;
        float _lastBegin = float.NegativeInfinity;

        /// <summary>Create the behaviour.</summary>
        public SafetyRecoverBehaviour() : base("SafetyRecover", BehaviourPriority.SafetyRecover) { }

        /// <summary>The hazard being handled.</summary>
        public HazardInfo Hazard { get; private set; }

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb)
        {
            if (_active && bb.ManualActive)
            {
                _active = false;               // a human took the wheel: let them drive
                return false;
            }
            if (_active) return true;
            if (!bb.Hazard.Pending) return false;
            if (bb.ManualActive || bb.SuppressSafetyRecover)
            {
                bb.Hazard.Pending = false;     // the human (or the dock approach) deals with it
                return false;
            }
            return true;
        }

        /// <summary>Drop any recovery in progress (the robot was picked up and put somewhere else).</summary>
        public void Abort()
        {
            _active = false;
            _streak = 0;
        }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            if (!_active || bb.Hazard.Pending) Begin(bb);
            else _plan.OnEnter(bb);     // re-entered after an E-STOP: redo the recovery from here
        }

        void Begin(BlackBoard bb)
        {
            _active = true;
            Hazard = bb.Hazard;
            bb.Hazard.Pending = false;
            var c = bb.Config.behaviour;

            // Still stuck from the last attempt? Then try the other way this time.
            _streak = bb.Time - _lastBegin < c.recoverRepeatWindow ? _streak + 1 : 0;
            _lastBegin = bb.Time;
            float flip = (_streak % 2 == 1) ? -1f : 1f;

            var req = Hazard.Requested;
            bool spinning = Mathf.Abs(req.Linear) < 1e-3f && Mathf.Abs(req.Angular) > 1e-3f;
            float side;
            if (Hazard.CliffLeft && !Hazard.CliffRight) side = 1f;        // edge on the left → turn right
            else if (Hazard.CliffRight && !Hazard.CliffLeft) side = -1f;  // edge on the right → turn left
            else if (spinning) side = -Mathf.Sign(req.Angular) * flip;   // jammed while turning → turn back
            else side = (bb.Random.Chance(0.5f) ? 1f : -1f);
            bool cliffSide = Hazard.CliffLeft != Hazard.CliffRight;      // turning towards that edge is never allowed

            // Back off away from what we were doing: forward if the edge is behind us or we were reversing.
            // Stuck in the same spot again and again (a gap between a prop and the edge): back off further.
            bool goForward = Hazard.Code == "CLIFF_BACK" || req.Linear < -1e-3f;
            float reach = c.recoverBackoff * (_streak >= c.recoverEscalateAfter ? c.recoverEscalateBackoff : 1f);
            // Alternate only when the way to the hazard is unknown (jammed turning on the spot). Driving,
            // it is the way we were going: alternating then reversed straight back into a monitor stand
            // the robot had just stalled against while backing off, over and over.
            bool knownWay = Hazard.Code.StartsWith("CLIFF") || Mathf.Abs(req.Linear) > 1e-3f;
            float backoff = (goForward ? reach : -reach) * (knownWay ? 1f : flip);
            // Only for the first hazard of a series: stopped again straight after (backed into something
            // low behind it), the plain back-off ping-ponged between the two, so the full turn-away follows.
            if (_streak == 0 && bb.Time - bb.PlannedDriveTime < c.recoverPlannedWindow)
            {
                // Always away from what stopped it (the alternating direction only made sense with a turn).
                float away = goForward ? reach : -reach;
                _plan = new SequenceBehaviour("Recover", new MoveExactBehaviour(away, DriveMode.Careful, "BackOff"));
                _plan.OnEnter(bb);
                Reason = $"{Hazard.Code}: backing off {reach * 100f:F0} cm, then planning another way" +
                         (_streak >= c.recoverEscalateAfter ? $" (attempt {_streak + 1} here)" : "");
                return;
            }
            float angle = PickTurn(bb, backoff, side, cliffSide);
            _plan = new SequenceBehaviour("Recover",
                new MoveExactBehaviour(backoff, DriveMode.Careful, "BackOff"),
                SpinBehaviour.By(angle, "TurnAway", DriveMode.Careful),
                new MoveExactBehaviour(c.recoverDetour, DriveMode.Careful, "GoAround")) { ContinueOnFailure = true };
            _plan.OnEnter(bb);
            Reason = $"{Hazard.Code}: backing off {Mathf.Abs(backoff) * 100f:F0} cm, turning {angle:F0}°, going round" +
                     (_streak >= c.recoverEscalateAfter ? $" (attempt {_streak + 1} here)" : "");
        }

        /// <summary>
        /// The turn (deg, + = clockwise) for the way out: the first candidate whose short drive after
        /// the back-off ends clear on the map (no learnt edge, no bump mark), trying the preferred
        /// side first. Uses only the robot's own map and pose estimate. If the map has no clear way,
        /// a random turn on the preferred side, as before.
        /// </summary>
        float PickTurn(BlackBoard bb, float backoff, float side, bool sideFixed)
        {
            var c = bb.Config.behaviour;
            if (bb.Costs != null && c.recoverTurnCandidates != null)
            {
                var pose = bb.Pose;
                var from = pose.Position + pose.Forward * backoff;
                float look = c.recoverDetour + bb.Config.nav.robotRadius;
                foreach (float a in c.recoverTurnCandidates)
                    for (int k = 0; k < (sideFixed ? 1 : 2); k++)
                    {
                        float turn = (k == 0 ? side : -side) * a;
                        float h = pose.Heading + turn * Mathf.Deg2Rad;
                        var to = from + new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * look;
                        // Only the far half: right after a bump or a cliff stop the robot itself is
                        // inside that obstacle's keep-out zone, so any line from here starts "unsafe".
                        if (bb.Costs.LineSafe(Vector2.Lerp(from, to, 0.5f), to)) return turn;
                    }
            }
            return side * bb.Random.Range(c.recoverTurnMinDeg, c.recoverTurnMaxDeg);
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            // Let the firmware's own cliff reflex (reverse 3 cm) finish first.
            if (bb.Telemetry.Has(SafetyFlags.Reversing)) return MotorRequest.Stop;

            var r = _plan.Tick(bb, dt);
            if (_plan.Status == BehaviourStatus.Running) return r;
            _plan.OnExit(bb);
            EventBus.Publish(RobotEventType.Behaviour, "RECOVERED", $"Recovered from {Hazard.Code}");
            if (bb.Hazard.Pending && !bb.ManualActive && !bb.SuppressSafetyRecover)
            {
                Begin(bb);                 // a new hazard during the recovery: handle it straight away
                return MotorRequest.Stop;
            }
            _active = false;
            return MotorRequest.Stop;
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            if (_plan != null && _plan.Status == BehaviourStatus.Running) _plan.OnExit(bb);
        }
    }
}
