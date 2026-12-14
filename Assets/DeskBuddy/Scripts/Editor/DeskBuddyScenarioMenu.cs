using DeskBuddy.Testing;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Menu: DeskBuddy/Run All Scenarios (and a quick 20 % version). From Edit mode it enters Play
    /// first and starts the run once the scene is up (a SessionState flag carries the request
    /// across the Play-mode switch).
    /// </summary>
    [InitializeOnLoad]
    public static class DeskBuddyScenarioMenu
    {
        const string Key = "DeskBuddy.RunScenariosScale";

        static DeskBuddyScenarioMenu()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        /// <summary>All ten scenarios with the spec's trial counts.</summary>
        [MenuItem("DeskBuddy/Run All Scenarios", false, 200)]
        public static void RunAll() => Run(1f);

        /// <summary>The same with a fifth of the trials, for a quick check.</summary>
        [MenuItem("DeskBuddy/Run Quick Scenarios (20 % trials)", false, 201)]
        public static void RunQuick() => Run(0.2f);

        static void Run(float scale)
        {
            if (EditorApplication.isPlaying)
            {
                Start(scale);
                return;
            }
            SessionState.SetFloat(Key, scale);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            float scale = SessionState.GetFloat(Key, 0f);
            if (scale <= 0f) return;
            SessionState.EraseFloat(Key);
            // Wait a moment so the robot wakes and the brain finishes its first ticks.
            double at = EditorApplication.timeSinceStartup + 1.0;
            void Wait()
            {
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= Wait;
                Start(scale);
            }
            EditorApplication.update += Wait;
        }

        static void Start(float scale)
        {
            var runner = ScenarioRunner.Instance;
            if (runner == null) { Debug.LogError("[DeskBuddy] No ScenarioRunner in the scene: run DeskBuddy/Install Robot Software first."); return; }
            if (!runner.StartRun(null, scale)) Debug.LogWarning("[DeskBuddy] Scenarios are already running (or the demo is).");
        }
    }
}
