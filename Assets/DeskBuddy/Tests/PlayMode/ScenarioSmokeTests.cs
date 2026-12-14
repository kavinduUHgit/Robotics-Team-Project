using System.Collections;
using DeskBuddy.Testing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// PlayMode tests through Unity's Test Runner: load the DeskBuddy scene and run scenarios
    /// with the ScenarioRunner (fewer trials than the full F5 run, so the suite stays quick).
    /// The full run with the spec's trial counts is DeskBuddy/Run All Scenarios or F5.
    /// </summary>
    public class ScenarioSmokeTests
    {
        const string Scene = "DeskBuddy";
        const float TrialScale = 0.2f;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            if (SceneManager.GetActiveScene().name != Scene)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/DeskBuddy/Scenes/DeskBuddy.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync(Scene);
#endif
            }
            yield return new WaitForSeconds(1f);   // let the robot boot on the dock
        }

        IEnumerator Run(string id, float timeoutSeconds)
        {
            var runner = ScenarioRunner.Instance;
            Assert.IsNotNull(runner, "No ScenarioRunner in the scene (run DeskBuddy/Install Robot Software)");
            Assert.IsTrue(runner.StartRun(new[] { id }, TrialScale), "runner busy");
            float until = Time.realtimeSinceStartup + timeoutSeconds;
            while (runner.Running && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(runner.Running, $"{id} did not finish in {timeoutSeconds} s");
        }

        static MetricSummary.Metric Metric(string scenario, string name)
        {
            foreach (var m in ScenarioRunner.Instance.LastSummary.Metrics)
                if (m.Scenario == scenario && m.Name == name) return m;
            Assert.Fail($"metric {scenario}/{name} missing");
            return null;
        }

        /// <summary>T1: driving at the edge at full manual speed never falls.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator T1_EdgeSafety_NoFalls()
        {
            yield return Run("T1", 500f);
            var falls = Metric("T1", "falls");
            Assert.Greater(falls.Values.Count, 0);
            Assert.AreEqual(0.0, falls.Max, "the robot fell off the desk");
        }

        /// <summary>T9: the phrase set parses at ≥ 95 %.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator T9_IntentAccuracy()
        {
            yield return Run("T9", 50f);
            Assert.GreaterOrEqual(Metric("T9", "accuracy (%)").Mean, 95.0);
        }

        /// <summary>T5: MoveExact 20 cm lands within 10 mm on average.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator T5_MoveExact()
        {
            yield return Run("T5", 250f);
            Assert.LessOrEqual(System.Math.Abs(Metric("T5", "distance error (mm)").Mean), 10.0);
        }
    }
}
