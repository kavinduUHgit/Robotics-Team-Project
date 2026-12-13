using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>Runs child behaviours one after another (e.g. undock, then explore).</summary>
    public class SequenceBehaviour : BehaviourBase
    {
        readonly List<IBehaviour> _steps;
        int _index;

        /// <summary>Create a sequence.</summary>
        public SequenceBehaviour(string name, params IBehaviour[] steps) : base(name)
        {
            _steps = new List<IBehaviour>(steps);
        }

        /// <summary>If true a failed step is skipped instead of failing the whole sequence.</summary>
        public bool ContinueOnFailure { get; set; }

        /// <summary>The step being run (null when done).</summary>
        public IBehaviour CurrentStep => _index < _steps.Count ? _steps[_index] : null;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _index = 0;
            if (_steps.Count > 0) StartChild(_steps[0], bb);
        }

        /// <summary>Resume the current step rather than starting from the first.</summary>
        public override void OnResume(BlackBoard bb)
        {
            Status = BehaviourStatus.Running;
            if (CurrentStep is BehaviourBase b) b.OnResume(bb);
            else CurrentStep?.OnEnter(bb);
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            if (_index >= _steps.Count) return Succeed(Name + " done");
            var step = _steps[_index];
            if (step.Status == BehaviourStatus.Running)
            {
                Reason = step.Name + ": " + step.Reason;
                var r = step.Tick(bb, dt);
                if (step.Status == BehaviourStatus.Running) return r;
                step.OnExit(bb);
            }
            if (step.Status == BehaviourStatus.Failed && !ContinueOnFailure)
                return Fail(step.Name + " failed: " + step.Reason);
            _index++;
            if (_index >= _steps.Count) return Succeed(step.Reason);
            _steps[_index].OnEnter(bb);
            return MotorRequest.Stop;
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            if (CurrentStep != null && CurrentStep.Status == BehaviourStatus.Running) CurrentStep.OnExit(bb);
        }
    }
}
