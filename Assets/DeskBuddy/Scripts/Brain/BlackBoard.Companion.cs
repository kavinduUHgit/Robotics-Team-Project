using DeskBuddy.Personality;

namespace DeskBuddy.Brain
{
    /// <summary>BlackBoard, companion part: focus timer, privacy and the user's presence.</summary>
    public partial class BlackBoard
    {
        /// <summary>Pomodoro focus / break timer.</summary>
        public FocusTimer Focus;

        /// <summary>Privacy mode: the microphone is fully off and nothing is recorded.</summary>
        public bool PrivacyMode;

        /// <summary>True during focus (do-not-disturb).</summary>
        public bool Focusing => Focus != null && Focus.Focusing;
    }
}
