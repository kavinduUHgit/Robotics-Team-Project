using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Go to the front spot, face the user (-Z, where we assume they sit) and chirp happily.
    /// The trip itself is built by a factory so Phase 3 can swap in the path planner.
    /// </summary>
    public class ComeHereBehaviour : BehaviourBase
    {
        readonly System.Func<BlackBoard, Vector2, float?, IBehaviour> _makeTrip;

        /// <summary>Create the behaviour.</summary>
        /// <param name="makeTrip">Builds a "go to point, face heading" behaviour.</param>
        public ComeHereBehaviour(System.Func<BlackBoard, Vector2, float?, IBehaviour> makeTrip) : base("ComeHere")
        {
            _makeTrip = makeTrip;
        }

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            var nav = bb.Config.nav;
            StartChild(_makeTrip(bb, nav.frontSpot, nav.frontHeadingDeg * Mathf.Deg2Rad), bb);
            Reason = "coming to the front of the desk";
        }

        /// <summary>Carry on with the same trip (it replans from here, avoiding where it got stuck).</summary>
        public override void OnResume(BlackBoard bb) => ResumeHere(bb);

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var r = TickChild(bb, dt);
            if (ChildRunning) { Reason = Child.Reason; return r; }
            if (Child.Status == BehaviourStatus.Failed) return Fail("couldn't get to the front: " + Child.Reason);
            EventBus.Publish(RobotEventType.Personality, "CHIRP_HAPPY", "Here I am!");
            return Succeed("here, facing you");
        }
    }
}
