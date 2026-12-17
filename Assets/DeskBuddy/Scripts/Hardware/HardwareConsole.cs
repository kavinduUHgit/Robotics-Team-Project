using System.Text;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Console verbs for the hardware (spec 6.16): <c>selftest</c>, <c>devices</c>, <c>fault &lt;device&gt; &lt;mode&gt;</c>
    /// (e.g. <c>fault tof dead</c>, <c>fault cliff_fl stuck</c>, <c>fault servo_pan stall</c>, <c>fault all clear</c>),
    /// <c>touch &lt;pad&gt; &lt;gesture&gt;</c>, <c>power &lt;sleep|idle|listening|llm&gt;</c>.
    /// Faults only break sensors and actuators: they never switch off the firmware's safety layer.
    /// </summary>
    public static class HardwareConsole
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RegisterVerbs()
        {
            ConsoleCommands.Register("selftest", _ => HardwareSelfTest.Report());
            ConsoleCommands.Register("devices", _ => Devices());
            ConsoleCommands.Register("fault", Fault);
            ConsoleCommands.Register("touch", Touch);
            ConsoleCommands.Register("power", Power);
        }

        static string Devices()
        {
            var sb = new StringBuilder();
            foreach (var d in DeviceRegistry.All)
            {
                sb.Append(d.Id).Append(' ').Append(d.Health);
                if (d is IFaultable f) sb.Append(" [").Append(string.Join(", ", f.FaultModes)).Append(']');
                sb.AppendLine();
            }
            return sb.Length > 0 ? sb.ToString() : "no devices";
        }

        static string Fault(string[] a)
        {
            if (a.Length == 0 || a[0] == "list") return Devices();
            if (a.Length < 2) return "usage: fault <device> <mode>   (fault list)";
            string id = a[0].ToLowerInvariant(), mode = a[1].ToLowerInvariant();
            if (id == "all" && mode == "clear")
            {
                foreach (var d in DeviceRegistry.All) if (d is IFaultable f) f.InjectFault("clear");
                return "all faults cleared";
            }
            // servo_pan / servo_tilt live in the neck device.
            if (id.StartsWith("servo_")) { mode = id.Substring(6) + "_" + mode; id = "neck"; }
            if (DeviceRegistry.Find(id) is IFaultable dev)
                return dev.InjectFault(mode) ? $"{dev.Id}: {mode} → {dev.Health}" : $"{dev.Id} has no fault '{a[1]}' (has: {string.Join(", ", dev.FaultModes)})";
            return $"no device '{a[0]}' (try: fault list)";
        }

        static string Touch(string[] a)
        {
            if (a.Length < 2) return "usage: touch <head|top|left|right> <pat|hold|stroke|doubletap>";
            if (!System.Enum.TryParse(a[1], true, out TouchGesture g)) return "unknown gesture " + a[1];
            var pads = DeviceRegistry.Find("touch") as TouchPads;
            if (pads == null) return "no touch pads";
            return pads.Simulate(a[0].ToLowerInvariant(), g, g == TouchGesture.Stroke ? Vector2.right : Vector2.zero) ? $"touched {a[0]} ({g})" : "no pad " + a[0];
        }

        static string Power(string[] a)
        {
            var th = DeviceRegistry.Find("thermal") as ThermalDevice;
            if (th == null) return "no thermal device";
            if (a.Length == 0) return $"{th.State}: {th.ComputeW:0.0} W, {th.Model.TempC:0.0} °C";
            if (!System.Enum.TryParse(a[0], true, out ComputeState s)) return "states: sleep, idle, listening, llm";
            th.State = s;
            return $"compute state {s} ({th.ComputeW:0.0} W)";
        }
    }
}
