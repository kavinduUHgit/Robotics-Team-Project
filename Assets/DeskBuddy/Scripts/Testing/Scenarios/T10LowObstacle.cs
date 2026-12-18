using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T10 low obstacle: drive (MoveExact 25 cm) straight at a low object. Two targets:
    /// - the keyboard (the spec's case): its raised back edge is 3.3 cm tall, so the sonar's lower
    ///   rays usually catch it first (reported as RangeLabel);
    /// - the notebook: 8 mm thick with a pen lying on it, below the beam. The robot may drive over
    ///   it (fine) or get stuck on it (the case stall detection is for).
    /// Stall detection is scored from the moment the robot is truly blocked (ground truth: less
    /// than <see cref="BlockedMove"/> of progress in <see cref="BlockedWindow"/> while still driving),
    /// not from the first touch, because touching a climbable object isn't being stuck.
    /// </summary>
    public class T10LowObstacle : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T10";
        /// <inheritdoc/>
        public string FileName => "T10_low_obstacle";
        /// <inheritdoc/>
        public string Title => "Low obstacle bump (keyboard, notebook)";

        const int SpecTrials = 10;
        const float Drive = 0.25f;
        const float BlockedWindow = 0.4f;   // s of history to judge "not moving"
        const float BlockedMove = 0.005f;   // m: less progress than this in the window = blocked
        const float SpinUp = 0.6f;          // s: ignore the start, the robot is still accelerating
        const float DetectWindow = 2f;      // s after being blocked that a stall flag still counts
        static readonly string[] Targets = { "Keyboard", "Notebook" };

        /// <summary>D3 has the 8×8 ToF + IR proximity instead of the sonar; the firmware reports a ToF block as SONAR_BLOCK.</summary>
        static bool IsD3 => Object.FindFirstObjectByType<DeskBuddy.Hardware.Tof8x8>(FindObjectsInactive.Include) != null;

        static string RangeLabel => IsD3 ? "ToF/IR stopped first" : "sonar stopped first";

        /// <summary>First range-sensor block (sonar or ToF, and the D3 IR proximity pair), or NaN.</summary>
        static float RangeBlockAt(ScenarioContext ctx)
        {
            float a = ctx.FirstEvent("SONAR_BLOCK"), b = ctx.FirstEvent("PROXIMITY_BLOCK");
            return float.IsNaN(a) ? b : float.IsNaN(b) ? a : Mathf.Min(a, b);
        }

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var csv = ctx.Csv(FileName, "target", "trial", "x", "z", "outcome", "contact", "blocked_s", "stall_s", "detect_ms");
            var s = ctx.Summary;
            int n = ctx.Trials(SpecTrials);
            var notes = new List<string>();
            foreach (var target in Targets)
            {
                var box = Footprint(target);
                s.Get(Id, $"{target}: stall detected (% of blocked runs)", "≥ 90 %", m => m.Mean >= 90);
                s.Get(Id, $"{target}: time to detect after blocked (ms)");
                s.Get(Id, $"{target}: {RangeLabel} (%)");
                s.Get(Id, $"{target}: drove over or past (%)");
                s.Get(Id, $"{target}: blocked (%)");
                var tally = new Dictionary<string, int>();
                int blockedRuns = 0, detected = 0;
                for (int t = 0; t < n; t++)
                {
                    ctx.Progress?.Invoke($"{Id} {target} trial {t + 1}/{n}");
                    var start = PickStart(ctx, box);
                    ctx.Place(start, 180f);   // facing the target (−Z)
                    yield return new WaitForSeconds(0.3f);
                    ctx.BeginTrial();
                    var trail = new Queue<KeyValuePair<float, Vector2>>();
                    float blockedAt = float.NaN;
                    var cmd = ctx.Submit(Commands.CommandType.Move, Drive);
                    float until = Time.time + 12f;
                    while (!ScenarioContext.Done(cmd) && Time.time < until)
                    {
                        yield return null;
                        // Ground truth (scoring only): is the robot still making progress?
                        float now = ctx.TrialTime;
                        var p = ctx.Oracle.TruePose;
                        trail.Enqueue(new KeyValuePair<float, Vector2>(now, new Vector2(p.X, p.Z)));
                        while (trail.Count > 1 && now - trail.Peek().Key > BlockedWindow) trail.Dequeue();
                        bool driving = float.IsNaN(RangeBlockAt(ctx)) && float.IsNaN(ctx.FirstEvent("STALLED"));
                        if (float.IsNaN(blockedAt) && now > SpinUp && driving && now - trail.Peek().Key >= BlockedWindow * 0.9f &&
                            Vector2.Distance(trail.Peek().Value, new Vector2(p.X, p.Z)) < BlockedMove)
                            blockedAt = now;
                    }
                    float sonarAt = RangeBlockAt(ctx);
                    float stallAt = ctx.FirstEvent("STALLED");
                    float contactAt = float.IsNaN(ctx.Probe.FirstContactTime) ? float.NaN : ctx.Probe.FirstContactTime - ctx.TrialStart;
                    bool contact = !float.IsNaN(contactAt) && (float.IsNaN(sonarAt) || contactAt < sonarAt);
                    // The firmware may flag the stall a little before our 0.4 s truth window closes.
                    bool blocked = !float.IsNaN(blockedAt) || (!float.IsNaN(stallAt) && contact);
                    if (float.IsNaN(blockedAt) && blocked) blockedAt = stallAt;
                    bool stall = blocked && !float.IsNaN(stallAt) && stallAt >= blockedAt - BlockedWindow && stallAt - blockedAt <= DetectWindow;
                    float ms = stall ? Mathf.Max(0f, stallAt - blockedAt) * 1000f : float.NaN;

                    string outcome = !float.IsNaN(sonarAt) && !contact ? RangeLabel
                                   : blocked ? (stall ? "blocked, stall flagged" : "blocked, NOT flagged")
                                   : contact ? "drove over or past" : "no contact";
                    tally[outcome] = tally.TryGetValue(outcome, out int c) ? c + 1 : 1;
                    if (blocked) { blockedRuns++; if (stall) detected++; }
                    s.Add(Id, $"{target}: {RangeLabel} (%)", outcome == RangeLabel ? 100 : 0);
                    s.Add(Id, $"{target}: drove over or past (%)", outcome == "drove over or past" ? 100 : 0);
                    s.Add(Id, $"{target}: blocked (%)", blocked ? 100 : 0);
                    if (blocked) s.Add(Id, $"{target}: stall detected (% of blocked runs)", stall ? 100 : 0);
                    if (stall) s.Add(Id, $"{target}: time to detect after blocked (ms)", ms);
                    csv.Row(target, t + 1, start.x, start.y, outcome, contact, blockedAt, stallAt, ms);
                    ctx.Brain.Router.CancelAll("trial done");
                    ctx.EndTrial(t + 1);
                    yield return new WaitForSeconds(1f);
                }
                var parts = new List<string>();
                foreach (var kv in tally) parts.Add($"{kv.Key} {kv.Value}/{n}");
                notes.Add($"{target}: " + string.Join(", ", parts) + $" (stall flagged in {detected} of {blockedRuns} blocked runs)");
            }
            csv.Flush();
            s.Note(Id, string.Join("; ", notes) + ". Stall detection compares commanded PWM and motor current with encoder speed over a 0.4 s window, " +
                       "so the time to detect is about that window plus the motor ramp. If a target has no blocked runs its stall rule has no data.");
        }

        /// <summary>
        /// In front of the target, body 4-8 cm from it, with nothing else in the way
        /// (set-up, ground truth).
        /// </summary>
        static Vector2 PickStart(ScenarioContext ctx, Rect box)
        {
            const float halfLength = 0.06f;
            for (int i = 0; i < 300; i++)
            {
                float gap = ctx.Range(0.04f, 0.08f);
                var p = new Vector2(ctx.Range(box.xMin + 0.05f, box.xMax - 0.05f), box.yMax + halfLength + gap);
                if (ctx.IsClear(p, 0.07f) && ctx.PathClear(p, 180f, gap, 0.05f)) return p;
            }
            return new Vector2(box.center.x, box.yMax + 0.12f);
        }

        /// <summary>A prop's footprint from its colliders (set-up, ground truth).</summary>
        static Rect Footprint(string name)
        {
            var go = GameObject.Find("Environment/Props/" + name);
            var cols = go.GetComponentsInChildren<Collider>();
            var b = cols[0].bounds;
            foreach (var c in cols) b.Encapsulate(c.bounds);
            return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
        }
    }
}
