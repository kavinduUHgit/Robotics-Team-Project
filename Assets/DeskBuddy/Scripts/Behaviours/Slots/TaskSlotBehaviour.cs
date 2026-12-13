using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Base for the arbiter's priority levels (UserCommand, LowBattery, ...). A level owns at
    /// most one task behaviour; if a higher level interrupts it, the task is resumed (not
    /// restarted from scratch) when control comes back.
    /// </summary>
    public abstract class TaskSlotBehaviour : BehaviourBase
    {
        /// <summary>Create a level.</summary>
        protected TaskSlotBehaviour(string name, int priority) : base(name, priority) { }

        /// <summary>The task being carried out, or null.</summary>
        public IBehaviour Task { get; private set; }

        bool _taskStarted;

        /// <summary>Start a new task (the old one, if any, is dropped).</summary>
        protected void SetTask(IBehaviour task, BlackBoard bb, bool startNow)
        {
            if (Task != null && Task.Status == BehaviourStatus.Running && _taskStarted) Task.OnExit(bb);
            Task = task;
            _taskStarted = false;
            if (task != null && startNow) StartTask(bb);
        }

        void StartTask(BlackBoard bb)
        {
            Task.OnEnter(bb);
            _taskStarted = true;
        }

        /// <summary>Drop the task.</summary>
        protected void ClearTask(BlackBoard bb) => SetTask(null, bb, false);

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            if (Task == null) return;
            if (!_taskStarted) StartTask(bb);
            else if (Task is BehaviourBase b) b.OnResume(bb);
            else Task.OnEnter(bb);
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            base.OnExit(bb);
            if (Task != null && Task.Status == BehaviourStatus.Running && _taskStarted) Task.OnExit(bb);
        }

        /// <summary>Tick the task. Returns Stop (and leaves Task with its final status) when it ends.</summary>
        protected MotorRequest TickTask(BlackBoard bb, float dt)
        {
            if (Task == null) return MotorRequest.Stop;
            if (!_taskStarted) StartTask(bb);
            if (Task.Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var r = Task.Tick(bb, dt);
            Reason = Task.Name + ": " + Task.Reason;
            if (Task.Status != BehaviourStatus.Running)
            {
                Task.OnExit(bb);
                return MotorRequest.Stop;
            }
            return r;
        }

        /// <summary>True if there is a task and it has finished.</summary>
        protected bool TaskFinished => Task != null && _taskStarted && Task.Status != BehaviourStatus.Running;
    }
}
