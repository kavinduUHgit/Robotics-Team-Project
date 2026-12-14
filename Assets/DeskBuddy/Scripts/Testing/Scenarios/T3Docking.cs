using System.Collections;
using System.Linq;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T3 docking from random poses on the default desk. Success = DOCKED and the charge contacts closed. Scored
    /// with ground truth: time, sideways offset and yaw relative to the dock axis, back-off retries.
    /// </summary>
    public class T3Docking : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T3";
        /// <inheritdoc/>
        public string FileName => "T3_docking";
        /// <inheritdoc/>
        public string Title => "Dock from random poses";

        const int SpecTrials = 20;
        const float Timeout = 120f;
        const float MinFromDock = 0.25f;
        const float StartBattery = 60f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var dock = DockStation.All[0].transform;
            var csv = ctx.Csv(FileName, "trial", "x", "z", "heading_deg", "success", "seconds", "lateral_mm", "yaw_deg", "retries");
            var s = ctx.Summary;
            s.Get(Id, "success (%)", "≥ 90 %", m => m.Mean >= 90);
            s.Get(Id, "time to dock (s)");
            s.Get(Id, "lateral offset (mm)", "|max| ≤ 14", m => m.Values.All(v => System.Math.Abs(v) <= 14));
            s.Get(Id, "yaw error (°)");
            s.Get(Id, "retries");
            int n = ctx.Trials(SpecTrials), ok = 0;
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                Vector3 start;
                int guard = 0;
                do start = ctx.RandomClearPose(0.1f, 0.09f);
                while (Vector2.Distance(new Vector2(start.x, start.y), new Vector2(dock.position.x, dock.position.z)) < MinFromDock && ++guard < 100);
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                ctx.Firmware.ForceBatteryPercent(StartBattery);   // so it really charges once docked
                var cmd = ctx.Submit(Commands.CommandType.Dock);
                yield return ctx.WaitUntil(() => ctx.Saw("DOCKED") || ctx.Saw("DOCK_FAILED") || ScenarioContext.Done(cmd), Timeout);
                yield return new WaitForSeconds(0.5f);
                bool success = ctx.Saw("DOCKED") && ctx.BB.Telemetry.OnDockContacts;
                float secs = success ? ctx.FirstEvent("DOCKED") : ctx.TrialTime;
                // Ground truth: final pose relative to the dock, for scoring only.
                var local = dock.InverseTransformPoint(ctx.Firmware.transform.position);
                float yaw = Mathf.DeltaAngle(dock.eulerAngles.y + 180f, ctx.Firmware.transform.eulerAngles.y);
                int retries = ctx.Count("DOCK_BACKOFF");
                if (success) ok++;
                s.Add(Id, "success (%)", success ? 100 : 0);
                s.Add(Id, "retries", retries);
                if (success)
                {
                    s.Add(Id, "time to dock (s)", secs);
                    s.Add(Id, "lateral offset (mm)", local.x * 1000f);
                    s.Add(Id, "yaw error (°)", yaw);
                }
                csv.Row(t + 1, start.x, start.y, start.z, success, secs, local.x * 1000f, yaw, retries);
                ctx.Brain.Router.CancelAll("trial done");
                ctx.EndTrial(t + 1);
            }
            csv.Flush();
            s.Note(Id, $"{ok}/{n} docked and charged. Offsets and yaw are over the successful runs; the pogo pads tolerate ±14 mm sideways.");
        }
    }
}
