namespace DeskBuddy.Commands
{
    /// <summary>
    /// Names of the app-level actions (CommandType.App, in Command.Target): things the voice,
    /// console and control panel can ask the app for that aren't robot behaviour. One list, so a
    /// phrase and the button doing the same thing can't drift apart.
    /// </summary>
    public static class AppActionIds
    {
        /// <summary>Start the scripted demo.</summary>
        public const string Demo = "demo";
        /// <summary>Abort the scripted demo.</summary>
        public const string DemoStop = "demo-stop";
        /// <summary>Run all test scenarios.</summary>
        public const string Tests = "tests";
        /// <summary>Open or close the help overlay.</summary>
        public const string Help = "help";
        /// <summary>Show the HUD panels.</summary>
        public const string HudShow = "hud-show";
        /// <summary>Hide the HUD panels (the control panel stays).</summary>
        public const string HudHide = "hud-hide";
        /// <summary>Open or close the text console.</summary>
        public const string Console = "console";
        /// <summary>Switch to camera N (Command.Value, 1-4).</summary>
        public const string Camera = "cam";
        /// <summary>Switch to the next camera.</summary>
        public const string CameraNext = "cam-next";
        /// <summary>Switch the object detector (simulated / YOLO).</summary>
        public const string Detector = "detector";
    }
}
