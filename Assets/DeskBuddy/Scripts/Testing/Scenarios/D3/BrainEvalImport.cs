using System.Collections;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T13 voice latency, T14 intent accuracy, T15 tool-call accuracy, T20 synthetic vs real detector: these run on the
    /// brain (`make evals`, training metrics). This scenario imports `Brain/data/evals/latest.json` into the summary so
    /// one report holds every test; when the file is missing it says how to make it.
    /// </summary>
    public class BrainEvalImport : IScenario
    {
        readonly string _id, _title, _key;
        readonly (string metric, string target, System.Func<double, bool> pass)[] _metrics;

        /// <summary>One brain-side test.</summary>
        public BrainEvalImport(string id, string title, string key, params (string, string, System.Func<double, bool>)[] metrics)
        {
            _id = id; _title = title; _key = key; _metrics = metrics;
        }

        /// <inheritdoc/>
        public string Id => _id;
        /// <inheritdoc/>
        public string FileName => $"{_id}_{_key}";
        /// <inheritdoc/>
        public string Title => _title;

        /// <summary>Path of the brain's latest eval results.</summary>
        public static string ResultsPath => Path.Combine(D3Find.Root, "Brain", "data", "evals", "latest.json");

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var s = ctx.Summary;
            JObject all = File.Exists(ResultsPath) ? JObject.Parse(File.ReadAllText(ResultsPath)) : null;
            var block = all?[_key] as JObject;
            if (block == null)
            {
                s.Note(Id, $"Brain-side test: run `make evals` (writes {ResultsPath}), then re-run the report.");
                yield break;
            }
            var csv = ctx.Csv(FileName, "metric", "value");
            foreach (var (metric, target, pass) in _metrics)
            {
                var v = block[metric];
                if (v == null || v.Type == JTokenType.Null) continue;
                double x = v.Value<double>();
                var m = target != null ? s.Get(Id, metric, target, mm => pass(mm.Mean)) : s.Get(Id, metric);
                m.Values.Add(x);
                csv.Row(metric, x);
            }
            csv.Flush();
            if (block["note"] != null) s.Note(Id, block["note"].Value<string>());
            yield break;
        }

        /// <summary>The four brain-side tests.</summary>
        public static IScenario[] All() => new IScenario[]
        {
            new BrainEvalImport("T13", "Voice pipeline latency", "voice_latency",
                ("vad_ms_p50", null, null), ("stt_ms_p50", null, null), ("llm_first_token_ms_p50", null, null), ("tts_first_audio_ms_p50", null, null),
                ("eos_to_first_audio_ms_p50", "≤ 1500", x => x <= 1500), ("eos_to_first_audio_ms_p95", "≤ 2500", x => x <= 2500)),
            new BrainEvalImport("T14", "Intent accuracy", "intent",
                ("accuracy", "≥ 0.95", x => x >= 0.95), ("oos_recall", "≥ 0.90", x => x >= 0.90), ("n", null, null)),
            new BrainEvalImport("T15", "Tool-call accuracy", "tool_calls",
                ("tool_accuracy", "≥ 0.90", x => x >= 0.90), ("n", null, null)),
            new BrainEvalImport("T20", "Synthetic vs real detector", "detector",
                ("synthetic_map50", null, null), ("real_map50", null, null)),
        };
    }
}
