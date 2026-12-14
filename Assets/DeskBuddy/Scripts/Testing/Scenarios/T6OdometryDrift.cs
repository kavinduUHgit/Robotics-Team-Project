using System.Collections;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T6 odometry drift: explore for 60 s on random layouts, then compare where the robot thinks
    /// it is (its own odometry) with where it really is (ground truth).
    /// </summary>
    public class T6OdometryDrift : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T6";
        /// <inheritdoc/>
        public string FileName => "T6_odometry_drift";
        /// <inheritdoc/>
        public string Title => "Odometry drift (explore 60 s)";

        const int SpecTrials = 5;
        const float ExploreSeconds = 60f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var csv = ctx.Csv(FileName, "trial", "x", "z", "heading_deg", "distance_m", "position_error_mm", "heading_error_deg", "stalls", "error_per_metre_mm");
            var s = ctx.Summary;
            s.Get(Id, "final position error (mm)");
            s.Get(Id, "final heading error (°)");
            s.Get(Id, "position error per metre driven (mm/m)");
            s.Get(Id, "stalls per run");
            int n = ctx.Trials(SpecTrials);
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                ctx.Desk.Restore();
                var start = ctx.RandomClearPose(0.12f, 0.09f);
                ctx.Desk.Shuffle(ctx.Rng, new[] { new Vector3(start.x, start.y, 0.1f) });
                ctx.ForgetMap();
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                float d0 = ctx.Oracle.TotalDistance;   // ground truth: scoring only
                var cmd = ctx.Submit(Commands.CommandType.Explore, ExploreSeconds);
                yield return ctx.WaitDone(cmd, ExploreSeconds + 15f);
                yield return new WaitForSeconds(0.3f);
                float dist = ctx.Oracle.TotalDistance - d0;
                float posErr = Vector2.Distance(ctx.BB.Pose.Position, ctx.TruePos);
                float hErr = Mathf.DeltaAngle(ctx.TrueHeadingDeg, ctx.BB.Pose.Heading * Mathf.Rad2Deg);
                int stalls = ctx.Count("STALLED");
                float perMetre = dist > 0.05f ? posErr * 1000f / dist : float.NaN;
                s.Add(Id, "final position error (mm)", posErr * 1000f);
                s.Add(Id, "final heading error (°)", hErr);
                if (!float.IsNaN(perMetre)) s.Add(Id, "position error per metre driven (mm/m)", perMetre);
                s.Add(Id, "stalls per run", stalls);
                csv.Row(t + 1, start.x, start.y, start.z, dist, posErr * 1000f, hErr, stalls, perMetre);
                ctx.EndTrial(t + 1);
            }
            ctx.Desk.Restore();
            csv.Flush();
            s.Note(Id, "Odometry only (no landmarks): the error grows with distance and jumps when the wheels slip against a low obstacle (each stall). " +
                       "On the real robot the dock re-sets the pose (RELOCALISED) every time it charges.");
        }
    }
}
