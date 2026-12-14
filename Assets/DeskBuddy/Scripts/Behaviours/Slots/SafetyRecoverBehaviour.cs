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
            float angle = side * bb.Random.Range(c.recoverTurnMinDeg, c.recoverTurnMaxDeg);

            // Back off away from what we were doing: forward if the edge is behind us or we were reversing.
            bool goForward = Hazard.Code == "CLIFF_BACK" || req.Linear < -1e-3f;
            float backoff = (goForward ? c.recoverBackoff : -c.recoverBackoff) * (Hazard.Code.StartsWith("CLIFF") ? 1f : flip);
            _plan = new SequenceBehaviour("Recover",
                new MoveExactBehaviour(backoff, DriveMode.Careful, "BackOff"),
                SpinBehaviour.By(angle, "TurnAway", DriveMode.Careful),
                new MoveExactBehaviour(c.recoverDetour, DriveMode.Careful, "GoAround")) { ContinueOnFailure = true };
            _plan.OnEnter(bb);
            Reason = $"{Hazard.Code}: backing off, turning {angle:F0}°, going round";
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
