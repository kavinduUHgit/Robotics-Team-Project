using DeskBuddy.Personality;

namespace DeskBuddy.Brain
{
    /// <summary>BlackBoard, personality part: mood, presence and autonomy.</summary>
    public partial class BlackBoard
    {
        /// <summary>Energy / curiosity / social and the derived mood.</summary>
        public MoodModel Mood;

        /// <summary>Is the user at the desk?</summary>
        public PresenceModel Presence;

        /// <summary>Autonomous behaviour allowed (tests switch it off for repeatable runs).</summary>
        public bool AutonomyEnabled = true;

        /// <summary>Set by ExploreBehaviour while it runs (spends curiosity).</summary>
        public bool Exploring;

        /// <summary>The robot put itself to sleep (a nap), so it may also wake itself.</summary>
        public bool Napping;
    }
}
