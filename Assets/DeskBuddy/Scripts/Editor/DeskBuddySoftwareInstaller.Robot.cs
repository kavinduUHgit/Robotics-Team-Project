using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Sensors;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        // Sensor mounting (robot local space, metres). The front cliff sensors sit at the chassis'
        // front corners (±32 mm) rather than ±24 mm: then the sensor always reaches an edge before
        // the wheel axle unless the robot meets the edge at less than ~13° (see README).
        static readonly Vector3 CliffLeftPos = new Vector3(-0.032f, 0.010f, 0.050f);
        static readonly Vector3 CliffRightPos = new Vector3(0.032f, 0.010f, 0.050f);
        static readonly Vector3 CliffBackPos = new Vector3(0f, 0.010f, -0.050f);    // proposed hardware addition
        static readonly Vector3 ChargePadsPos = new Vector3(0f, 0.004f, 0.030f);     // pogo-pin pads under the chassis
        static readonly Quaternion FacingDown = Quaternion.Euler(90f, 0f, 0f);

        /// <summary>Robots built before the wide rear skid: give theirs the same dome (see the scene builder).</summary>
        static void WidenRearSkid(GameObject robot)
        {
            var skid = robot.transform.Find("Skid_Back");
            var ball = skid != null ? skid.GetComponent<SphereCollider>() : null;
            if (ball == null) return;
            ball.radius = DeskBuddySceneBuilder.RearSkidRadius;
            ball.center = DeskBuddySceneBuilder.RearSkidCentre;
        }

        /// <summary>On-board software on the PerceptBot prefab instance, then applied to the prefab asset.</summary>
        static void InstallRobot(DeskBuddyConfig cfg)
        {
            var robot = FindRoot("PerceptBot");
            if (robot == null)
            {
                Debug.LogWarning("[DeskBuddy] No PerceptBot in the scene: run DeskBuddy/Build Robot first.");
                return;
            }
            var sensors = EnsureChild(robot, "Sensors");

            // ---- sensors
            var sonar = Ensure<SonarHCSR04>(EnsureChild(sensors, "SonarOrigin"));
            sonar.config = cfg;
            var cliffL = InstallCliff(sensors, "CliffSensor_L", CliffLeftPos, "front-left", cfg);
            var cliffR = InstallCliff(sensors, "CliffSensor_R", CliffRightPos, "front-right", cfg);
            var cliffB = InstallCliff(sensors, "CliffSensor_B", CliffBackPos, "back", cfg);
            var ir = Ensure<IRBeaconReceiver>(EnsureChild(sensors, "IRReceiver"));
            ir.config = cfg;
            var pads = EnsureChild(sensors, "ChargePads").transform;
            pads.localPosition = ChargePadsPos;

            // ---- firmware
            var fw = Ensure<FirmwareLoop>(robot);
            fw.config = cfg;
            fw.wheelLeft = robot.transform.Find("Wheel_L").GetComponent<ArticulationBody>();
            fw.wheelRight = robot.transform.Find("Wheel_R").GetComponent<ArticulationBody>();
            fw.sonar = sonar;
            fw.cliffLeft = cliffL;
            fw.cliffRight = cliffR;
            fw.cliffBack = cliffB;
            fw.irReceiver = ir;
            fw.chargePads = pads;
            InstallAddOns(cfg, robot, fw);
            WidenRearSkid(robot);
            foreach (var name in new[] { "Wheel_L", "Wheel_R" })
                robot.transform.Find(name).GetComponent<ArticulationBody>().jointFriction = DeskBuddySceneBuilder.WheelJointFriction;

            RemoveByName(robot, "DiffDriveTest");     // replaced by ManualDriveSource (Phase 1)
            RemoveByName(robot, "PhysicsSmokeTest");
            DBGeo.SetLayerRecursive(robot, LayerMask.NameToLayer("Robot"));
            ApplyRobotPrefab(robot);
        }

        static CliffSensor InstallCliff(GameObject sensors, string name, Vector3 pos, string label, DeskBuddyConfig cfg)
        {
            var go = EnsureChild(sensors, name);
            go.transform.localPosition = pos;
            go.transform.localRotation = FacingDown;
            var c = Ensure<CliffSensor>(go);
            c.label = label;
            c.config = cfg;
            return c;
        }

        /// <summary>Remove a component by type name (for scripts that may already be deleted).</summary>
        static void RemoveByName(GameObject go, string typeName)
        {
            foreach (var c in go.GetComponents<Component>())
                if (c == null || c.GetType().Name == typeName)
                    if (c != null) Object.DestroyImmediate(c);
            // Missing-script entries (null components) from deleted files.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        }

        /// <summary>Save the instance's changes into Prefabs/PerceptBot.prefab so both stay identical.</summary>
        static void ApplyRobotPrefab(GameObject robot)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(robot) && PrefabUtility.HasPrefabInstanceAnyOverrides(robot, false))
                PrefabUtility.ApplyPrefabInstance(robot, InteractionMode.AutomatedAction);
        }
    }
}
