using System.Collections;
using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Perception;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// What a scenario can use: the robot, the brain, the SimulationOracle (ground truth, for
    /// scoring and for setting up trials only), a seeded random stream, CSV output and metrics.
    /// The robot's brain never sees anything from here except commands and a pose it is told
    /// (as if it had been tracking from the dock).
    /// </summary>
    public class ScenarioContext
    {
        /// <summary>The brain under test.</summary>
        public RobotBrain Brain;
        /// <summary>The firmware (battery hook, E-STOP, teleport reset).</summary>
        public FirmwareLoop Firmware;
        /// <summary>Ground truth (scoring only).</summary>
        public SimulationOracle Oracle;
        /// <summary>Manual drive (scripted W).</summary>
        public ManualDriveSource Manual;
        /// <summary>Perception (detector choice, counts).</summary>
        public PerceptionSystem Perception;
        /// <summary>Movable props.</summary>
        public RandomDesk Desk;
        /// <summary>All metrics.</summary>
        public MetricSummary Summary;
        /// <summary>Output folder of this run.</summary>
        public string Folder;
        /// <summary>Seeded stream for this scenario.</summary>
        public System.Random Rng;
        /// <summary>Robot root height when resting on the desk (captured at start).</summary>
        public float RestY;
        /// <summary>Trials per scenario are multiplied by this (1 = the spec's counts).</summary>
        public float TrialScale = 1f;
        /// <summary>Largest time scale the running scenario allows (T11 needs real time).</summary>
        public float TimeScaleCap = float.PositiveInfinity;
        /// <summary>Ground-truth contacts and clearance (scoring only).</summary>
        public TruthProbe Probe;
        /// <summary>Event log of the current scenario.</summary>
        public TrialLogger Log;
        /// <summary>Progress line for the caption (scenario, trial).</summary>
        public System.Action<string> Progress;

        readonly List<RobotEvent> _events = new List<RobotEvent>();
        float _trialStart;

        /// <summary>The blackboard.</summary>
        public BlackBoard BB => Brain.BlackBoard;
        /// <summary>All configs.</summary>
        public DeskBuddyConfig Cfg => Brain.config;
        /// <summary>True robot position (x, z) — scoring only.</summary>
        public Vector2 TruePos => Oracle.TruePose.Position;
        /// <summary>True heading (deg) — scoring only.</summary>
        public float TrueHeadingDeg => Oracle.TruePose.Heading * Mathf.Rad2Deg;
        /// <summary>Sim time the current trial started.</summary>
        public float TrialStart => _trialStart;
        /// <summary>Seconds since <see cref="BeginTrial"/>.</summary>
        public float TrialTime => Time.time - _trialStart;

        /// <summary>Events since <see cref="BeginTrial"/>.</summary>
        public IReadOnlyList<RobotEvent> Events => _events;

        /// <summary>Start listening to events.</summary>
        public void Attach() => EventBus.Published += OnEvent;
        /// <summary>Stop listening.</summary>
        public void Detach() => EventBus.Published -= OnEvent;
        void OnEvent(RobotEvent e) => _events.Add(e);

        /// <summary>Trials to run for a spec count (scaled for quick runs).</summary>
        public int Trials(int specCount) => Mathf.Max(1, Mathf.RoundToInt(specCount * TrialScale));

        /// <summary>Start a trial: clear the event list, the clock and the contact counters.</summary>
        public void BeginTrial()
        {
            _events.Clear();
            _trialStart = Time.time;
            Probe.ResetCounts();
            Firmware.ForceBatteryPercent(100f);   // no low-battery trips mid-trial
        }

        /// <summary>End a trial: write its events to the scenario's event log.</summary>
        public void EndTrial(int trial)
        {
            Manual.Injected = null;
            Log?.Trial(trial, _trialStart, _events);
        }

        /// <summary>
        /// Wipe the robot's map and remembered objects (a fresh layout it hasn't seen). The
        /// runner backs the memory file up first and restores it at the end.
        /// </summary>
        public void ForgetMap() => Brain.ForgetEverything();

        /// <summary>
        /// A random start pose clear of props (set-up, ground truth): at least <paramref name="edgeMargin"/>
        /// from the edges, with <paramref name="radius"/> of free space round it.
        /// </summary>
        public Vector3 RandomClearPose(float edgeMargin, float radius, int attempts = 500)
        {
            var d = Cfg.nav;
            for (int i = 0; i < attempts; i++)
            {
                var p = new Vector2(Range(d.deskMin.x + edgeMargin, d.deskMax.x - edgeMargin), Range(d.deskMin.y + edgeMargin, d.deskMax.y - edgeMargin));
                if (!IsClear(p, radius) || NearDock(p, radius)) continue;
                float heading = Range(0f, 360f);
                if (HeadClear(p, heading)) return new Vector3(p.x, p.y, heading);
            }
            return new Vector3(0f, 0f, 180f);
        }

        /// <summary>Is a point within <paramref name="radius"/> of the dock (set-up check, ground truth)?</summary>
        public bool NearDock(Vector2 p, float radius)
        {
            foreach (var d in DockStation.All)
                if (Vector2.Distance(p, new Vector2(d.transform.position.x, d.transform.position.z)) < radius + 0.08f) return true;
            return false;
        }

        /// <summary>First time (s since trial start) an event with this code arrived, or NaN.</summary>
        public float FirstEvent(string code)
        {
            foreach (var e in _events) if (e.Code == code) return e.Time - _trialStart;
            return float.NaN;
        }

        /// <summary>Did an event with this code arrive this trial?</summary>
        public bool Saw(string code) => !float.IsNaN(FirstEvent(code));

        /// <summary>Count of events with this code this trial.</summary>
        public int Count(string code)
        {
            int n = 0;
            foreach (var e in _events) if (e.Code == code) n++;
            return n;
        }

        /// <summary>
        /// Put the robot somewhere (test set-up): teleport, reset the firmware's latched state,
        /// cancel commands, and tell the brain its pose (as if it had tracked there).
        /// </summary>
        public void Place(Vector2 pos, float headingDeg)
        {
            Manual.Injected = null;
            Brain.Router.CancelActive("test set-up");
            // A reaction clip from the last trial (its body move is a brain action) must not carry into this one.
            var actions = Object.FindFirstObjectByType<DeskBuddy.Motion.ActionServer>();   // set-up only, not a hot path
            if (actions != null) actions.CancelAll("test set-up");
            var ab = Firmware.GetComponent<ArticulationBody>();
            ab.TeleportRoot(new Vector3(pos.x, RestY, pos.y), Quaternion.Euler(0f, headingDeg, 0f));
            ab.linearVelocity = Vector3.zero;
            ab.angularVelocity = Vector3.zero;
            Firmware.ResetAfterTeleport();
            Brain.SetPoseEstimate(new Pose2D(pos.x, pos.y, headingDeg * Mathf.Deg2Rad));
            Firmware.ForceBatteryPercent(100f);   // before the reset, so no low-battery trip re-latches
            Brain.ResetAfterPickUp();
            BB.Sleeping = false;
            BB.Napping = false;
        }

        /// <summary>
        /// Put the robot on its dock (test set-up, ground truth): docked pose, just above the base
        /// plate, then wait for it to settle and the charge contacts to close.
        /// </summary>
        public IEnumerator PlaceOnDock(float settleTimeout = 2f)
        {
            var nav = Cfg.nav;
            Place(nav.dockPose, nav.dockHeadingDeg);
            var ab = Firmware.GetComponent<ArticulationBody>();
            float top = float.NegativeInfinity, lowest = float.PositiveInfinity;
            var from = new Vector3(nav.dockPose.x, RestY + 0.2f, nav.dockPose.y);
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 0.4f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(Firmware.transform)) top = Mathf.Max(top, hit.point.y);
            foreach (var c in Firmware.GetComponentsInChildren<Collider>())
                if (!c.isTrigger) lowest = Mathf.Min(lowest, c.bounds.min.y);
            if (!float.IsInfinity(top) && !float.IsInfinity(lowest))
            {
                float rootAboveFeet = Firmware.transform.position.y - lowest;
                ab.TeleportRoot(new Vector3(nav.dockPose.x, top + rootAboveFeet + DockDropHeight, nav.dockPose.y),
                    Quaternion.Euler(0f, nav.dockHeadingDeg, 0f));
                ab.linearVelocity = Vector3.zero;
                ab.angularVelocity = Vector3.zero;
            }
            yield return WaitUntil(() => BB.OnDock, settleTimeout);
            yield return new WaitForSeconds(DockSettleTime);
        }

        const float DockDropHeight = 0.002f;   // m above the plate, so the robot settles onto it rather than into it
        const float DockSettleTime = 0.5f;     // s on the contacts before a trial starts (the brain re-localises)

        /// <summary>Send a command as the test source.</summary>
        public Command Submit(CommandType type, float value = float.NaN, string target = null) =>
            Brain.Router.Submit(new Command(type, CommandSource.Test, value, target));

        /// <summary>True once a command has finished one way or another.</summary>
        public static bool Done(Command c) => c == null || c.Status == CommandStatus.Completed || c.Status == CommandStatus.Failed ||
                                              c.Status == CommandStatus.Rejected || c.Status == CommandStatus.Cancelled;

        /// <summary>Wait for a command (or the timeout, in sim seconds).</summary>
        public IEnumerator WaitDone(Command c, float timeout)
        {
            float until = Time.time + timeout;
            while (!Done(c) && Time.time < until) yield return null;
        }

        /// <summary>Wait until a condition holds (or the timeout, in sim seconds).</summary>
        public IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float until = Time.time + timeout;
            while (!condition() && Time.time < until) yield return null;
        }

        /// <summary>Random float in [a, b).</summary>
        public float Range(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

        /// <summary>
        /// Is the raised head clear of props at this pose (set-up check, ground truth)? <see cref="IsClear"/> looks at body
        /// height only: the monitor's lower edge hangs 1 mm below the top of the head, and a start with the head inside it
        /// threw the robot over.
        /// </summary>
        public bool HeadClear(Vector2 p, float headingDeg)
        {
            var turn = Quaternion.Euler(0f, headingDeg, 0f);
            var centre = new Vector3(p.x, RestY + HeadCentre.y, p.y) + turn * new Vector3(0f, 0f, HeadCentre.z);
            foreach (var c in Physics.OverlapBox(centre, HeadHalf, turn, ~0, QueryTriggerInteraction.Ignore))
                if (c.CompareTag("Obstacle")) return false;
            return true;
        }

        // The D3 head seen from the resting root, with a few millimetres to spare (m).
        static readonly Vector3 HeadCentre = new Vector3(0f, 0.082f, 0.027f), HeadHalf = new Vector3(0.045f, 0.032f, 0.05f);

        /// <summary>
        /// Is a disc on the desk free of props (set-up check, ground truth)? Flat paper doesn't
        /// count: the robot drives over it.
        /// </summary>
        public bool IsClear(Vector2 p, float radius)
        {
            var d = Cfg.nav;
            if (p.x - radius < d.deskMin.x || p.x + radius > d.deskMax.x || p.y - radius < d.deskMin.y || p.y + radius > d.deskMax.y) return false;
            foreach (var c in Physics.OverlapSphere(new Vector3(p.x, RestY + 0.03f, p.y), radius, ~0, QueryTriggerInteraction.Ignore))
                if (c.CompareTag("Obstacle") && !c.name.StartsWith("PaperSheet")) return false;
            return true;
        }

        /// <summary>Is a straight drive clear of props (set-up check, ground truth)?</summary>
        public bool PathClear(Vector2 from, float headingDeg, float length, float radius)
        {
            float h = headingDeg * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
            var hits = Physics.SphereCastAll(new Vector3(from.x, RestY + 0.03f, from.y), radius, dir, length, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (hit.collider.CompareTag("Obstacle") && !hit.collider.name.StartsWith("PaperSheet")) return false;
            return true;
        }

        /// <summary>Distance from a point to the nearest desk edge (m; negative = off the desk).</summary>
        public float EdgeDistance(Vector2 p)
        {
            var d = Cfg.nav;
            return Mathf.Min(Mathf.Min(p.x - d.deskMin.x, d.deskMax.x - p.x), Mathf.Min(p.y - d.deskMin.y, d.deskMax.y - p.y));
        }

        /// <summary>Open (and remember) a CSV in this run's folder.</summary>
        public CsvWriter Csv(string scenario, params string[] columns) =>
            new CsvWriter(System.IO.Path.Combine(Folder, scenario + ".csv"), columns);
    }
}
