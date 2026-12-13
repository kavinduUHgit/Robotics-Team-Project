using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>Stand still for a while (a beat in a routine).</summary>
    public class PauseBehaviour : BehaviourBase
    {
        readonly float _seconds;

        /// <summary>Create it.</summary>
        public PauseBehaviour(float seconds, string name = "Pause") : base(name) { _seconds = seconds; }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            Reason = "pausing";
            return Elapsed(bb) >= _seconds ? Succeed("paused") : MotorRequest.Stop;
        }
    }
}
