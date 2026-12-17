using DeskBuddy.Behaviours;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Brain, part 5: personality. Mood and presence models, the focus routine (dock and sleep,
    /// then a break reminder at the front), greetings when the user returns, phone notifications
    /// (respecting focus), and mood-scaled speed.
    /// </summary>
    public partial class RobotBrain
    {
        void SetupPersonality(DeskBuddyConfig cfg)
        {
            var bb = BlackBoard;
            bb.Mood = new MoodModel(cfg.personality);
            bb.Mood.Changed += (from, to) => EventBus.Publish(RobotEventType.Personality, "MOOD", $"Mood: {from} → {to}");
            bb.Presence = new PresenceModel(cfg.personality.autoAwayAfter);
            bb.Presence.Left += () => EventBus.Publish(RobotEventType.Personality, "USER_AWAY", "You've gone away");
            bb.Presence.Returned += away =>
            {
                EventBus.Publish(RobotEventType.Personality, "USER_BACK", $"You're back (away {away:0} s)");
                bb.Mood.Interact();
                if (!bb.Focusing) RunRoutine(CompanionRoutines.Greet);
            };

            bb.Focus.FocusStarted += m => RunRoutine(CompanionRoutines.FocusRest);
            bb.Focus.FocusCancelled += () => { if (bb.Sleeping) bb.Sleeping = false; };
            bb.Focus.BreakStarted += () =>
            {
                bb.Sleeping = false;
                bb.Focus.Hold();
                _breakRoutine = RunRoutine(CompanionRoutines.Break);
            };
            // The break countdown starts once the reminder is delivered (or could not be).
            System.Action<Command> reminderDone = c =>
            {
                if (c != _breakRoutine) return;
                _breakRoutine = null;
                bb.Focus.RestartClock(cfg.personality.breakMinutes, SimClock.Now);
            };
            Router.Completed += reminderDone;
            Router.Failed += reminderDone;
            Router.Cancelled += reminderDone;
            Router.Rejected += reminderDone;
            bb.Focus.BreakEnded += () => Toasts.Show("Break over. Back to it!", ToastKind.Success);

            // Anything the user asks counts as interaction (social) and proves they are here.
            Router.Accepted += c =>
            {
                if (c.Source == CommandSource.Schedule || c.Source == CommandSource.Test) return;
                if (c.Type == CommandType.PresenceToggle || c.Type == CommandType.PhoneNotify) return;   // world events, not the user talking to the robot
                bb.Presence.Input(SimClock.Now);
                bb.Mood.Interact();
            };
            CompanionCommand += OnPersonalityCommand;
        }

        Command _breakRoutine;

        void OnPersonalityCommand(Command c)
        {
            var bb = BlackBoard;
            switch (c.Type)
            {
                case CommandType.PresenceToggle:
                    // A value sets it (said: "I'm back" / "I'm leaving"); none toggles (U key, button).
                    if (c.HasValue) bb.Presence.Set(c.Value > 0.5f, bb.Time);
                    else bb.Presence.Toggle(bb.Time);
                    c.Detail = bb.Presence.Present ? "user present" : "user away";
                    break;
                case CommandType.PhoneNotify:
                    // The robot only knows *that* a notification arrived, never what it says.
                    EventBus.Publish(RobotEventType.Personality, "PHONE_RING", "Phone notification");
                    if (bb.Focusing)
                    {
                        c.Detail = "phone rang during focus: amber pulse only";
                        EventBus.Publish(RobotEventType.Personality, "PHONE_QUIET", "Phone rang (focus: not moving)");
                    }
                    else
                    {
                        c.Detail = "going to the phone";
                        RunRoutine(CompanionRoutines.Phone);
                    }
                    break;
            }
        }

        /// <summary>Run a companion routine as a scheduled (robot-initiated) command.</summary>
        public Command RunRoutine(string name) =>
            Router.Submit(new Command(CommandType.Routine, CommandSource.Schedule, target: name));

        void UpdatePersonality(BlackBoard bb)
        {
            if (bb.ManualActive) bb.Presence.Input(bb.Time);
            bb.Presence.Tick(bb.Time);
            var t = bb.Telemetry;
            bool moving = Mathf.Abs(t.Applied.Linear) > 0.005f || Mathf.Abs(t.Applied.Angular) > 0.05f;
            bb.Mood.Tick(bb.Time, bb.Dt, new MoodModel.Inputs
            {
                BatteryPercent = bb.BatteryPercent,
                Resting = bb.Sleeping || bb.OnDock,
                Exploring = bb.Exploring,
                Moving = moving,
                Idle = Arbiter.Current is IdleBehaviour,
                Charging = t.Charging,
                Focusing = bb.Focusing,
            });
            bb.Memory.Data.mood = bb.Mood.Valence;
        }

        // Mood scales ordinary driving only; careful, docking and manual modes keep their speeds.
        static MotorRequest ApplyMood(BlackBoard bb, MotorRequest r)
        {
            if (bb.Mood == null || r.Mode != DriveMode.Normal || bb.ManualActive) return r;
            float k = bb.Mood.SpeedScale;
            return new MotorRequest(r.Linear * k, r.Angular * k, r.Mode);
        }
    }
}
