using System.Collections.Generic;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// The phrase set the IntentParser matches against, and the vocabularies for its slots.
    /// In a phrase, "#" is a number slot, "@o" an object and "@p" a place (or object).
    /// Adding synonyms here is all it takes to teach the robot new wording.
    /// </summary>
    public static class IntentPhrases
    {
        /// <summary>One phrase pattern.</summary>
        public struct Phrase
        {
            /// <summary>Command it maps to.</summary>
            public CommandType Type;
            /// <summary>Pattern text (also shown as a suggestion).</summary>
            public string Text;
            /// <summary>Value when the phrase has no number (NaN = none).</summary>
            public float Default;
            /// <summary>Multiplies the number (−1 for "back" and "left").</summary>
            public float Sign;
            /// <summary>Fixed target (app actions: which one), or null.</summary>
            public string Target;
        }

        static Phrase P(CommandType t, string text, float def = float.NaN, float sign = 1f) =>
            new Phrase { Type = t, Text = text, Default = def, Sign = sign };

        // An app-level action (camera, HUD, demo...): see AppActionIds.
        static Phrase A(string action, string text, float value = float.NaN) =>
            new Phrase { Type = CommandType.App, Text = text, Default = value, Sign = 1f, Target = action };

        /// <summary>Words ignored when they are not part of a phrase ("please", "the"...).</summary>
        public static readonly HashSet<string> Fillers = new HashSet<string>
        {
            "please", "the", "a", "an", "can", "could", "would", "will", "you", "hey", "ok", "okay",
            "percy", "robot", "buddy", "just", "now", "kindly", "um", "uh", "to", "my", "your", "some",
            "for", "is", "are", "be", "go", "and", "then", "little", "bit"
        };

        /// <summary>Unit words after a number (converted by the parser).</summary>
        public static readonly Dictionary<string, float> LengthUnitsToMetres = new Dictionary<string, float>
        {
            {"cm",0.01f},{"centimetre",0.01f},{"centimetres",0.01f},{"centimeter",0.01f},{"centimeters",0.01f},{"cms",0.01f},
            {"mm",0.001f},{"millimetre",0.001f},{"millimetres",0.001f},{"millimeter",0.001f},{"millimeters",0.001f},
            {"m",1f},{"metre",1f},{"metres",1f},{"meter",1f},{"meters",1f},
            {"inch",0.0254f},{"inches",0.0254f}
        };

        /// <summary>Other unit words that are simply skipped.</summary>
        public static readonly HashSet<string> OtherUnits = new HashSet<string>
        {
            "degrees", "degree", "deg", "degs", "minutes", "minute", "min", "mins", "seconds", "second", "secs", "sec"
        };

        /// <summary>Spoken object words → COCO class labels used by the detector.</summary>
        public static readonly Dictionary<string, string> Objects = new Dictionary<string, string>
        {
            {"phone","cell phone"},{"mobile","cell phone"},{"cell","cell phone"},{"cellphone","cell phone"},{"iphone","cell phone"},
            {"mug","cup"},{"cup","cup"},{"coffee","cup"},
            {"keyboard","keyboard"},{"mouse","mouse"},{"laptop","laptop"},{"computer","laptop"},
            {"book","book"},{"books","book"},{"notebook","book"},
            {"plant","potted plant"},{"flower","potted plant"},{"plants","potted plant"},
            {"monitor","tv"},{"screen","tv"},{"tv","tv"},{"display","tv"},
            {"toy","toy"},{"cube","toy"}
        };

        /// <summary>Spoken place words → NamedPlaces names.</summary>
        public static readonly Dictionary<string, string> Places = new Dictionary<string, string>
        {
            {"centre","centre"},{"center","centre"},{"middle","centre"},
            {"front","front"},{"dock","dock"},{"home","dock"},{"charger","dock"}
        };

        /// <summary>All phrases. Order breaks ties (earlier wins).</summary>
        public static readonly Phrase[] All =
        {
            P(CommandType.Stop, "stop"), P(CommandType.Stop, "freeze"), P(CommandType.Stop, "halt"),
            P(CommandType.Stop, "wait"), P(CommandType.Stop, "stop moving"),

            P(CommandType.Dock, "go to your dock"), P(CommandType.Dock, "go home"), P(CommandType.Dock, "charge yourself"),
            P(CommandType.Dock, "go charge"), P(CommandType.Dock, "dock"), P(CommandType.Dock, "return to base"),

            P(CommandType.ComeHere, "come here"), P(CommandType.ComeHere, "come to me"), P(CommandType.ComeHere, "over here"),

            P(CommandType.Spin, "do a #"), P(CommandType.Spin, "spin around", 360f), P(CommandType.Spin, "spin #"),
            P(CommandType.Spin, "spin", 360f), P(CommandType.Spin, "turn around", 180f), P(CommandType.Spin, "do a full turn", 360f),

            P(CommandType.Move, "forward #"), P(CommandType.Move, "move forward #"), P(CommandType.Move, "drive forward #"),
            P(CommandType.Move, "go forward", 10f), P(CommandType.Move, "back #", float.NaN, -1f),
            P(CommandType.Move, "go back #", float.NaN, -1f), P(CommandType.Move, "move back #", float.NaN, -1f),
            P(CommandType.Move, "backwards #", float.NaN, -1f), P(CommandType.Move, "reverse #", float.NaN, -1f),
            P(CommandType.Move, "back up", 5f, -1f),

            P(CommandType.Turn, "turn left #", float.NaN, -1f), P(CommandType.Turn, "turn right #"),
            P(CommandType.Turn, "turn left", 90f, -1f), P(CommandType.Turn, "turn right", 90f),

            P(CommandType.Explore, "explore"), P(CommandType.Explore, "look around"), P(CommandType.Explore, "patrol"),
            P(CommandType.Explore, "have a wander"), P(CommandType.Explore, "wander around"),
            P(CommandType.Explore, "explore for # seconds"), P(CommandType.Explore, "explore for # minutes"),

            P(CommandType.Find, "find my @o"), P(CommandType.Find, "where is my @o"), P(CommandType.Find, "look for @o"),
            P(CommandType.Find, "search for @o"),

            P(CommandType.GoTo, "go to the @p"), P(CommandType.GoTo, "drive to the @p"), P(CommandType.GoTo, "move to the @p"),
            P(CommandType.GoTo, "go near the @p"), P(CommandType.GoTo, "go next to the @p"), P(CommandType.GoTo, "go close to the @p"),
            P(CommandType.GoTo, "go over to the @p"), P(CommandType.GoTo, "approach the @p"),

            P(CommandType.Focus, "focus for # minutes"), P(CommandType.Focus, "start focus", 25f), P(CommandType.Focus, "focus mode", 25f),
            P(CommandType.Focus, "pomodoro", 25f), P(CommandType.Focus, "do not disturb", 25f), P(CommandType.Focus, "focus", 25f),
            P(CommandType.Focus, "focus #"),

            P(CommandType.EndFocus, "end focus"), P(CommandType.EndFocus, "stop focus"), P(CommandType.EndFocus, "im done"),
            P(CommandType.EndFocus, "finish focus"),

            P(CommandType.Break, "take a break"), P(CommandType.Break, "break time"), P(CommandType.Break, "break"),

            P(CommandType.Dance, "dance"), P(CommandType.Dance, "celebrate"), P(CommandType.Dance, "do a happy dance"),

            P(CommandType.Sleep, "go to sleep"), P(CommandType.Sleep, "nap"), P(CommandType.Sleep, "sleep"), P(CommandType.Sleep, "take a nap"),
            P(CommandType.Wake, "wake up"), P(CommandType.Wake, "wake"),

            P(CommandType.Battery, "hows your battery"), P(CommandType.Battery, "battery level"), P(CommandType.Battery, "battery"),
            P(CommandType.Battery, "how much charge"),

            P(CommandType.WhatDoYouSee, "what do you see"), P(CommandType.WhatDoYouSee, "whats in front of you"),
            P(CommandType.WhatDoYouSee, "what can you see"),

            P(CommandType.Remember, "what do you remember"), P(CommandType.Remember, "stats"), P(CommandType.Remember, "statistics"),
            P(CommandType.Remember, "what do you know"),

            P(CommandType.Privacy, "privacy mode"), P(CommandType.Privacy, "privacy"), P(CommandType.Privacy, "mute"),
            P(CommandType.Privacy, "stop listening"),
            P(CommandType.Unmute, "unmute"), P(CommandType.Unmute, "start listening"), P(CommandType.Unmute, "privacy off"),

            P(CommandType.Forget, "forget everything"), P(CommandType.Forget, "erase your memory"),
            P(CommandType.Confirm, "confirm"), P(CommandType.Confirm, "yes"), P(CommandType.Confirm, "yes do it"),

            P(CommandType.Name, "whats your name"), P(CommandType.Name, "who are you"),

            // Said, the E-STOP and presence set a state (saying "emergency stop" twice must not release it).
            P(CommandType.EStopToggle, "emergency stop", 1f), P(CommandType.EStopToggle, "e stop", 1f),
            P(CommandType.EStopToggle, "release emergency stop", 0f), P(CommandType.EStopToggle, "release the brake", 0f),
            P(CommandType.EStopToggle, "all clear", 0f),
            P(CommandType.PresenceToggle, "im back", 1f), P(CommandType.PresenceToggle, "im here", 1f),
            P(CommandType.PresenceToggle, "im leaving", 0f), P(CommandType.PresenceToggle, "be right back", 0f),
            P(CommandType.PresenceToggle, "im going away", 0f),
            P(CommandType.PhoneNotify, "simulate a notification"), P(CommandType.PhoneNotify, "phone notification"),
            P(CommandType.PhoneNotify, "my phone is ringing"),

            // App: everything on the control panel can be said too.
            A(AppActionIds.Demo, "start the demo"), A(AppActionIds.Demo, "run the demo"), A(AppActionIds.Demo, "show me a demo"),
            A(AppActionIds.DemoStop, "stop the demo"), A(AppActionIds.DemoStop, "end the demo"),
            A(AppActionIds.Tests, "run the tests"), A(AppActionIds.Tests, "run all tests"), A(AppActionIds.Tests, "test yourself"),
            A(AppActionIds.Help, "show help"), A(AppActionIds.Help, "help"), A(AppActionIds.Help, "what can i say"),
            A(AppActionIds.Help, "what can you do"),
            A(AppActionIds.HudHide, "hide the panels"), A(AppActionIds.HudHide, "hide the hud"),
            A(AppActionIds.HudShow, "show the panels"), A(AppActionIds.HudShow, "show the hud"),
            A(AppActionIds.Console, "open the console"), A(AppActionIds.Console, "show the console"),
            A(AppActionIds.Camera, "camera #"), A(AppActionIds.Camera, "view #"),
            A(AppActionIds.Camera, "person view", 1f), A(AppActionIds.Camera, "top down view", 2f), A(AppActionIds.Camera, "top view", 2f),
            A(AppActionIds.Camera, "follow view", 3f), A(AppActionIds.Camera, "robot view", 4f), A(AppActionIds.Camera, "your view", 4f),
            A(AppActionIds.Camera, "robot cam view", 4f),
            A(AppActionIds.CameraNext, "switch camera"), A(AppActionIds.CameraNext, "next camera"),
            A(AppActionIds.Detector, "switch detector"), A(AppActionIds.Detector, "use yolo"),
        };
    }
}
