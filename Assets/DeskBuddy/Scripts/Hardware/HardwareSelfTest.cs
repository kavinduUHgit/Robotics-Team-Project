using System.Collections.Generic;
using System.Text;
using DeskBuddy.Core;
using DeskBuddy.Sensors;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Power-on self test of the simulated hardware (spec 6, Done-when): each device answers and reads something
    /// plausible. Runs from the menu <c>DeskBuddy/D3/Hardware Self-Test</c> or the console (<c>selftest</c>).
    /// Uses only what the devices report.
    /// </summary>
    public static class HardwareSelfTest
    {
        /// <summary>One check.</summary>
        public struct Result
        {
            /// <summary>Device id.</summary>
            public string Device;
            /// <summary>Passed.</summary>
            public bool Pass;
            /// <summary>What was seen.</summary>
            public string Detail;
        }

        /// <summary>Run every check against the registered devices.</summary>
        public static List<Result> Run()
        {
            var results = new List<Result>();
            foreach (var d in DeviceRegistry.All) results.Add(Check(d));
            if (results.Count == 0) results.Add(new Result { Device = "-", Pass = false, Detail = "no devices registered (enter Play mode in the D3 scene)" });
            return results;
        }

        /// <summary>Run and format the results as text.</summary>
        public static string Report()
        {
            var r = Run();
            var sb = new StringBuilder();
            int pass = 0;
            foreach (var x in r)
            {
                if (x.Pass) pass++;
                sb.AppendLine($"{(x.Pass ? "PASS" : "FAIL")}  {x.Device,-10} {x.Detail}");
            }
            sb.Insert(0, $"Hardware self-test: {pass}/{r.Count} pass\n");
            return sb.ToString();
        }

        static Result Check(IDevice d)
        {
            bool ok = d.Health == DeviceHealth.Ok;
            string detail = d.Health.ToString();
            switch (d)
            {
                case Tof8x8 t:
                {
                    var f = t.Latest;
                    int valid = 0;
                    if (f != null) foreach (var s in f.Status) if (s == TofZoneStatus.Valid) valid++;
                    ok &= f != null && f.Sequence > 0 && Time.time - t.Timestamp < 1f && valid > 0;
                    detail = $"frame {f?.Sequence ?? 0}, {valid}/{f?.Status.Length ?? 0} zones valid, {t.Hz:0} Hz";
                    break;
                }
                case CliffSensor c:
                    ok &= !c.Cliff;
                    detail = $"range {(float.IsInfinity(c.Range) ? "none" : (c.Range * 1000f).ToString("0.0") + " mm")}, cliff={c.Cliff}";
                    break;
                case IrProximity p:
                    ok &= Time.time - p.Timestamp < 1f;
                    detail = $"{p.Latest:0} counts";
                    break;
                case ImuIcm42688 i:
                {
                    float g = i.Latest.AccelG.magnitude;
                    ok &= Mathf.Abs(g - 1f) < 0.1f && i.Latest.TiltDeg < 10f;
                    detail = $"|a|={g:0.000} g, tilt {i.Latest.TiltDeg:0.0}°, gyro {i.Latest.GyroDps.magnitude:0.00} °/s";
                    break;
                }
                case NeckServos n:
                    detail = $"pan {n.Pan.CommandedAngle:0.0}°, tilt {n.Tilt.CommandedAngle:0.0}°, stalled={n.Pan.Stalled || n.Tilt.Stalled}";
                    ok &= !n.Pan.Stalled && !n.Tilt.Stalled;
                    break;
                case OledDisplay o:
                    ok &= o.FrameCount > 0;
                    detail = $"{o.Width}×{o.Height}, {o.FrameCount} frames";
                    break;
                case RobotCamera cam:
                    ok &= cam.ShutterClosed || cam.FrameCount > 0;
                    detail = cam.ShutterClosed ? "shutter closed" : $"{cam.FrameCount} stream frames";
                    break;
                case MicArray m:
                    detail = $"level {m.Latest.LevelDb:0} dB" + (m.Latest.Active ? $", DoA {m.Latest.Theta:0}° / {m.Latest.Mirror:0}°" : "");
                    break;
                case LedBar l:
                    ok &= l.Count == 8;
                    detail = $"{l.Count} pixels, headlights {l.HeadlightLevel:0.0}";
                    break;
                case PowerMonitor pm:
                    ok &= pm.Latest.Volts > 6f && pm.Latest.Volts < 8.6f;
                    detail = $"{pm.Latest.Volts:0.000} V, {pm.Latest.Amps * 1000f:0.0} mA";
                    break;
                case ThermalDevice th:
                    ok &= !th.Model.Throttled;
                    detail = $"{th.Model.TempC:0.0} °C, fan {th.Model.FanLevel}, {th.State} {th.ComputeW:0.0} W";
                    break;
                case TrackDrive td:
                    detail = $"counts L {td.CountsLeft} R {td.CountsRight}, I {td.CurrentLeft * 1000f:0} / {td.CurrentRight * 1000f:0} mA";
                    break;
                case SpeakerDevice sp:
                    ok &= sp.Source != null;
                    detail = sp.Playing ? "playing" : "ready";
                    break;
            }
            return new Result { Device = d.Id, Pass = ok, Detail = detail };
        }
    }
}
