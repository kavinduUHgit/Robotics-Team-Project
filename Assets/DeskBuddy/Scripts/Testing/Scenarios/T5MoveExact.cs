using System.Collections;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>T5 MoveExact 20 cm: the real distance driven along the start heading (ground truth) against 200 mm.</summary>
    public class T5MoveExact : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T5";
        /// <inheritdoc/>
        public string FileName => "T5_move_exact";
        /// <inheritdoc/>
        public string Title => "MoveExact 20 cm";

        const int SpecTrials = 10;
        const float Distance = 0.2f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var csv = ctx.Csv(FileName, "trial", "x", "z", "heading_deg", "true_mm", "odometry_mm", "error_mm", "sideways_mm", "seconds");
            var s = ctx.Summary;
            s.Get(Id, "distance error (mm)", "|mean| ≤ 10", m => System.Math.Abs(m.Mean) <= 10);
            s.Get(Id, "sideways drift (mm)");
            s.Get(Id, "time (s)");
            int n = ctx.Trials(SpecTrials);
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                var start = PickStart(ctx);
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                var p0 = ctx.TruePos;   // ground truth: scoring only
                float odo0 = ctx.BB.Odometry.SignedDistance;
                var cmd = ctx.Submit(Commands.CommandType.Move, Distance);
                yield return ctx.WaitDone(cmd, 20f);
                float secs = ctx.TrialTime;
                yield return new WaitForSeconds(0.3f);
                float h = start.z * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(h), Mathf.Cos(h));
                var delta = ctx.TruePos - p0;
                float along = Vector2.Dot(delta, dir), side = Vector2.Dot(delta, new Vector2(dir.y, -dir.x));
                float odo = ctx.BB.Odometry.SignedDistance - odo0;
                s.Add(Id, "distance error (mm)", (along - Distance) * 1000f);
                s.Add(Id, "sideways drift (mm)", side * 1000f);
                s.Add(Id, "time (s)", secs);
                csv.Row(t + 1, start.x, start.y, start.z, along * 1000f, odo * 1000f, (along - Distance) * 1000f, side * 1000f, secs);
                ctx.EndTrial(t + 1);
            }
            csv.Flush();
            s.Note(Id, "Positive error = overshoot. MoveExact stops on the encoder count, so the error is mostly braking overshoot and wheel slip.");
        }

        /// <summary>A start with 35 cm clear ahead and the end well inside the desk (set-up, ground truth).</summary>
        static Vector3 PickStart(ScenarioContext ctx)
        {
            for (int i = 0; i < 300; i++)
            {
                var p = ctx.RandomClearPose(0.1f, 0.08f);
                float h = p.z * Mathf.Deg2Rad;
                var end = new Vector2(p.x, p.y) + 0.3f * new Vector2(Mathf.Sin(h), Mathf.Cos(h));
                if (ctx.PathClear(new Vector2(p.x, p.y), p.z, 0.35f, 0.06f) && ctx.EdgeDistance(end) > 0.08f && !ctx.NearDock(end, 0.08f)) return p;
            }
            return new Vector3(-0.2f, 0.1f, 90f);
        }
    }
}
