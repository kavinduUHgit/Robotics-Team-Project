using System.Collections;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// F1: a scripted ~3-minute showcase for the viva, with a caption for each step. It only
    /// does what a user could do: typed commands (through the same interpreter as voice), the
    /// phone key, holding W, and, for the last step, the battery "forced low" (a test hook on
    /// the sim battery). Demo mode on, fixed seed. F1 again aborts.
    /// </summary>
    public class DemoDirector : ConfiguredBehaviour
    {
        [Tooltip("The brain.")] public RobotBrain brain;
        [Tooltip("Voice controller (its interpreter is shared with the console).")] public VoiceController voice;
        [Tooltip("Manual drive (for the override attempt).")] public ManualDriveSource manualDrive;
        [Tooltip("Caption panel.")] public CaptionPanel captions;

        Coroutine _run;
        bool _savedDemoMode, _savedAutonomy;

        /// <summary>True while the demo runs.</summary>
        public bool Running => _run != null || (V2 != null && V2.Running);

        /// <summary>The D3 Demo Director v2 on the same object, when installed and enabled.</summary>
        Demo.DemoDirectorD3 V2 => (_v2 != null || TryGetComponent(out _v2)) && _v2.enabled ? _v2 : null;

        Demo.DemoDirectorD3 _v2;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive || !kb.f1Key.wasPressedThisFrame) return;
            if (V2 != null) { V2.Toggle(); return; }   // D3: Demo Director v2
            if (Running) Abort("Demo aborted (F1)");
            else StartDemo();
        }

        /// <summary>Start the demo (F1).</summary>
        public void StartDemo()
        {
            if (V2 != null) { if (!V2.Running) V2.Toggle(); return; }
            if (!Running && brain != null && brain.Ready) _run = StartCoroutine(Run());
        }

        /// <summary>Stop the demo and put things back.</summary>
        public void Abort(string why)
        {
            if (V2 != null && V2.Running) { V2.Abort(why); return; }
            if (_run != null) StopCoroutine(_run);
            _run = null;
            if (manualDrive != null) manualDrive.Injected = null;
            if (brain != null && brain.Ready)
            {
                brain.Router.CancelActive("demo aborted");
                brain.BlackBoard.AutonomyEnabled = _savedAutonomy;
            }
            SimClock.DemoMode = _savedDemoMode;
            Caption(why, "");
            EventBus.Publish(RobotEventType.Test, "DEMO_END", why);
        }

        IEnumerator Run()
        {
            var d = Cfg.demo;
            var bb = brain.BlackBoard;
            _savedDemoMode = SimClock.DemoMode;
            _savedAutonomy = bb.AutonomyEnabled;
            SimClock.DemoMode = true;
            SimRandom.SetSeed(Cfg.sim.seed);
            bb.AutonomyEnabled = false;      // the script decides what happens; no surprises
            EventBus.Publish(RobotEventType.Test, "DEMO_START", "Demo started (demo mode, fixed seed)");

            yield return Step(1, "Wake up on the dock", "DeskBuddy sleeps on its charging dock. A wake word wakes it.",
                Say("go to sleep"), d.shortPause);
            yield return Do("wake up", d.shortPause);

            yield return Step(2, "Undock and explore", "It backs off the dock and maps the desk with its sonar and cliff sensors.", null, 0f);
            yield return Do($"explore for {d.exploreSeconds:0} seconds", d.stepTimeout);

            yield return Step(3, "Avoid the mug", "Go to the mug: the camera and sonar place it; the planner stops short, no contact.", null, 0f);
            yield return Do("go to the mug", d.stepTimeout);

            yield return Step(4, "The edge veto", "Drive at the desk edge: the cliff sensors stop the motors in firmware, whatever the brain asks.", null, 0f);
            // A place by coordinates, as the console's "go to x, z" would give.
            yield return Until(brain.Router.Submit(new Command(CommandType.GoTo, CommandSource.Demo,
                target: $"{d.edgeSpot.x:0.00}, {d.edgeSpot.y:0.00}")), d.stepTimeout);
            yield return TurnTo(d.edgeHeadingDeg);
            yield return Do($"forward {d.edgeDriveCm:0} cm", d.stepTimeout);

            yield return Step(5, "Manual override? Refused", "Holding W towards the edge: the firmware veto still refuses to go forward.", null, 0f);
            yield return TurnTo(d.edgeHeadingDeg);
            manualDrive.Injected = new Vector2(1f, 0f);
            yield return Wait(d.holdSeconds);
            manualDrive.Injected = null;
            yield return Wait(d.shortPause);

            yield return Step(6, "\"Find my phone\"", "Recall where it was seen, look around, drive over, stop 8 cm away and face you.", null, 0f);
            yield return Do("find my phone", d.stepTimeout);

            yield return Step(7, "\"Do a 360\"", "Encoder odometry only, no compass: here is how far it really turned.", null, 0f);
            float yaw0 = OracleYaw();
            yield return Do("do a 360", d.stepTimeout);
            float turned = Mathf.Abs(OracleYaw() - yaw0);
            // Ground truth from the SimulationOracle: allowed for metrics shown to the audience.
            Caption("\"Do a 360\"", $"Asked 360°, really turned {turned:0.0}° (error {turned - 360f:+0.0;-0.0}°)");
            yield return Wait(d.readPause);

            yield return Step(8, "Phone notification", "Your phone buzzes. Not focusing, so it goes over and lets you know (it never reads the content).", null, 0f);
            brain.Router.Submit(new Command(CommandType.PhoneNotify, CommandSource.Demo));
            yield return WaitIdle(d.stepTimeout);

            yield return Step(9, "Focus 1 minute → break", "Do not disturb: it docks and sleeps quietly. (Demo mode: 1 minute = 1 second.) Then: break time!", null, 0f);
            yield return Do("focus for 1 minute", d.shortPause);
            yield return WaitIdle(d.stepTimeout);
            yield return Wait(d.readPause);

            yield return Step(10, "Low battery → dock → charge", "Battery forced low: it heads home on its own, docks on the IR beacon, charges and re-localises.", null, 0f);
            brain.robot.ForceBatteryPercent(d.forcedBatteryPercent);
            yield return WaitFor(() => bb.Telemetry.Charging, d.stepTimeout);
            yield return Wait(d.readPause);

            Caption("Demo complete", "Thanks for watching! Press H for the HUD, ? for help.");
            EventBus.Publish(RobotEventType.Test, "DEMO_END", "Demo finished");
            bb.AutonomyEnabled = _savedAutonomy;
            SimClock.DemoMode = _savedDemoMode;
            _run = null;
        }

        // --- steps -------------------------------------------------------------------------

        IEnumerator Step(int n, string title, string text, IEnumerator then, float pause)
        {
            Caption($"{n}/10  {title}", text);
            EventBus.Publish(RobotEventType.Test, "DEMO_STEP", $"{n}: {title}");
            yield return Wait(Cfg.demo.captionLead);
            if (then != null) yield return then;
            if (pause > 0f) yield return Wait(pause);
        }

        IEnumerator Say(string text) { Handle(text); yield break; }

        // Type a command, then wait until it is done (or the timeout).
        IEnumerator Do(string text, float timeout) => Until(Handle(text), timeout);

        static IEnumerator Until(Command c, float timeout)
        {
            if (c == null) yield break;
            float until = Time.time + timeout;
            while (Time.time < until && !Done(c)) yield return null;
        }

        Command Handle(string text) => voice != null && voice.Interpreter != null ? voice.Interpreter.Handle(text, CommandSource.Demo) : null;

        static bool Done(Command c) =>
            c.Status == CommandStatus.Completed || c.Status == CommandStatus.Failed ||
            c.Status == CommandStatus.Rejected || c.Status == CommandStatus.Cancelled;

        // Turn to an absolute heading using the robot's own estimate (as a user would say "turn left 40").
        IEnumerator TurnTo(float headingDeg)
        {
            float now = brain.BlackBoard.Pose.Heading * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(now, headingDeg);
            if (Mathf.Abs(delta) < Cfg.demo.turnTolerance) yield break;
            yield return Do(delta > 0f ? $"turn right {delta:0} degrees" : $"turn left {-delta:0} degrees", Cfg.demo.stepTimeout);
        }

        IEnumerator WaitIdle(float timeout)
        {
            yield return Wait(Cfg.demo.shortPause);
            yield return WaitFor(() => brain.Router.Active == null, timeout);
        }

        static IEnumerator WaitFor(System.Func<bool> condition, float timeout)
        {
            float until = Time.time + timeout;
            while (Time.time < until && !condition()) yield return null;
        }

        static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }

        static float OracleYaw() => SimulationOracle.Instance != null ? SimulationOracle.Instance.TotalYawDeg : 0f;

        void Caption(string title, string text)
        {
            if (captions != null) captions.Show(title, text);
        }
    }
}
