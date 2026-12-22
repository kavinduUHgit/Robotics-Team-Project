using System.Collections;
using System.Collections.Generic;
using DeskBuddy.Attention;
using DeskBuddy.Hardware;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T11 neck face tracking: the avatar walks side to side at 0.3 m/s; a simulated face detector (sensor simulator:
    /// ground-truth head position → bearing, 8 fps, 120 ms pipeline delay, 1° noise) feeds attention. Scored: RMS of
    /// (true bearing − true neck pan) and the lag that best aligns the two (ground truth for scoring only).
    /// </summary>
    public class T11NeckTracking : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T11";
        /// <inheritdoc/>
        public string FileName => "T11_neck_tracking";
        /// <inheritdoc/>
        public string Title => "Neck face tracking";

        const int SpecTrials = 10;
        const float Speed = 0.3f, Half = 0.25f, TrialS = 8f, SettleS = 1.5f;
        const float DetectHz = 8f, DelayS = 0.12f, NoiseDeg = 1f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var att = D3Find.One<AttentionManager>();
            var neck = D3Find.One<NeckServos>();
            var avatar = D3Find.One<UserAvatar>();
            var s = ctx.Summary;
            if (att == null || neck == null || avatar == null || avatar.head == null || avatar.voice == null) { s.Note(Id, "Needs attention, neck and avatar (D3 scene)."); yield break; }
            var csv = ctx.Csv(FileName, "trial", "t", "true_bearing_deg", "neck_pan_deg", "error_deg");
            s.Get(Id, "RMS error (°)", "< 5", m => m.Mean < 5);
            s.Get(Id, "lag (ms)", "< 150", m => m.Mean < 150);
            var prevSource = att.FaceSource;
            var queue = new Queue<(float t, float pan, float tilt)>();
            AttentionCandidate? latest = null;
            att.FaceSource = () => latest;
            avatar.SetPresent(true);
            var body = ctx.Firmware.transform;
            var voiceHome = avatar.voice.transform.position;
            int n = ctx.Trials(SpecTrials);
            // The look-at loop runs once per frame: at ×4 it would get a quarter of the updates per simulated second that
            // it gets in use, and the test would measure that instead. So this one runs in real time.
            ctx.TimeScaleCap = 1f;
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                D3Find.PlaceCentre(ctx);
                yield return null;
                var toUser = avatar.head.position - body.position;
                ctx.Place(new Vector2(body.position.x, body.position.z), Mathf.Atan2(toUser.x, toUser.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(0.5f);
                ctx.BeginTrial();
                var truth = new List<float>();
                var pan = new List<float>();
                float t0 = Time.time, nextDetect = 0f, phase = (float)ctx.Rng.NextDouble();
                queue.Clear();
                while (Time.time - t0 < TrialS)
                {
                    float tt = Time.time - t0;
                    // Triangle wave at constant 0.3 m/s between ±Half (test harness moves the user).
                    float period = 4f * Half / Speed, x = Mathf.PingPong((tt / period + phase) * 4f * Half, 2f * Half) - Half;
                    avatar.voice.transform.position = voiceHome + Vector3.right * x;
                    float bearing = Bearing(body, avatar.head.position, out float elev);   // ground truth (sensor simulator + scoring)
                    if (Time.time >= nextDetect)
                    {
                        nextDetect = Time.time + 1f / DetectHz;
                        queue.Enqueue((Time.time, bearing + Gauss(ctx) * NoiseDeg, elev));
                    }
                    while (queue.Count > 0 && Time.time - queue.Peek().t >= DelayS)
                    {
                        var q = queue.Dequeue();
                        latest = new AttentionCandidate { Name = "face", Pan = q.pan, Tilt = q.tilt, Score = 0.8f };
                    }
                    yield return new WaitForFixedUpdate();
                    if (tt < SettleS) continue;
                    float np = neck.TrueAnglesDeg.x;
                    truth.Add(bearing);
                    pan.Add(np);
                    csv.Row(t + 1, tt, bearing, np, bearing - np);
                }
                s.Add(Id, "RMS error (°)", Rms(truth, pan, 0));
                s.Add(Id, "lag (ms)", BestLag(truth, pan) * Time.fixedDeltaTime * 1000f);
                ctx.EndTrial(t + 1);
            }
            ctx.TimeScaleCap = float.PositiveInfinity;
            avatar.voice.transform.position = voiceHome;
            att.FaceSource = prevSource;
            csv.Flush();
            s.Note(Id, $"The simulated detector adds {DelayS * 1000f:0} ms of pipeline delay at {DetectHz:0} fps, so part of the lag is the camera path, not the neck.");
        }

        static float Bearing(Transform body, Vector3 target, out float elev)
        {
            var local = body.InverseTransformPoint(target);
            elev = Mathf.Atan2(local.y - 0.12f, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        static float Rms(List<float> a, List<float> b, int shift)
        {
            double sum = 0;
            int n = 0;
            for (int i = 0; i + shift < b.Count && i < a.Count; i++) { double e = a[i] - b[i + shift]; sum += e * e; n++; }
            return n == 0 ? float.NaN : (float)System.Math.Sqrt(sum / n);
        }

        static int BestLag(List<float> truth, List<float> pan)
        {
            int best = 0;
            float bestErr = float.PositiveInfinity;
            for (int k = 0; k < Mathf.Min(120, pan.Count / 2); k++)
            {
                float e = Rms(truth, pan, k);
                if (e < bestErr) { bestErr = e; best = k; }
            }
            return best;
        }

        static float Gauss(ScenarioContext ctx)
        {
            double u1 = 1.0 - ctx.Rng.NextDouble(), u2 = ctx.Rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }
    }
}
