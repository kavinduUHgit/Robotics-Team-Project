using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// The companion's routines and gestures, built from smaller behaviours. Gestures are
    /// non-verbal by design: wiggle, nod, look at the user, startle. Mood scales their size.
    /// </summary>
    public static class CompanionRoutines
    {
        /// <summary>Routine names (Command.Target for CommandType.Routine).</summary>
        public const string FocusRest = "focus-rest", Nap = "nap", Break = "break", Greet = "greet",
                            Attention = "attention", Phone = "phone";

        /// <summary>Build a routine by name (null if unknown).</summary>
        public static IBehaviour Make(BlackBoard bb, TaskFactory f, string name, float hintHeadingDeg = float.NaN)
        {
            var p = bb.Config.personality;
            switch (name)
            {
                case FocusRest:
                case Nap:
                    // Go home and sleep quietly (charging happens by itself on the contacts).
                    var sleep = new SleepBehaviour();
                    return bb.OnDock ? sleep : (IBehaviour)new SequenceBehaviour(name == Nap ? "Nap" : "FocusRest", new DockBehaviour(f), sleep);
                case Break:
                    return new SequenceBehaviour("BreakReminder",
                        Front(bb, f), Nod(bb),
                        new AnnounceBehaviour(RobotEventType.Personality, "BREAK_REMINDER", "Break time! Stand up and stretch", ToastKind.Alert))
                        { ContinueOnFailure = true };
                case Greet:
                    // On the dock a turn would pull the pads off the contacts: greet with sound and light only.
                    if (bb.OnDock)
                        return new SequenceBehaviour("Greet", new PauseBehaviour(0.3f),
                            new AnnounceBehaviour(RobotEventType.Personality, "GREET", "Welcome back!", ToastKind.Success));
                    return new SequenceBehaviour("Greet", LookAtUser(bb), Wiggle(bb),
                        new AnnounceBehaviour(RobotEventType.Personality, "GREET", "Welcome back!", ToastKind.Success))
                        { ContinueOnFailure = true };
                case Attention:
                    return new SequenceBehaviour("SeekAttention", Front(bb, f), Wiggle(bb),
                        new AnnounceBehaviour(RobotEventType.Personality, "ATTENTION", "Hi! Got a minute?"));
                case Phone:
                    // Go to the phone (from memory, or look for it), then face the user and alert.
                    // A hint (heard the ringtone from that way) makes the first look-around start facing it.
                    return new SequenceBehaviour("PhoneAlert", new FindBehaviour("cell phone", f) { Quiet = true, HintHeadingDeg = hintHeadingDeg },
                        new AnnounceBehaviour(RobotEventType.Personality, "PHONE_ALERT", "Your phone is ringing", ToastKind.Alert));
            }
            return null;
        }

        static IBehaviour Front(BlackBoard bb, TaskFactory f)
        {
            var nav = bb.Config.nav;
            // (TaskFactory adds the undock step for the whole routine if it starts on the dock.)
            return f.MakeTrip(bb, nav.frontSpot, nav.frontHeadingDeg * Mathf.Deg2Rad);
        }

        /// <summary>Wiggle: ±15° three times (scaled by mood), ending where it started.</summary>
        public static IBehaviour Wiggle(BlackBoard bb)
        {
            float a = bb.Config.perception.wiggleAngle * (bb.Mood != null ? bb.Mood.GestureScale : 1f);
            int n = bb.Config.perception.wiggleCount;
            var steps = new IBehaviour[n * 2];
            for (int i = 0; i < n * 2; i++)
            {
                float turn = i == 0 ? a : i == n * 2 - 1 ? -a : (i % 2 == 0 ? 2f * a : -2f * a);
                steps[i] = SpinBehaviour.By(turn, "Wiggle");
            }
            return new SequenceBehaviour("Wiggle", steps) { ContinueOnFailure = true };
        }

        /// <summary>Nod: forward and back by 1 cm, twice (a "yes").</summary>
        public static IBehaviour Nod(BlackBoard bb)
        {
            var p = bb.Config.personality;
            float d = p.nodDistance * (bb.Mood != null ? bb.Mood.GestureScale : 1f);
            var steps = new IBehaviour[p.nodCount * 2];
            for (int i = 0; i < steps.Length; i++)
                steps[i] = new MoveExactBehaviour(i % 2 == 0 ? d : -d, DriveMode.Careful, "Nod");
            return new SequenceBehaviour("Nod", steps) { ContinueOnFailure = true };
        }

        /// <summary>Turn to face the user (the front of the desk, −Z).</summary>
        public static IBehaviour LookAtUser(BlackBoard bb) =>
            SpinBehaviour.ToHeading(bb.Config.nav.frontHeadingDeg * Mathf.Deg2Rad, "LookAtUser");

        /// <summary>Startle: a quick 2 cm back-off.</summary>
        public static IBehaviour Startle(BlackBoard bb) =>
            new MoveExactBehaviour(-bb.Config.personality.startleDistance, DriveMode.Careful, "Startle");
    }
}
