using System.Collections;
using System.Collections.Generic;
using DeskBuddy.Commands;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T9 intent accuracy: the labelled phrase set (typos, number words, fillers) through the same
    /// parser and threshold the voice and console use. Correct = type, value and target all match.
    /// </summary>
    public class T9IntentAccuracy : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T9";
        /// <inheritdoc/>
        public string FileName => "T9_intent";
        /// <inheritdoc/>
        public string Title => "Intent accuracy";

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Progress?.Invoke($"{Id} phrase set");
            var parser = new IntentParser(ctx.Cfg.voice.confidenceThreshold);
            var csv = ctx.Csv(FileName, "phrase", "expected_type", "expected_value", "expected_target", "got_type", "got_value", "got_target", "confidence", "correct");
            var wrong = new List<string>();
            int right = 0;
            foreach (var c in IntentTestSet.All)
            {
                var i = parser.Parse(c.Text);
                bool ok = i.Type == c.Type &&
                          (float.IsNaN(c.Value) || System.Math.Abs(c.Value - i.Value) < 1e-3f) &&
                          (c.Target == null || c.Target == i.Target);
                if (ok) right++;
                else wrong.Add($"\"{c.Text}\" → {i.Type} (expected {c.Type})");
                csv.Row(c.Text, c.Type, c.Value, c.Target, i.Type, i.Value, i.Target, i.Confidence, ok);
            }
            csv.Flush();
            float accuracy = 100f * right / IntentTestSet.All.Length;
            ctx.Summary.Get(Id, "accuracy (%)", "≥ 95 %", m => m.Mean >= 95).Values.Add(accuracy);
            ctx.Summary.Get(Id, "phrases").Values.Add(IntentTestSet.All.Length);
            ctx.Summary.Note(Id, wrong.Count == 0
                ? $"All {IntentTestSet.All.Length} phrases parsed correctly (no confusions)."
                : $"Confusions: {string.Join("; ", wrong)}.");
            yield break;
        }
    }
}
