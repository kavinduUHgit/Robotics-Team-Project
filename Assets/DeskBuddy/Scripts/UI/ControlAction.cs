using System;

namespace DeskBuddy.UI
{
    /// <summary>
    /// One thing the user can ask for: its button label, which tab it is on, the keyboard
    /// shortcut, an example of what to say for it, and what it does. The control panel's
    /// buttons and the help overlay are both built from these, so they always agree.
    /// </summary>
    public class ControlAction
    {
        /// <summary>Button text.</summary>
        public string Label;
        /// <summary>Tab it appears on.</summary>
        public string Group;
        /// <summary>Keyboard shortcut shown on the button (display only; null = none).</summary>
        public string Key;
        /// <summary>An example of how to say it (voice or console).</summary>
        public string Say;
        /// <summary>What a click does.</summary>
        public Action Run;
        /// <summary>Shown switched on while this is true (null = never).</summary>
        public Func<bool> IsOn;
        /// <summary>Label while switched on (null = same label).</summary>
        public string OnLabel;
        /// <summary>Clickable only while this is true (null = always).</summary>
        public Func<bool> IsAvailable;
    }
}
