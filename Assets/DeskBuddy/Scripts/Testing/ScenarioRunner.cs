using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Perception;
using DeskBuddy.Testing.Scenarios;
using DeskBuddy.UI;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Runs the T1..T10 scenarios (F5, or the menu DeskBuddy/Run All Scenarios) with a fixed
    /// seed and a faster clock, writes one CSV (+ an event log) per scenario to
    /// <c>TestResults/&lt;yyyy-MM-dd_HHmm&gt;/</c> and a <c>summary.md</c> at the end. The robot's
    /// memory file is backed up first and put back afterwards, so tests don't change what it knows.
    /// </summary>
    public class ScenarioRunner : ConfiguredBehaviour
    {
        [Tooltip("The brain.")] public RobotBrain brain;
        [Tooltip("Manual drive (for the hold-W edge test).")] public ManualDriveSource manualDrive;
        [Tooltip("Perception (detector switch for T7).")] public PerceptionSystem perception;
        [Tooltip("Caption panel for progress.")] public CaptionPanel captions;
        [Tooltip("Demo director (tests don't start while the demo runs).")] public DemoDirector demo;

        /// <summary>The runner in the scene (for the editor menu and PlayMode tests).</summary>
        public static ScenarioRunner Instance { get; private set; }
        /// <summary>True while scenarios are running.</summary>
        public bool Running => _run != null;
        /// <summary>Output folder of the latest run.</summary>
        public string LastFolder { get; private set; }
        /// <summary>Metrics of the latest run.</summary>
        public MetricSummary LastSummary { get; private set; }
        /// <summary>Raised with the output folder when a run ends.</summary>
        public event Action<string> Finished;

        /// <summary>All scenarios, in report order.</summary>
        public static IScenario[] AllScenarios()
        {
            // D3 (has the 8×8 ToF): ToF bench instead of sonar, plus T11–T22; D2 keeps its original set.
            bool d3 = UnityEngine.Object.FindFirstObjectByType<DeskBuddy.Hardware.Tof8x8>(FindObjectsInactive.Include) != null;
            if (!d3)
                return new IScenario[]
                {
                    new T1EdgeSafety(), new T2ObstacleAvoidance(), new T3Docking(), new T4Spin(), new T5MoveExact(),
                    new T6OdometryDrift(), new T7FindPhone(), new T8SonarBench(), new T9IntentAccuracy(), new T10LowObstacle(), new T11EverydayCommands(),
                };
            var list = new System.Collections.Generic.List<IScenario>
            {
                new T1EdgeSafety(), new T2ObstacleAvoidance(), new T3Docking(), new T4Spin(), new T5MoveExact(),
                new T6OdometryDrift(), new T7FindPhone(), new Scenarios.D3.T8TofBench(), new T9IntentAccuracy(), new T10LowObstacle(),
                new Scenarios.D3.T11NeckTracking(), new Scenarios.D3.T12ExpressionLatency(),
                new Scenarios.D3.T16Watchdog(), new Scenarios.D3.T17ServoFuzz(), new Scenarios.D3.T18BatteryThermal(),
                new Scenarios.D3.T19RoomSensors(), new Scenarios.D3.T21Soak(), new Scenarios.D3.T22FaultInjection(),
                new T11EverydayCommands { IdOverride = "T23" },
            };
            list.AddRange(Scenarios.D3.BrainEvalImport.All());
            return list.ToArray();
        }

        Coroutine _run;
        string _memoryBackup;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            // Play stopped mid-run: still put the robot's memory back (this runs after the
            // brain's save-on-quit, so the restore wins).
            if (_run != null && brain != null) RestoreMemory(brain.BlackBoard, _memoryBackup);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (_ctx != null) PaceTime();
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive || !kb.f5Key.wasPressedThisFrame) return;
            if (Running) Debug.Log("[DeskBuddy] Scenarios already running.");
            else StartRun(null, 1f);
        }

        /// <summary>
        /// Start a run. <paramref name="ids"/> picks scenarios (null = all); <paramref name="trialScale"/>
        /// scales the trial counts (1 = the spec's numbers, less for a quick smoke run).
        /// </summary>
        public bool StartRun(ICollection<string> ids, float trialScale)
        {
            if (Running || (demo != null && demo.Running)) return false;
            var list = new List<IScenario>();
            foreach (var s in AllScenarios()) if (ids == null || ids.Contains(s.Id)) list.Add(s);
            _run = StartCoroutine(RunAll(list, trialScale));
            return true;
        }

        IEnumerator RunAll(List<IScenario> scenarios, float trialScale)
        {
            var fw = brain.robot;
            var bb = brain.BlackBoard;
            var oracle = SimulationOracle.Instance;
            string root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestResults");
            string folder = Path.Combine(root, DateTime.Now.ToString("yyyy-MM-dd_HHmm"));
            Directory.CreateDirectory(folder);
            LastFolder = folder;

            // Remember what to put back.
            float oldScale = Time.timeScale;
            bool oldAutonomy = bb.AutonomyEnabled;
            var startPos = fw.transform.position;
            var startRot = fw.transform.rotation;
            var startEstimate = bb.Pose;
            string memoryBackup = _memoryBackup = BackupMemory(bb);

            SimRandom.SetSeed(Cfg.sim.seed);
            Time.timeScale = Mathf.Min(4f, Cfg.sim.maxTestTimeScale);
            bb.AutonomyEnabled = false;
            var ctx = new ScenarioContext
            {
                Brain = brain, Firmware = fw, Oracle = oracle, Manual = manualDrive, Perception = perception,
                Desk = new RandomDesk(GameObject.Find("Environment/Props").transform, Cfg.nav.deskMin, Cfg.nav.deskMax),
                Summary = new MetricSummary(), Folder = folder, RestY = startPos.y, TrialScale = trialScale,
                Probe = TruthProbe.Attach(fw.gameObject),
                Progress = line => { if (captions != null) captions.Show("Test run", line); },
            };
            LastSummary = ctx.Summary;
            _ctx = ctx;
            _frame = Cfg.sim.maxTestFrameTime / Time.timeScale;
            ctx.Attach();
            float realStart = Time.realtimeSinceStartup, simStart = Time.time;
            EventBus.Publish(RobotEventType.Test, "TEST_START", $"Running {scenarios.Count} scenarios (seed {Cfg.sim.seed}) → {folder}");
            var done = new List<string>();
            foreach (var sc in scenarios)
            {
                ctx.Rng = new System.Random(Cfg.sim.seed ^ SimRandom.StableHash(sc.Id));
                ctx.Log = new TrialLogger(folder, sc.FileName);
                ctx.ForgetMap();   // every scenario starts with a fresh robot, so results don't depend on what it saved before
                EventBus.Publish(RobotEventType.Test, "TEST_SCENARIO", $"{sc.Id} {sc.Title}");
                yield return Safe(sc.Run(ctx), sc, ctx);
                ctx.Manual.Injected = null;
                brain.Router.CancelAll("scenario finished");
                done.Add($"{sc.Id} {sc.Title}");
                WriteSummary(ctx, folder, done, realStart, simStart, trialScale);   // after each, so a partial run still reports
            }
            ctx.Detach();

            // Put everything back.
            ctx.Desk.Restore();
            ctx.Place(new Vector2(startPos.x, startPos.z), startRot.eulerAngles.y);
            brain.SetPoseEstimate(startEstimate);
            RestoreMemory(bb, memoryBackup);
            bb.AutonomyEnabled = oldAutonomy;
            _ctx = null;
            Time.timeScale = oldScale;
            EventBus.Publish(RobotEventType.Test, "TEST_END", $"Tests finished: {folder}");
            if (captions != null) captions.Show("Tests finished", $"Results in TestResults/{Path.GetFileName(folder)}");
            Debug.Log($"[DeskBuddy] Scenario results: {folder}");
            _run = null;
            Finished?.Invoke(folder);
        }

        ScenarioContext _ctx;
        float _frame;

        // Hold the update rate the robot's per-frame loops need, whatever else the computer is doing.
        void PaceTime()
        {
            _frame = Mathf.Lerp(_frame, Mathf.Clamp(Time.unscaledDeltaTime, 0.002f, 0.2f), 0.1f);
            float cap = Mathf.Min(Mathf.Min(4f, Cfg.sim.maxTestTimeScale), _ctx.TimeScaleCap);
            Time.timeScale = Mathf.Clamp(Cfg.sim.maxTestFrameTime / _frame, Mathf.Min(1f, cap), cap);
        }

        /// <summary>Step a scenario, catching exceptions so one broken scenario doesn't stop the rest.</summary>
        static IEnumerator Safe(IEnumerator body, IScenario sc, ScenarioContext ctx)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) yield break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    ctx.Summary.Note(sc.Id, $"**Scenario aborted with an error:** {e.Message}");
                    yield break;
                }
                yield return current;
            }
        }

        void WriteSummary(ScenarioContext ctx, string folder, List<string> done, float realStart, float simStart, float trialScale)
        {
            string header =
                "# DeskBuddy test results\n\n" +
                $"- Date: {DateTime.Now:yyyy-MM-dd HH:mm}\n" +
                $"- Seed: {Cfg.sim.seed}, time scale ≤ ×{Mathf.Min(4f, Cfg.sim.maxTestTimeScale):0.#} (average ×{(Time.time - simStart) / Mathf.Max(1f, Time.realtimeSinceStartup - realStart):0.#}), trial scale ×{trialScale:0.##}\n" +
                $"- Scenarios: {string.Join(", ", done)}\n" +
                $"- Simulated time {Time.time - simStart:0} s, wall-clock {Time.realtimeSinceStartup - realStart:0} s\n" +
                "- Scored with the SimulationOracle (ground truth); the robot itself only had its sensors, odometry and memory.\n" +
                "- Per-trial data: `<scenario>.csv`; every robot event of every trial: `<scenario>_events.csv`.";
            ctx.Summary.Write(Path.Combine(folder, "summary.md"), header);
            PointLatest(folder);
        }

        /// <summary>TestResults/latest → this run (symlink on macOS/Linux; LATEST.txt everywhere). Plots: `make report`.</summary>
        static void PointLatest(string folder)
        {
            string root = Path.GetDirectoryName(folder), name = Path.GetFileName(folder);
            File.WriteAllText(Path.Combine(root, "LATEST.txt"), name + "\n");
            if (Application.platform == RuntimePlatform.WindowsEditor) return;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("/bin/ln", $"-sfn \"{name}\" \"{Path.Combine(root, "latest")}\"")
                    { UseShellExecute = false, CreateNoWindow = true };
                System.Diagnostics.Process.Start(psi)?.WaitForExit(2000);
            }
            catch (System.Exception e) { Debug.LogWarning("TestResults/latest link: " + e.Message); }
        }

        static string BackupMemory(BlackBoard bb)
        {
            if (bb.Memory == null || !File.Exists(bb.Memory.FilePath)) return null;
            string copy = Path.Combine(Application.temporaryCachePath, "deskbuddy_memory_backup.json");
            File.Copy(bb.Memory.FilePath, copy, true);
            return copy;
        }

        static void RestoreMemory(BlackBoard bb, string backup)
        {
            if (bb.Memory == null) return;
            if (backup != null && File.Exists(backup)) File.Copy(backup, bb.Memory.FilePath, true);
            else if (File.Exists(bb.Memory.FilePath)) File.Delete(bb.Memory.FilePath);   // there was none before
            if (bb.Map == null) return;
            bb.Map.Clear();
            bb.Memory.Load(bb.Map, out _);
        }
    }
}
