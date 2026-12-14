using System.Collections;
using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T7 "find my phone", simulated detector against YOLO, on the same random layouts and
    /// starts (each trial's set-up comes from its own seeded stream, so both detectors get
    /// identical trials). Success = FOUND and really within 35 cm of the phone (ground truth).
    /// </summary>
    public class T7FindPhone : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T7";
        /// <inheritdoc/>
        public string FileName => "T7_find_phone";
        /// <inheritdoc/>
        public string Title => "Find my phone: simulated detector vs YOLO";

        const int SpecTrials = 10;
        const float Timeout = 90f;
        const float NearEnough = 0.35f;
        const string Label = "cell phone";

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var csv = ctx.Csv(FileName, "detector", "trial", "x", "z", "heading_deg", "success", "seconds", "end_distance_mm", "frames", "phone_frames", "detection_rate");
            int n = ctx.Trials(SpecTrials);
            var summaryText = new List<string>();
            foreach (bool yolo in new[] { false, true })
            {
                string det = yolo ? "YOLO" : "Sim";
                ctx.Perception.Use(yolo);
                yield return null;
                if (yolo && (ctx.Perception.yolo == null || !ctx.Perception.yolo.Available))
                {
                    ctx.Summary.Note(Id, "YOLO was not available (no model loaded), so only the simulated detector was tested.");
                    break;
                }
                var s = ctx.Summary;
                s.Get(Id, $"{det}: success (%)", "≥ 70 %", m => m.Mean >= 70);
                s.Get(Id, $"{det}: time to find (s)");
                s.Get(Id, $"{det}: phone detections / frames");
                int ok = 0, frames = 0, phoneFrames = 0;
                void OnDetected(IReadOnlyList<Detection> list)
                {
                    frames++;
                    foreach (var d in list) if (d.Label == Label) { phoneFrames++; break; }
                }
                ctx.Perception.Detected += OnDetected;
                for (int t = 0; t < n; t++)
                {
                    ctx.Progress?.Invoke($"{Id} {det} trial {t + 1}/{n}");
                    var setup = new System.Random(SimRandom.Seed + 7000 + t);
                    var saved = ctx.Rng;
                    ctx.Rng = setup;
                    ctx.Desk.Restore();
                    var start = ctx.RandomClearPose(0.12f, 0.09f);
                    ctx.Desk.Shuffle(setup, new[] { new Vector3(start.x, start.y, 0.12f) });
                    ctx.Rng = saved;
                    ctx.ForgetMap();
                    ctx.Place(new Vector2(start.x, start.y), start.z);
                    yield return new WaitForSeconds(0.3f);
                    ctx.BeginTrial();
                    frames = phoneFrames = 0;
                    var cmd = ctx.Submit(Commands.CommandType.Find, float.NaN, Label);
                    yield return ctx.WaitDone(cmd, Timeout);
                    float secs = ctx.TrialTime;
                    float dist = Vector2.Distance(ctx.TruePos, ctx.Desk.PositionOf("Phone"));   // ground truth: scoring only
                    bool success = cmd.Status == Commands.CommandStatus.Completed && ctx.Saw("FOUND") && dist <= NearEnough;
                    if (success) ok++;
                    float rate = frames > 0 ? (float)phoneFrames / frames : 0f;
                    s.Add(Id, $"{det}: success (%)", success ? 100 : 0);
                    if (success) s.Add(Id, $"{det}: time to find (s)", secs);
                    s.Add(Id, $"{det}: phone detections / frames", rate);
                    csv.Row(det, t + 1, start.x, start.y, start.z, success, secs, dist * 1000f, frames, phoneFrames, rate);
                    ctx.Brain.Router.CancelAll("trial done");
                    ctx.EndTrial(t + 1);
                }
                ctx.Perception.Detected -= OnDetected;
                summaryText.Add($"{det} found it {ok}/{n} times");
            }
            ctx.Perception.Use(false);
            ctx.Desk.Restore();
            csv.Flush();
            ctx.Summary.Note(Id, string.Join(", ", summaryText) + ". Detections/frames is the share of detector frames during the search that contained the phone: " +
                                 "the phone is flat (8 mm), so it is only in view from close and in front.");
        }
    }
}
