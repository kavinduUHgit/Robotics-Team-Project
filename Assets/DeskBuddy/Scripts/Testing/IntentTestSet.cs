using DeskBuddy.Commands;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Labelled phrases for the intent parser: used by the EditMode tests and by scenario T9
    /// (intent accuracy). Includes typos, number words, fillers and "override".
    /// </summary>
    public static class IntentTestSet
    {
        /// <summary>One labelled phrase.</summary>
        public struct Case
        {
            /// <summary>What the user typed or said.</summary>
            public string Text;
            /// <summary>Expected command.</summary>
            public CommandType Type;
            /// <summary>Expected value (NaN = not checked).</summary>
            public float Value;
            /// <summary>Expected target (null = not checked).</summary>
            public string Target;
        }

        static Case C(string text, CommandType t, float value = float.NaN, string target = null) =>
            new Case { Text = text, Type = t, Value = value, Target = target };

        /// <summary>The phrase set.</summary>
        public static readonly Case[] All =
        {
            C("stop", CommandType.Stop), C("Freeze!", CommandType.Stop), C("halt", CommandType.Stop), C("wait", CommandType.Stop),
            C("go to your dock", CommandType.Dock), C("go home", CommandType.Dock), C("charge yourself", CommandType.Dock),
            C("go charge please", CommandType.Dock), C("go hom", CommandType.Dock),
            C("come here", CommandType.ComeHere), C("come to me", CommandType.ComeHere), C("over here Percy", CommandType.ComeHere),
            C("do a 360", CommandType.Spin, 360f), C("do a three sixty", CommandType.Spin, 360f), C("spin around", CommandType.Spin, 360f),
            C("turn around", CommandType.Spin, 180f), C("spin 90", CommandType.Spin, 90f), C("spin ninety", CommandType.Spin, 90f),
            C("spin one eighty", CommandType.Spin, 180f),
            C("forward 20 cm", CommandType.Move, 0.2f), C("go back 5 centimetres", CommandType.Move, -0.05f),
            C("move forward twenty five centimeters", CommandType.Move, 0.25f), C("forward 20cm", CommandType.Move, 0.2f),
            C("turn left 45 degrees", CommandType.Turn, -45f), C("turn right ninety degrees", CommandType.Turn, 90f),
            C("turn left", CommandType.Turn, -90f),
            C("explore", CommandType.Explore), C("look around", CommandType.Explore), C("patrol", CommandType.Explore),
            C("have a wander", CommandType.Explore), C("explor", CommandType.Explore),
            C("find my phone", CommandType.Find, float.NaN, "cell phone"), C("find my mug", CommandType.Find, float.NaN, "cup"),
            C("find my cup", CommandType.Find, float.NaN, "cup"), C("find my keyboard", CommandType.Find, float.NaN, "keyboard"),
            C("find my plant", CommandType.Find, float.NaN, "potted plant"), C("find my book", CommandType.Find, float.NaN, "book"),
            C("find my laptop", CommandType.Find, float.NaN, "laptop"), C("find my mouse", CommandType.Find, float.NaN, "mouse"),
            C("where is my fone", CommandType.Find, float.NaN, "cell phone"),
            C("go near mug", CommandType.GoTo, float.NaN, "cup"), C("go near the plant", CommandType.GoTo, float.NaN, "potted plant"),
            C("go next to my phone", CommandType.GoTo, float.NaN, "cell phone"), C("go close to the book", CommandType.GoTo, float.NaN, "book"),
            C("go to the mug", CommandType.GoTo, float.NaN, "cup"), C("go to the centre", CommandType.GoTo, float.NaN, "centre"),
            C("go to the center", CommandType.GoTo, float.NaN, "centre"), C("go to the plant", CommandType.GoTo, float.NaN, "potted plant"),
            C("focus for 25 minutes", CommandType.Focus, 25f), C("focus for ten minutes", CommandType.Focus, 10f),
            C("start focus", CommandType.Focus, 25f), C("pomodoro", CommandType.Focus, 25f), C("do not disturb", CommandType.Focus, 25f),
            C("end focus", CommandType.EndFocus), C("stop focus", CommandType.EndFocus), C("I'm done", CommandType.EndFocus),
            C("and focus.", CommandType.EndFocus),   // Whisper's usual mishearing of "end focus"
            C("take a break", CommandType.Break), C("break time", CommandType.Break),
            C("dance", CommandType.Dance), C("celebrate", CommandType.Dance), C("do a happy dance", CommandType.Dance),
            C("go to sleep", CommandType.Sleep), C("nap", CommandType.Sleep), C("wake up", CommandType.Wake),
            C("how's your battery?", CommandType.Battery), C("battery level", CommandType.Battery),
            C("what do you see", CommandType.WhatDoYouSee), C("what's in front of you", CommandType.WhatDoYouSee),
            C("what do you remember", CommandType.Remember), C("stats", CommandType.Remember),
            C("privacy mode", CommandType.Privacy), C("mute", CommandType.Privacy), C("stop listening", CommandType.Privacy),
            C("unmute", CommandType.Unmute),
            C("forget everything", CommandType.Forget), C("confirm", CommandType.Confirm),
            C("what's your name", CommandType.Name),
            C("override dance", CommandType.Dance), C("please could you spin around", CommandType.Spin, 360f),
            C("banana telephone sandwich", CommandType.Unknown), C("", CommandType.Unknown),

            // The control panel's words (hover text): each button can be said.
            C("emergency stop", CommandType.EStopToggle, 1f), C("all clear", CommandType.EStopToggle, 0f),
            C("release emergency stop", CommandType.EStopToggle, 0f), C("stop", CommandType.Stop),
            C("I'm leaving", CommandType.PresenceToggle, 0f), C("I'm back", CommandType.PresenceToggle, 1f),
            C("phone notification", CommandType.PhoneNotify), C("find my mouse", CommandType.Find, float.NaN, "mouse"),
            C("start the demo", CommandType.App, float.NaN, AppActionIds.Demo), C("stop the demo", CommandType.App, float.NaN, AppActionIds.DemoStop),
            C("run the tests", CommandType.App, float.NaN, AppActionIds.Tests), C("what can I say", CommandType.App, float.NaN, AppActionIds.Help),
            C("hide the panels", CommandType.App, float.NaN, AppActionIds.HudHide), C("show the panels", CommandType.App, float.NaN, AppActionIds.HudShow),
            C("open the console", CommandType.App, float.NaN, AppActionIds.Console), C("camera three", CommandType.App, 3f, AppActionIds.Camera),
            C("camera 2", CommandType.App, 2f, AppActionIds.Camera), C("next camera", CommandType.App, float.NaN, AppActionIds.CameraNext),
            C("switch detector", CommandType.App, float.NaN, AppActionIds.Detector),
            C("person view", CommandType.App, 1f, AppActionIds.Camera), C("robot view", CommandType.App, 4f, AppActionIds.Camera),
            C("top-down view", CommandType.App, 2f, AppActionIds.Camera),
            C("stop listening", CommandType.Privacy), C("forward 10 cm", CommandType.Move, 0.1f), C("back up", CommandType.Move, -0.05f),
        };
    }
}
