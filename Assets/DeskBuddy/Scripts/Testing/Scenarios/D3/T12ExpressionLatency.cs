using System.Collections;
using DeskBuddy.Face;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>T12 expression latency: 50 emotion commands; time from command to the first FaceRT frame that changed.</summary>
    public class T12ExpressionLatency : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T12";
        /// <inheritdoc/>
        public string FileName => "T12_expression_latency";
        /// <inheritdoc/>
        public string Title => "Expression latency";

        const int SpecTrials = 50;
        static readonly string[] Emotions = { "happy", "sad", "surprised", "sleepy", "love", "annoyed", "confused", "excited", "curious", "neutral" };

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var face = D3Find.One<FaceController>();
            var s = ctx.Summary;
            if (face == null) { s.Note(Id, "No FaceController (D3 face) in this scene."); yield break; }
            var csv = ctx.Csv(FileName, "trial", "emotion", "latency_ms");
            s.Get(Id, "command → FaceRT changed (ms)", "max < 50", m => m.Max < 50);
            int n = ctx.Trials(SpecTrials);
            string last = "";
            for (int t = 0; t < n; t++)
            {
                string e;
                do e = Emotions[ctx.Rng.Next(Emotions.Length)]; while (e == last);
                last = e;
                face.SetEmotion(e, 1f, 1f);
                yield return new WaitForSeconds(0.25f);
                float ms = face.LastLatencyMs;
                if (ms >= 0f) s.Add(Id, "command → FaceRT changed (ms)", ms);
                csv.Row(t + 1, e, ms);
            }
            csv.Flush();
            s.Note(Id, "FaceController stamps each command and the next presented OLED frame whose pixels differ; at 60 fps rendering " +
                       "and a 30 Hz face loop the floor is one face tick.");
        }
    }
}
