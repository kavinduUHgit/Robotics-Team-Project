namespace DeskBuddy.Commands
{
    /// <summary>Where a command came from.</summary>
    public enum CommandSource
    {
        /// <summary>Hotkey.</summary>
        Keyboard,
        /// <summary>Typed into the console.</summary>
        Console,
        /// <summary>Spoken (Whisper).</summary>
        Voice,
        /// <summary>The robot's own schedule (focus timer, phone notifier, low battery).</summary>
        Schedule,
        /// <summary>The scripted Demo Director.</summary>
        Demo,
        /// <summary>Automated tests.</summary>
        Test,
        /// <summary>A button on the on-screen control panel.</summary>
        Panel,
        /// <summary>The Python brain (PBP) through the action server (D3).</summary>
        Brain
    }
}
