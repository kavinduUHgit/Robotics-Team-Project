using DeskBuddy.Behaviours;
using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Motion
{
    /// <summary>Plays a body primitive as a behaviour (motion channel): drives and moves the head.</summary>
    public class PrimitiveBehaviour : BehaviourBase
    {
        readonly MotionPrimitive _p;

        /// <summary>Wrap a primitive.</summary>
        public PrimitiveBehaviour(MotionPrimitive p) : base(p.Name) => _p = p;

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            float t = Elapsed(bb);
            if (t >= _p.Duration)
            {
                bb.LookRequest?.Invoke(0f, 0f);
                return Succeed("done");
            }
            var f = _p.Sample(t);
            if (!float.IsNaN(f.Pan) || !float.IsNaN(f.Tilt))
                bb.LookRequest?.Invoke(float.IsNaN(f.Pan) ? 0f : f.Pan, float.IsNaN(f.Tilt) ? 0f : f.Tilt);
            Reason = $"{_p.Name} {t:F1}/{_p.Duration:F1} s";
            return MotionPrimitive.Drive(f);
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            base.OnExit(bb);
            bb.LookRequest?.Invoke(0f, 0f);
        }
    }
}
