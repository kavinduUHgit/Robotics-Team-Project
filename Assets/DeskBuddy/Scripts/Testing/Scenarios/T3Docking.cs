using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T3 docking, point A to point B: the desk in its original layout (nothing shuffled), and the
    /// robot starts beside each desk object in turn, facing it, then is told to dock. It knows where
    /// it is at the start (as after driving there from the dock: odometry, gyro and the dock marker
    /// keep it within a centimetre or two). The map is wiped once at the start of the scenario and
    /// then kept, as on a real desk the robot lives on. Scored with ground truth: success, time,
    /// the distance it really drove against the straight line (how direct it was), stalls and
    /// recoveries, and the sideways offset and yaw on the dock.
    /// </summary>
    public class T3Docking : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T3";
        /// <inheritdoc/>
        public string FileName => "T3_docking";
        /// <inheritdoc/>
        public string Title => "Dock from beside each desk object (original layout)";

        const float Timeout = 120f;
        const float MinFromDock = 0.25f;
        const float StartBattery = 60f;
        const float RobotClearance = 0.075f;   // free radius round the start (m): the robot's half-width plus a little
        static readonly float[] Gaps = { 0.015f, 0.04f, 0.07f, 0.1f };   // distance from the object's side, nearest that fits (m)
        const int Directions = 16;             // sides tried round each object
        // Objects that are not separate places to start from: the laptop sits on the book stack,
        // the cable has no body.
        static readonly string[] Skip = { "Laptop", "Cable_USB-C" };

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            ctx.Desk.Restore();
            ctx.ForgetMap();
            var dock = DockStation.All[0].transform;
            // D3 docks by the fiducial on the dock (camera MarkerDetector): count sightings per trial.
            var marker = Object.FindFirstObjectByType<DeskBuddy.Perception.MarkerDetector>();
            var dockPos = new Vector2(dock.position.x, dock.position.z);
            var csv = ctx.Csv(FileName, "trial", "object", "x", "z", "heading_deg", "success", "seconds", "driven_m", "straight_m",
                              "directness", "stalls", "recoveries", "lateral_mm", "yaw_deg");
            var s = ctx.Summary;
            s.Get(Id, "success (%)", "≥ 90 %", m => m.Mean >= 90);
            s.Get(Id, "time to dock (s)");
            s.Get(Id, "directness (straight line / distance driven)");
            s.Get(Id, "stalls per trial");
            s.Get(Id, "recoveries per trial");
            s.Get(Id, "lateral offset (mm)", "|max| ≤ 14", m => m.Values.All(v => System.Math.Abs(v) <= 14));
            s.Get(Id, "yaw error (°)");

            var starts = StartPoses(ctx, dockPos);
            int t = 0, ok = 0;
            var failed = new List<string>();
            foreach (var (name, start) in starts)
            {
                t++;
                ctx.Progress?.Invoke($"{Id} trial {t}/{starts.Count}: from the {name}");
                // Earlier trials push the light props about: one lying on this start would leave the robot wedged on top of it.
                if (!ctx.IsClear(new Vector2(start.x, start.y), RobotClearance) || !ctx.HeadClear(new Vector2(start.x, start.y), start.z))
                {
                    ctx.Desk.Restore();
                    yield return new WaitForFixedUpdate();
                    EventBus.Publish(RobotEventType.Test, "DESK_RESTORED", $"trial {t}: a moved prop lay on the start spot");
                }
                ctx.Place(new Vector2(start.x, start.y), start.z);
                yield return new WaitForSeconds(0.3f);
                ctx.BeginTrial();
                int sightings0 = marker != null ? marker.Sightings : 0;
                ctx.Firmware.ForceBatteryPercent(StartBattery);   // so it really charges once docked
                // Ground truth: the path really driven, for scoring only.
                float driven = 0f;
                var last = ctx.TruePos;
                var cmd = ctx.Submit(Commands.CommandType.Dock);
                yield return ctx.WaitUntil(() =>
                {
                    driven += Vector2.Distance(last, ctx.TruePos);
                    last = ctx.TruePos;
                    return ctx.Saw("DOCKED") || ctx.Saw("DOCK_FAILED") || ScenarioContext.Done(cmd);
                }, Timeout);
                yield return new WaitForSeconds(0.5f);
                bool success = ctx.Saw("DOCKED") && ctx.BB.Telemetry.OnDockContacts;
                float secs = success ? ctx.FirstEvent("DOCKED") : ctx.TrialTime;
                var local = dock.InverseTransformPoint(ctx.Firmware.transform.position);   // ground truth, scoring
                float yaw = Mathf.DeltaAngle(ctx.BB.DockPose.Heading * Mathf.Rad2Deg, ctx.Firmware.transform.eulerAngles.y);
                float straight = Vector2.Distance(new Vector2(start.x, start.y), dockPos);
                float directness = driven > 1e-3f ? straight / driven : 0f;
                int stalls = ctx.Count("STALLED");
                int recoveries = ctx.Count("RECOVERED");
                if (success) ok++;
                else failed.Add(name);
                s.Add(Id, "success (%)", success ? 100 : 0);
                s.Add(Id, "stalls per trial", stalls);
                s.Add(Id, "recoveries per trial", recoveries);
                if (marker != null) s.Add(Id, "marker sightings per trial", marker.Sightings - sightings0);
                if (success)
                {
                    s.Add(Id, "time to dock (s)", secs);
                    s.Add(Id, "directness (straight line / distance driven)", directness);
                    s.Add(Id, "lateral offset (mm)", local.x * 1000f);
                    s.Add(Id, "yaw error (°)", yaw);
                }
                csv.Row(t, name, start.x, start.y, start.z, success, secs, driven, straight, directness, stalls, recoveries, local.x * 1000f, yaw);
                ctx.Brain.Router.CancelAll("trial done");
                ctx.EndTrial(t);
            }
            csv.Flush();
            s.Note(Id, $"{ok}/{starts.Count} docked and charged, one start beside each desk object." +
                       (failed.Count > 0 ? $" Failed from: {string.Join(", ", failed)}." : "") +
                       " Directness 1 = drove the straight line; offsets and yaw are over the successful runs (the pogo pads tolerate ±14 mm).");
        }

        /// <summary>
        /// One start per desk object (set-up, ground truth): the clear spot beside it that faces the
        /// open desk best, facing the object.
        /// </summary>
        static List<(string, Vector3)> StartPoses(ScenarioContext ctx, Vector2 dockPos)
        {
            var result = new List<(string, Vector3)>();
            var props = GameObject.Find("Environment/Props");
            if (props == null) return result;
            var nav = ctx.Cfg.nav;
            var centre = (nav.deskMin + nav.deskMax) * 0.5f;
            foreach (Transform obj in props.transform)
            {
                if (Skip.Contains(obj.name)) continue;
                var cols = obj.GetComponentsInChildren<Collider>();
                if (cols.Length == 0) continue;
                var b = cols[0].bounds;
                foreach (var c in cols) b.Encapsulate(c.bounds);
                var mid = new Vector2(b.center.x, b.center.z);
                var half = new Vector2(b.extents.x, b.extents.z);
                // Try the sides in order of how much they face the open middle of the desk.
                var toCentre = (centre - mid).sqrMagnitude > 1e-6f ? (centre - mid).normalized : Vector2.down;
                var dirs = Enumerable.Range(0, Directions)
                    .Select(i => { float a = i * 2f * Mathf.PI / Directions; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); })
                    .OrderByDescending(d => Vector2.Dot(d, toCentre));
                // Right beside it if the robot fits there; where the monitor or the laptop hangs over every such spot, a little
                // further off, so each object still gives one start.
                foreach (float gap in Gaps)
                {
                    var start = SpotBeside(ctx, mid, half, dirs, gap, dockPos);
                    if (!start.HasValue) continue;
                    result.Add((obj.name, start.Value));
                    break;
                }
            }
            return result;
        }

        static Vector3? SpotBeside(ScenarioContext ctx, Vector2 mid, Vector2 half, IEnumerable<Vector2> dirs, float gap, Vector2 dockPos)
        {
            foreach (var d in dirs)
            {
                // Distance from the middle to the box side along d, then the gap and the robot.
                float side = Mathf.Min(Mathf.Abs(d.x) > 1e-4f ? half.x / Mathf.Abs(d.x) : float.MaxValue,
                                       Mathf.Abs(d.y) > 1e-4f ? half.y / Mathf.Abs(d.y) : float.MaxValue);
                var p = mid + d * (side + gap + RobotClearance);
                if (!ctx.IsClear(p, RobotClearance) || ctx.NearDock(p, RobotClearance) || Vector2.Distance(p, dockPos) < MinFromDock) continue;
                float facing = Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg;   // looking at the object
                if (ctx.HeadClear(p, facing)) return new Vector3(p.x, p.y, facing);
            }
            return null;
        }
    }
}
