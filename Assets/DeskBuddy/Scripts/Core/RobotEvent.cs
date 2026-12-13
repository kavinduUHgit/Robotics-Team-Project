namespace DeskBuddy.Core
{
    /// <summary>
    /// Something that happened, with a short machine-readable code (e.g. "CLIFF_FRONT")
    /// and a human-readable reason. Published on the EventBus; shown in the HUD log,
    /// written to CSV by the TrialLogger and counted by the tests.
    /// </summary>
    [System.Serializable]
    public struct RobotEvent
    {
        /// <summary>Simulation time (s) when it happened.</summary>
        public float Time;
        /// <summary>Category.</summary>
        public RobotEventType Type;
        /// <summary>Short upper-case code, stable for tests (e.g. "STALLED").</summary>
        public string Code;
        /// <summary>Human-readable reason.</summary>
        public string Message;

        /// <summary>Create an event.</summary>
        public RobotEvent(float time, RobotEventType type, string code, string message)
        {
            Time = time;
            Type = type;
            Code = code;
            Message = message;
        }

        /// <inheritdoc/>
        public override string ToString() => $"[{Time,7:F2}] {Type} {Code}: {Message}";
    }
}
