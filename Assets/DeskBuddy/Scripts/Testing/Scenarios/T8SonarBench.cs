using System.Collections;
using DeskBuddy.Sensors;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T8 sonar bench: the HC-SR04 model against a flat board at 5, 10, 20, 40 and 80 cm, square
    /// on (0°) and turned 30°. 50 raw readings each: mean, spread and dropouts. The desk is
    /// cleared for the bench and the board is a temporary object (test set-up).
    /// </summary>
    public class T8SonarBench : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T8";
        /// <inheritdoc/>
        public string FileName => "T8_sonar";
        /// <inheritdoc/>
        public string Title => "Sonar bench";

        static readonly float[] Distances = { 0.05f, 0.1f, 0.2f, 0.4f, 0.8f };
        static readonly float[] Angles = { 0f, 30f };
        const int SpecReadings = 50;
        static readonly Vector3 BoardSize = new Vector3(0.3f, 0.15f, 0.01f);
        static readonly Vector2 BenchSpot = new Vector2(-0.55f, 0f);   // robot faces +X along the desk

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var sonar = Object.FindFirstObjectByType<SonarHCSR04>();
            var props = GameObject.Find("Environment/Props");
            var csv = ctx.Csv(FileName, "distance_m", "angle_deg", "reading", "raw_m", "echo");
            var s = ctx.Summary;
            int perPoint = Mathf.Max(10, ctx.Trials(SpecReadings));
            if (props != null) RandomDesk.SetAllActive(props.transform, false);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "T8_Board";
            board.tag = "Obstacle";
            board.layer = LayerMask.NameToLayer("Environment");
            board.transform.localScale = BoardSize;
            ctx.Place(BenchSpot, 90f);
            yield return new WaitForSeconds(0.5f);
            var bias = new float[Angles.Length];
            var drop = new float[Angles.Length];
            for (int a = 0; a < Angles.Length; a++)
            foreach (float d in Distances)
            {
                float angle = Angles[a];
                ctx.Progress?.Invoke($"{Id} {d * 100f:0} cm at {angle:0}°");
                // Board face centred on the beam axis, d in front of the transducer, turned by angle.
                var origin = sonar.transform.position;
                var fwd = Vector3.ProjectOnPlane(ctx.Firmware.transform.forward, Vector3.up).normalized;
                var rot = Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, angle, 0f);
                board.transform.SetPositionAndRotation(origin + fwd * d + rot * Vector3.forward * (BoardSize.z * 0.5f), rot);
                Physics.SyncTransforms();
                yield return new WaitForSeconds(0.2f);
                string key = $"{d * 100f:0} cm @ {angle:0}°";
                var m = s.Get(Id, $"{key}: reading (mm)", angle == 0f ? $"|mean − {d * 1000f:0}| ≤ {Tolerance(d) * 1000f:0}" : null,
                              angle == 0f ? (System.Func<MetricSummary.Metric, bool>)(x => System.Math.Abs(x.Mean - d * 1000f) <= Tolerance(d) * 1000f) : null);
                int dropouts = 0;
                for (int i = 0; i < perPoint; i++)
                {
                    int count = sonar.MeasurementCount;
                    yield return ctx.WaitUntil(() => sonar.MeasurementCount != count, 1f);
                    bool echo = sonar.HasEcho && sonar.RawDistance < ctx.Cfg.sensors.sonarMaxRange - 1e-3f;
                    if (echo) m.Values.Add(sonar.RawDistance * 1000f);
                    else dropouts++;
                    csv.Row(d, angle, i + 1, sonar.RawDistance, echo);
                }
                float pct = 100f * dropouts / perPoint;
                drop[a] += pct / Distances.Length;
                if (m.Values.Count > 0) bias[a] += ((float)m.Mean - d * 1000f) / Distances.Length;
                s.Get(Id, $"{key}: dropout (%)", angle == 0f ? "≤ 10 %" : null, angle == 0f ? (System.Func<MetricSummary.Metric, bool>)(x => x.Mean <= 10) : null)
                 .Values.Add(pct);
            }
            Object.Destroy(board);
            if (props != null) RandomDesk.SetAllActive(props.transform, true);
            csv.Flush();
            var parts = new System.Collections.Generic.List<string>();
            for (int a = 0; a < Angles.Length; a++)
                parts.Add($"at {Angles[a]:0}° the readings were {Mathf.Abs(bias[a]):0.#} mm {(bias[a] >= 0f ? "long" : "short")} on average with {drop[a]:0.#} % dropouts");
            s.Note(Id, string.Join("; ", parts) + ". Square on, the error is the modelled noise (a few mm, growing with range). " +
                       "Turned 30°, the nearer half of the board is hit first by the beam cone, so the first echo comes from closer than the centre and reads short; " +
                       $"30° is still inside the model's {ctx.Cfg.sensors.sonarSpecularMaxIncidence:0}° specular limit, so the board still echoes. " +
                       "Past that angle a smooth board reflects the sound away and the sonar sees nothing: the real HC-SR04's main weakness on a desk.");
        }

        /// <summary>Allowed bias square on: 1 cm plus 2 % of range.</summary>
        static float Tolerance(float d) => 0.01f + 0.02f * d;
    }
}
