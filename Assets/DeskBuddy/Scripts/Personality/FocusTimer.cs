using System;
using DeskBuddy.Core;

namespace DeskBuddy.Personality
{
    /// <summary>Focus timer states.</summary>
    public enum FocusState
    {
        /// <summary>No timer running.</summary>
        Off,
        /// <summary>Focus (do not disturb).</summary>
        Focus,
        /// <summary>Break after a focus block.</summary>
        Break
    }

    /// <summary>
    /// Pomodoro timer: focus for N minutes (do-not-disturb), then a break. Minutes follow
    /// SimClock, so in demo mode one minute lasts SimConfig.demoSecondsPerMinute seconds.
    /// Pure logic; the brain reacts to its events (dock and sleep, break reminder...).
    /// </summary>
    public class FocusTimer
    {
        readonly Func<float, float> _minutesToSeconds;
        float _endsAt;

        /// <summary>Current state.</summary>
        public FocusState State { get; private set; } = FocusState.Off;

        /// <summary>True during focus (do-not-disturb).</summary>
        public bool Focusing => State == FocusState.Focus;

        /// <summary>Seconds left in the current focus or break block.</summary>
        public float Remaining(float now) => State == FocusState.Off ? 0f : Math.Max(0f, _endsAt - now);

        /// <summary>Raised when focus starts: minutes.</summary>
        public event Action<float> FocusStarted;
        /// <summary>Raised when focus time is up (the break starts).</summary>
        public event Action BreakStarted;
        /// <summary>Raised when the break is over.</summary>
        public event Action BreakEnded;
        /// <summary>Raised when focus is ended early by the user.</summary>
        public event Action FocusCancelled;

        /// <param name="minutesToSeconds">Converts timer minutes into SimClock seconds (demo mode aware).</param>
        public FocusTimer(Func<float, float> minutesToSeconds) { _minutesToSeconds = minutesToSeconds; }

        /// <summary>Start a focus block.</summary>
        public void StartFocus(float minutes, float now)
        {
            State = FocusState.Focus;
            _endsAt = now + _minutesToSeconds(minutes);
            FocusStarted?.Invoke(minutes);
        }

        /// <summary>Start a break straight away (also used when focus time is up).</summary>
        public void StartBreak(float minutes, float now)
        {
            State = FocusState.Break;
            _endsAt = now + _minutesToSeconds(minutes);
            BreakStarted?.Invoke();
        }

        /// <summary>
        /// Hold the clock (it won't run out) until <see cref="RestartClock"/>: the break only
        /// starts counting once the robot has actually delivered the reminder.
        /// </summary>
        public void Hold() => _endsAt = float.PositiveInfinity;

        /// <summary>Restart the current phase's countdown from now, without raising events.</summary>
        public void RestartClock(float minutes, float now)
        {
            if (State != FocusState.Off) _endsAt = now + _minutesToSeconds(minutes);
        }

        /// <summary>End focus (or a break) early.</summary>
        public void End()
        {
            var was = State;
            State = FocusState.Off;
            if (was == FocusState.Focus) FocusCancelled?.Invoke();
            else if (was == FocusState.Break) BreakEnded?.Invoke();
        }

        /// <summary>Advance the timer.</summary>
        public void Tick(float now, float breakMinutes)
        {
            if (State == FocusState.Off || now < _endsAt) return;
            if (State == FocusState.Focus) StartBreak(breakMinutes, now);
            else { State = FocusState.Off; BreakEnded?.Invoke(); }
        }
    }
}
