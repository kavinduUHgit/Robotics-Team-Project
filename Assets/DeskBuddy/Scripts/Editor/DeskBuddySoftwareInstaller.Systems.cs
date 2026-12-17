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

            var robot = FindRoot(RobotRootName);
            var firmware = robot != null ? robot.GetComponent<FirmwareLoop>() : null;

            InstallDock(cfg);

            // ---- ground truth for metrics/tests/minimap ghost (never read by the brain)
            var oracle = Ensure<SimulationOracle>(EnsureChild(systems, "SimulationOracle"));
            oracle.robot = robot != null ? robot.transform : null;

            // ---- companion app (runs on the laptop/phone in the real design)
            var app = EnsureChild(systems, "CompanionApp");
            var manual = Ensure<ManualDriveSource>(app);
            manual.config = cfg;
            manual.robot = firmware;
            InstallBrain(cfg, app, firmware, manual);
            InstallVoice(cfg, app, robot);
            InstallHud(cfg, systems);
            InstallCompanionHud(cfg, systems, app);
            InstallPerception(cfg, systems, app, robot);
            InstallDockMarker(cfg, app, robot);
            InstallPersonality(cfg, systems, app, robot);
            InstallHudPolish(cfg, systems, app);
            InstallControlCentre(cfg, systems, app);
            if (IsD3 && robot != null) InstallSystemsD3(app, robot);
            PlaceRobotOnDock(robot, cfg);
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

            // Guide rails are glossy moulded plastic: a tyre touching one slides along the funnel.
            foreach (var railName in new[] { "GuideRail_L", "GuideRail_R" })
            {
                var rail = dockT.Find(railName);
                var col = rail != null ? rail.GetComponent<Collider>() : null;
                if (col != null) col.sharedMaterial = DeskBuddyMaterials.PM("PM_SlickPlastic");
                if (rail != null) AddRailFlare(rail, railName.EndsWith("_L") ? -1f : 1f);
            }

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

        const float FlareLength = 0.03f;     // m, lead-in length
        const float FlareAngle = 35f;        // deg outward from the rail line

        /// <summary>
        /// Adds a short angled lead-in at the mouth of a dock guide rail, like the flared entry on a real
        /// charging dock: a tyre that arrives a little off-centre slides along it instead of jamming on the
        /// blunt end of the rail. outwardSign is the sign of the rail's local X that points away from the slot.
        /// </summary>
        static void AddRailFlare(Transform rail, float outwardSign)
        {
            var box = rail.GetComponent<BoxCollider>();
            if (box == null) return;
            var flareT = rail.Find("Flare");
            if (flareT == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Flare";
                flareT = go.transform;
                flareT.SetParent(rail, false);
            }
            float a = FlareAngle * Mathf.Deg2Rad;
            float end = box.center.z + box.size.z * 0.5f;     // local +Z end faces the dock entrance
            flareT.localRotation = Quaternion.Euler(0f, outwardSign * FlareAngle, 0f);
            flareT.localPosition = new Vector3(box.center.x + outwardSign * Mathf.Sin(a) * FlareLength * 0.5f,
                                               box.center.y, end + Mathf.Cos(a) * FlareLength * 0.5f);
            flareT.localScale = new Vector3(box.size.x, box.size.y, FlareLength);
            var mr = rail.GetComponent<MeshRenderer>();
            if (mr != null) flareT.GetComponent<MeshRenderer>().sharedMaterial = mr.sharedMaterial;
            flareT.GetComponent<BoxCollider>().sharedMaterial = DeskBuddyMaterials.PM("PM_SlickPlastic");
            flareT.gameObject.isStatic = rail.gameObject.isStatic;
        }
    }
}
