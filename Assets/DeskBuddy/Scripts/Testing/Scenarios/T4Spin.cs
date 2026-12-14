using System.Collections;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T4 spin 360: how far the robot thinks it turned (wheel odometry) against how far it really
    /// turned (ground truth), and how close the real turn was to 360°.
    /// </summary>
    public class T4Spin : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T4";
        /// <inheritdoc/>
        public string FileName => "T4_spin360";
        /// <inheritdoc/>
        public string Title => "Spin 360";

        const int SpecTrials = 10;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            var csv = ctx.Csv(FileName, "trial", "x", "z", "heading_deg", "odometry_deg", "true_deg", "heading_error_deg", "turn_error_deg", "seconds");
            var s = ctx.Summary;
            s.Get(Id, "heading error, odometry vs truth (°)", "|mean| ≤ 5", m => System.Math.Abs(m.Mean) <= 5);
            s.Get(Id, "real turn minus 360 (°)", "|mean| ≤ 10", m => System.Math.Abs(m.Mean) <= 10);
            s.Get(Id, "time (s)");
            int n = ctx.Trials(SpecTrials);
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                var start = ctx.RandomClearPose(0.12f, 0.1f);
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                float odo0 = ctx.BB.Odometry.TotalTurn * Mathf.Rad2Deg;
                float true0 = ctx.Oracle.TotalYawDeg;   // ground truth: scoring only
                var cmd = ctx.Submit(Commands.CommandType.Spin, 360f);
                yield return ctx.WaitDone(cmd, 30f);
                float secs = ctx.TrialTime;
                yield return new WaitForSeconds(0.3f);   // settle
                float odo = ctx.BB.Odometry.TotalTurn * Mathf.Rad2Deg - odo0;
                float real = ctx.Oracle.TotalYawDeg - true0;
                s.Add(Id, "heading error, odometry vs truth (°)", odo - real);
                s.Add(Id, "real turn minus 360 (°)", Mathf.Abs(real) - 360f);
                s.Add(Id, "time (s)", secs);
                csv.Row(t + 1, start.x, start.y, start.z, odo, real, odo - real, Mathf.Abs(real) - 360f, secs);
                ctx.EndTrial(t + 1);
            }
            csv.Flush();
            s.Note(Id, "The heading error is what the robot's encoders get wrong on a turn on the spot (wheel slip, rounding); " +
                       "the turn error is how far the real spin missed 360°.");
        }
    }
}
