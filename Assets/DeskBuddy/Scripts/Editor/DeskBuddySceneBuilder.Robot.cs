// Robot part of the DeskBuddy scene builder: PerceptBot D2 from the team's Fusion 360 FBX.
//
// Notes on the CAD export (botproject.fbx):
//  * Scale: Convert Units already gives real size (0.100 x 0.064 x 0.108 m). The builder checks
//    this every time and corrects a 10x / 1000x error if the import settings change.
//  * Every mesh's pivot is at the robot origin. Wheel_L / Wheel_R empties are created at the tyre
//    bounds centre and the tyre, rim and axle are re-parented under them, so rotating a Wheel_ empty
//    spins the wheel in place.
//  * Left/right: the robot faces +Z, so its LEFT is -X. In the CAD the parts named *_L sit at +X
//    (the CAD names L/R as seen from the front). The builder groups wheel parts by their real
//    position: Wheel_L (-X) holds Tyre_R / Rim_R / Axle_R. The CAD names are kept so they still
//    match the CAD file.
using System.Collections.Generic;
using DeskBuddy.Testing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySceneBuilder
    {
        public const string FbxPath = Root + "/Models/PerceptBot/botproject.fbx";
        static readonly Vector3 RobotStartPos = new Vector3(-0.10f, DT, -0.12f);

        static readonly string[] RobotParts =
        {
            "Chassis", "Bracket_1", "Bracket_2", "Tyre_L", "Tyre_R", "Rim_L", "Rim_R", "Axle_L", "Axle_R",
            "Front_Backing", "Front_Plate", "HCSR04_PCB", "HCSR04_Transducer_1", "HCSR04_Transducer_2",
            "L298N_Driver", "Arduino_Nano", "LiPo_2S", "N20_Motor_L", "N20_Motor_R"
        };

        static string RobotMaterial(string part)
        {
            if (part == "Chassis" || part.StartsWith("Bracket_") || part == "Front_Backing") return "M_PLA_Body";
            if (part == "Front_Plate" || part.StartsWith("Rim_")) return "M_PLA_Accent";
            if (part.StartsWith("Tyre_")) return "M_Tyre_Rubber";
            if (part.StartsWith("Axle_")) return "M_Steel_Axle";
            if (part == "HCSR04_PCB") return "M_PCB_Blue";
            if (part.StartsWith("HCSR04_Transducer_")) return "M_Sonar_Can";
            if (part == "L298N_Driver") return "M_PCB_Red";
            if (part == "Arduino_Nano") return "M_PCB_Teal";
            if (part == "LiPo_2S") return "M_LiPo_Wrap";
            if (part.StartsWith("N20_Motor_")) return "M_Motor_Can";
            return "M_PLA_Body";
        }

        /// <summary>Tyre crown: edge radius is this much smaller than the centre radius (m).</summary>
        const float TyreCrown = 0.0025f;

        /// <summary>Rear skid mount height (2 mm clearance under a level robot, with the dome below).</summary>
        const float SkidCentreY = 0.006f;

        /// <summary>
        /// Rear skid: a wide printed dome (8 mm radius of curvature), centred this far above its mount
        /// so its lowest point keeps the 2 mm clearance. The robot rests on it, so it meets every low
        /// edge first: a 4 mm nub jammed on a 3 mm mouse-pad edge (the contact was almost level, a wall
        /// to it), while this dome meets the same edge at ~40° and rides up. Collider only, no mesh.
        /// (The front skid stays a 4 mm nub: a dome there held the nose up on the dock, off the contacts.)
        /// </summary>
        internal const float RearSkidRadius = 0.008f;

        /// <summary>
        /// Wheel joint friction: none. PhysX makes joint friction proportional to the load on the joint,
        /// so Unity's default (0.05) acted like a 1.75 m bearing: the wheels needed ~36 % PWM to start,
        /// and a tyre pressed against a 3 mm mouse-pad edge locked solid (encoder 0 at 70 % PWM) because
        /// the push raised the load and so the friction. The gearbox's real friction is in DcMotorModel.
        /// </summary>
        internal const float WheelJointFriction = 0f;
        internal static readonly Vector3 RearSkidCentre = new Vector3(0f, RearSkidRadius - 0.004f, 0f);

        /// <summary>
        /// Front skid ball centre height: 6 mm clearance. The centre of mass is behind the axle, so the robot
        /// rests on its tyres and the rear skid; the front skid only catches a nose-dive. Lower, it reached the
        /// 15° dock ramp before the tyres did (they touch the slope only 25 mm later) and jammed the robot.
        /// </summary>
        const float FrontSkidCentreY = 0.010f;

        static bool IsWheelPart(string n) => n.StartsWith("Tyre_") || n.StartsWith("Rim_") || n.StartsWith("Axle_");

        /// <summary>
        /// Import settings: Convert Units on, no animation, no generated colliders, Read/Write off.
        /// Materials: the FBX's embedded materials ("Part_col") are remapped to our external DeskBuddy
        /// materials, so no duplicate .mat files are extracted.
        /// </summary>
        static void ConfigureRobotImporter()
        {
            var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (imp == null) { Debug.LogError("[DeskBuddy] Robot FBX not found at " + FbxPath); return; }
            bool changed = false;
            if (!imp.useFileScale) { imp.useFileScale = true; changed = true; }
            if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; changed = true; }
            if (imp.importAnimation) { imp.importAnimation = false; changed = true; }
            if (imp.addCollider) { imp.addCollider = false; changed = true; }
            if (imp.isReadable) { imp.isReadable = false; changed = true; }
            if (imp.materialImportMode == ModelImporterMaterialImportMode.None)
            { imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; changed = true; }

            var existing = imp.GetExternalObjectMap();
            foreach (var part in RobotParts)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), part + "_col");
                var mat = M(RobotMaterial(part));
                if (existing.TryGetValue(id, out var cur) && cur == mat) continue;
                imp.AddRemap(id, mat);
                changed = true;
            }
            if (changed) imp.SaveAndReimport();
        }

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds();
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void BuildRobot()
        {
            DeleteRoot("PerceptBot");
            ConfigureRobotImporter();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // ---- scale check: the robot should be ~0.1 m long
            var b0 = RendererBounds(inst);
            float len = Mathf.Max(b0.size.x, b0.size.z);
            if (len > 0.3f || len < 0.03f)
            {
                float factor = Mathf.Pow(10f, Mathf.Round(Mathf.Log10(0.1f / len)));
                inst.transform.localScale *= factor;
                Debug.LogWarning($"[DeskBuddy] Robot was {len:F3} m long; scaled by {factor} (check the FBX import scale).");
            }
            else Debug.Log($"[DeskBuddy] Robot bounds OK: {b0.size.x:F3} x {b0.size.y:F3} x {b0.size.z:F3} m (W x H x L)");

            var root = new GameObject("PerceptBot");
            var visual = DBGeo.Empty("Visual", root.transform, Vector3.zero).transform;

            // ---- collect the mesh leaves (hierarchy in the FBX: Name:1/Name/Name)
            var leaves = new List<MeshFilter>(inst.GetComponentsInChildren<MeshFilter>(true));
            Vector3 wheelLPos = new Vector3(-0.042f, 0.032f, 0.008f), wheelRPos = new Vector3(0.042f, 0.032f, 0.008f);
            float wheelRadius = 0.032f, tyreWidth = 0.012f;
            foreach (var mf in leaves)
            {
                if (!mf.name.StartsWith("Tyre_")) continue;
                var c = mf.GetComponent<Renderer>().bounds;
                if (c.center.x < 0f) wheelLPos = c.center; else wheelRPos = c.center;
                wheelRadius = Mathf.Max(c.extents.y, c.extents.z);
                tyreWidth = c.size.x;
            }
            var wheelL = DBGeo.Empty("Wheel_L", root.transform, wheelLPos).transform;
            var wheelR = DBGeo.Empty("Wheel_R", root.transform, wheelRPos).transform;

            Bounds? frontPlate = null;
            var transducers = new List<Bounds>();
            foreach (var mf in leaves)
            {
                var t = mf.transform;
                string n = t.name;
                var rb = mf.GetComponent<Renderer>().bounds;
                if (n == "Front_Plate") frontPlate = rb;
                if (n.StartsWith("HCSR04_Transducer_")) transducers.Add(rb);
                Transform dest = visual;
                if (IsWheelPart(n)) dest = rb.center.x < 0f ? wheelL : wheelR;
                t.SetParent(dest, true);
                var r = mf.GetComponent<MeshRenderer>();
                r.sharedMaterial = M(RobotMaterial(n));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            Object.DestroyImmediate(inst);

            // dark mesh faces on the HC-SR04 transducer cans
            var meshMat = M("M_Sonar_Mesh");
            for (int i = 0; i < transducers.Count; i++)
            {
                var tb = transducers[i];
                DBGeo.Part($"HCSR04_MeshFace_{i + 1}", visual, DBGeo.Cylinder(tb.extents.x * 0.72f, 0.0006f, 28), meshMat,
                    new Vector3(tb.center.x, tb.center.y, tb.max.z + 0.0004f), new Vector3(90f, 0f, 0f));
            }

            // ---- physics: articulation root + two revolute wheels
            var body = root.AddComponent<ArticulationBody>();
            body.immovable = false;
            body.mass = 0.31f;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.05f;
            body.useGravity = true;

            foreach (var w in new[] { wheelL, wheelR })
            {
                var ab = w.gameObject.AddComponent<ArticulationBody>();
                ab.jointType = ArticulationJointType.RevoluteJoint;
                ab.mass = 0.02f;
                ab.matchAnchors = true;
                ab.anchorPosition = Vector3.zero;
                ab.anchorRotation = Quaternion.identity; // joint axis = local X
                ab.twistLock = ArticulationDofLock.FreeMotion;
                ab.linearDamping = 0.05f;
                ab.angularDamping = 0.05f;
                ab.jointFriction = WheelJointFriction;
                var d = ab.xDrive;
                d.driveType = ArticulationDriveType.Force;
                d.stiffness = 0f;
                d.damping = 10f;
                d.forceLimit = 1f;
                d.target = 0f;
                d.targetVelocity = 0f;
                ab.xDrive = d;
                // Tyre collider: a crowned convex tyre as wide as the CAD tyre. A sphere would bulge
                // 25 mm sideways and jam between the dock's guide rails; a flat cylinder touches along a
                // 16 mm patch that scrubs so hard on pivot turns that the body turns ~half as far as
                // the wheels say. The crown gives single-point contact like a real rubber tyre.
                var tyreCol = DBGeo.Empty("TyreCollider", w, Vector3.zero);
                DBGeo.ConvexMesh(tyreCol, DBGeo.CrownedTyre(wheelRadius, tyreWidth, TyreCrown), PM("PM_Rubber"));
            }

            // Skids sit clear of the desk when level (rear 2 mm, front 6 mm), so the weight is on the tyres,
            // as on the real robot, which rests on the rear skid. Level skids carried the load and the tyres slipped.
            var skidF = DBGeo.Empty("Skid_Front", root.transform, new Vector3(0f, FrontSkidCentreY, 0.044f));
            DBGeo.Sphere(skidF, Vector3.zero, 0.004f, PM("PM_Skid"));
            var skidB = DBGeo.Empty("Skid_Back", root.transform, new Vector3(0f, SkidCentreY, -0.044f));
            DBGeo.Sphere(skidB, RearSkidCentre, RearSkidRadius, PM("PM_Skid"));

            // body collider: chassis + front plate, starting 8 mm above the ground (only wheels + skids touch)
            var bodyCol = DBGeo.Empty("BodyCollider", root.transform, Vector3.zero);
            DBGeo.Box(bodyCol, new Vector3(0f, 0.029f, 0.004f), new Vector3(0.074f, 0.042f, 0.108f), PM("PM_Plastic"));

            // ---- sensors
            var sensors = DBGeo.Empty("Sensors", root.transform, Vector3.zero).transform;
            Vector3 sonar = new Vector3(0f, 0.032f, 0.057f);
            if (transducers.Count == 2)
                sonar = new Vector3((transducers[0].center.x + transducers[1].center.x) / 2f,
                    (transducers[0].center.y + transducers[1].center.y) / 2f,
                    Mathf.Max(transducers[0].max.z, transducers[1].max.z));
            DBGeo.Empty("SonarOrigin", sensors, sonar);
            DBGeo.Empty("CliffSensor_L", sensors, new Vector3(-0.024f, 0.01f, 0.05f), new Vector3(90f, 0f, 0f));
            DBGeo.Empty("CliffSensor_R", sensors, new Vector3(0.024f, 0.01f, 0.05f), new Vector3(90f, 0f, 0f));
            var fp = frontPlate ?? new Bounds(new Vector3(0f, 0.032f, 0.056f), new Vector3(0.066f, 0.044f, 0.004f));
            DBGeo.Empty("IRReceiver", sensors, new Vector3(0f, fp.max.y - 0.007f, fp.max.z));

            // ---- robot camera (feeds YOLO later): just above the sonar, facing +Z
            var camGo = DBGeo.Empty("RobotCam", root.transform, new Vector3(0f, fp.max.y + 0.006f, sonar.z - 0.004f));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 10f;
            cam.targetTexture = EnsureRobotRT();
            cam.depth = -10f;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // ---- layers, placement. The robot software (firmware, sensors, LED) is added by
            // DeskBuddySoftwareInstaller, which LinkReferences runs after every build.
            DBGeo.SetLayerRecursive(root, LayerRobot);
            cam.cullingMask = ~(1 << LayerRobot);

            // wheels exactly touching the desk: the lowest wheel point is at local y = 0
            float lift = -(wheelLPos.y - wheelRadius);
            root.transform.SetPositionAndRotation(RobotStartPos + Vector3.up * lift, Quaternion.identity);

            SavePrefab(root, "PerceptBot");
        }
    }
}
