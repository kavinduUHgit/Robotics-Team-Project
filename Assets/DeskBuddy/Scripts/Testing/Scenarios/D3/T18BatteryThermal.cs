using System.Collections;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T18 battery + thermal: the Pi runs the LLM load (ComputeState.Llm) off the dock for a scaled 30 minutes while the
    /// robot idles; the battery drop is extrapolated to a runtime (target 1.4 h ±15 %) and throttling is logged.
    /// </summary>
    public class T18BatteryThermal : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T18";
        /// <inheritdoc/>
        public string FileName => "T18_battery_thermal";
        /// <inheritdoc/>
        public string Title => "Battery + thermal (LLM chat load)";

        const float SpecSeconds = 1800f, TargetH = 1.4f, Band = 0.15f, SampleS = 5f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var thermal = D3Find.One<ThermalDevice>();
            var s = ctx.Summary;
            if (thermal == null) { s.Note(Id, "No thermal device (D3) in this scene."); yield break; }
            var csv = ctx.Csv(FileName, "t_s", "battery_pct", "soc_c", "fan", "throttled");
            s.Get(Id, "extrapolated runtime (h)", $"{TargetH} ±{Band * 100:0} %", m => System.Math.Abs(m.Mean - TargetH) <= TargetH * Band);
            s.Get(Id, "peak SoC temperature (°C)");
            s.Get(Id, "time throttled (%)");
            D3Find.PlaceCentre(ctx);
            yield return new WaitForSeconds(0.5f);
            var prev = thermal.State;
            thermal.State = ComputeState.Llm;
            float dur = Mathf.Max(60f, SpecSeconds * ctx.TrialScale), t0 = Time.time;
            float pct0 = ctx.Firmware.Latest.BatteryPercent, peak = 0f;
            int samples = 0, throttled = 0;
            while (Time.time - t0 < dur)
            {
                yield return new WaitForSeconds(SampleS);
                var tel = ctx.Firmware.Latest;
                var m = thermal.Model;
                peak = Mathf.Max(peak, m.TempC);
                samples++;
                if (m.Throttled) throttled++;
                csv.Row(Time.time - t0, tel.BatteryPercent, m.TempC, m.FanLevel, m.Throttled);
                ctx.Progress?.Invoke($"{Id} {Time.time - t0:0}/{dur:0} s, battery {tel.BatteryPercent:0.0} %");
            }
            thermal.State = prev;
            float used = pct0 - ctx.Firmware.Latest.BatteryPercent;
            // The gauge's 100 % is the whole pack; the spec's runtime is to the cut-off (usable Wh of the nominal Wh):
            // extrapolate to that share, from the robot's own percentage and its configured pack numbers.
            var bc = ctx.Cfg.battery;
            float usablePct = 100f * Mathf.Clamp01(thermal.hardware != null
                ? thermal.hardware.power.usableWh / (bc.capacityMah / 1000f * bc.vNominal) : 1f);
            float hours = used > 0.01f ? dur / 3600f * usablePct / used : float.PositiveInfinity;
            s.Add(Id, "extrapolated runtime (h)", hours);
            s.Add(Id, "peak SoC temperature (°C)", peak);
            s.Add(Id, "time throttled (%)", samples > 0 ? 100f * throttled / samples : 0f);
            csv.Flush();
            s.Note(Id, $"Runtime is extrapolated to the usable {usablePct:0} % of the pack (to the cut-off), as the spec's 21 Wh ÷ 14.9 W.");
            s.Note(Id, $"{dur / 60f:0} min of LLM load used {used:0.0} % of the battery (the percentage comes from the robot's own INA219/voltage estimate).");
        }
    }
}
