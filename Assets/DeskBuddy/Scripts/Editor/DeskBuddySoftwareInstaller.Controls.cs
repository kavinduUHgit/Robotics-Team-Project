using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using DeskBuddy.Testing;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>
        /// The control centre: its action catalogue on the app object, the panel bottom-left, and
        /// the event log and console moved to its right so nothing overlaps. Runs after the
        /// other HUD steps (it rearranges what they placed).
        /// </summary>
        static void InstallControlCentre(DeskBuddyConfig cfg, GameObject systems, GameObject app)
        {
            var hc = cfg.hud;
            var hud = EnsureChild(systems, "HUD");
            var brain = app.GetComponent<RobotBrain>();
            var voice = app.GetComponent<VoiceController>();

            var actions = Ensure<ControlActions>(app);
            actions.config = cfg;
            actions.brain = brain;
            actions.voice = voice;
            actions.demo = app.GetComponent<DemoDirector>();
            actions.cameras = Object.FindAnyObjectByType<CameraSwitcher>();
            actions.hudToggle = hud.GetComponent<HudToggle>();
            actions.help = hud.GetComponentInChildren<HelpPanel>(true);
            actions.console = hud.GetComponentInChildren<ConsolePanel>(true);
            actions.perception = Object.FindAnyObjectByType<PerceptionSystem>();
            if (actions.help != null) actions.help.actions = actions;

            var panelGo = Place(EnsureChild(hud, "Controls"), Vector2.zero, new Vector2(Margin, Margin), hc.controlSize);
            var panel = Ensure<ControlPanel>(panelGo);
            panel.config = cfg;
            panel.actions = actions;
            panel.brain = brain;
            panel.voice = voice;

            // Event log and console: right of the control panel, left of the right-hand column.
            float left = 2f * Margin + hc.controlSize.x;
            float right = Margin + hc.voicePanelSize.x + Margin;
            float width = hc.referenceResolution.x - left - right;
            var log = Child(hud, "EventLog");
            float logHeight = 0f;
            if (log != null)
            {
                var rt = (RectTransform)log.transform;
                rt.anchoredPosition = new Vector2(left, Margin);
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
                logHeight = rt.sizeDelta.y;
            }
            var console = Child(hud, "Console");
            if (console != null)
            {
                var rt = (RectTransform)console.transform;
                rt.anchoredPosition = new Vector2(left, 2f * Margin + logHeight);
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            }

            // Overlays stay on top of the new panel.
            foreach (var name in new[] { "Captions", "Toasts", "Remember", "Console", "Help" })
            {
                var t = hud.transform.Find(name);
                if (t != null) t.SetAsLastSibling();
            }
        }
    }
}
