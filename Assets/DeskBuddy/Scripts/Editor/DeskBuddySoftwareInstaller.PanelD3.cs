using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Bridge;
using DeskBuddy.Face;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.UI;
using DeskBuddy.UI.V2;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.EditorTools
{
    /// <summary>Phase 12: the UI Toolkit control panel v2 (PanelSettings + theme + UIDocument + wiring).</summary>
    public static partial class DeskBuddySoftwareInstaller
    {
        const string UiDir = "Assets/DeskBuddy/UI";
        const string ThemePath = UiDir + "/DeskBuddyTheme.tss";
        const string PanelSettingsPath = UiDir + "/ControlPanelV2Settings.asset";
        const string UxmlPath = UiDir + "/ControlPanelV2.uxml";

        static void InstallPanelD3(GameObject app, GameObject robot, RoomEnvironment room)
        {
            if (!System.IO.File.Exists(ThemePath))
            {
                System.IO.File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath);
            }
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.match = 0.5f;
            settings.sortingOrder = 10;
            EditorUtility.SetDirty(settings);

            var go = GameObject.Find("ControlPanelV2") ?? new GameObject("ControlPanelV2");
            var doc = Ensure<UIDocument>(go);
            doc.panelSettings = settings;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            var p = Ensure<ControlPanelV2>(go);
            p.brain = app.GetComponent<RobotBrain>();
            p.firmware = robot.GetComponentInChildren<FirmwareLoop>(true) ?? Object.FindFirstObjectByType<FirmwareLoop>();
            p.bridge = app.GetComponent<PbpBridge>();
            p.face = app.GetComponent<FaceController>();
            p.actions = app.GetComponent<ActionServer>();
            p.attention = app.GetComponent<AttentionManager>();
            p.lookAt = app.GetComponent<LookAtController>();
            var b = p.bridge;
            if (b != null)
            {
                p.tof = b.tof; p.irLeft = b.irLeft; p.irRight = b.irRight; p.imu = b.imu; p.touch = b.touch; p.mics = b.mics;
                p.neck = b.neck; p.robotCamera = b.robotCamera; p.thermal = b.thermal;
            }
            p.room = room;
            p.legacyHud = Object.FindFirstObjectByType<HudToggle>(FindObjectsInactive.Include);
            // The v2 palette replaces the legacy console on ` (both would open otherwise).
            var console = Object.FindFirstObjectByType<ConsolePanel>(FindObjectsInactive.Include);
            if (console != null) { console.enabled = false; EditorUtility.SetDirty(console); }
            EditorUtility.SetDirty(p);
            EditorUtility.SetDirty(doc);

            // P13: F6 synthetic detector data.
            var synth = Ensure<DeskBuddy.Training.SyntheticDataCapture>(app);
            synth.config = p.brain != null ? p.brain.config : AssetDatabase.LoadAssetAtPath<DeskBuddy.Core.DeskBuddyConfig>("Assets/DeskBuddy/Config/DeskBuddyConfig.asset");
            synth.lights = Object.FindFirstObjectByType<LightingPresets>();
            EditorUtility.SetDirty(synth);
        }
    }
}
