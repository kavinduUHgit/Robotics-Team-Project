namespace DeskBuddy.Firmware
{
    /// <summary>One safety intervention, as sent in telemetry and shown in the panel log.</summary>
    public readonly struct SafetyEvent
    {
        /// <summary>Rule code, e.g. CLIFF_FRONT, ESTOP, BRAIN_LOST.</summary>
        public readonly string Rule;
        /// <summary>Human-readable detail.</summary>
        public readonly string Detail;
        /// <summary>Sim time of the event (s).</summary>
        public readonly float Time;

        /// <summary>Create an event.</summary>
        public SafetyEvent(string rule, string detail, float time)
        {
            Rule = rule;
            Detail = detail;
            Time = time;
        }

        /// <inheritdoc/>
        public override string ToString() => $"[{Time,8:F2}] {Rule}: {Detail}";
    }
}
