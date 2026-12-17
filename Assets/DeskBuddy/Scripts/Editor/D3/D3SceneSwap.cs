// Swaps the DeskBuddy scene from the D2 robot to PerceptBot D3 (spec 5.7). The D2 scene is copied first to
// DeskBuddy_D2_Legacy.unity (kept for regression, never deleted); then DeskBuddy.unity gets Dock_D3, the
// D3 robot on it, the FaceCam (key 5) and the robot software in D3 mode (Config/D3).
using DeskBuddy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DeskBuddy.EditorTools
{
    /// <summary>One-time D2 → D3 scene swap (safe to re-run: it rebuilds the D3 parts).</summary>
    public static class D3SceneSwap
    {
        /// <summary>The D2 legacy scene.</summary>
        public const string LegacyScenePath = "Assets/DeskBuddy/Scenes/DeskBuddy_D2_Legacy.unity";
        const string D2RobotName = "PerceptBot";

        /// <summary>Menu: make DeskBuddy.unity a D3 scene.</summary>
        [MenuItem("DeskBuddy/D3/Swap Scene To D3", priority = 35)]
        public static void Swap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[D3] Stop Play mode first."); return; }
            var scene = SceneManager.GetActiveScene();
            if (scene.path != DeskBuddySceneBuilder.ScenePath) { Debug.LogError("[D3] Open " + DeskBuddySceneBuilder.ScenePath + " first."); return; }

            // 1. Keep the D2 scene (only once, and only while it still is the D2 scene).
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LegacyScenePath) == null)
            {
                if (GameObject.Find(D2RobotName) == null) { Debug.LogError("[D3] No D2 robot in the scene and no legacy copy: refusing to continue."); return; }
                if (scene.isDirty) EditorSceneManager.SaveScene(scene);
                if (!AssetDatabase.CopyAsset(DeskBuddySceneBuilder.ScenePath, LegacyScenePath)) { Debug.LogError("[D3] Could not copy the legacy scene."); return; }
                Debug.Log("[D3] D2 scene kept as " + LegacyScenePath);
            }

            // 2. Replace robot and dock.
            var d2 = GameObject.Find(D2RobotName);
            if (d2 != null) Object.DestroyImmediate(d2);
            D3DockBuilder.BuildAndPlace();
            var hw = D3ConfigBuilder.Hardware();
            D3ConfigBuilder.Ensure();
            D3Materials.UpgradeAll();
            var old = GameObject.Find(D3RobotBuilder.RobotName);
            if (old != null) Object.DestroyImmediate(old);
            D3RobotBuilder.Build(hw);

            // 3. FaceCam as view 5.
            EnsureFaceCam();

            // 4. Software (D3 mode: the scene holds PerceptBot_D3) + save.
            DeskBuddySoftwareInstaller.InstallAll();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[D3] DeskBuddy.unity now runs PerceptBot D3.");
        }

        static void EnsureFaceCam()
        {
            var cams = GameObject.Find("Cameras");
            if (cams == null) return;
            var t = cams.transform.Find("FaceCam");
            GameObject go;
            if (t != null) go = t.gameObject;
            else
            {
                go = new GameObject("FaceCam");
                go.transform.SetParent(cams.transform, false);
                go.AddComponent<Camera>();
                go.AddComponent<UniversalAdditionalCameraData>();
                go.AddComponent<FaceCam>();
            }
            var cam = go.GetComponent<Camera>();
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            cam.enabled = false;
            go.GetComponent<FaceCam>().robotName = D3RobotBuilder.RobotName;

            var sw = cams.GetComponent<CameraSwitcher>();
            if (sw == null) return;
            if (sw.views.Length < 5)
            {
                var v = new Camera[5];
                for (int i = 0; i < sw.views.Length; i++) v[i] = sw.views[i];
                sw.views = v;
            }
            sw.views[4] = cam;
            if (sw.labels.Length < 5) sw.labels = new[] { "Person", "Top-down", "Follow", "Robot cam", "Face" };
            EditorUtility.SetDirty(sw);
        }
    }
}
