using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Motion;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing.Demo
{
    /// <summary>Demo Director v2: scene references, user-level actions, per-step checks and the run log.</summary>
    public partial class DemoDirectorD3
    {
        [Tooltip("The robot's Pi-side brain (Offline behaviours, router).")] public RobotBrain brain;
        [Tooltip("Offline voice/typed command interpreter.")] public VoiceController voice;
        [Tooltip("Manual drive (hold W).")] public ManualDriveSource manualDrive;
        [Tooltip("Caption panel.")] public CaptionPanel captions;
        [Tooltip("PBP bridge to the Python brain (optional).")] public Bridge.PbpBridge bridge;
        [Tooltip("Action server (brain motion).")] public ActionServer actions;
        [Tooltip("Room model (window).")] public RoomEnvironment room;
        [Tooltip("User avatar (U).")] public UserAvatar avatar;

        Coroutine _run;
        bool _savedDemoMode, _savedAutonomy;
        int _step, _passed;
        float _stepStart;
        string _stepTitle, _result;
        readonly HashSet<string> _seen = new HashSet<string>();
        readonly List<string> _rows = new List<string>();

        bool Ready => brain != null && brain.Ready;
        BlackBoard Bb => brain.BlackBoard;
        Bridge.PbpBridge Bridge => bridge;
        ActionServer Actions => actions;
        FirmwareLoop Firmware => brain.robot;
        RoomEnvironment Room => room != null ? room : RoomEnvironment.Active;

        void OnEvent(RobotEvent e) { if (!string.IsNullOrEmpty(e.Code)) _seen.Add(e.Code); }

        bool SawAny(params string[] codes)
        {
            foreach (var c in codes) if (_seen.Contains(c)) return true;
            return false;
        }

        bool MotionIdle() => brain.Router.Active == null && (actions == null || !actions.MotionBusy);

        void BeginRun()
        {
            _savedDemoMode = SimClock.DemoMode;
            _savedAutonomy = Bb.AutonomyEnabled;
            SimClock.DemoMode = true;
            SimRandom.SetSeed(Cfg.sim.seed);
            Bb.AutonomyEnabled = false;   // the script decides; no surprises
            _step = 0; _passed = 0;
            _rows.Clear();
            _rows.Add("step,title,result,seconds");
            EventBus.Published += OnEvent;
            EventBus.Publish(RobotEventType.Test, "DEMO_START", "Demo v2 started (demo mode, fixed seed)");
        }

        void EndRun()
        {
            FinishStep();
            string log = WriteLog();
            Caption("Demo complete", $"{_passed}/{Steps} steps passed. Log: {log}. Press H for help.");
            EventBus.Publish(RobotEventType.Test, "DEMO_END", $"Demo finished: {_passed}/{Steps}");
            Restore();
            _run = null;
        }

        /// <summary>Stop the demo and put things back.</summary>
        public void Abort(string why)
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            if (manualDrive != null) manualDrive.Injected = null;
            if (Ready) brain.Router.CancelActive("demo aborted");
            FinishStep();
            WriteLog();
            Restore();
            Caption(why, "");
            EventBus.Publish(RobotEventType.Test, "DEMO_END", why);
        }

        void Restore()
        {
            EventBus.Published -= OnEvent;
            if (Ready) Bb.AutonomyEnabled = _savedAutonomy;
            SimClock.DemoMode = _savedDemoMode;
            SetSpeaking(false);
        }

        IEnumerator Step(int n, string title, string text)
        {
            FinishStep();
            _step = n; _stepTitle = title; _result = null; _stepStart = Time.time;
            _seen.Clear();
            Caption($"{n}/{Steps}  {title}", text);
            EventBus.Publish(RobotEventType.Test, "DEMO_STEP", $"{n}: {title}");
            yield return Wait(Cfg.demo.captionLead);
        }

        void FinishStep()
        {
            if (_step == 0) return;
            string r = _result ?? "ok";
            if (r == "ok") _passed++;
            _rows.Add($"{_step},\"{_stepTitle}\",\"{r}\",{Time.time - _stepStart:0.0}");
            EventBus.Publish(RobotEventType.Test, "DEMO_STEP_RESULT", $"{_step}: {r}");
            _step = 0;
        }

        void Result(string r) { if (_result == null) _result = r; }

        /// <summary>Wait for the step's success condition; on timeout mark the step skipped and move on.</summary>
        IEnumerator Check(System.Func<bool> ok, float timeout, IEnumerator then = null)
        {
            float until = Time.time + timeout;
            while (!ok() && Time.time < until) yield return null;
            if (!ok())
            {
                Result($"skipped (timeout {timeout:0} s)");
                Caption($"{_step}/{Steps}  {_stepTitle}", "Skipped: didn't happen in time. Moving on.");
                brain.Router.CancelActive("demo step timeout");
                yield return Wait(Cfg.demo.shortPause);
                yield break;
            }
            if (then != null) yield return then;
        }

        IEnumerator NeedsBrain(IEnumerator said, float pause)
        {
            if (Bridge == null || !Bridge.BrainOnline) { Result("skipped (needs the brain: make brain)"); yield return Wait(Cfg.demo.shortPause); yield break; }
            yield return said;
            yield return Wait(pause);
        }

        /// <summary>Say a line: to the Python brain when it is online, else to the Offline interpreter.</summary>
        IEnumerator Say(string text)
        {
            EventBus.Publish(RobotEventType.Voice, "DEMO_SAY", text);
            if (Bridge != null && Bridge.BrainOnline) { Bridge.SendSay(text); yield return Wait(Cfg.demo.shortPause); yield break; }
            var c = Handle(text);
            if (c != null) yield return Until(c, Cfg.demo.v2StepTimeout);
        }

        /// <summary>A typed command through the Offline interpreter (as the console would), waited on.</summary>
        IEnumerator Do(string text, float timeout) => Until(Handle(text), timeout);

        Command Handle(string text) => voice != null && voice.Interpreter != null ? voice.Interpreter.Handle(text, CommandSource.Demo) : null;

        static IEnumerator Until(Command c, float timeout)
        {
            if (c == null) yield break;
            float until = Time.time + timeout;
            while (Time.time < until && c.Status != CommandStatus.Completed && c.Status != CommandStatus.Failed &&
                   c.Status != CommandStatus.Rejected && c.Status != CommandStatus.Cancelled) yield return null;
        }

        IEnumerator TurnTo(float headingDeg)
        {
            float delta = Mathf.DeltaAngle(Bb.Pose.Heading * Mathf.Rad2Deg, headingDeg);   // the robot's own estimate
            if (Mathf.Abs(delta) < Cfg.demo.turnTolerance) yield break;
            yield return Do(delta > 0f ? $"turn right {delta:0} degrees" : $"turn left {-delta:0} degrees", Cfg.demo.v2StepTimeout);
        }

        IEnumerator HoldW(float seconds)
        {
            if (manualDrive == null) yield break;
            manualDrive.Injected = new Vector2(1f, 0f);
            yield return Wait(seconds);
            manualDrive.Injected = null;
        }

        void SetUser(bool present) { if (avatar != null && avatar.Present != present) avatar.SetPresent(present); }
        static void SetSpeaking(bool on) { if (VoiceSourceSim.Active != null) VoiceSourceSim.Active.Speaking = on; }
        void SetWindow(bool open) { if (Room != null) Room.WindowOpen = open; }
        void ForceBattery(float pct) { if (Firmware != null) Firmware.ForceBatteryPercent(pct); }

        static IEnumerator WaitFor(System.Func<bool> condition, float timeout)
        {
            float until = Time.time + timeout;
            while (Time.time < until && !condition()) yield return null;
        }

        static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }

        void Caption(string title, string text) { if (captions != null) captions.Show(title, text); }

        string WriteLog()
        {
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "TestResults", "demo");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"demo_{System.DateTime.Now:yyyy-MM-dd_HHmmss}.csv");
            File.WriteAllLines(path, _rows);
            return $"TestResults/demo/{Path.GetFileName(path)}";
        }
    }
}
