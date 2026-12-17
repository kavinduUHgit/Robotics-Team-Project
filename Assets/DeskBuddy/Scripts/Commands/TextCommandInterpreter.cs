using System;
using DeskBuddy.Brain;
using DeskBuddy.Core;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// The one path from words to commands, shared by the console and voice so the console is a
    /// faithful fallback for the microphone: parse → (if understood) submit → report.
    /// </summary>
    public class TextCommandInterpreter
    {
        readonly RobotBrain _brain;
        readonly IntentParser _parser;

        /// <summary>Raised after every sentence: (text, intent, command or null if not understood).</summary>
        public event Action<string, Intent, Command> Interpreted;

        /// <summary>
        /// An app-level action was asked for (camera, HUD, demo...): the action's name and its
        /// number (NaN if none). The control centre carries these out; the robot never sees them.
        /// </summary>
        public static event Action<string, float> AppRequested;

        /// <summary>The most recent intent (for the HUD).</summary>
        public Intent LastIntent { get; private set; }

        /// <param name="brain">Where commands go.</param>
        /// <param name="threshold">Confidence threshold (VoiceConfig).</param>
        public TextCommandInterpreter(RobotBrain brain, float threshold)
        {
            _brain = brain;
            _parser = new IntentParser(threshold);
        }

        /// <summary>Interpret a sentence from the given source. Returns the submitted command, or null.</summary>
        public Command Handle(string text, CommandSource source)
        {
            var intent = _parser.Parse(text);
            LastIntent = intent;
            Command cmd = null;
            if (!intent.Understood)
            {
                string tips = intent.Suggestions.Length > 0 ? " Try: \"" + string.Join("\" or \"", intent.Suggestions) + "\"" : "";
                EventBus.Publish(RobotEventType.Command, "NOT_UNDERSTOOD", $"\"{text}\" ({intent.Confidence:0.00}){tips}");
                Toasts.Show("Sorry, I didn't catch that." + tips, ToastKind.Refused);
            }
            else if (intent.Type == CommandType.App)
            {
                EventBus.Publish(RobotEventType.Command, source == CommandSource.Voice ? "HEARD" : "TYPED", $"\"{text}\" → {intent}");
                AppRequested?.Invoke(intent.Target, intent.Value);
            }
            else if (_brain != null && _brain.Ready)
            {
                EventBus.Publish(RobotEventType.Command, source == CommandSource.Voice ? "HEARD" : "TYPED",
                    $"\"{text}\" → {intent}");
                cmd = _brain.Submit(intent.ToCommand(source, text));
            }
            Interpreted?.Invoke(text, intent, cmd);
            return cmd;
        }
    }
}
