using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Robot height on the dock plate (desk top 0.75 + 6 mm plate + clearance).</summary>
        const float DockedRootY = 0.757f;

        /// <summary>Companion-app brain plus hotkeys.</summary>
        static void InstallBrain(DeskBuddyConfig cfg, GameObject app, FirmwareLoop firmware, ManualDriveSource manual)
        {
            var brain = Ensure<RobotBrain>(app);
            brain.config = cfg;
            brain.robot = firmware;
            brain.manualDrive = manual;
            var keys = Ensure<KeyboardCommandSource>(app);
            keys.brain = brain;
        }

        /// <summary>Screen-space HUD canvas (Phase 7 fills in the rest of the panels).</summary>
        static void InstallHud(DeskBuddyConfig cfg, GameObject systems)
        {
            var hudGo = EnsureChild(systems, "HUD");
            var canvas = Ensure<Canvas>(hudGo);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = Ensure<CanvasScaler>(hudGo);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = cfg.hud.referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            Ensure<GraphicRaycaster>(hudGo);

            var logGo = EnsureChild(hudGo, "EventLog");
            var rt = Ensure<RectTransform>(logGo);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(16f, 16f);
            float lineHeight = cfg.hud.fontSize * 1.25f;
            rt.sizeDelta = new Vector2(cfg.hud.logWidth, cfg.hud.logLines * lineHeight + 2f * cfg.hud.padding);
            Ensure<EventLogPanel>(logGo).config = cfg;

            // Minimap, top-right.
            var mapGo = EnsureChild(hudGo, "Minimap");
            var mrt = Ensure<RectTransform>(mapGo);
            mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 1f);
            mrt.pivot = new Vector2(1f, 1f);
            mrt.anchoredPosition = new Vector2(-16f, -16f);
            mrt.sizeDelta = cfg.hud.minimapSize;
            var minimap = Ensure<MinimapPanel>(mapGo);
            minimap.config = cfg;
            minimap.brain = systems.GetComponentInChildren<RobotBrain>(true);
        }

        /// <summary>
        /// "Fresh Play → the robot wakes on the dock" (spec, definition of done): put the robot's
        /// scene instance on the dock, facing in, pads on the contacts.
        /// </summary>
        static void PlaceRobotOnDock(GameObject robot, DeskBuddyConfig cfg)
        {
            if (robot == null) return;
            var p = cfg.nav.dockPose;
            robot.transform.SetPositionAndRotation(new Vector3(p.x, DockedY(robot), p.y),
                Quaternion.Euler(0f, cfg.nav.dockHeadingDeg, 0f));
        }
    }
}
