// PerceptBot D3 robot builder (spec section 5): FBX → articulated, sensor-mounted prefab.
//
//   DeskBuddy/D3/Build D3 Robot : rebuilds Prefabs/PerceptBotD3.prefab and swaps it into the open scene
//                                 (at the robot's current pose), then installs the robot software.
//
// Physics layout (all ArticulationBodies, one tree):
//   PerceptBot_D3 (root, 0.380 kg, box inertia)
//   ├─ Sprocket_L_Rear / Sprocket_L_Front / RoadWheel_L_F / RoadWheel_L_B   revolute about X, 4 g each
//   ├─ (same for R)                                                           driven together per side
//   └─ Neck_Pan (revolute about Y, 12 g) └─ Head_Tilt (revolute about X, 30 g)
// Only the eight wheel colliders touch the desk; the hull and pod colliders start ≥ 4 mm above it.
using System.Collections.Generic;
using DeskBuddy.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DeskBuddy.EditorTools
{
    /// <summary>Builds the D3 robot prefab from the CAD FBX.</summary>
    public static partial class D3RobotBuilder
    {
        /// <summary>Root object name of the D3 robot.</summary>
        public const string RobotName = "PerceptBot_D3";
        /// <summary>The D3 prefab.</summary>
        public const string PrefabPath = "Assets/DeskBuddy/Prefabs/PerceptBotD3.prefab";
        const string FbxPath = "Assets/DeskBuddy/Models/PerceptBotD3/PerceptBot_D3.fbx";
        const string FaceRTPath = "Assets/DeskBuddy/RenderTextures/RT_Face.renderTexture";
        const string RobotTag = "Robot";
        /// <summary>Crown of the wheel colliders (edge radius this much smaller than the centre).</summary>
        const float WheelCrown = 0.002f;
        /// <summary>
        /// Wheel link inertia (kg·m²): the tyre plus its share of the rubber belt. At 1e-6 (the bare disc) the PhysX
        /// solver didn't converge on the tiny links next to the 0.46 kg body: contact friction locked the wheels and
        /// the robot could not turn on the spot at all. 1e-5 turns at ~1.6 rad/s; RobotConfig.trackBeltInertia was
        /// lowered by the same 4 × 1e-5 per side, so the drivetrain's total inertia is unchanged.
        /// </summary>
        public const float WheelInertia = 1e-5f;

        static readonly string[] Sides = { "L", "R" };

        /// <summary>Menu: build the prefab and put it in the open scene.</summary>
        [MenuItem("DeskBuddy/D3/Build D3 Robot", priority = 30)]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[D3] Stop Play mode first."); return; }
            var hw = D3ConfigBuilder.Hardware();
            D3ConfigBuilder.Ensure();
            D3Materials.UpgradeAll();
            var old = GameObject.Find(RobotName);
            Vector3 pos = old != null ? old.transform.position : new Vector3(0.56f, 0.754f, 0.22f);
            Quaternion rot = old != null ? old.transform.rotation : Quaternion.identity;
            if (old != null) Object.DestroyImmediate(old);
            var robot = Build(hw);
            robot.transform.SetPositionAndRotation(pos, rot);
            Debug.Log("[D3] PerceptBot_D3 built and saved to " + PrefabPath);
        }

        /// <summary>Build the robot in the open scene and save it as the prefab (connected instance).</summary>
        public static GameObject Build(HardwareConfigD3 hw)
        {
            EnsureTag(RobotTag);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = RobotName;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            BuildRoot(root, hw);
            var wheels = BuildTracks(root, hw);
            BuildNeck(root, hw);
            BuildMounts(root, hw);
            BuildFace(root, hw);
            BuildLights(root, hw);
            BuildCamera(root, hw);
            AddHardware(root, hw, wheels);

            DBGeo.SetLayerRecursive(root, LayerMask.NameToLayer("Robot"));
            root.tag = RobotTag;
            Save(root);
            return root;
        }

        // ------------------------------------------------------------------ root body
        static void BuildRoot(GameObject root, HardwareConfigD3 hw)
        {
            var b = hw.body;
            var ab = root.AddComponent<ArticulationBody>();
            ab.immovable = false;
            ab.useGravity = true;
            ab.mass = b.rootMassKg;
            ab.automaticCenterOfMass = false;
            ab.centerOfMass = b.centreOfMass;
            ab.automaticInertiaTensor = false;
            var s = b.inertiaBox;
            float k = b.rootMassKg / 12f;
            ab.inertiaTensor = new Vector3(k * (s.y * s.y + s.z * s.z), k * (s.x * s.x + s.z * s.z), k * (s.x * s.x + s.y * s.y));
            ab.inertiaTensorRotation = Quaternion.identity;
            ab.linearDamping = b.damping;
            ab.angularDamping = b.damping;

            // Compound hull: the box between the pods (CAD Hull_Bottom/Top: 80.5 × 51 × 108 mm, bottom 4 mm up)
            // and one box per track cover (the CAD covers are boxy; a capsule as wide would stick out 3 mm and
            // rub the dock rails). Nothing but the track wheels reaches the desk.
            var hull = DBGeo.Empty("HullCollider", root.transform, Vector3.zero);
            var hb = LocalBounds(root.transform, "Hull_Bottom", "Hull_Top");
            float bottom = Mathf.Max(b.hullBottom, hb.min.y);
            DBGeo.Box(hull, new Vector3(hb.center.x, (bottom + hb.max.y) * 0.5f, hb.center.z),
                new Vector3(hb.size.x, hb.max.y - bottom, hb.size.z), DeskBuddyMaterials.PM("PM_Plastic"));
            foreach (var side in Sides)
            {
                var cb = LocalBounds(root.transform, "Track_Cover_" + side);
                float cbot = Mathf.Max(b.hullBottom, cb.min.y);
                DBGeo.Box(hull, new Vector3(cb.center.x, (cbot + cb.max.y) * 0.5f, cb.center.z),
                    new Vector3(cb.size.x, cb.max.y - cbot, cb.size.z), DeskBuddyMaterials.PM("PM_Plastic"));
            }
        }

        // ------------------------------------------------------------------ tracks
        /// <summary>Per side: [encoder sprocket, other links...]. Returns L then R.</summary>
        static ArticulationBody[][] BuildTracks(GameObject root, HardwareConfigD3 hw)
        {
            var b = hw.body;
            var result = new ArticulationBody[2][];
            var tyre = DBGeo.CrownedTyre(b.trackRadius, b.beltWidth, WheelCrown);
            var pm = DeskBuddyMaterials.PM("PM_TrackRubber");
            for (int si = 0; si < 2; si++)
            {
                string side = Sides[si];
                float x = (si == 0 ? -1f : 1f) * b.trackSpacing * 0.5f;
                var links = new List<ArticulationBody>();
                // Rear sprocket = the driven one with the encoder (first), then the front sprocket, then road wheels.
                foreach (var name in new[] { $"Sprocket_{side}_Rear", $"Sprocket_{side}_Front" })
                {
                    var t = FindDeep(root.transform, name);
                    t.SetParent(root.transform, true);
                    links.Add(WheelLink(t.gameObject, tyre, pm, hw));
                }
                foreach (var z in new[] { b.roadWheelZ, -b.roadWheelZ })
                {
                    var go = DBGeo.Empty($"RoadWheel_{side}_{(z > 0 ? "F" : "B")}", root.transform, new Vector3(x, b.axleHeight, z));
                    links.Add(WheelLink(go, tyre, pm, hw));
                }
                result[si] = links.ToArray();
                var belt = FindDeep(root.transform, "Track_Belt_" + side).GetComponent<MeshRenderer>();
                belt.sharedMaterial = D3Materials.TrackTread();
            }
            return result;
        }

        static ArticulationBody WheelLink(GameObject go, Mesh tyre, PhysicsMaterial pm, HardwareConfigD3 hw)
        {
            var ab = go.AddComponent<ArticulationBody>();
            ab.jointType = ArticulationJointType.RevoluteJoint;
            ab.mass = hw.body.wheelMassKg;
            ab.automaticInertiaTensor = false;
            ab.inertiaTensor = Vector3.one * WheelInertia;
            ab.matchAnchors = true;
            ab.anchorPosition = Vector3.zero;
            ab.anchorRotation = Quaternion.identity;   // joint axis = local X
            ab.twistLock = ArticulationDofLock.FreeMotion;
            ab.linearDamping = hw.body.damping;
            ab.angularDamping = hw.body.damping;
            ab.jointFriction = 0f;                     // gearbox friction lives in DcMotorModel (see D2 notes)
            var d = ab.xDrive;
            d.driveType = ArticulationDriveType.Force;
            d.stiffness = 0f;
            d.damping = 1f;
            d.forceLimit = hw.drive.stallTorque * 0.25f;
            ab.xDrive = d;
            // A crowned rubber wheel as wide as the belt: single-point contact, no 32 mm sphere bulge
            // that would jam between the dock rails.
            var col = DBGeo.Empty("WheelCollider", go.transform, Vector3.zero);
            DBGeo.ConvexMesh(col, tyre, pm);
            return ab;
        }

        // ------------------------------------------------------------------ neck
        static void BuildNeck(GameObject root, HardwareConfigD3 hw)
        {
            var n = hw.neck;
            var pan = FindDeep(root.transform, "Neck_Pan").gameObject;
            var tilt = FindDeep(root.transform, "Head_Tilt").gameObject;
            // Joint axis = anchor X; rotate it onto Y for the pan. + = clockwise seen from above = look right.
            NeckJoint(pan, n.panMassKg, Quaternion.Euler(0f, 0f, 90f), n.panHardDeg.x, n.panHardDeg.y, n);
            // Tilt about X: a positive drive angle pitches the head down, so the limits are -tilt.
            NeckJoint(tilt, n.headMassKg, Quaternion.identity, -n.tiltHardDeg.y, -n.tiltHardDeg.x, n);

            var arm = LocalBounds(pan.transform, "Neck_Arm");
            DBGeo.Box(DBGeo.Empty("NeckCollider", pan.transform, Vector3.zero), arm.center, arm.size, DeskBuddyMaterials.PM("PM_Plastic"));
            var head = LocalBounds(tilt.transform, "Screen_Shell");
            DBGeo.Box(DBGeo.Empty("HeadCollider", tilt.transform, Vector3.zero), head.center, head.size, DeskBuddyMaterials.PM("PM_Plastic"));
        }

        static void NeckJoint(GameObject go, float mass, Quaternion anchor, float lo, float hi, HardwareConfigD3.NeckSection n)
        {
            var ab = go.AddComponent<ArticulationBody>();
            ab.jointType = ArticulationJointType.RevoluteJoint;
            ab.mass = mass;
            ab.matchAnchors = true;
            ab.anchorPosition = Vector3.zero;
            ab.anchorRotation = anchor;
            ab.twistLock = ArticulationDofLock.LimitedMotion;
            ab.linearDamping = 0.05f;
            ab.angularDamping = 0.05f;
            ab.jointFriction = 0.05f;
            var d = ab.xDrive;
            d.driveType = ArticulationDriveType.Force;
            d.lowerLimit = lo;
            d.upperLimit = hi;
            d.stiffness = n.driveStiffness;
            d.damping = n.driveDamping;
            d.forceLimit = n.forceLimit;
            d.target = 0f;
            ab.xDrive = d;
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Bounds of the named renderers in <paramref name="space"/>'s local frame.</summary>
        internal static Bounds LocalBounds(Transform space, params string[] names)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var name in names)
            {
                var t = FindDeep(space.root, name);
                var mf = t != null ? t.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = space.InverseTransformPoint(t.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            if (!any) Debug.LogError("[D3] Missing CAD part(s): " + string.Join(", ", names));
            return bounds;
        }

        internal static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static void EnsureTag(string tag)
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = tm.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; i++)
                if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Save(GameObject root)
        {
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (!l.GetComponent<UniversalAdditionalLightData>()) l.gameObject.AddComponent<UniversalAdditionalLightData>();
            foreach (var c in root.GetComponentsInChildren<Camera>(true))
                if (!c.GetComponent<UniversalAdditionalCameraData>()) c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
        }
    }
}
