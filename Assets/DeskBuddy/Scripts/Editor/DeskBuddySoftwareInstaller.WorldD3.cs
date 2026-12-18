using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Bridge;
using DeskBuddy.Face;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.Perception;
using DeskBuddy.Personality;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Installer part (D3, P6): user avatar, toy cube, room environment, lighting presets and the PBP bridge.</summary>
    public static partial class DeskBuddySoftwareInstaller
    {
        const string AvatarLayer = "Avatar";
        static readonly Color Skin = new Color(0.86f, 0.68f, 0.55f), Shirt = new Color(0.25f, 0.42f, 0.62f), ChairCol = new Color(0.15f, 0.15f, 0.17f);

        static void InstallWorldD3(GameObject app, GameObject robot)
        {
            var env = GameObject.Find("Environment");
            if (env == null) return;
            int layer = EnsureLayer(AvatarLayer);
            var avatar = BuildAvatar(env, layer);
            var eye = GameObject.Find("Cameras/PersonView");
            if (eye != null && layer >= 0)
            {
                var cam = eye.GetComponent<Camera>();
                if (cam != null) { cam.cullingMask &= ~(1 << layer); EditorUtility.SetDirty(cam); }
            }
            var mouth = env.transform.Find("Avatar_Mouth");
            avatar.voice = mouth != null ? mouth.GetComponent<VoiceSourceSim>() : null;
            BuildToyCube(env);

            var room = Ensure<RoomEnvironment>(env);
            room.user = avatar;
            var lights = Ensure<LightingPresets>(env);
            lights.sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindFirstObjectByType<Light>();
            var lamp = GameObject.Find("Environment/Props/DeskLamp");
            lights.lamp = lamp != null ? lamp.GetComponentInChildren<Light>(true) : null;
            room.lighting = lights;
            var face = app.GetComponent<FaceController>();
            if (face != null) EditorUtility.SetDirty(face);
            EditorUtility.SetDirty(room);
            EditorUtility.SetDirty(lights);
            InstallBridgeD3(app, robot, room);
            InstallPanelD3(app, robot, room);
            InstallDemoD3(app, room);
        }

        /// <summary>Demo Director v2 (F1 on D3); the D2 director on the same object forwards F1 to it.</summary>
        static void InstallDemoD3(GameObject app, RoomEnvironment room)
        {
            var old = app.GetComponent<DeskBuddy.Testing.DemoDirector>();
            var v2 = Ensure<DeskBuddy.Testing.Demo.DemoDirectorD3>(app);
            v2.config = old != null ? old.config : v2.config;
            v2.brain = app.GetComponent<RobotBrain>();
            v2.voice = app.GetComponent<DeskBuddy.Voice.VoiceController>();
            v2.manualDrive = Object.FindFirstObjectByType<DeskBuddy.Commands.ManualDriveSource>();
            v2.captions = old != null ? old.captions : Object.FindFirstObjectByType<DeskBuddy.UI.CaptionPanel>(FindObjectsInactive.Include);
            v2.bridge = app.GetComponent<PbpBridge>();
            v2.actions = app.GetComponent<ActionServer>();
            v2.room = room;
            v2.avatar = Object.FindFirstObjectByType<UserAvatar>(FindObjectsInactive.Include);
            EditorUtility.SetDirty(v2);
        }

        static void InstallBridgeD3(GameObject app, GameObject robot, RoomEnvironment room)
        {
            var client = Ensure<PbpClient>(app);
            var b = Ensure<PbpBridge>(app);
            b.client = client;
            b.brain = app.GetComponent<RobotBrain>();
            b.firmware = robot.GetComponentInChildren<FirmwareLoop>(true) ?? Object.FindFirstObjectByType<FirmwareLoop>();
            b.actions = app.GetComponent<ActionServer>();
            b.face = app.GetComponent<FaceController>();
            b.attention = app.GetComponent<AttentionManager>();
            b.lookAt = app.GetComponent<LookAtController>();
            b.neck = robot.GetComponentInChildren<NeckServos>(true);
            b.ledBar = robot.GetComponentInChildren<LedBar>(true);
            b.speaker = robot.GetComponentInChildren<SpeakerDevice>(true);
            b.chirps = robot.GetComponentInChildren<ChirpSynth>(true) ?? app.GetComponentInChildren<ChirpSynth>(true);
            b.robotCamera = robot.GetComponentInChildren<RobotCamera>(true);
            b.mics = robot.GetComponentInChildren<MicArray>(true);
            b.touch = robot.GetComponentInChildren<TouchPads>(true);
            b.imu = robot.GetComponentInChildren<ImuIcm42688>(true);
            var irs = robot.GetComponentsInChildren<IrProximity>(true);
            b.irLeft = b.firmware != null && b.firmware.irLeft != null ? b.firmware.irLeft : irs.Length > 0 ? irs[0] : null;
            b.irRight = b.firmware != null && b.firmware.irRight != null ? b.firmware.irRight : irs.Length > 1 ? irs[1] : null;
            b.tof = robot.GetComponentInChildren<Tof8x8>(true);
            b.thermal = robot.GetComponentInChildren<ThermalDevice>(true);
            b.room = room;
            b.avatar = room != null ? room.user : null;
            EditorUtility.SetDirty(b);
            EditorUtility.SetDirty(client);
        }

        static UserAvatar BuildAvatar(GameObject env, int layer)
        {
            var root = EnsureChild(env, "UserAvatar");
            var avatar = Ensure<UserAvatar>(root);
            var eye = GameObject.Find("Cameras/PersonView");
            Vector3 headPos = eye != null ? eye.transform.position : new Vector3(0f, 1.18f, -0.62f);
            root.transform.position = new Vector3(headPos.x, 0f, headPos.z);
            var body = EnsureChild(root, "Body");
            avatar.body = body;
            float deskY = 0.75f, hy = headPos.y;
            // Low-poly seated person: chair, torso, neck, head (+ eyes), arms resting on the desk.
            Part(body, "Chair_Seat", PrimitiveType.Cube, new Vector3(0f, 0.46f, -0.08f), new Vector3(0.46f, 0.05f, 0.44f), ChairCol, layer);
            Part(body, "Chair_Back", PrimitiveType.Cube, new Vector3(0f, 0.80f, -0.30f), new Vector3(0.44f, 0.6f, 0.05f), ChairCol, layer);
            Part(body, "Hips", PrimitiveType.Cube, new Vector3(0f, 0.53f, -0.10f), new Vector3(0.34f, 0.12f, 0.30f), Shirt * 0.6f, layer);
            Part(body, "Torso", PrimitiveType.Capsule, new Vector3(0f, hy - 0.40f, -0.04f), new Vector3(0.36f, 0.30f, 0.22f), Shirt, layer);
            Part(body, "Neck", PrimitiveType.Cylinder, new Vector3(0f, hy - 0.16f, -0.02f), new Vector3(0.09f, 0.05f, 0.09f), Skin, layer);
            var head = Part(body, "Head", PrimitiveType.Sphere, new Vector3(0f, hy - 0.02f, -0.02f), new Vector3(0.17f, 0.22f, 0.19f), Skin, layer);
            Part(head, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.2f, 0.12f, 0.45f), Vector3.one * 0.12f, Color.black, layer, true);
            Part(head, "Eye_R", PrimitiveType.Sphere, new Vector3(0.2f, 0.12f, 0.45f), Vector3.one * 0.12f, Color.black, layer, true);
            avatar.head = head.transform;
            for (int s = -1; s <= 1; s += 2)
            {
                var upper = Part(body, s < 0 ? "UpperArm_L" : "UpperArm_R", PrimitiveType.Capsule, new Vector3(0.2f * s, hy - 0.42f, 0.02f), new Vector3(0.08f, 0.15f, 0.08f), Shirt, layer);
                upper.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                var fore = Part(body, s < 0 ? "Forearm_L" : "Forearm_R", PrimitiveType.Capsule, new Vector3(0.16f * s, deskY + 0.035f, 0.22f), new Vector3(0.07f, 0.16f, 0.07f), Skin, layer);
                fore.transform.localRotation = Quaternion.Euler(90f, -12f * s, 0f);
            }
            EditorUtility.SetDirty(avatar);
            return avatar;
        }

        static GameObject Part(GameObject parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Color colour, int layer, bool local = false)
        {
            var existing = parent.transform.Find(name);
            var go = existing != null ? existing.gameObject : GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (layer >= 0) go.layer = layer;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = WorldMat("M_Avatar_" + ColorUtility.ToHtmlStringRGB(colour), colour);
            }
            // Arms on the desk keep their colliders (the ToF can see them); the rest of the body is out of reach.
            if (!name.StartsWith("Forearm"))
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            return go;
        }

        static void BuildToyCube(GameObject env)
        {
            var props = env.transform.Find("Props");
            var parent = props != null ? props.gameObject : env;
            var t = parent.transform.Find("ToyCube");
            var go = t != null ? t.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ToyCube";
            go.transform.SetParent(parent.transform, true);
            if (t == null) go.transform.position = new Vector3(0.25f, 0.75f + 0.02f, 0.05f);
            go.transform.localScale = Vector3.one * 0.04f;
            // Same tag and layer as the other desk props, so test set-up (clear-start and clear-path checks) sees it.
            go.tag = "Obstacle";
            go.layer = LayerMask.NameToLayer("Environment");
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = WorldMat("M_ToyCube", new Color(1f, 0.48f, 0.1f));
            var rb = Ensure<Rigidbody>(go);
            rb.mass = 0.03f;
            Ensure<DetectableObject>(go).label = "toy";
            Ensure<SurfaceAlbedo>(go).albedo = 0.45f;
        }

        /// <summary>A simple lit material saved under Materials/World (created once).</summary>
        static Material WorldMat(string name, Color colour)
        {
            const string dir = "Assets/DeskBuddy/Materials/World";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/DeskBuddy/Materials", "World");
            string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            m.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Make sure a user layer with this name exists; returns its index (or −1 if no slot is free).</summary>
        static int EnsureLayer(string name)
        {
            int idx = LayerMask.NameToLayer(name);
            if (idx >= 0) return idx;
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(p.stringValue)) continue;
                p.stringValue = name;
                tm.ApplyModifiedProperties();
                return i;
            }
            return -1;
        }
    }
}
