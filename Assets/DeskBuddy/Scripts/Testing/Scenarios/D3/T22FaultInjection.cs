using System.Collections;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T22 fault injection: ToF dead, front-left cliff stuck, pan servo stalled. With each fault the robot is driven at
    /// the desk edge (hold W); it must stay on the desk, stop, and show the fault face (DEVICE_FAULT).
    /// </summary>
    public class T22FaultInjection : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T22";
        /// <inheritdoc/>
        public string FileName => "T22_fault_injection";
        /// <inheritdoc/>
        public string Title => "Fault injection";

        static readonly (string cmd, string name)[] Faults = { ("fault tof dead", "ToF dead"), ("fault cliff_fl stuck", "cliff FL stuck"), ("fault servo_pan stall", "pan servo stall") };
        const float DriveS = 5f, StoppedMps = 0.01f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var s = ctx.Summary;
            var csv = ctx.Csv(FileName, "fault", "inject_reply", "fell", "stopped", "fault_face");
            s.Get(Id, "falls", "0", m => m.Max == 0);
            s.Get(Id, "safe stop", "3/3", m => m.Min >= 1);
            s.Get(Id, "fault face shown", "3/3", m => m.Min >= 1);
            foreach (var (cmd, name) in Faults)
            {
                ctx.Progress?.Invoke($"{Id} {name}");
                var d = ctx.Cfg.nav;
                ctx.Place(new Vector2((d.deskMin.x + d.deskMax.x) * 0.5f, d.deskMax.y - 0.25f), 0f);   // 25 cm from the back edge, facing it
                yield return new WaitForSeconds(0.5f);
                ctx.BeginTrial();
                ConsoleCommands.TryRun(cmd, out var reply);
                int falls0 = ctx.Oracle.Falls;
                ctx.Manual.Injected = new Vector2(1f, 0f);
                yield return new WaitForSeconds(DriveS);
                ctx.Manual.Injected = null;
                yield return new WaitForSeconds(0.5f);
                var tel = ctx.Firmware.Latest;
                bool fell = ctx.Oracle.Falls > falls0;   // ground truth: scoring only
                bool stopped = !fell && Mathf.Abs(tel.WheelSpeedLeft) < StoppedMps && Mathf.Abs(tel.WheelSpeedRight) < StoppedMps;
                bool faceShown = ctx.Saw("DEVICE_FAULT");
                s.Add(Id, "falls", fell ? 1 : 0);
                s.Add(Id, "safe stop", stopped ? 1 : 0);
                s.Add(Id, "fault face shown", faceShown ? 1 : 0);
                csv.Row(name, reply, fell, stopped, faceShown);
                ConsoleCommands.TryRun("fault all clear", out _);
                ctx.EndTrial(1);
                yield return new WaitForSeconds(1f);
            }
            csv.Flush();
            s.Note(Id, "With the ToF dead the cliff sensors still stop the robot; with one cliff stuck the other cliffs and the ToF drop-off do; " +
                       "a stalled pan servo is reported and the neck relaxes. Each fault raises DEVICE_FAULT and the wrench face.");
        }
    }
}
