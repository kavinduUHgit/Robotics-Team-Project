namespace DeskBuddy.Commands
{
    /// <summary>
    /// Result of parsing a sentence: which command it means, its slots (number, unit, target),
    /// how sure the parser is, and the two best alternatives when it isn't sure.
    /// </summary>
    public class Intent
    {
        /// <summary>The command it maps to (Unknown if nothing matched well enough).</summary>
        public CommandType Type = CommandType.Unknown;
        /// <summary>Number slot (degrees, centimetres, minutes...), NaN if none.</summary>
        public float Value = float.NaN;
        /// <summary>Text slot (object class or place), null if none.</summary>
        public string Target;
        /// <summary>The sentence started with "override" (allowed during focus).</summary>
        public bool Override;
        /// <summary>Match score 0..1.</summary>
        public float Confidence;
        /// <summary>The normalised text that was matched.</summary>
        public string Normalised;
        /// <summary>Best example phrases when confidence is low ("did you mean...").</summary>
        public string[] Suggestions = new string[0];

        /// <summary>True if the parser is confident enough to act.</summary>
        public bool Understood => Type != CommandType.Unknown;

        /// <summary>Turn it into a command from the given source.</summary>
        public Command ToCommand(CommandSource source, string text) =>
            new Command(Type, source, Value, Target, text, Override);

        /// <inheritdoc/>
        public override string ToString() =>
            $"{Type}{(float.IsNaN(Value) ? "" : " " + Value)}{(Target == null ? "" : " " + Target)} ({Confidence:0.00})";
    }
}
