using System.Collections;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T10 low obstacle: drive (MoveExact 25 cm) straight at a low object. Two targets:
    /// - the keyboard (the spec's case): in this scene its raised back edge is 3.3 cm tall, so the
    ///   sonar's lower rays usually catch it first (reported as "sonar stopped first");
    /// - the notebook (1.8 cm, really under the beam): the firmware has to notice the wheels
    ///   pushing but not turning (STALLED).
    /// Scored with ground truth: contact while driving forward, whether the stall was flagged, and
    /// how long after the first contact.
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
        const float DetectWindow = 3f;   // a stall later than this after contact doesn't count (s)
        static readonly string[] Targets = { "Keyboard", "Notebook" };

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var csv = ctx.Csv(FileName, "target", "trial", "x", "z", "contact", "stall_detected", "detect_ms", "climbed", "sonar_stopped_first");
            var s = ctx.Summary;
            int n = ctx.Trials(SpecTrials);
            var notes = new System.Collections.Generic.List<string>();
            foreach (var target in Targets)
            {
                var box = Footprint(target);
                s.Get(Id, $"{target}: stall detected (% of contacts)", "≥ 90 %", m => m.Mean >= 90);
                s.Get(Id, $"{target}: time to detect (ms)");
                s.Get(Id, $"{target}: contact (%)");
                s.Get(Id, $"{target}: sonar stopped first (%)");
                int contacts = 0, detected = 0, sonar = 0;
                for (int t = 0; t < n; t++)
                {
                    ctx.Progress?.Invoke($"{Id} {target} trial {t + 1}/{n}");
                    var start = PickStart(ctx, box);
                    ctx.Place(start, 180f);   // facing the target (−Z)
                    yield return new WaitForSeconds(0.3f);
                    ctx.BeginTrial();
                    float y0 = ctx.Firmware.transform.position.y, maxY = y0;
                    var cmd = ctx.Submit(Commands.CommandType.Move, Drive);
                    float until = Time.time + 12f;
                    while (!ScenarioContext.Done(cmd) && Time.time < until)
                    {
                        yield return null;
                        maxY = Mathf.Max(maxY, ctx.Firmware.transform.position.y);   // ground truth: scoring only
                    }
                    // Only a contact while still driving forward counts (not one during the turn away).
                    float sonarAt = ctx.FirstEvent("SONAR_BLOCK");
                    float contactAt = float.IsNaN(ctx.Probe.FirstContactTime) ? float.NaN : ctx.Probe.FirstContactTime - ctx.TrialStart;
                    bool contact = !float.IsNaN(contactAt) && (float.IsNaN(sonarAt) || contactAt < sonarAt);
                    float stallAt = ctx.FirstEvent("STALLED");
                    bool stall = contact && !float.IsNaN(stallAt) && stallAt >= contactAt - 0.05f && stallAt - contactAt <= DetectWindow;
                    float ms = stall ? (stallAt - contactAt) * 1000f : float.NaN;
                    bool sonarFirst = !float.IsNaN(sonarAt) && !contact;
                    bool climbed = maxY - y0 > 0.01f;
                    if (contact) contacts++;
                    if (stall) detected++;
                    if (sonarFirst) sonar++;
                    s.Add(Id, $"{target}: contact (%)", contact ? 100 : 0);
                    s.Add(Id, $"{target}: sonar stopped first (%)", sonarFirst ? 100 : 0);
                    if (contact) s.Add(Id, $"{target}: stall detected (% of contacts)", stall ? 100 : 0);
                    if (stall) s.Add(Id, $"{target}: time to detect (ms)", ms);
                    csv.Row(target, t + 1, start.x, start.y, contact, stall, ms, climbed, sonarFirst);
                    ctx.Brain.Router.CancelAll("trial done");
                    ctx.EndTrial(t + 1);
                    yield return new WaitForSeconds(1f);
                }
                notes.Add($"{target}: the sonar stopped it first in {sonar}/{n}, it touched in {contacts}/{n}, and the stall was flagged in {detected} of those");
            }
            csv.Flush();
            s.Note(Id, string.Join("; ", notes) + ". Stall detection compares commanded PWM and motor current with encoder speed over a 0.4 s window, " +
                       "so the time to detect is that window plus the motor ramp.");
        }

        /// <summary>
        /// In front of the target, body 4-8 cm from it, with nothing else (the eraser) in the way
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
