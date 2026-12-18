using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// The arbiter's BrainAction level (priority 65): runs the motion action the action server gave it, below
    /// safety, battery and the keyboard, above scheduled and autonomous behaviour. Offline (no brain) it is
    /// simply empty, so all the DESKBUDDY behaviours keep working.
    /// </summary>
    public class BrainActionBehaviour : TaskSlotBehaviour
    {
        /// <summary>Create the level.</summary>
        public BrainActionBehaviour() : base("BrainAction", BehaviourPriority.BrainAction) { }

        MotorRequest _velocity;
        float _velocityUntil = float.NegativeInfinity;
        bool _velocityMode;

        /// <summary>Called when the task ends: (succeeded, reason).</summary>
        public System.Action<bool, string> Finished;

        /// <summary>True while a task or velocity command is active.</summary>
        public bool Busy => _velocityMode || Task != null;

        /// <summary>Run a behaviour (replaces any current one; the caller has already reported it pre-empted).</summary>
        public void Run(IBehaviour task, BlackBoard bb)
        {
            _velocityMode = false;
            SetTask(task, bb, false);
        }

        /// <summary>Drive at a velocity until <paramref name="until"/> (deadman: refresh to keep going).</summary>
        public void Velocity(MotorRequest request, float until, BlackBoard bb)
        {
            if (Task != null) ClearTask(bb);
            _velocity = request;
            _velocityUntil = until;
            _velocityMode = true;
        }

        /// <summary>Stop whatever is running.</summary>
        public void Cancel(BlackBoard bb)
        {
            _velocityMode = false;
            if (Task != null) ClearTask(bb);
        }

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb) => _velocityMode || Task != null && Task.Status == BehaviourStatus.Running;

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (_velocityMode)
            {
                if (bb.Time > _velocityUntil)
                {
                    _velocityMode = false;
                    Finished?.Invoke(true, "velocity command expired");
                    return MotorRequest.Stop;
                }
                Reason = $"drive_velocity {_velocity.Linear:F2} m/s {_velocity.Angular:F2} rad/s";
                return _velocity;
            }
            var r = TickTask(bb, dt);
            if (TaskFinished)
            {
                bool ok = Task.Status == BehaviourStatus.Succeeded;
                string why = Task.Reason;
                ClearTask(bb);
                Finished?.Invoke(ok, why);
            }
            return r;
        }
    }
}
