using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Lowest priority, always willing: stay put, with a small fidget (a little left-right
    /// look) every 10–30 s so the robot looks alive. No fidgets while asleep or on the dock
    /// (a twist could pull the pads off the contacts).
    /// </summary>
    public class IdleBehaviour : BehaviourBase
    {
        float _nextFidget;

        /// <summary>Create the behaviour.</summary>
        public IdleBehaviour() : base("Idle", BehaviourPriority.Idle) { }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            Schedule(bb);
            Reason = "nothing to do";
        }

        void Schedule(BlackBoard bb)
        {
            var c = bb.Config.behaviour;
            _nextFidget = bb.Time + bb.Random.Range(c.idleFidgetMinInterval, c.idleFidgetMaxInterval);
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (ChildRunning)
            {
                var r = TickChild(bb, dt);
                if (!ChildRunning) Schedule(bb);
                return r;
            }
            if (bb.Sleeping) { Reason = "asleep"; return MotorRequest.Stop; }
            if (bb.OnDock) { Reason = "resting on the dock"; return new MotorRequest(0f, 0f, DriveMode.DockFinal); }
            Reason = "nothing to do";
            if (bb.Time < _nextFidget) return MotorRequest.Stop;

            float a = bb.Config.behaviour.idleFidgetAngle * (bb.Random.Chance(0.5f) ? 1f : -1f);
            StartChild(new SequenceBehaviour("Fidget",
                SpinBehaviour.By(a, "Fidget", DriveMode.Careful),
                SpinBehaviour.By(-a, "Fidget", DriveMode.Careful)) { ContinueOnFailure = true }, bb);
            Reason = "fidgeting";
            return MotorRequest.Stop;
        }
    }
}
