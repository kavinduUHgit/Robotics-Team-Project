using UnityEngine;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Tells keyboard readers when to ignore keys: while the console has focus (typing "dance"
    /// must not trigger the D/A drive keys or the J hotkey) or while a scripted demo/test runs.
    /// </summary>
    public static class InputGate
    {
        /// <summary>A text field has keyboard focus.</summary>
        public static bool TextInputActive { get; set; }

        /// <summary>A demo or automated test owns the robot; hotkeys and WASD are ignored.</summary>
        public static bool AutomationActive { get; set; }

        /// <summary>True if hotkeys and WASD should be ignored.</summary>
        public static bool Blocked => TextInputActive || AutomationActive;

        // Domain reload is disabled, so reset statics on entering Play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            TextInputActive = false;
            AutomationActive = false;
        }
    }
}
