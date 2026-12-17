using System;

namespace DeskBuddy.Personality
{
    /// <summary>
    /// Is the user at the desk? Toggled with U, or "away" automatically after a while with no
    /// input (keys, console, voice, WASD). Any input while away means they are back.
    /// We assume the user sits at the front-centre of the desk (the −Z side).
    /// </summary>
    public class PresenceModel
    {
        readonly float _autoAwayAfter;
        float _lastInput;

        /// <summary>True while the user is at the desk.</summary>
        public bool Present { get; private set; } = true;

        /// <summary>When the user left (s), if away.</summary>
        public float AwaySince { get; private set; }

        /// <summary>Raised when the user leaves.</summary>
        public event Action Left;
        /// <summary>Raised when the user comes back: seconds they were away.</summary>
        public event Action<float> Returned;

        /// <param name="autoAwayAfter">Seconds without input before the user counts as away.</param>
        public PresenceModel(float autoAwayAfter) { _autoAwayAfter = autoAwayAfter; }

        /// <summary>The user did something (a key, a command, WASD).</summary>
        public void Input(float now)
        {
            _lastInput = now;
            if (!Present) SetPresent(true, now);
        }

        /// <summary>U key: toggle present / away.</summary>
        public void Toggle(float now)
        {
            _lastInput = now;
            SetPresent(!Present, now);
        }

        /// <summary>Seconds the user has been away (0 if present).</summary>
        public float AwayFor(float now) => Present ? 0f : now - AwaySince;

        /// <summary>Advance: go away automatically after the timeout.</summary>
        public void Tick(float now)
        {
            if (Present && now - _lastInput > _autoAwayAfter) SetPresent(false, now);
        }

        /// <summary>Set present or away (no change if it already is).</summary>
        public void Set(bool present, float now) => SetPresent(present, now);

        void SetPresent(bool present, float now)
        {
            if (present == Present) return;
            Present = present;
            if (!present) { AwaySince = now; Left?.Invoke(); }
            else Returned?.Invoke(now - AwaySince);
        }
    }
}
