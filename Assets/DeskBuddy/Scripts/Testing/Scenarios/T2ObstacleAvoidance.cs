using System.Collections;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T2 obstacle avoidance: explore for 60 s from random starts on the original desk layout, with a fresh map. Scored with
    /// ground truth: contact episodes with props, the smallest body-to-prop gap, and how much of
    /// the free desk the robot's footprint swept.
    /// </summary>
    public class T2ObstacleAvoidance : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T2";
        /// <inheritdoc/>
        public string FileName => "T2_obstacle_avoidance";
        /// <inheritdoc/>
        public string Title => "Obstacle avoidance (explore 60 s)";

        const int SpecTrials = 10;
        const float ExploreSeconds = 60f;
        const float Cell = 0.02f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var csv = ctx.Csv(FileName, "trial", "x", "z", "heading_deg", "tall_collisions", "low_bumps", "min_clearance_mm", "area_pct", "distance_m", "falls", "completed");
            // Where each contact happened on the body and what the robot was doing (diagnosis; ground truth).
            var hits = ctx.Csv(FileName + "_contacts", "trial", "t_s", "prop", "part", "tall", "local_x_mm", "local_y_mm", "local_z_mm", "side", "speed_mps", "yaw_dps");
            var s = ctx.Summary;
            s.Get(Id, "collisions with tall props per run", "mean ≤ 1", m => m.Mean <= 1);
            s.Get(Id, "bumps into low props per run");
            s.Get(Id, "min clearance (mm)");
            s.Get(Id, "area covered (%)");
            s.Get(Id, "distance driven (m)");
            s.Get(Id, "falls", "total = 0", m => System.Linq.Enumerable.Sum(m.Values) == 0);
            int n = ctx.Trials(SpecTrials);
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                ctx.Desk.Restore();
                var start = ctx.RandomClearPose(0.12f, 0.09f);
                ctx.ForgetMap();
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                var free = FreeCells(ctx, out int freeCount);
                var swept = new bool[free.GetLength(0), free.GetLength(1)];
                int sweptCount = 0, fallsBefore = ctx.Oracle.Falls;
                float d0 = ctx.Oracle.TotalDistance;   // ground truth: scoring only
                float clearance = float.PositiveInfinity;
                ctx.BeginTrial();
                var cmd = ctx.Submit(Commands.CommandType.Explore, ExploreSeconds);
                float until = Time.time + ExploreSeconds + 15f;
                while (!ScenarioContext.Done(cmd) && Time.time < until)
                {
                    yield return null;
                    clearance = Mathf.Min(clearance, ctx.Probe.Clearance(0.3f));   // ground truth: scoring only
                    sweptCount += Sweep(ctx, free, swept);
                }
                float area = freeCount > 0 ? 100f * sweptCount / freeCount : 0f;
                int falls = ctx.Oracle.Falls - fallsBefore;
                s.Add(Id, "collisions with tall props per run", ctx.Probe.TallCollisions);
                s.Add(Id, "bumps into low props per run", ctx.Probe.Collisions - ctx.Probe.TallCollisions);
                s.Add(Id, "min clearance (mm)", float.IsInfinity(clearance) ? float.NaN : clearance * 1000f);
                s.Add(Id, "area covered (%)", area);
                float driven = ctx.Oracle.TotalDistance - d0;
                s.Add(Id, "distance driven (m)", driven);
                s.Add(Id, "falls", falls);
                foreach (var e in ctx.Probe.Episodes)
                {
                    string side = Mathf.Abs(e.Local.z) >= Mathf.Abs(e.Local.x) ? (e.Local.z > 0f ? "front" : "rear") : (e.Local.x > 0f ? "right" : "left");
                    hits.Row(t + 1, e.Time - ctx.TrialStart, e.Prop, e.Part, e.Tall, e.Local.x * 1000f, e.Local.y * 1000f, e.Local.z * 1000f, side, e.Speed, e.YawRate);
                }
                csv.Row(t + 1, start.x, start.y, start.z, ctx.Probe.TallCollisions, ctx.Probe.Collisions - ctx.Probe.TallCollisions, clearance * 1000f, area, driven, falls,
                        cmd.Status == Commands.CommandStatus.Completed);
                ctx.EndTrial(t + 1);
            }
            ctx.Desk.Restore();
            csv.Flush();
            hits.Flush();
            s.Note(Id, "A collision is one contact episode with a prop taller than 4 mm (paper and the mouse pad are driven over). " +
                       "Props under 3 cm (keyboard, phone, mouse pad) are below the sonar beam, so the robot finds them by bumping (stall) and marks them on its map: " +
                       "those bumps are expected and counted separately; only collisions with taller props count against the target.");
        }

        /// <summary>Desk cells with no prop on them (set-up, ground truth).</summary>
        static bool[,] FreeCells(ScenarioContext ctx, out int count)
        {
            var d = ctx.Cfg.nav;
            int w = Mathf.FloorToInt((d.deskMax.x - d.deskMin.x) / Cell), h = Mathf.FloorToInt((d.deskMax.y - d.deskMin.y) / Cell);
            var free = new bool[w, h];
            count = 0;
            for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                var c = new Vector2(d.deskMin.x + (i + 0.5f) * Cell, d.deskMin.y + (j + 0.5f) * Cell);
                free[i, j] = ctx.IsClear(c, Cell * 0.5f) && !ctx.NearDock(c, 0f);
                if (free[i, j]) count++;
            }
            return free;
        }

        /// <summary>Mark free cells under the robot's footprint; returns how many were new.</summary>
        static int Sweep(ScenarioContext ctx, bool[,] free, bool[,] swept)
        {
            var d = ctx.Cfg.nav;
            var p = ctx.TruePos;
            const float half = 0.05f;   // half the chassis width
            int added = 0;
            int i0 = Mathf.FloorToInt((p.x - half - d.deskMin.x) / Cell), i1 = Mathf.FloorToInt((p.x + half - d.deskMin.x) / Cell);
            int j0 = Mathf.FloorToInt((p.y - half - d.deskMin.y) / Cell), j1 = Mathf.FloorToInt((p.y + half - d.deskMin.y) / Cell);
            for (int i = Mathf.Max(0, i0); i <= Mathf.Min(free.GetLength(0) - 1, i1); i++)
            for (int j = Mathf.Max(0, j0); j <= Mathf.Min(free.GetLength(1) - 1, j1); j++)
            {
                if (!free[i, j] || swept[i, j]) continue;
                var c = new Vector2(d.deskMin.x + (i + 0.5f) * Cell, d.deskMin.y + (j + 0.5f) * Cell);
                if ((c - p).sqrMagnitude > half * half) continue;
                swept[i, j] = true;
                added++;
            }
            return added;
        }
    }
}
