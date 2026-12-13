using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Go to sleep where the robot is: stop and set the Sleeping flag (no fidgets; the LED
    /// breathes slow blue). "Wake up", any motion command or the user returning clears it.
    /// </summary>
    public class SleepBehaviour : BehaviourBase
    {
        /// <summary>Create the sleep behaviour.</summary>
        public SleepBehaviour() : base("Sleep") { }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            if (!bb.Sleeping)
            {
                bb.Sleeping = true;
                EventBus.Publish(RobotEventType.Personality, "SLEEP", "Going to sleep");
            }
            return Succeed("asleep");
        }
    }
}
