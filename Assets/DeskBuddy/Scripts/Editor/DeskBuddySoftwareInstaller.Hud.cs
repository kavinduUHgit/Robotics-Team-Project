using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using DeskBuddy.Perception;
using DeskBuddy.Testing;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const float Margin = 16f;

        /// <summary>
        /// Phase 7 HUD layout: status top-left, sensors under it, camera and minimap top-right,
        /// log bottom-left, voice bottom-right, captions top-centre with toasts under them;
        /// H toggles the panels. Plus the F1 demo director.
        /// </summary>
        static void InstallHudPolish(DeskBuddyConfig cfg, GameObject systems, GameObject app)
        {
            var hc = cfg.hud;
            var hud = EnsureChild(systems, "HUD");
            var brain = app.GetComponent<RobotBrain>();

            var statusGo = Place(EnsureChild(hud, "Status"), new Vector2(0f, 1f), new Vector2(Margin, -Margin), hc.statusSize);
            var status = Ensure<StatusPanel>(statusGo);
            status.config = cfg;
            status.brain = brain;
            status.expression = app.GetComponent<ExpressionController>();

            var sensorGo = Place(EnsureChild(hud, "Sensors"), new Vector2(0f, 1f),
                new Vector2(Margin, -2f * Margin - hc.statusSize.y), hc.sensorSize);
            var sensors = Ensure<SensorPanel>(sensorGo);
            sensors.config = cfg;
            sensors.brain = brain;

            var captionGo = Place(EnsureChild(hud, "Captions"), new Vector2(0.5f, 1f), new Vector2(0f, -Margin), hc.captionSize);
            var captions = Ensure<CaptionPanel>(captionGo);
            captions.config = cfg;
            var toasts = hud.transform.Find("Toasts");
            if (toasts != null) ((RectTransform)toasts).anchoredPosition = new Vector2(0f, -2f * Margin - hc.captionSize.y);

            var toggle = Ensure<HudToggle>(hud);
            toggle.panels = new[]
            {
                statusGo, sensorGo, Child(hud, "RobotCam"), Child(hud, "Minimap"), Child(hud, "EventLog"), Child(hud, "Voice")
            };

            var director = Ensure<DemoDirector>(app);
            director.config = cfg;
            director.brain = brain;
            director.voice = app.GetComponent<VoiceController>();
            director.manualDrive = Object.FindFirstObjectByType<ManualDriveSource>();
            director.captions = captions;

            // Test scenarios (F5 / DeskBuddy/Run All Scenarios).
            var runner = Ensure<ScenarioRunner>(app);
            runner.config = cfg;
            runner.brain = brain;
            runner.manualDrive = director.manualDrive;
            runner.perception = Object.FindFirstObjectByType<PerceptionSystem>();
            runner.captions = captions;
            runner.demo = director;

            // The props the test runner shuffles must not be static (static batching would leave
            // their meshes behind when they move).
            var props = GameObject.Find("Environment/Props");
            if (props != null)
                foreach (Transform t in props.transform)
                    if (System.Array.IndexOf(RandomDesk.Movable, t.name) >= 0 || t.name == "Laptop")
                        foreach (var child in t.GetComponentsInChildren<Transform>(true))
                            GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);

            // Overlays last so they draw on top.
            foreach (var name in new[] { "Captions", "Toasts", "Remember", "Console", "Help" })
            {
                var t = hud.transform.Find(name);
                if (t != null) t.SetAsLastSibling();
            }
        }

        static GameObject Child(GameObject parent, string name)
        {
            var t = parent.transform.Find(name);
            return t != null ? t.gameObject : null;
        }
    }
}
