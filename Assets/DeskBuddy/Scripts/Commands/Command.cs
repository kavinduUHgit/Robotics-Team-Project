namespace DeskBuddy.Commands
{
    /// <summary>
    /// A request for the robot: {type, args, source, priority, timestamp, id}. Hotkeys, the
    /// console, voice, the schedule and the demo all produce these; the CommandRouter decides.
    /// </summary>
    public class Command
    {
        static int s_nextId;

        /// <summary>Unique id (per Play session).</summary>
        public readonly int Id;
        /// <summary>What to do.</summary>
        public readonly CommandType Type;
        /// <summary>Who asked.</summary>
        public readonly CommandSource Source;
        /// <summary>Numeric argument (degrees, metres, minutes); NaN if none.</summary>
        public readonly float Value;
        /// <summary>Text argument (object class or place name); null if none.</summary>
        public readonly string Target;
        /// <summary>The original words, if it came from text or speech.</summary>
        public readonly string Text;
        /// <summary>Prefixed with "override": allowed even in focus mode.</summary>
        public readonly bool Override;

        /// <summary>Simulation time it was created (s).</summary>
        public float Timestamp;
        /// <summary>Where it is in its life cycle.</summary>
        public CommandStatus Status = CommandStatus.New;
        /// <summary>Last status detail (why it was rejected, how it ended...).</summary>
        public string Detail;

        /// <summary>Create a command.</summary>
        public Command(CommandType type, CommandSource source, float value = float.NaN, string target = null,
                       string text = null, bool isOverride = false)
        {
            Id = ++s_nextId;
            Type = type;
            Source = source;
            Value = value;
            Target = target;
            Text = text;
            Override = isOverride;
            Timestamp = Core.SimClock.Now;
        }

        /// <summary>True if Value was given.</summary>
        public bool HasValue => !float.IsNaN(Value);

        /// <summary>Priority: stop beats everything; people beat the robot's own schedule.</summary>
        public int Priority
        {
            get
            {
                if (Type == CommandType.Stop || Type == CommandType.EStopToggle) return 100;
                switch (Source)
                {
                    case CommandSource.Schedule: return 10;
                    default: return 20;
                }
            }
        }

        /// <summary>True for commands that move the robot (they become the active command).</summary>
        public bool IsMotion
        {
            get
            {
                switch (Type)
                {
                    case CommandType.Dock: case CommandType.ComeHere: case CommandType.Spin:
                    case CommandType.Move: case CommandType.Turn: case CommandType.Explore:
                    case CommandType.Find: case CommandType.GoTo: case CommandType.Dance:
                    case CommandType.Sleep: case CommandType.Routine:
                        return true;
                    default:
                        return false;
                }
            }
        }

        /// <summary>Short description for logs, e.g. "Spin 360 (Voice #12)".</summary>
        public string Describe()
        {
            string arg = HasValue ? " " + Value.ToString("0.##") : "";
            if (!string.IsNullOrEmpty(Target)) arg += " " + Target;
            return $"{Type}{arg} ({Source} #{Id})";
        }

        /// <inheritdoc/>
        public override string ToString() => Describe();
    }
}
