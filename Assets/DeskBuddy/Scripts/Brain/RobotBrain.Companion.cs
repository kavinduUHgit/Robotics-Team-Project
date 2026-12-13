using System;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Brain, part 4: companion commands that change state rather than move the robot: focus
    /// (do-not-disturb gate), privacy, "forget everything" with confirmation, and the spoken
    /// reports (battery, stats, what it sees). Later phases add the behaviours that go with them.
    /// </summary>
    public partial class RobotBrain
    {
        float _forgetPendingUntil = float.NegativeInfinity;

        /// <summary>Describes what the camera sees, for "what do you see" (set by perception).</summary>
        public Func<string> DescribeView;

        /// <summary>Raised for companion commands the brain itself doesn't handle (phone, presence...).</summary>
        public event Action<Command> CompanionCommand;

        void SetupCompanion(DeskBuddyConfig cfg)
        {
            var bb = BlackBoard;
            bb.Focus = new FocusTimer(SimClock.MinutesToSeconds);
            bb.Focus.FocusStarted += m => EventBus.Publish(RobotEventType.Personality, "FOCUS_START", $"Focus for {m:0} min: do not disturb");
            bb.Focus.FocusCancelled += () => EventBus.Publish(RobotEventType.Personality, "FOCUS_END", "Focus ended");
            bb.Focus.BreakStarted += () => EventBus.Publish(RobotEventType.Personality, "BREAK_START", "Break time! Stand up and stretch");
            bb.Focus.BreakEnded += () => EventBus.Publish(RobotEventType.Personality, "BREAK_END", "Break over");

            // Gates, in order: E-STOP refuses motion; focus mode refuses everything except the
            // short list the spec allows, anything said with "override", and the robot's own schedule.
            Router.Gate = c =>
            {
                if (c.IsMotion && robot.EStopLatched) return "E-STOP is on (Space to release)";
                if (bb.Focusing && !c.Override && c.Source != CommandSource.Schedule && !AllowedInFocus(c.Type))
                    return "focus mode is on: say \"override ...\" or \"end focus\"";
                return null;
            };
            Router.Rejected += c =>
            {
                if (c.Source != CommandSource.Schedule) Toasts.Show($"Not now: {c.Detail}", ToastKind.Refused);
            };
        }

        static bool AllowedInFocus(CommandType t)
        {
            switch (t)
            {
                case CommandType.Stop: case CommandType.EStopToggle: case CommandType.EndFocus:
                case CommandType.Battery: case CommandType.WhatDoYouSee: case CommandType.Privacy:
                case CommandType.Unmute: case CommandType.Focus:
                // Simulated world events, not requests: their handlers respect focus themselves.
                case CommandType.PhoneNotify: case CommandType.PresenceToggle:
                    return true;
                default:
                    return false;
            }
        }

        void UpdateCompanion(BlackBoard bb) => bb.Focus.Tick(bb.Time, Cfg.personality.breakMinutes);

        void OnCompanionCommand(Command c)
        {
            var bb = BlackBoard;
            switch (c.Type)
            {
                case CommandType.Focus:
                    float minutes = c.HasValue ? c.Value : Cfg.personality.focusMinutes;
                    bb.Focus.StartFocus(minutes, bb.Time);
                    c.Detail = $"focus for {minutes:0} min";
                    Toasts.Show($"Focus for {minutes:0} min. I'll be quiet.", ToastKind.Info);
                    break;
                case CommandType.EndFocus:
                    c.Detail = bb.Focus.State == FocusState.Off ? "no focus timer running" : "focus ended";
                    bb.Focus.End();
                    break;
                case CommandType.Break:
                    bb.Focus.StartBreak(Cfg.personality.breakMinutes, bb.Time);
                    c.Detail = $"break for {Cfg.personality.breakMinutes:0} min";
                    break;
                case CommandType.Privacy:
                    bb.PrivacyMode = true;
                    c.Detail = "privacy mode: microphone off, nothing recorded";
                    EventBus.Publish(RobotEventType.Personality, "PRIVACY_ON", "Privacy mode: microphone off");
                    Toasts.Show("Privacy mode: microphone off", ToastKind.Info);
                    break;
                case CommandType.Unmute:
                    bb.PrivacyMode = false;
                    c.Detail = "microphone on (push-to-talk)";
                    EventBus.Publish(RobotEventType.Personality, "PRIVACY_OFF", "Microphone on (hold V to talk)");
                    Toasts.Show("Microphone on: hold V to talk", ToastKind.Info);
                    break;
                case CommandType.Forget:
                    _forgetPendingUntil = bb.Time + Cfg.behaviour.confirmWindow;
                    c.Detail = "say or type \"confirm\" to forget everything";
                    Toasts.Show("Forget everything? Say or type \"confirm\".", ToastKind.Alert);
                    break;
                case CommandType.Confirm:
                    if (bb.Time <= _forgetPendingUntil)
                    {
                        _forgetPendingUntil = float.NegativeInfinity;
                        ForgetEverything();
                        c.Detail = "forgot everything: map, objects and stats";
                        Toasts.Show("Done. I've forgotten everything.", ToastKind.Info);
                    }
                    else c.Detail = "nothing to confirm";
                    break;
                case CommandType.Remember:
                    c.Detail = DescribeMemory();
                    EventBus.Publish(RobotEventType.Personality, "REMEMBER", c.Detail);
                    Toasts.Show(c.Detail, ToastKind.Info);
                    break;
                case CommandType.WhatDoYouSee:
                    c.Detail = DescribeView != null ? DescribeView() : "my camera isn't connected yet";
                    EventBus.Publish(RobotEventType.Personality, "I_SEE", c.Detail);
                    Toasts.Show(c.Detail, ToastKind.Info);
                    break;
                case CommandType.Battery:
                case CommandType.Name:
                    break;
                default:
                    CompanionCommand?.Invoke(c);
                    break;
            }
        }

        string DescribeMemory()
        {
            var m = BlackBoard.Memory.Data;
            var s = m.stats;
            string objects = m.objects.Count == 0 ? "no objects yet" : $"{m.objects.Count} objects ({string.Join(", ", m.objects.ConvertAll(o => o.name))})";
            return $"Day {BlackBoard.Memory.DaysTogether + 1} together: {s.distanceDriven:F1} m driven, {s.docks} docks, " +
                   $"{s.commands} commands, {s.fallsPrevented} falls prevented, {objects}";
        }
    }
}
