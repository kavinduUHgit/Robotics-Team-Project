namespace DeskBuddy.Personality
{
    /// <summary>The robot's mood, derived from energy, curiosity and social need.</summary>
    public enum Mood
    {
        /// <summary>All needs met.</summary>
        Happy,
        /// <summary>Wants to explore.</summary>
        Curious,
        /// <summary>Low energy.</summary>
        Sleepy,
        /// <summary>Wants attention.</summary>
        Lonely,
        /// <summary>Focus mode: quiet.</summary>
        Focused,
        /// <summary>On the dock, charging.</summary>
        Charging
    }
}
