using System.Collections;
using DeskBuddy.Motion;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T16 watchdog: a brain-owned move is running while heartbeats arrive; then the heartbeats stop (the brain "dies").
    /// Time from the last heartbeat until the wheels stop (< 1.0 s, 10/10).
    /// </summary>
    public class T16Watchdog : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T16";
        /// <inheritdoc/>
        public string FileName => "T16_watchdog";
        /// <inheritdoc/>
        public string Title => "Watchdog: brain dies mid-move";

        const int SpecTrials = 10;
        const float StoppedMps = 0.005f, DriveBeforeS = 0.8f, TimeoutS = 3f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var actions = D3Find.One<ActionServer>();
            var s = ctx.Summary;
            if (actions == null) { s.Note(Id, "No ActionServer (D3) in this scene."); yield break; }
            var bridge = D3Find.One<Bridge.PbpBridge>();
            bool bridgeWasEnabled = bridge != null && bridge.enabled;
            if (bridge != null) bridge.enabled = false;   // the test plays the brain's heartbeat itself
            var csv = ctx.Csv(FileName, "trial", "stop_time_s", "stopped");
            s.Get(Id, "stop time after last heartbeat (s)", "max < 1.0", m => m.Max < 1.0);
            s.Get(Id, "stopped", "10/10", m => m.Min >= 1);
            int n = ctx.Trials(SpecTrials);
            for (int t = 0; t < n; t++)
            {
                ctx.Progress?.Invoke($"{Id} trial {t + 1}/{n}");
                var start = ctx.RandomClearPose(0.25f, 0.1f);
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                var a = RobotAction.Make("move_distance");
                a.Args["metres"] = "0.4";
                a.FromBrain = true;
                a.TimeoutS = 10f;
                ctx.Firmware.BrainHeartbeat();
                actions.Submit(a, out _);
                float until = Time.time + DriveBeforeS;
                while (Time.time < until) { ctx.Firmware.BrainHeartbeat(); yield return null; }
                float dead = Time.time, stopAt = float.NaN;
                while (Time.time - dead < TimeoutS)
                {
                    yield return new WaitForFixedUpdate();
                    var tel = ctx.Firmware.Latest;   // the robot's own encoders
                    if (Mathf.Abs(tel.WheelSpeedLeft) < StoppedMps && Mathf.Abs(tel.WheelSpeedRight) < StoppedMps) { stopAt = Time.time; break; }
                }
                bool stopped = !float.IsNaN(stopAt);
                float secs = stopped ? stopAt - dead : TimeoutS;
                s.Add(Id, "stop time after last heartbeat (s)", secs);
                s.Add(Id, "stopped", stopped ? 1 : 0);
                csv.Row(t + 1, secs, stopped);
                actions.Cancel(a.Id);
                ctx.EndTrial(t + 1);
                yield return new WaitForSeconds(0.3f);
            }
            if (bridge != null) bridge.enabled = bridgeWasEnabled;
            csv.Flush();
            s.Note(Id, "The firmware watchdog ramps the motors to zero when a brain-owned motion loses its heartbeat; the bridge then drops to Offline mode.");
        }
    }
}
