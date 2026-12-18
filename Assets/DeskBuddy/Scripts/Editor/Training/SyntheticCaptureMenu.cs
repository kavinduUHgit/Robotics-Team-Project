using DeskBuddy.Core;
using DeskBuddy.Training;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Menu: DeskBuddy/D3/Synthetic Data Capture: the same capture as F6, in edit mode with a progress bar.</summary>
    public static class SyntheticCaptureMenu
    {
        [MenuItem("DeskBuddy/D3/Synthetic Data Capture")]
        public static void Capture() => Run(null);

        /// <summary>Run the capture; <paramref name="countOverride"/> (train, val) for quick smoke runs.</summary>
        public static string Run(Vector2Int? countOverride)
        {
            var comp = Object.FindFirstObjectByType<SyntheticDataCapture>();
            var s = comp != null ? comp.settings : new SyntheticSettings();
            if (countOverride.HasValue) { s = JsonUtility.FromJson<SyntheticSettings>(JsonUtility.ToJson(s)); s.trainCount = countOverride.Value.x; s.valCount = countOverride.Value.y; }
            var cfg = comp != null && comp.config != null ? comp.config : AssetDatabase.LoadAssetAtPath<DeskBuddyConfig>("Assets/DeskBuddy/Config/DeskBuddyConfig.asset");
            if (cfg == null) return "no DeskBuddyConfig";
            var lights = Object.FindFirstObjectByType<LightingPresets>();
            var cap = new SyntheticCapturer(s, cfg.nav.deskMin, cfg.nav.deskMax, comp != null ? comp.deskTopY : 0.75f, lights);
            int total = s.trainCount + s.valCount;
            try
            {
                cap.WriteDataYaml();
                for (int i = 0; i < total; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Synthetic data", $"{i}/{total}", (float)i / total)) break;
                    cap.CaptureOne(i < s.trainCount ? "train" : "val", i);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                cap.Dispose();
            }
            return $"{cap.Written} images, {cap.Boxes} boxes → {s.outDir}";
        }
    }
}
