using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Common plumbing for behaviours: status/reason bookkeeping, elapsed time, and running one
    /// child behaviour (so e.g. Dock can use Spin and MoveExact as building blocks).
    /// </summary>
    public abstract class BehaviourBase : IBehaviour
    {
        /// <summary>Create a behaviour.</summary>
        /// <param name="name">Name shown in the HUD/log.</param>
        /// <param name="priority">Arbiter priority (only used for top-level behaviours).</param>
        protected BehaviourBase(string name, int priority = 0)
        {
            Name = name;
            Priority = priority;
            Reason = name;
        }

        /// <inheritdoc/>
        public string Name { get; protected set; }

        /// <inheritdoc/>
        public int Priority { get; }

        /// <inheritdoc/>
        public BehaviourStatus Status { get; protected set; } = BehaviourStatus.Running;

        /// <inheritdoc/>
        public string Reason { get; protected set; }

        /// <summary>Time this behaviour was (re)started.</summary>
        protected float StartTime { get; private set; }

        /// <summary>Child behaviour currently being run, or null.</summary>
        protected IBehaviour Child { get; private set; }

        // The child that was running when this behaviour was interrupted (OnExit), kept for ResumeHere.
        IBehaviour _interruptedChild;

        /// <summary>True while a child is running.</summary>
        protected bool ChildRunning => Child != null && Child.Status == BehaviourStatus.Running;

        /// <summary>Seconds since OnEnter.</summary>
        protected float Elapsed(BlackBoard bb) => bb.Time - StartTime;

        /// <inheritdoc/>
        public virtual bool WantsControl(BlackBoard bb) => true;

        /// <inheritdoc/>
        public virtual void OnEnter(BlackBoard bb)
        {
            Status = BehaviourStatus.Running;
            StartTime = bb.Time;
            Child = null;
            _interruptedChild = null;
        }

        /// <inheritdoc/>
        public abstract MotorRequest Tick(BlackBoard bb, float dt);

        /// <inheritdoc/>
        public virtual void OnExit(BlackBoard bb)
        {
            _interruptedChild = ChildRunning ? Child : null;
            StopChild(bb);
        }

        /// <summary>
        /// Called instead of OnEnter when a higher-priority behaviour interrupted this one and
        /// it gets control back. Default: start again from the current position.
        /// </summary>
        public virtual void OnResume(BlackBoard bb) => OnEnter(bb);

        /// <summary>Finish successfully.</summary>
        protected MotorRequest Succeed(string why)
        {
            Status = BehaviourStatus.Succeeded;
            Reason = why;
            return MotorRequest.Stop;
        }

        /// <summary>Give up.</summary>
        protected MotorRequest Fail(string why)
        {
            Status = BehaviourStatus.Failed;
            Reason = why;
            return MotorRequest.Stop;
        }

        /// <summary>Start a child behaviour (stopping any previous one).</summary>
        protected void StartChild(IBehaviour child, BlackBoard bb)
        {
            StopChild(bb);
            _interruptedChild = null;
            Child = child;
            child.OnEnter(bb);
        }

        /// <summary>Tick the child. When it finishes, OnExit is called and Child keeps its final Status.</summary>
        protected MotorRequest TickChild(BlackBoard bb, float dt)
        {
            if (Child == null) return MotorRequest.Stop;
            if (Child.Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var r = Child.Tick(bb, dt);
            if (Child.Status != BehaviourStatus.Running) Child.OnExit(bb);
            return r;
        }

        /// <summary>
        /// For <see cref="OnResume"/> overrides: carry on where this behaviour was (same step, same
        /// clock) and let the running child resume too, instead of starting the whole task again.
        /// Restarting is what made a task loop for minutes: every safety stop began it afresh, with
        /// fresh time limits that never ran out.
        /// </summary>
        protected void ResumeHere(BlackBoard bb)
        {
            Status = BehaviourStatus.Running;
            if (Child == null && _interruptedChild != null && _interruptedChild.Status == BehaviourStatus.Running)
                Child = _interruptedChild;
            _interruptedChild = null;
            if (!ChildRunning) return;
            if (Child is BehaviourBase b) b.OnResume(bb);
            else Child.OnEnter(bb);
        }

        /// <summary>Stop and forget the child.</summary>
        protected void StopChild(BlackBoard bb)
        {
            if (Child != null && Child.Status == BehaviourStatus.Running) Child.OnExit(bb);
            Child = null;
        }
    }
}
