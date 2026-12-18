using System.Collections;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>T17 servo limits fuzz: 1,000 random neck commands (incl. far out of range, NaN, ∞); the true joint angles
    /// must never leave the hard limits (scored with ground truth).</summary>
    public class T17ServoFuzz : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T17";
        /// <inheritdoc/>
        public string FileName => "T17_servo_fuzz";
        /// <inheritdoc/>
        public string Title => "Servo limits fuzz";

        const int SpecCommands = 1000;
        const float HoldS = 0.03f, ToleranceDeg = 0.5f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var neck = D3Find.One<NeckServos>();
            var s = ctx.Summary;
            if (neck == null || neck.hardware == null) { s.Note(Id, "No D3 neck in this scene."); yield break; }
            var lim = neck.hardware.neck;
            var csv = ctx.Csv(FileName, "command", "pan_cmd", "tilt_cmd", "pan_true", "tilt_true", "violation");
            s.Get(Id, "violations", "total = 0", m => m.Values.Count == 0 || m.Max == 0);
            int n = ctx.Trials(SpecCommands), violations = 0;
            for (int i = 0; i < n; i++)
            {
                float p = Fuzz(ctx), tl = Fuzz(ctx);
                neck.Command(p, tl);
                float until = Time.time + HoldS;
                bool bad = false;
                Vector2 a = Vector2.zero;
                while (Time.time < until)
                {
                    yield return new WaitForFixedUpdate();
                    a = neck.TrueAnglesDeg;   // ground truth: scoring only
                    bad |= float.IsNaN(a.x) || float.IsNaN(a.y) || a.x < lim.panHardDeg.x - ToleranceDeg || a.x > lim.panHardDeg.y + ToleranceDeg ||
                           a.y < lim.tiltHardDeg.x - ToleranceDeg || a.y > lim.tiltHardDeg.y + ToleranceDeg;
                }
                if (bad) violations++;
                if (bad || i % 50 == 0) csv.Row(i + 1, p, tl, a.x, a.y, bad);
                if (i % 100 == 0) ctx.Progress?.Invoke($"{Id} command {i}/{n}");
            }
            s.Add(Id, "violations", violations);
            neck.Command(0f, 0f);
            csv.Flush();
            s.Note(Id, $"{n} commands, {violations} hard-limit violations. Commands are clamped to the soft limits by the servo model; NaN/∞ are rejected.");
        }

        static float Fuzz(ScenarioContext ctx)
        {
            double r = ctx.Rng.NextDouble();
            if (r < 0.02) return float.NaN;
            if (r < 0.04) return ctx.Rng.Next(2) == 0 ? float.PositiveInfinity : float.NegativeInfinity;
            if (r < 0.3) return ctx.Range(-720f, 720f);
            return ctx.Range(-120f, 120f);
        }
    }
}
