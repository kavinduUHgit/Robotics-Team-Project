// DeskBuddy scene builder: rebuilds the whole simulation scene from code.
//
//   DeskBuddy/Build Environment : deletes and rebuilds the "Environment", "Cameras" and "Systems" roots
//   DeskBuddy/Build Robot       : deletes and rebuilds the "PerceptBot" root (from botproject.fbx)
//   DeskBuddy/Build All         : project settings + materials + both of the above, in
//                                 Assets/DeskBuddy/Scenes/DeskBuddy.unity, then saves the scene
//
// Every build is idempotent: run it again and you get the same result. Prefabs in Assets/DeskBuddy/Prefabs
// and generated meshes are overwritten in place (same GUIDs).
//
// The code is split into partial-class files:
//   DeskBuddySceneBuilder.cs              menus, project setup, scene/prefab handling, linking
//   DeskBuddySceneBuilder.Environment.cs  room, desk, chair, props, dock, lighting, cameras, systems
//   DeskBuddySceneBuilder.Robot.cs        PerceptBot from the CAD model
using System.IO;
using DeskBuddy.Testing;
using DeskBuddy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CameraSwitcher = DeskBuddy.UI.CameraSwitcher;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySceneBuilder
    {
        public const string Root = "Assets/DeskBuddy";
        public const string ScenePath = Root + "/Scenes/DeskBuddy.unity";
        public const string PrefabDir = Root + "/Prefabs";
        public const string SettingsDir = Root + "/Settings";
        public const string RobotRTPath = Root + "/RenderTextures/RT_RobotCam.renderTexture";

        /// <summary>Desk top surface height (m).</summary>
        public const float DT = 0.75f;

        static int LayerRobot => LayerMask.NameToLayer("Robot");
        static int LayerEnv => LayerMask.NameToLayer("Environment");

        static Material M(string n) => DeskBuddyMaterials.M(n);
        static PhysicsMaterial PM(string n) => DeskBuddyMaterials.PM(n);

        // ================================================================== menus
        [MenuItem("DeskBuddy/Build Environment", priority = 1)]
        public static void BuildEnvironmentMenu()
        {
            EnsureProjectSetup();
            BuildEnvironment();
            LinkReferences();
            MarkDirty();
        }

        [MenuItem("DeskBuddy/Build Robot", priority = 2)]
        public static void BuildRobotMenu()
        {
            EnsureProjectSetup();
            BuildRobot();
            LinkReferences();
            MarkDirty();
        }

        [MenuItem("DeskBuddy/Build All", priority = 3)]
        public static void BuildAll()
        {
            if (!EnsureDeskBuddySceneOpen()) return;
            EnsureProjectSetup();
            BuildEnvironment();
            BuildRobot();
            LinkReferences();
            MarkDirty();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[DeskBuddy] Build All finished: " + ScenePath);
        }

        static void MarkDirty() => EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        // ================================================================== scene
        static bool EnsureDeskBuddySceneOpen()
        {
            var active = SceneManager.GetActiveScene();
            if (active.path == ScenePath) return true;
            if (active.isDirty && !string.IsNullOrEmpty(active.path))
            {
                Debug.LogError($"[DeskBuddy] '{active.path}' has unsaved changes. Save or discard them, then run Build All again.");
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, ScenePath);
            }
            return true;
        }

        static void DeleteRoot(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == name) Object.DestroyImmediate(go);
        }

        static void SavePrefab(GameObject go, string name)
        {
            Directory.CreateDirectory(PrefabDir);
            // URP adds these to scene lights/cameras later, which would show up as prefab overrides
            foreach (var l in go.GetComponentsInChildren<Light>(true))
                if (!l.GetComponent<UniversalAdditionalLightData>()) l.gameObject.AddComponent<UniversalAdditionalLightData>();
            foreach (var c in go.GetComponentsInChildren<Camera>(true))
                if (!c.GetComponent<UniversalAdditionalCameraData>()) c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"{PrefabDir}/{name}.prefab", InteractionMode.AutomatedAction);
        }

        /// <summary>Static flags for non-moving environment objects (skips anything with a Rigidbody).</summary>
        static void MarkStatic(GameObject root)
        {
            const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic |
                                            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponentInParent<Rigidbody>(true) != null) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        // ================================================================== project setup
        public static void EnsureProjectSetup()
        {
            EnsureTagsAndLayers();
            // Physics: 200 Hz fixed step, more solver iterations for the small, light robot.
            Time.fixedDeltaTime = 0.005f;
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;
            EnsureRenderPipeline();
            DBGeo.BeginBuild();
            DeskBuddyMaterials.CreateAll();
            EnsureRobotRT();
            AssetDatabase.SaveAssets();
        }

        static void EnsureTagsAndLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = tm.FindProperty("tags");
            foreach (var t in new[] { "Desk", "Obstacle", "Dock" })
            {
                bool found = false;
                for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == t) found = true;
                if (found) continue;
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = t;
            }
            var layers = tm.FindProperty("layers");
            foreach (var l in new[] { "Robot", "Environment" })
            {
                bool found = false;
                for (int i = 0; i < layers.arraySize; i++) if (layers.GetArrayElementAtIndex(i).stringValue == l) found = true;
                if (found) continue;
                for (int i = 6; i < layers.arraySize; i++)
                {
                    var p = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = l; break; }
                }
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Uses a DeskBuddy copy of the template's PC URP asset and renderer (Assets/DeskBuddy/Settings), so
        /// the template files stay untouched. Adds soft 4096 shadows, 3 m shadow distance with 4 cascades, and SSAO
        /// (intensity 0.6, radius 0.05), and assigns it in Graphics + the "PC" quality level.
        /// </summary>
        static void EnsureRenderPipeline()
        {
            Directory.CreateDirectory(SettingsDir);
            string rpPath = SettingsDir + "/DeskBuddy_URP.asset", rdPath = SettingsDir + "/DeskBuddy_Renderer.asset";
            if (!File.Exists(rdPath) && File.Exists("Assets/Settings/PC_Renderer.asset"))
                AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", rdPath);
            if (!File.Exists(rpPath) && File.Exists("Assets/Settings/PC_RPAsset.asset"))
                AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", rpPath);
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath);
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rdPath);
            if (rp == null || rd == null)
            {
                Debug.LogWarning("[DeskBuddy] Template URP assets not found; render settings not changed.");
                return;
            }

            var so = new SerializedObject(rp);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = rd;
            SetInt(so, "m_DefaultRendererIndex", 0);
            SetInt(so, "m_MainLightShadowmapResolution", 4096);
            SetInt(so, "m_AdditionalLightsShadowmapResolution", 2048);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetBool(so, "m_AdditionalLightShadowsSupported", true);
            SetFloat(so, "m_ShadowDistance", 3f);
            SetInt(so, "m_ShadowCascadeCount", 4);
            SetBool(so, "m_SupportsHDR", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            bool ssao = false;
            foreach (var f in rd.rendererFeatures)
            {
                if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var fso = new SerializedObject(f);
                SetFloat(fso, "m_Settings.Intensity", 0.6f);
                SetFloat(fso, "m_Settings.Radius", 0.05f);
                fso.ApplyModifiedPropertiesWithoutUndo();
                f.SetActive(true);
                EditorUtility.SetDirty(f);
                ssao = true;
            }
            if (!ssao) Debug.LogWarning("[DeskBuddy] No SSAO renderer feature found in " + rdPath + "; add it by hand.");
            EditorUtility.SetDirty(rp);
            EditorUtility.SetDirty(rd);

            GraphicsSettings.defaultRenderPipeline = rp;
            var qsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var qso = new SerializedObject(qsAsset);
            var levels = qso.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var e = levels.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("name").stringValue == "PC")
                    e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp;
            }
            qso.ApplyModifiedPropertiesWithoutUndo();
            if (QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC") QualitySettings.renderPipeline = rp;
        }

        static void SetInt(SerializedObject so, string p, int v) { var x = so.FindProperty(p); if (x != null) x.intValue = v; else Debug.LogWarning("[DeskBuddy] property not found: " + p); }
        static void SetBool(SerializedObject so, string p, bool v) { var x = so.FindProperty(p); if (x != null) x.boolValue = v; else Debug.LogWarning("[DeskBuddy] property not found: " + p); }
        static void SetFloat(SerializedObject so, string p, float v) { var x = so.FindProperty(p); if (x != null) x.floatValue = v; else Debug.LogWarning("[DeskBuddy] property not found: " + p); }

        static RenderTexture EnsureRobotRT()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RobotRTPath));
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RobotRTPath);
            // sRGB colour format: the project is in linear space, so a non-sRGB RT shows up
            // washed out when drawn with GUI.DrawTexture or sampled by a vision script.
            const UnityEngine.Experimental.Rendering.GraphicsFormat colour =
                UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB;
            if (rt == null)
            {
                rt = new RenderTexture(640, 480, colour,
                    UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt) { name = "RT_RobotCam" };
                AssetDatabase.CreateAsset(rt, RobotRTPath);
            }
            else if (rt.width != 640 || rt.height != 480 || rt.graphicsFormat != colour || rt.depth != 24)
            {
                rt.Release();
                rt.width = 640; rt.height = 480;
                rt.graphicsFormat = colour;
                rt.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt;
                EditorUtility.SetDirty(rt);
            }
            return rt;
        }

        // ================================================================== linking
        static void LinkReferences()
        {
            var robot = GameObject.Find("PerceptBot");
            var cams = GameObject.Find("Cameras");
            if (cams != null)
            {
                var sw = cams.GetComponent<CameraSwitcher>();
                if (sw) { sw.robotCamTexture = EnsureRobotRT(); EditorUtility.SetDirty(sw); }
                var follow = cams.GetComponentInChildren<FollowCam>(true);
                if (follow && robot)
                {
                    follow.target = robot.transform;
                    var f = robot.transform.forward;
                    follow.transform.position = robot.transform.position - f * follow.back + Vector3.up * follow.up;
                    follow.transform.LookAt(robot.transform.position + f * follow.lookAhead + Vector3.up * 0.03f);
                    EditorUtility.SetDirty(follow);
                }
            }
            var fall = Object.FindAnyObjectByType<FallDetector>(FindObjectsInactive.Include);
            if (fall && robot) { fall.robotRoot = robot.GetComponent<ArticulationBody>(); EditorUtility.SetDirty(fall); }

            // Re-install the robot software so a rebuild never loses it (idempotent).
            DeskBuddySoftwareInstaller.InstallAll();
        }

        static void BakeReflectionProbes()
        {
            var dir = Path.Combine(Path.GetDirectoryName(ScenePath), Path.GetFileNameWithoutExtension(ScenePath));
            Directory.CreateDirectory(dir);
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>())
            {
                if (p.mode != UnityEngine.Rendering.ReflectionProbeMode.Baked) continue;
                var path = $"{dir}/{p.name}.exr".Replace('\\', '/');
                if (Lightmapping.BakeReflectionProbe(p, path))
                {
                    AssetDatabase.ImportAsset(path);
                    var tex = AssetDatabase.LoadAssetAtPath<Texture>(path);
                    if (tex) p.bakedTexture = tex;
                    EditorUtility.SetDirty(p);
                }
                else Debug.LogWarning("[DeskBuddy] Reflection probe bake failed: " + p.name);
            }
        }
    }
}
