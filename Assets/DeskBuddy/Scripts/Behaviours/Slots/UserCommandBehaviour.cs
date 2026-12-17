using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Carries out the CommandRouter's active command (and WASD manual driving, which overrides
    /// it). The same class, with <c>scheduled = true</c>, is the Scheduled level: it runs the
    /// robot's own scheduled commands (focus/break, phone notification) at a lower priority.
    /// </summary>
    public class UserCommandBehaviour : TaskSlotBehaviour
    {
        readonly TaskFactory _factory;
        readonly bool _scheduled;
        Command _command;

        /// <summary>Create the level.</summary>
        /// <param name="factory">Turns commands into behaviours.</param>
        /// <param name="scheduled">True for the Scheduled level, false for UserCommand.</param>
        public UserCommandBehaviour(TaskFactory factory, bool scheduled)
            : base(scheduled ? "Scheduled" : "UserCommand", scheduled ? BehaviourPriority.Scheduled : BehaviourPriority.UserCommand)
        {
            _factory = factory;
            _scheduled = scheduled;
        }

        /// <summary>The command being carried out.</summary>
        public Command Command => _command;

        bool Handles(Command c) => c != null && (c.Source == CommandSource.Schedule) == _scheduled;

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb)
        {
            if (!_scheduled && (bb.ManualActive || bb.StopHeld)) return true;
            return bb.Router != null && Handles(bb.Router.Active);
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (!_scheduled && bb.ManualActive)
            {
                if (bb.Router.Active != null) bb.Router.CancelActive("manual override");
                Drop(bb);
                Reason = "manual drive (WASD)";
                return bb.ManualRequest;
            }

            var active = bb.Router.Active;
            if (!Handles(active))
            {
                Drop(bb);
                Reason = bb.StopHeld ? "stopped" : "no command";
                return MotorRequest.Stop;
            }

            if (_command != active)
            {
                _command = active;
                var task = _factory.FromCommand(bb, active);
                if (task == null)
                {
                    bb.Router.Complete(active, false, "I can't do that yet");
                    _command = null;
                    return MotorRequest.Stop;
                }
                if (active.Type != CommandType.Sleep) bb.Sleeping = false;
                bb.Costs?.ClearDetours();   // stuck spots belong to the command that found them
                SetTask(task, bb, true);
            }

            var r = TickTask(bb, dt);
            if (TaskFinished)
            {
                bool ok = Task.Status == BehaviourStatus.Succeeded;
                var done = _command;
                string why = Task.Reason;
                _command = null;
                ClearTask(bb);
                bb.Router.Complete(done, ok, why);
            }
            return r;
        }

        void Drop(BlackBoard bb)
        {
            if (Task != null) ClearTask(bb);
            _command = null;
        }
    }
}
