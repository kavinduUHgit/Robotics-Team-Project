using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>Highest priority: while the firmware's E-STOP is latched, request a stop.</summary>
    public class EStopBehaviour : BehaviourBase
    {
        /// <summary>Create the behaviour.</summary>
        public EStopBehaviour() : base("EStop", BehaviourPriority.EStop)
        {
            Reason = "E-STOP latched (Space to release)";
        }

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb) => bb.Link != null && bb.Link.EStopLatched;

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt) => MotorRequest.Stop;
    }
}
