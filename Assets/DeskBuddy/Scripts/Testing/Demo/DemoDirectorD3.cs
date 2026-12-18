using System.Collections;
using DeskBuddy.Core;
using DeskBuddy.Face;
using UnityEngine;

namespace DeskBuddy.Testing.Demo
{
    /// <summary>
    /// Demo Director v2 (spec 20): F1, ~4 min, fixed seed, captions, a timeout per step and skip-on-fail. It only does
    /// what a person at the desk could do: speak (to the brain when online, else the Offline interpreter), the scene
    /// keys (U avatar, Y window, F9 link, P photo), touch the pads, hold W; plus the forced-low battery test hook. Each
    /// run writes <c>TestResults/demo/&lt;ts&gt;.csv</c> (step, result, seconds) so "3× without intervention" is checkable.
    /// The D2 <see cref="DemoDirector"/> forwards F1 here when this component is enabled.
    /// </summary>
    public partial class DemoDirectorD3 : ConfiguredBehaviour
    {
        const int Steps = 12;

        /// <summary>True while the demo runs.</summary>
        public bool Running => _run != null;

        /// <summary>Start, or abort when running (F1).</summary>
        public void Toggle()
        {
            if (Running) Abort("Demo aborted (F1)");
            else if (Ready) _run = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            var d = Cfg.demo;
            BeginRun();

            yield return Step(1, "Asleep on the dock → good morning", "The user is away, Percy sleeps on its dock with the clock face. The user sits down and says good morning.");
            SetUser(false);
            yield return Say("go to sleep");
            yield return Wait(d.shortPause);
            SetUser(true);
            yield return Say("hey percy, good morning");
            yield return Check(() => !Bb.Sleeping, d.v2StepTimeout);

            yield return Step(2, "Undock and explore", "It backs off the dock and looks around; the ToF heatmap (panel) shows the keyboard as a low bump.");
            yield return Say("explore the desk");
            yield return Check(() => !Bb.Telemetry.OnDockContacts, d.v2StepTimeout, then: Wait(d.exploreSeconds * 0.5f));

            yield return Step(3, "The desk edge", "Driving at the edge: the cliff sensors and the ToF drop-off stop the motors in firmware. Holding W towards the edge is refused too.");
            yield return Do($"go to {d.edgeSpot.x:0.00}, {d.edgeSpot.y:0.00}", d.v2StepTimeout);
            yield return TurnTo(d.edgeHeadingDeg);
            yield return Do($"forward {d.edgeDriveCm:0} cm", d.v2StepTimeout);
            yield return HoldW(d.holdSeconds);
            yield return Check(() => SawAny("CLIFF_FRONT", "DROPOFF_AHEAD"), 1f);

            yield return Step(4, "\"Hey Percy, come here\"", "It turns to the voice (direction of arrival), drives over and makes eye contact.");
            SetSpeaking(true);
            yield return Say("hey percy, come here");
            SetSpeaking(false);
            yield return Check(MotionIdle, d.v2StepTimeout);

            yield return Step(5, "\"Is it Friday?\"", "A question for the language model; the answer comes with a nod or a shake.");
            yield return NeedsBrain(Say("is it friday today?"), d.speechPause);

            yield return Step(6, "A pasta timer", "\"Set a pasta timer for 1 minute\": the timer lives in the brain and rings later in the demo.");
            yield return NeedsBrain(Say("set a pasta timer for 1 minute"), d.speechPause);

            yield return Step(7, "\"Take a picture\"", "Frames you, counts down, flashes, and shows a QR code that opens the photo on your phone.");
            if (Bridge != null) Bridge.TakePhoto();
            yield return Check(() => true, 0f, then: Wait(d.readPause * 2f));

            yield return Step(8, "Temperature and the window", "\"What's the temperature?\" shows the thermometer. Opening the window (Y) cools the room: later a \"chilly\" nudge.");
            yield return Say("what's the temperature?");
            SetWindow(true);
            yield return Check(() => Room == null || Room.WindowOpen, 1f, then: Wait(d.speechPause));

            yield return Step(9, "\"Where's my phone?\"", "It scans with the camera, finds the phone and says so.");
            yield return Say("where's my phone?");
            yield return Check(() => SawAny("FOUND", "FIND_SEEN"), d.v2StepTimeout);

            yield return Step(10, "Touch and play", "A pat on the head, a stroke on the side (purr), then rock-paper-scissors.");
            ConsoleCommands.TryRun("touch head pat", out _);
            yield return Wait(d.shortPause);
            ConsoleCommands.TryRun("touch left stroke", out _);
            yield return Wait(d.shortPause);
            yield return Say("let's play rock paper scissors");
            yield return Check(() => true, 0f, then: Wait(d.speechPause));

            yield return Step(11, "Kill the brain", "Unplug the brain (F9): the watchdog stops any brain motion, the face goes Offline; plug it back and it recovers.");
            yield return BrainKillStep();

            yield return Step(12, "Low battery → home → charge", "Battery forced low: it heads home, docks on the fiducial, starts charging and re-localises.");
            SetWindow(false);
            ForceBattery(d.forcedBatteryPercent);
            yield return Check(() => Bb.Telemetry.Charging, d.v2DockTimeout);

            EndRun();
        }

        // ------------------------------------------------------------------ step 11
        IEnumerator BrainKillStep()
        {
            var d = Cfg.demo;
            if (Bridge == null || !Bridge.BrainOnline)
            {
                Result("skipped (brain not running: the robot is already in Offline mode)");
                yield break;
            }
            yield return Say("explore the desk");
            yield return Wait(d.shortPause);
            Bridge.ToggleLink();
            yield return WaitFor(() => !Bridge.BrainOnline, d.v2StepTimeout);
            yield return Wait(d.brainDownSeconds);
            bool stopped = !Actions.MotionBusy || !Firmware.BrainOwnsMotion;
            Bridge.ToggleLink();
            yield return WaitFor(() => Bridge.BrainOnline, d.brainReconnectTimeout);
            Result(Bridge.BrainOnline && stopped ? "ok" : Bridge.BrainOnline ? "fail (motion kept going)" : "fail (no reconnect)");
        }
    }
}
