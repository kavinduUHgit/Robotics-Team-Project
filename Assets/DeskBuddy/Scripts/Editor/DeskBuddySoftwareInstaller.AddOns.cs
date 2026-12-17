using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Sensors;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        // Add-on module sizes (m), from the parts' datasheets.
        static readonly Vector3 TofBoardSize = new Vector3(0.014f, 0.010f, 0.0015f);      // VL53L5CX breakout
        static readonly Vector3 TofChipSize = new Vector3(0.0064f, 0.003f, 0.0015f);
        static readonly Vector3 ImuBoardSize = new Vector3(0.016f, 0.0016f, 0.012f);      // MPU-6050 breakout
        const float AddOnGap = 0.0005f;   // keeps the add-ons from z-fighting with the body

        /// <summary>
        /// The three add-on sensors, bolted onto the original PerceptBot without changing any of its
        /// parts: a 360° LiDAR in a styled turret on the front top bracket (over the centre of mass,
        /// forward of the status LED, under the dock marker), a multizone ToF breakout on the front plate below the sonar,
        /// tilted down, and an IMU breakout on the Arduino. The LiDAR has a collider (it raises the
        /// robot's height); the firmware adds the modules' mass to the body and their current to the
        /// battery load, because a real robot pays both. Their mounting (heights, offsets) is measured here and
        /// written into RobotConfig, like calibrating a real robot once with a ruler.
        /// Each can be switched off in RobotConfig (hasLidar, hasTof, hasGyro).
        /// </summary>
        static void InstallAddOns(DeskBuddyConfig cfg, GameObject robot, FirmwareLoop fw)
        {
            var sensors = EnsureChild(robot, "Sensors");
            var root = robot.transform;
            var visual = root.Find("Visual");
            // Everything is measured in the robot's own frame (x right, y up, z forward), so the
            // result doesn't depend on where the robot happens to stand or face.
            var body = LocalBounds(root, visual != null ? visual.gameObject : robot);
            float rootAboveSurface = root.position.y - SurfaceBelow(root.position);

            // ---- LiDAR: an LD06-class scanner inside a styled turret on the front top bracket, over
            // the centre of mass and just ahead of the status LED (which stays visible behind it).
            var rc = cfg.robot;
            var lidar = EnsureChild(sensors, "Lidar_LD06");
            float baseY = body.max.y;
            float scanY = baseY + TurretScanHeight;
            lidar.transform.localPosition = new Vector3(0f, scanY, rc.lidarForward);
            lidar.transform.localRotation = Quaternion.identity;
            BuildLidarTurret(lidar, root, new Vector3(0f, baseY, rc.lidarForward));
            rc.lidarHeight = scanY + rootAboveSurface;

            // ---- ToF: breakout on the front plate, below the sonar, between the cliff sensors.
            var frontPlate = visual != null ? visual.Find("Front_Plate") : null;
            var fp = frontPlate != null ? LocalBounds(root, frontPlate.gameObject) : body;
            float tofY = fp.min.y + TofBoardSize.y * 0.5f + 0.002f;
            float tofZ = fp.max.z + TofBoardSize.z + AddOnGap;
            var tof = EnsureChild(sensors, "ToF_VL53L5CX");
            tof.transform.localPosition = new Vector3(0f, tofY, tofZ);
            tof.transform.localRotation = Quaternion.Euler(cfg.sensors.tofTiltDown, 0f, 0f);
            var board = Part(tof, "Board", PrimitiveType.Cube, "M_PCB_Blue");
            PlaceLocal(board.transform, root, new Vector3(0f, tofY, tofZ - TofBoardSize.z * 0.5f), TofBoardSize);
            var chip = Part(tof, "Sensor", PrimitiveType.Cube, "M_Plastic_Black_Matte");
            PlaceLocal(chip.transform, root, new Vector3(0f, tofY, tofZ + TofChipSize.z * 0.5f), TofChipSize);
            rc.tofForward = tofZ;
            rc.tofHeight = tofY + rootAboveSurface;

            // ---- Gyro: breakout on top of the Arduino (inside the body, hidden like the real one).
            var nano = visual != null ? visual.Find("Arduino_Nano") : null;
            var nb = nano != null ? LocalBounds(root, nano.gameObject) : body;
            var imu = EnsureChild(sensors, "IMU_MPU6050");
            imu.transform.localPosition = new Vector3(nb.center.x, nb.max.y + ImuBoardSize.y * 0.5f + AddOnGap, nb.max.z - ImuBoardSize.z * 0.5f);
            imu.transform.localRotation = Quaternion.identity;
            var imuBoard = Part(imu, "Board", PrimitiveType.Cube, "M_PCB_Teal");
            PlaceLocal(imuBoard.transform, root, imu.transform.localPosition, ImuBoardSize);

            // ---- components
            var l = Ensure<LidarLD06>(lidar); l.config = cfg;
            var t = Ensure<TofVL53L5CX>(tof); t.config = cfg;
            var g = Ensure<GyroMPU6050>(imu); g.config = cfg;
            fw.lidar = l;
            fw.tof = t;
            fw.gyro = g;
            EditorUtility.SetDirty(rc);
            Debug.Log($"[DeskBuddy] Add-on sensors: LiDAR scan plane {rc.lidarHeight * 1000f:F0} mm above the desk, " +
                      $"top {(baseY + TurretTop + rootAboveSurface) * 1000f:F0} mm; ToF {rc.tofHeight * 1000f:F0} mm up, " +
                      $"{rc.tofForward * 1000f:F0} mm ahead.");
        }

        static GameObject Part(GameObject parent, string name, PrimitiveType shape, string material)
        {
            var go = EnsureChild(parent, name);
            MeshFrom(go, shape);
            Ensure<MeshRenderer>(go).sharedMaterial = DeskBuddyMaterials.M(material);
            NoCollider(go);
            return go;
        }

        /// <summary>Place a part by its position in the robot root's frame and its world size.</summary>
        static void PlaceLocal(Transform t, Transform root, Vector3 rootLocal, Vector3 size)
        {
            t.SetPositionAndRotation(root.TransformPoint(rootLocal), root.rotation);
            t.localScale = Vector3.one;
            SetWorldScale(t, size);
        }

        /// <summary>Bounds of a part's renderers in the root's own frame.</summary>
        static Bounds LocalBounds(Transform root, GameObject go)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x, (i & 2) == 0 ? wb.min.y : wb.max.y, (i & 4) == 0 ? wb.min.z : wb.max.z);
                    var p = root.InverseTransformPoint(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>Height of the surface the robot stands on (editor time, ignoring the robot).</summary>
        static float SurfaceBelow(Vector3 p)
        {
            int mask = PhysicsLayers.SensorMask;
            return Physics.Raycast(p + Vector3.up * 0.05f, Vector3.down, out var hit, 0.5f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }
    }
}
