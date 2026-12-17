using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using DeskBuddy.Testing;
using DeskBuddy.Voice;
using UnityEngine;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Everything the user can do, in one catalogue: robot commands (sent as CommandSource.Panel,
    /// through the same router, priorities and safety as voice and keys) and app actions
    /// (cameras, HUD, help, demo, tests, detector). The control panel and the help overlay are
    /// built from it, and the app-level voice phrases ("camera 2", "start the demo") land here.
    /// </summary>
    public class ControlActions : ConfiguredBehaviour
    {
        [Tooltip("Where robot commands go.")] public RobotBrain brain;
        [Tooltip("Voice (talk, privacy).")] public VoiceController voice;
        [Tooltip("Scripted demo (F1).")] public DemoDirector demo;
        [Tooltip("Cameras (1-4).")] public CameraSwitcher cameras;
        [Tooltip("Panel show / hide (H).")] public HudToggle hudToggle;
        [Tooltip("Help overlay (?).")] public HelpPanel help;
        [Tooltip("Text console (`).")] public ConsolePanel console;
        [Tooltip("Object detector switch (T).")] public PerceptionSystem perception;

        /// <summary>Tab names, in order.</summary>
        public static readonly string[] Groups = { "Drive", "Buddy", "Find", "View", "System" };

        readonly List<ControlAction> _all = new List<ControlAction>();

        /// <summary>All actions, in tab and button order.</summary>
        public IReadOnlyList<ControlAction> All
        {
            get
            {
                if (_all.Count == 0) Build();
                return _all;
            }
        }

        void OnEnable() => TextCommandInterpreter.AppRequested += RunApp;
        void OnDisable() => TextCommandInterpreter.AppRequested -= RunApp;

        bool Ready => brain != null && brain.Ready;
        BlackBoard Bb => brain.BlackBoard;

        /// <summary>Send a robot command from the panel.</summary>
        public void Send(CommandType type, float value = float.NaN, string target = null)
        {
            if (Ready) brain.Submit(new Command(type, CommandSource.Panel, value, target));
        }

        void Add(string group, string label, string key, string say, System.Action run,
                 System.Func<bool> isOn = null, string onLabel = null, System.Func<bool> available = null) =>
            _all.Add(new ControlAction
            {
                Group = group, Label = label, Key = key, Say = say, Run = run, IsOn = isOn, OnLabel = onLabel, IsAvailable = available
            });

        void Build()
        {
            const string drive = "Drive", buddy = "Buddy", find = "Find", view = "View", sys = "System";
            Add(drive, "Go to dock", "G", "go home", () => Send(CommandType.Dock));
            Add(drive, "Come here", "C", "come here", () => Send(CommandType.ComeHere));
            Add(drive, "Explore", "E", "explore", () => Send(CommandType.Explore));
            Add(drive, "Turn left", null, "turn left", () => Send(CommandType.Turn, -90f));
            Add(drive, "Spin 360°", "R", "do a 360", () => Send(CommandType.Spin, 360f));
            Add(drive, "Turn right", null, "turn right", () => Send(CommandType.Turn, 90f));
            Add(drive, "Forward 10 cm", null, "forward 10 cm", () => Send(CommandType.Move, 0.10f));
            Add(drive, "Stop", null, "stop", () => Send(CommandType.Stop));
            Add(drive, "Back 5 cm", null, "back up", () => Send(CommandType.Move, -0.05f));

            Add(buddy, "Focus 25 min", "F", "focus for 25 minutes", () => Send(CommandType.Focus, 25f), () => Ready && Bb.Focusing);
            Add(buddy, "End focus", null, "end focus", () => Send(CommandType.EndFocus));
            Add(buddy, "Take a break", "B", "take a break", () => Send(CommandType.Break));
            Add(buddy, "Dance", "J", "dance", () => Send(CommandType.Dance));
            Add(buddy, "Sleep", "Z", "go to sleep / wake up",
                () => Send(Ready && Bb.Sleeping ? CommandType.Wake : CommandType.Sleep), () => Ready && Bb.Sleeping, "Wake up");
            Add(buddy, "Battery", null, "how's your battery", () => Send(CommandType.Battery));
            Add(buddy, "What do you see?", null, "what do you see", () => Send(CommandType.WhatDoYouSee));
            Add(buddy, "Memory", null, "what do you remember", () => Send(CommandType.Remember));
            Add(buddy, "Your name?", null, "what's your name", () => Send(CommandType.Name));

            foreach (var o in new[] { ("Phone", "cell phone"), ("Mug", "cup"), ("Keyboard", "keyboard"), ("Mouse", "mouse"),
                                      ("Laptop", "laptop"), ("Book", "book"), ("Plant", "potted plant"), ("Monitor", "tv") })
            {
                var label = o.Item2;
                Add(find, "Find " + o.Item1.ToLowerInvariant(), null, "find my " + o.Item1.ToLowerInvariant(), () => Send(CommandType.Find, float.NaN, label));
            }
            Add(find, "Go to centre", null, "go to the centre", () => Send(CommandType.GoTo, float.NaN, "centre"));

            string[] camNames = cameras != null ? cameras.labels : new[] { "Person", "Top-down", "Follow", "Robot cam" };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                Add(view, i < camNames.Length ? camNames[i] + " view" : "Camera " + (i + 1), (i + 1).ToString(), "camera " + (i + 1),
                    () => SelectCamera(index), () => cameras != null && cameras.Current == index);
            }
            Add(view, "Hide panels", "H", "hide the panels / show the panels",
                () => SetPanels(hudToggle == null || !hudToggle.Visible), () => hudToggle != null && !hudToggle.Visible, "Show panels");
            Add(view, "Console", "`", "open the console", () => console?.SetOpen(!console.Open), () => console != null && console.Open);
            Add(view, "Help", "?", "what can I say", () => help?.Toggle());

            Add(sys, "Run demo", "F1", "start the demo / stop the demo",
                () => { if (demo == null) return; if (demo.Running) demo.Abort("Demo stopped"); else demo.StartDemo(); },
                () => demo != null && demo.Running, "Stop demo");
            Add(sys, "Run all tests", "F5", "run the tests", RunTests, () => ScenarioRunner.Instance != null && ScenarioRunner.Instance.Running);
            Add(sys, "Switch detector", "T", "switch detector", () => perception?.Toggle());
            Add(sys, "Mute mic", "M", "privacy mode / unmute", () => voice?.TogglePrivacy(), () => Ready && Bb.PrivacyMode, "Unmute mic");
            Add(sys, "User away", "U", "I'm leaving / I'm back",
                () => Send(CommandType.PresenceToggle), () => Ready && Bb.Presence != null && !Bb.Presence.Present, "User back");
            Add(sys, "Phone rings", "N", "phone notification", () => Send(CommandType.PhoneNotify));
            Add(sys, "Forget all", null, "forget everything (then: confirm)", () => Send(CommandType.Forget));
            Add(sys, "Confirm", null, "confirm", () => Send(CommandType.Confirm));
        }

        void SelectCamera(int index)
        {
            if (cameras != null && index >= 0 && index < cameras.views.Length) cameras.Select(index);
        }

        void SetPanels(bool visible)
        {
            if (hudToggle != null) hudToggle.SetVisible(visible);
        }

        void RunTests()
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return;
            if (r.Running) Toasts.Show("The tests are already running", ToastKind.Info);
            else r.StartRun(null, 1f);
        }

        /// <summary>An app action asked for by voice or the console (see AppActionIds).</summary>
        void RunApp(string id, float value)
        {
            switch (id)
            {
                case AppActionIds.Demo: if (demo != null && !demo.Running) demo.StartDemo(); break;
                case AppActionIds.DemoStop: if (demo != null && demo.Running) demo.Abort("Demo stopped"); break;
                case AppActionIds.Tests: RunTests(); break;
                case AppActionIds.Help: help?.Toggle(); break;
                case AppActionIds.HudShow: SetPanels(true); break;
                case AppActionIds.HudHide: SetPanels(false); break;
                case AppActionIds.Console: console?.SetOpen(!console.Open); break;
                case AppActionIds.Camera: SelectCamera(float.IsNaN(value) ? 0 : Mathf.RoundToInt(value) - 1); break;
                case AppActionIds.CameraNext: if (cameras != null) SelectCamera((cameras.Current + 1) % cameras.views.Length); break;
                case AppActionIds.Detector: perception?.Toggle(); break;
            }
        }
    }
}
