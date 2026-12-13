using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// A short happy wiggle: quick left-right twists, then a little forward-back nod.
    /// Open loop on time (it's a gesture, not a manoeuvre).
    /// </summary>
    public class DanceBehaviour : BehaviourBase
    {
        int _step;
        float _stepStart;

        /// <summary>Create the dance.</summary>
        public DanceBehaviour() : base("Dance") { }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _step = 0;
            _stepStart = bb.Time;
            Reason = "dancing";
            EventBus.Publish(RobotEventType.Personality, "CHIRP_HAPPY", "Dance!");
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var c = bb.Config.behaviour;
            if (bb.Time - _stepStart >= c.danceStepTime)
            {
                _step++;
                _stepStart = bb.Time;
            }
            // Steps: R, L, L, R repeated (twists return to the start heading), then fwd, back.
            int twistSteps = 4 * c.danceRepeats;
            if (_step < twistSteps)
            {
                int k = _step % 4;
                float dir = (k == 0 || k == 3) ? 1f : -1f;
                return new MotorRequest(0f, dir * c.danceTurnRate, DriveMode.Careful);
            }
            int nod = _step - twistSteps;
            float nodSpeed = c.moveMinSpeed;     // about 1 cm per nod step
            if (nod == 0) return new MotorRequest(nodSpeed, 0f, DriveMode.Careful);
            if (nod == 1) return new MotorRequest(-nodSpeed, 0f, DriveMode.Careful);
            return Succeed("danced");
        }
    }
}
