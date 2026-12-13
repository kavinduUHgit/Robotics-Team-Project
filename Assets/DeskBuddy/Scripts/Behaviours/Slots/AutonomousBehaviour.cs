using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Personality;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// What the robot does when left alone: a small utility AI over the mood.
    /// Nap (low energy, or the user has been away a long time) → dock and sleep;
    /// SeekAttention (lonely, user present, at most once per 3 min) → come to the front and chirp;
    /// Explore (curious) → wander for a while; otherwise nothing (Idle takes over).
    /// Never in focus mode, never over a user command, a stop or manual driving.
    /// </summary>
    public class AutonomousBehaviour : TaskSlotBehaviour
    {
        readonly TaskFactory _factory;
        float _nextDecision;
        float _lastAttention = float.NegativeInfinity;
        string _choice;

        /// <summary>Create the slot.</summary>
        public AutonomousBehaviour(TaskFactory factory) : base("Autonomous", BehaviourPriority.Autonomous)
        {
            _factory = factory;
        }

        /// <inheritdoc/>
        public override bool WantsControl(BlackBoard bb)
        {
            if (!bb.AutonomyEnabled || bb.Mood == null || bb.Focusing || bb.CommandWaiting || bb.StopHeld || bb.ManualActive)
            {
                if (Task != null) ClearTask(bb);
                return false;
            }
            if (Task != null && !TaskFinished) return true;
            if (bb.Time < _nextDecision) return false;
            _nextDecision = bb.Time + bb.Config.personality.autonomousDecisionInterval;
            var task = Decide(bb, out _choice);
            if (task == null) return false;
            SetTask(task, bb, false);
            EventBus.Publish(RobotEventType.Behaviour, "AUTONOMOUS", $"{_choice} (mood {bb.Mood.Mood})");
            return true;
        }

        IBehaviour Decide(BlackBoard bb, out string why)
        {
            var p = bb.Config.personality;
            var mood = bb.Mood;
            why = null;
            bool awayLong = bb.Presence != null && bb.Presence.AwayFor(bb.Time) > p.napWhenAwayAfter;

            // Utility scores (0..1): how much each need is pressing. The highest one above zero wins.
            float nap = bb.Sleeping ? 0f : (awayLong ? 1f : Score(p.napEnergy - mood.Energy, p.napEnergy));
            float attention = bb.Sleeping || bb.Presence == null || !bb.Presence.Present || bb.Time - _lastAttention < p.seekAttentionCooldown
                ? 0f : Score(p.seekAttentionSocial - mood.Social, p.seekAttentionSocial);
            float explore = (bb.Sleeping && !bb.Napping) || bb.BatteryPercent < bb.Config.battery.lowPercent + p.exploreBatteryMargin
                ? 0f : Score(mood.Curiosity - p.exploreCuriosity, 1f - p.exploreCuriosity);

            if (nap <= 0f && attention <= 0f && explore <= 0f) return null;
            if (nap >= attention && nap >= explore)
            {
                why = awayLong ? "you've been away a while: napping on the dock" : "tired: napping on the dock";
                bb.Napping = true;
                return _factory.FromCommand(bb, new Commands.Command(Commands.CommandType.Routine, Commands.CommandSource.Schedule,
                    target: CompanionRoutines.Nap));
            }
            if (attention >= explore)
            {
                _lastAttention = bb.Time;
                why = "lonely: coming to say hello";
                return _factory.FromCommand(bb, new Commands.Command(Commands.CommandType.Routine, Commands.CommandSource.Schedule,
                    target: CompanionRoutines.Attention));
            }
            // Waking up from its own nap to go exploring is fine; from "go to sleep" it is not.
            bb.Sleeping = false;
            bb.Napping = false;
            why = "curious: having a look around";
            return _factory.WithUndock(bb, _factory.MakeExploreRun(p.autonomousExploreDuration));
        }

        // How far past its threshold a need is, as 0..1 (0 = not pressing).
        static float Score(float excess, float range) => excess <= 0f ? 0f : excess / (range > 1e-3f ? range : 1f) + 0.01f;

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            var r = TickTask(bb, dt);
            Reason = Task != null ? $"{_choice}: {Task.Reason}" : "deciding";
            if (TaskFinished) ClearTask(bb);
            return r;
        }
    }
}
