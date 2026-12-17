using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Sensors;
using DeskBuddy.Testing;
using DeskBuddy.UI;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Plate thickness of Dock_D3: a docked D3 stands on it (m).</summary>
        const float D3DockPlate = 0.004f;
        /// <summary>Size of the D3 status-LED overlay on the RGB bar (m), until the LED driver (P2) owns the bar.</summary>
        static readonly Vector3 D3StatusLedSize = new Vector3(0.030f, 0.002f, 1f);

        /// <summary>True when the open scene holds the D3 robot (DeskBuddy.unity); false in the D2 legacy scene.</summary>
        static bool IsD3 => FindRoot(D3RobotBuilder.RobotName) != null;

        /// <summary>Name of the robot root in the open scene.</summary>
        static string RobotRootName => IsD3 ? D3RobotBuilder.RobotName : "PerceptBot";

        /// <summary>The config set of the open scene: Config/D3 for D3, Config for the D2 legacy scene.</summary>
        static DeskBuddyConfig ConfigsForScene() => IsD3 ? D3ConfigBuilder.Ensure() : EnsureConfigs();

        /// <summary>On-board software of the D3: sensors at the CAD mounts, firmware with track links, neck firmware.</summary>
        static void InstallRobotD3(DeskBuddyConfig cfg)
        {
            var robot = FindRoot(D3RobotBuilder.RobotName);
            var hw = D3ConfigBuilder.Hardware();
            var root = robot.transform;
            var sensors = EnsureChild(robot, "Sensors");

            var fl = InstallCliffAt(sensors, root, "CliffSensor_FL", "Mount_Cliff_FL", "front-left", cfg);
            var fr = InstallCliffAt(sensors, root, "CliffSensor_FR", "Mount_Cliff_FR", "front-right", cfg);
            var rl = InstallCliffAt(sensors, root, "CliffSensor_RL", "Mount_Cliff_RL", "rear-left", cfg);
            var rr = InstallCliffAt(sensors, root, "CliffSensor_RR", "Mount_Cliff_RR", "rear-right", cfg);
            var tofGo = AtMount(EnsureChild(sensors, "ToF_VL53L5CX"), root, "Mount_ToF");
            var tof = Ensure<TofVL53L5CX>(tofGo); tof.config = cfg;
            var imuGo = AtMount(EnsureChild(sensors, "IMU_ICM42688"), root, "Mount_IMU");
            var gyro = Ensure<GyroMPU6050>(imuGo); gyro.config = cfg;   // D3 IMU model arrives in P2

            var fw = Ensure<FirmwareLoop>(robot);
            fw.config = cfg;
            fw.wheelLeft = Link(root, "Sprocket_L_Rear");
            fw.wheelRight = Link(root, "Sprocket_R_Rear");
            fw.trackLinksLeft = new[] { Link(root, "Sprocket_L_Front"), Link(root, "RoadWheel_L_F"), Link(root, "RoadWheel_L_B") };
            fw.trackLinksRight = new[] { Link(root, "Sprocket_R_Front"), Link(root, "RoadWheel_R_F"), Link(root, "RoadWheel_R_B") };
            fw.sonar = null;          // D3 has no sonar: the ToF covers the front
            fw.irReceiver = null;     // and no IR beacon receiver (AprilTag docking)
            fw.lidar = null;
            fw.cliffLeft = fl;
            fw.cliffRight = fr;
            fw.cliffBack = rl;
            fw.cliffBackRight = rr;
            fw.tof = tof;
            fw.gyro = gyro;
            fw.chargePads = sensors.transform.Find("ChargePads");

            var neck = Ensure<NeckFirmware>(robot);
            neck.hardware = hw;
            neck.servos = robot.GetComponent<NeckServos>();
            neck.firmware = fw;

            EnsureD3StatusLed(robot);
            DBGeo.SetLayerRecursive(robot, LayerMask.NameToLayer("Robot"));
            ApplyRobotPrefab(robot);
        }

        /// <summary>Scene-side D3 wiring: neck keys, camera/fall-detector names.</summary>
        static void InstallSystemsD3(GameObject app, GameObject robot)
        {
            var keys = app.GetComponent<KeyboardCommandSource>();
            var neckKeys = Ensure<NeckKeyboardSource>(app);
            neckKeys.neck = robot.GetComponent<NeckFirmware>();
            neckKeys.keyboard = keys;
            foreach (var f in Object.FindObjectsByType<FollowCam>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { f.targetName = D3RobotBuilder.RobotName; EditorUtility.SetDirty(f); }
            foreach (var f in Object.FindObjectsByType<FallDetector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { f.robotName = D3RobotBuilder.RobotName; EditorUtility.SetDirty(f); }
        }

        /// <summary>The status LED: an overlay on the RGB bar (the expression controller colours it).</summary>
        static void EnsureD3StatusLed(GameObject robot)
        {
            var led = robot.transform.Find("StatusLED");
            if (led == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "StatusLED";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(robot.transform, false);
                led = go.transform;
            }
            var bar = D3RobotBuilder.LocalBounds(robot.transform, "RGB_LED_Bar");
            led.localPosition = new Vector3(0f, bar.center.y, bar.max.z + 0.0001f);
            led.localRotation = Quaternion.Euler(0f, 180f, 0f);
            led.localScale = D3StatusLedSize;
        }

        static CliffSensor InstallCliffAt(GameObject sensors, Transform root, string name, string mount, string label, DeskBuddyConfig cfg)
        {
            var go = AtMount(EnsureChild(sensors, name), root, mount);
            var c = Ensure<CliffSensor>(go);
            c.label = label;
            c.config = cfg;
            return c;
        }

        static GameObject AtMount(GameObject go, Transform root, string mount)
        {
            var m = D3RobotBuilder.FindDeep(root, mount);
            go.transform.SetPositionAndRotation(m.position, m.rotation);
            return go;
        }

        static ArticulationBody Link(Transform root, string name) => D3RobotBuilder.FindDeep(root, name).GetComponent<ArticulationBody>();

        /// <summary>Root height of a docked robot: on the D3 dock plate, or the D2 value.</summary>
        static float DockedY(GameObject robot)
        {
            if (!IsD3) return DockedRootY;
            var dock = GameObject.Find("Environment/Dock");
            return (dock != null ? dock.transform.position.y : DeskBuddySceneBuilder.DT) + D3DockPlate;
        }
    }
}
