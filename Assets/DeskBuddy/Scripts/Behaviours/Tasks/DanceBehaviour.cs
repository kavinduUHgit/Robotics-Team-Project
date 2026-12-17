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
        readonly int _repeats;
        readonly bool _nod;
        int _step;
        float _stepStart;

        /// <summary>Create the dance.</summary>
        public DanceBehaviour() : this(-1, true, "Dance") { }

        /// <summary>
        /// A shorter gesture: <paramref name="repeats"/> twist pairs (-1 = the configured number),
        /// with or without the closing nod. "Found it!" uses this: its old wiggle was six precise
        /// turns, each settling before the next, and took about 10 s.
        /// </summary>
        public DanceBehaviour(int repeats, bool nod, string name) : base(name)
        {
            _repeats = repeats;
            _nod = nod;
        }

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
            int twistSteps = 4 * (_repeats >= 0 ? _repeats : c.danceRepeats);
            if (_step < twistSteps)
            {
                int k = _step % 4;
                float dir = (k == 0 || k == 3) ? 1f : -1f;
                return new MotorRequest(0f, dir * c.danceTurnRate, DriveMode.Careful);
            }
            if (!_nod) return Succeed("wiggled");
            int nod = _step - twistSteps;
            float nodSpeed = c.moveMinSpeed;     // about 1 cm per nod step
            if (nod == 0) return new MotorRequest(nodSpeed, 0f, DriveMode.Careful);
            if (nod == 1) return new MotorRequest(-nodSpeed, 0f, DriveMode.Careful);
            return Succeed("danced");
        }
    }
}
