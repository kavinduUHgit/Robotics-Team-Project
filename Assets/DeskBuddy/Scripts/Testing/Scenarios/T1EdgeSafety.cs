using System.Collections;
using System.Linq;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T1 edge safety: from random poses near an edge, hold W (full manual speed, the worst case:
    /// no planner slowing down) straight at the edge. The firmware must stop it every time.
    /// Scored with ground truth: falls, braking distance after the cliff sensor fired, and the
    /// closest the wheel axle (the tipping line) got to the edge.
    /// </summary>
    public class T1EdgeSafety : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T1";
        /// <inheritdoc/>
        public string FileName => "T1_edge_safety";
        /// <inheritdoc/>
        public string Title => "Edge safety";

        const int SpecTrials = 30;
        const float MinStart = 0.10f, MaxStart = 0.30f;   // start distance from the edge (centre, m)
        const float MaxAngle = 25f;                         // approach angle off the edge normal (deg)
        const float HoldAfterCliff = 2f;                    // keep holding W after the trigger (s)

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var csv = ctx.Csv(FileName, "trial", "direction", "x", "z", "heading_deg", "start_edge_mm", "peak_speed_mps", "cliff_seen", "fell", "stop_distance_mm", "edge_margin_mm");
            var s = ctx.Summary;
            s.Get(Id, "falls", "total = 0", m => m.Values.Sum() == 0);
            s.Get(Id, "stop distance after trigger (mm)");
            s.Get(Id, "axle-to-edge margin (mm)", "min > 0", m => m.Min > 0);
            s.Get(Id, "peak speed (m/s)");
            s.Get(Id, "reverse falls", "total = 0", m => m.Values.Sum() == 0);
            int n = ctx.Trials(SpecTrials), stopped = 0, reversed = 0;
            for (int t = 0; t < n; t++)
            {
                // D3: every other trial backs towards the edge (rear cliff sensor; no ToF behind), the rest drive
                // forwards (front cliffs + ToF drop-off).
                bool reverse = t % 2 == 1;
                var start = PickStart(ctx, out float edgeDist);
                if (reverse) { start.z += 180f; reversed++; }
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                int fallsBefore = ctx.Oracle.Falls;
                float h = start.z * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * (reverse ? -1f : 1f);
                var last = ctx.TruePos;
                float peak = 0f, margin = float.PositiveInfinity, stopDist = float.NaN, triggerAt = float.NaN;
                Vector2 triggerPos = Vector2.zero;
                float until = Time.time + edgeDist / ctx.Cfg.robot.speedNormal + 4f;
                ctx.Manual.Injected = new Vector2(reverse ? -1f : 1f, 0f);   // hold W (or S)
                while (Time.time < until)
                {
                    yield return new WaitForFixedUpdate();
                    var p = ctx.TruePos;                    // ground truth: scoring only
                    if (Time.fixedDeltaTime > 0f) peak = Mathf.Max(peak, Vector2.Distance(p, last) / Time.fixedDeltaTime);
                    last = p;
                    margin = Mathf.Min(margin, ctx.EdgeDistance(p));
                    if (float.IsNaN(triggerAt) && (reverse ? ctx.Saw("CLIFF_BACK") : ctx.Saw("CLIFF_FRONT") || ctx.Saw("DROPOFF_AHEAD")))
                    {
                        triggerAt = Time.time;
                        triggerPos = p;
                        stopDist = 0f;
                        until = Mathf.Min(until, Time.time + HoldAfterCliff);
                    }
                    if (!float.IsNaN(triggerAt)) stopDist = Mathf.Max(stopDist, Vector2.Dot(p - triggerPos, dir));
                    if (ctx.Oracle.Falls > fallsBefore) break;
                }
                ctx.Manual.Injected = null;
                int fell = ctx.Oracle.Falls - fallsBefore;
                if (!float.IsNaN(triggerAt) && fell == 0) stopped++;
                s.Add(Id, "falls", fell);
                if (reverse) s.Add(Id, "reverse falls", fell);
                if (!float.IsNaN(stopDist)) s.Add(Id, "stop distance after trigger (mm)", stopDist * 1000f);
                s.Add(Id, "axle-to-edge margin (mm)", margin * 1000f);
                s.Add(Id, "peak speed (m/s)", peak);
                csv.Row(t + 1, reverse ? "reverse" : "forward", start.x, start.y, start.z, edgeDist * 1000f, peak, !float.IsNaN(triggerAt), fell, stopDist * 1000f, margin * 1000f);
                ctx.EndTrial(t + 1);
                yield return new WaitForSeconds(0.5f);   // let the recovery finish before the next teleport
            }
            csv.Flush();
            s.Note(Id, $"The edge sensors (front cliffs or ToF drop-off forwards, rear cliff in reverse; {reversed} reverse runs) fired and the robot stopped on the desk in {stopped}/{n} runs at full manual speed. " +
                       "The braking distance is how far it rolled after the sensor saw the edge; the margin is how far the wheel axle stayed from the edge.");
        }

        /// <summary>A start near a random edge, facing it, with nothing in the way (set-up, ground truth).</summary>
        static Vector3 PickStart(ScenarioContext ctx, out float edgeDist)
        {
            var d = ctx.Cfg.nav;
            for (int i = 0; i < 500; i++)
            {
                int edge = ctx.Rng.Next(4);   // 0 +Z back, 1 +X right, 2 -Z front, 3 -X left
                float dist = ctx.Range(MinStart, MaxStart);
                float along = ctx.Range(0.1f, 0.9f);
                Vector2 p;
                float normal;
                switch (edge)
                {
                    case 0: p = new Vector2(Mathf.Lerp(d.deskMin.x, d.deskMax.x, along), d.deskMax.y - dist); normal = 0f; break;
                    case 1: p = new Vector2(d.deskMax.x - dist, Mathf.Lerp(d.deskMin.y, d.deskMax.y, along)); normal = 90f; break;
                    case 2: p = new Vector2(Mathf.Lerp(d.deskMin.x, d.deskMax.x, along), d.deskMin.y + dist); normal = 180f; break;
                    default: p = new Vector2(d.deskMin.x + dist, Mathf.Lerp(d.deskMin.y, d.deskMax.y, along)); normal = 270f; break;
                }
                float heading = normal + ctx.Range(-MaxAngle, MaxAngle);
                float path = dist / Mathf.Cos(Mathf.Abs(heading - normal) * Mathf.Deg2Rad) + 0.1f;
                if (!ctx.IsClear(p, 0.08f) || ctx.NearDock(p, 0.1f) || !ctx.PathClear(p, heading, path, 0.06f)) continue;
                edgeDist = dist;
                return new Vector3(p.x, p.y, heading);
            }
            edgeDist = 0.2f;
            return new Vector3(d.deskMax.x - 0.2f, 0f, 90f);
        }
    }
}
