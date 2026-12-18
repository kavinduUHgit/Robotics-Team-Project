using System.Collections;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.Profiling;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T21 soak: 30 minutes (scaled) of random commands, touches, notifications and brain-link drops. Counts exceptions,
    /// managed-memory growth and falls (targets 0, &lt; 10 %, 0).
    /// </summary>
    public class T21Soak : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T21";
        /// <inheritdoc/>
        public string FileName => "T21_soak";
        /// <inheritdoc/>
        public string Title => "Soak + events + brain restarts";

        const float SpecSeconds = 1800f, EventGapMin = 6f, EventGapMax = 15f, LinkToggleS = 180f;
        static readonly CommandType[] Moves = { CommandType.Spin, CommandType.Explore, CommandType.ComeHere, CommandType.Dock, CommandType.Dance };

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var s = ctx.Summary;
            var csv = ctx.Csv(FileName, "t_s", "event", "exceptions", "managed_mb", "falls");
            s.Get(Id, "exceptions", "0", m => m.Max == 0);
            s.Get(Id, "managed memory growth (%)", "< 10", m => m.Max < 10);
            s.Get(Id, "falls", "0", m => m.Max == 0);
            int exceptions = 0;
            void OnLog(string msg, string stack, LogType type) { if (type == LogType.Exception || type == LogType.Error) exceptions++; }
            Application.logMessageReceived += OnLog;
            var bridge = D3Find.One<Bridge.PbpBridge>();
            System.GC.Collect();
            yield return null;
            long mem0 = Profiler.GetMonoUsedSizeLong();
            int falls0 = ctx.Oracle.Falls;
            float dur = Mathf.Max(120f, SpecSeconds * ctx.TrialScale), t0 = Time.time, nextLink = t0 + LinkToggleS;
            D3Find.PlaceCentre(ctx);
            try
            {
                while (Time.time - t0 < dur)
                {
                    yield return new WaitForSeconds(ctx.Range(EventGapMin, EventGapMax));
                    string ev;
                    double r = ctx.Rng.NextDouble();
                    if (r < 0.5) { var c = Moves[ctx.Rng.Next(Moves.Length)]; ctx.Submit(c, c == CommandType.Spin ? 360f : float.NaN); ev = c.ToString(); }
                    else if (r < 0.7) { ConsoleCommands.TryRun("touch head pat", out _); ev = "touch"; }
                    else if (r < 0.85) { ctx.Submit(CommandType.PhoneNotify); ev = "notify"; }
                    else { ConsoleCommands.TryRun("face emotion surprised", out _); ev = "face"; }
                    if (bridge != null && Time.time >= nextLink) { bridge.ToggleLink(); nextLink = Time.time + LinkToggleS; ev += "+link"; }
                    csv.Row(Time.time - t0, ev, exceptions, Profiler.GetMonoUsedSizeLong() / 1048576.0, ctx.Oracle.Falls - falls0);
                    ctx.Progress?.Invoke($"{Id} {Time.time - t0:0}/{dur:0} s ({ev})");
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
            System.GC.Collect();
            yield return null;
            long mem1 = Profiler.GetMonoUsedSizeLong();
            s.Add(Id, "exceptions", exceptions);
            s.Add(Id, "managed memory growth (%)", mem0 > 0 ? 100.0 * (mem1 - mem0) / mem0 : 0);
            s.Add(Id, "falls", ctx.Oracle.Falls - falls0);
            csv.Flush();
            s.Note(Id, $"{dur / 60f:0} min (scaled) of random activity; managed heap {mem0 / 1048576.0:0.0} → {mem1 / 1048576.0:0.0} MB after GC.");
        }
    }
}
