using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Collects metric samples per scenario and writes summary.md: metric, n, mean, std, min,
    /// max, pass/fail, plus a short interpretation written from the numbers.
    /// </summary>
    public class MetricSummary
    {
        /// <summary>One metric's samples and its pass rule.</summary>
        public class Metric
        {
            /// <summary>Scenario id (T1..T10).</summary>
            public string Scenario;
            /// <summary>Metric name, with its unit.</summary>
            public string Name;
            /// <summary>Samples.</summary>
            public readonly List<double> Values = new List<double>();
            /// <summary>Pass rule on the samples (null = informative only).</summary>
            public Func<Metric, bool> Pass;
            /// <summary>The rule in words.</summary>
            public string Rule = "";

            /// <summary>Mean.</summary>
            public double Mean => Values.Count == 0 ? double.NaN : Values.Average();
            /// <summary>Sample standard deviation.</summary>
            public double Std
            {
                get
                {
                    if (Values.Count < 2) return 0;
                    double m = Mean;
                    return Math.Sqrt(Values.Sum(v => (v - m) * (v - m)) / (Values.Count - 1));
                }
            }
            /// <summary>Minimum.</summary>
            public double Min => Values.Count == 0 ? double.NaN : Values.Min();
            /// <summary>Maximum.</summary>
            public double Max => Values.Count == 0 ? double.NaN : Values.Max();
            /// <summary>"pass", "FAIL" or "-" (informative).</summary>
            public string Verdict => Pass == null || Values.Count == 0 ? "-" : Pass(this) ? "pass" : "FAIL";
        }

        readonly List<Metric> _metrics = new List<Metric>();
        readonly Dictionary<string, string> _notes = new Dictionary<string, string>();

        /// <summary>All metrics, in the order they were defined.</summary>
        public IReadOnlyList<Metric> Metrics => _metrics;

        /// <summary>Get (or define) a metric.</summary>
        public Metric Get(string scenario, string name, string rule = null, Func<Metric, bool> pass = null)
        {
            var m = _metrics.FirstOrDefault(x => x.Scenario == scenario && x.Name == name);
            if (m == null) _metrics.Add(m = new Metric { Scenario = scenario, Name = name });
            if (pass != null) { m.Pass = pass; m.Rule = rule ?? ""; }
            return m;
        }

        /// <summary>Add a sample.</summary>
        public void Add(string scenario, string name, double value) => Get(scenario, name).Values.Add(value);

        /// <summary>Attach an interpretation note to a scenario.</summary>
        public void Note(string scenario, string text) =>
            _notes[scenario] = _notes.TryGetValue(scenario, out var old) ? old + " " + text : text;

        /// <summary>Write the markdown summary.</summary>
        public void Write(string path, string header)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(header).Append("\n\n");
            sb.Append("| Scenario | Metric | n | Mean | Std | Min | Max | Rule | Result |\n");
            sb.Append("|---|---|---|---|---|---|---|---|---|\n");
            foreach (var m in _metrics)
                sb.Append($"| {m.Scenario} | {m.Name} | {m.Values.Count} | {F(m.Mean, c)} | {F(m.Std, c)} | {F(m.Min, c)} | {F(m.Max, c)} | {Cell(m.Rule)} | {m.Verdict} |\n");
            int pass = _metrics.Count(m => m.Verdict == "pass"), fail = _metrics.Count(m => m.Verdict == "FAIL");
            sb.Append($"\n**{pass} checks passed, {fail} failed** ({_metrics.Count(m => m.Verdict == "-")} informative metrics).\n\n");
            sb.Append("## Interpretation\n\n");
            foreach (var scenario in _metrics.Select(m => m.Scenario).Distinct())
            {
                var ms = _metrics.Where(m => m.Scenario == scenario).ToList();
                sb.Append($"- **{scenario}**: ");
                // Many metrics (the sonar bench): the table has them all; list only the failures here.
                var listed = ms.Count > 6 ? ms.Where(m => m.Verdict == "FAIL").ToList() : ms;
                sb.Append(string.Join("; ", listed.Where(m => m.Values.Count > 0).Select(m => $"{m.Name} {F(m.Mean, c)}" + (m.Values.Count > 1 ? $" ± {F(m.Std, c)}" : "") + (m.Verdict == "FAIL" ? " (**below target**)" : ""))));
                if (_notes.TryGetValue(scenario, out var note)) sb.Append(listed.Count > 0 ? ". " : "").Append(note);
                sb.Append('\n');
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString());
        }

        /// <summary>Escape pipes so a rule like "|mean| ≤ 10" doesn't split the table cell.</summary>
        static string Cell(string text) => (text ?? "").Replace("|", "\\|");

        static string F(double v, IFormatProvider c) => double.IsNaN(v) ? "-" : Math.Abs(v) >= 100 ? v.ToString("0", c) : v.ToString("0.##", c);
    }
}
