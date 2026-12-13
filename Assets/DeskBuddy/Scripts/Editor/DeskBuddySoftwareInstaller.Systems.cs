using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Scene-side software: bootstrap, world helpers, companion app, HUD, tests.</summary>
        static void InstallSystems(DeskBuddyConfig cfg)
        {
            var systems = EnsureRoot("Systems");
            Ensure<DeskBuddyBootstrap>(systems).config = cfg;

            var robot = FindRoot("PerceptBot");
            var firmware = robot != null ? robot.GetComponent<FirmwareLoop>() : null;

            InstallDock(cfg);

            // ---- companion app (runs on the laptop/phone in the real design)
            var app = EnsureChild(systems, "CompanionApp");
            var manual = Ensure<ManualDriveSource>(app);
            manual.config = cfg;
            manual.robot = firmware;
        }

        /// <summary>Dock: contact detection, charge LED and the IR beacon.</summary>
        static void InstallDock(DeskBuddyConfig cfg)
        {
            var env = FindRoot("Environment");
            var dockT = env != null ? env.transform.Find("Dock") : null;
            if (dockT == null)
            {
                Debug.LogWarning("[DeskBuddy] Environment/Dock not found.");
                return;
            }
            var dock = dockT.gameObject;
            var station = Ensure<DockStation>(dock);
            station.contactLeft = dockT.Find("Contact_L");
            station.contactRight = dockT.Find("Contact_R");
            var trigger = dockT.Find("DockTrigger");
            station.dockTrigger = trigger != null ? trigger.GetComponent<Collider>() : null;
            var led = dockT.Find("ChargeLED");
            station.chargeLed = led != null ? led.GetComponent<Renderer>() : null;
            var glow = led != null ? led.Find("Glow") : null;
            station.chargeGlow = glow != null ? glow.gameObject : null;

            var beaconT = dockT.Find("IRWindow/IRBeacon") ?? dockT.Find("IRBeacon");
            if (beaconT != null)
            {
                var beacon = Ensure<DockBeacon>(beaconT.gameObject);
                beacon.config = cfg;
                beacon.dockFrame = dockT;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(dock) && PrefabUtility.IsOutermostPrefabInstanceRoot(dock) &&
                PrefabUtility.HasPrefabInstanceAnyOverrides(dock, false))
                PrefabUtility.ApplyPrefabInstance(dock, InteractionMode.AutomatedAction);
        }
    }
}
