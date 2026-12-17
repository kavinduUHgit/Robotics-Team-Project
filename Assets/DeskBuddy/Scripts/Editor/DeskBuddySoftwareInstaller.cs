// DeskBuddy software installer: adds the robot's software components to the scene that
// DeskBuddySceneBuilder built. It never moves or restyles the environment.
//
//   DeskBuddy/Install Robot Software : (re)wires everything, saves the scene and the PerceptBot prefab.
//
// It is idempotent (run it as often as you like) and Build All calls it at the end, so
// rebuilding the scene never loses the software. Split by layer into partial files:
//   DeskBuddySoftwareInstaller.cs           menu, configs, helpers
//   DeskBuddySoftwareInstaller.Robot.cs     on-board firmware, sensors, LED (PerceptBot prefab)
//   DeskBuddySoftwareInstaller.Systems.cs   companion app, world, HUD, tests (scene objects)
using System.IO;
using DeskBuddy.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeskBuddy.EditorTools
{
    /// <summary>Editor tool that installs and wires the DeskBuddy runtime components.</summary>
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Folder for the config assets.</summary>
        public const string ConfigDir = "Assets/DeskBuddy/Config";

        /// <summary>Menu entry: install everything into the open DeskBuddy scene and save it.</summary>
        [MenuItem("DeskBuddy/Install Robot Software", priority = 20)]
        public static void InstallMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // Play mode moves the robot and changes its mass: measuring then would write wrong
                // mountings into the configs, and nothing in the scene would be kept anyway.
                Debug.LogError("[DeskBuddy] Stop Play mode before installing the robot software.");
                return;
            }
            var path = SceneManager.GetActiveScene().path;
            if (path != DeskBuddySceneBuilder.ScenePath && path != D3SceneSwap.LegacyScenePath)
            {
                Debug.LogError("[DeskBuddy] Open " + DeskBuddySceneBuilder.ScenePath + " (D3) or " + D3SceneSwap.LegacyScenePath + " first.");
                return;
            }
            InstallAll();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[DeskBuddy] Robot software installed.");
        }

        /// <summary>Install all layers. Safe to call repeatedly; does not save the scene.</summary>
        public static void InstallAll()
        {
            var cfg = ConfigsForScene();
            if (IsD3) InstallRobotD3(cfg);
            else InstallRobot(cfg);
            InstallSystems(cfg);
            DeskBuddySceneUpgrades.Apply();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // ------------------------------------------------------------------ configs
        /// <summary>Create any missing config asset (with the spec's default values) and return the root config.</summary>
        public static DeskBuddyConfig EnsureConfigs()
        {
            Directory.CreateDirectory(ConfigDir);
            var root = LoadOrCreate<DeskBuddyConfig>("DeskBuddyConfig");
            root.robot = LoadOrCreate<RobotConfig>("RobotConfig");
            root.battery = LoadOrCreate<BatteryConfig>("BatteryConfig");
            root.sensors = LoadOrCreate<SensorConfig>("SensorConfig");
            root.safety = LoadOrCreate<SafetyConfig>("SafetyConfig");
            root.nav = LoadOrCreate<NavConfig>("NavConfig");
            root.behaviour = LoadOrCreate<BehaviourConfig>("BehaviourConfig");
            root.personality = LoadOrCreate<PersonalityConfig>("PersonalityConfig");
            root.voice = LoadOrCreate<VoiceConfig>("VoiceConfig");
            root.sim = LoadOrCreate<SimConfig>("SimConfig");
            root.hud = LoadOrCreate<HudConfig>("HudConfig");
            root.perception = LoadOrCreate<PerceptionConfig>("PerceptionConfig");
            root.demo = LoadOrCreate<DemoConfig>("DemoConfig");
            EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssets();
            return root;
        }

        static T LoadOrCreate<T>(string name) where T : ScriptableObject
        {
            string path = $"{ConfigDir}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset; // never overwrite values someone has tuned
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Find a root object of the active scene by name (null if missing).</summary>
        static GameObject FindRoot(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        /// <summary>Find or create a root object.</summary>
        static GameObject EnsureRoot(string name)
        {
            var go = FindRoot(name);
            return go != null ? go : new GameObject(name);
        }

        /// <summary>Find or create a direct child.</summary>
        static GameObject EnsureChild(GameObject parent, string name)
        {
            var t = parent.transform.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.layer;
            return go;
        }

        /// <summary>Get a component or add it.</summary>
        static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>Remove a component if present.</summary>
        static void Remove<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c != null) Object.DestroyImmediate(c);
        }
    }
}
