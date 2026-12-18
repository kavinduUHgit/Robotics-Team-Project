using System.Collections.Generic;
using System.Globalization;

namespace DeskBuddy.Motion
{
    /// <summary>Lifecycle of an action (ROS-action style).</summary>
    public enum ActionState { Pending, Running, Succeeded, Failed, Cancelled, Preempted, TimedOut, Rejected }

    /// <summary>Which resource an action needs. Motion is exclusive; neck and face run beside it.</summary>
    public enum ActionChannel { Motion, Neck, Choreography, Vision }

    /// <summary>Priorities inside the BrainAction layer (a higher one pre-empts a lower one).</summary>
    public static class ActionPriority
    {
        /// <summary>Attention's own body turns.</summary>
        public const int Attention = 10;
        /// <summary>Autonomous ideas from the brain (explore, idle routines).</summary>
        public const int Autonomous = 20;
        /// <summary>Normal brain requests (LLM tools, skills).</summary>
        public const int Brain = 50;
        /// <summary>A direct user request relayed by the brain (dashboard button, spoken command).</summary>
        public const int User = 80;
    }

    /// <summary>One action: id, type, arguments, priority, timeout, cancel token, feedback and result.</summary>
    public class RobotAction
    {
        static int _next;

        /// <summary>Unique id (the brain's id when it sent one).</summary>
        public string Id;
        /// <summary>Type, e.g. move_distance, look_at, dock.</summary>
        public string Type;
        /// <summary>Arguments as strings (numbers in invariant culture).</summary>
        public readonly Dictionary<string, string> Args = new Dictionary<string, string>();
        /// <summary>Priority (see <see cref="ActionPriority"/>).</summary>
        public int Priority = ActionPriority.Brain;
        /// <summary>Timeout (s); ≤ 0 = the configured default.</summary>
        public float TimeoutS;
        /// <summary>Where it runs.</summary>
        public ActionChannel Channel;
        /// <summary>Current state.</summary>
        public ActionState State = ActionState.Pending;
        /// <summary>Latest progress text.</summary>
        public string Feedback = "";
        /// <summary>Result text when finished.</summary>
        public string Result = "";
        /// <summary>Sim time it started.</summary>
        public float StartTime;
        /// <summary>Set by Cancel; the server stops the action at its next tick.</summary>
        public bool CancelRequested;
        /// <summary>The brain owns this action (its heartbeat then guards it).</summary>
        public bool FromBrain;

        /// <summary>True once finished (any terminal state).</summary>
        public bool Done => State != ActionState.Pending && State != ActionState.Running;

        /// <summary>New action with a generated id.</summary>
        public static RobotAction Make(string type, int priority = ActionPriority.Brain) =>
            new RobotAction { Id = "u" + (++_next).ToString(CultureInfo.InvariantCulture), Type = type, Priority = priority };

        /// <summary>Add a numeric argument.</summary>
        public RobotAction With(string key, float value)
        {
            Args[key] = value.ToString("R", CultureInfo.InvariantCulture);
            return this;
        }

        /// <summary>Add a text argument.</summary>
        public RobotAction With(string key, string value)
        {
            Args[key] = value;
            return this;
        }

        /// <summary>A numeric argument, or the fallback.</summary>
        public float Float(string key, float fallback = float.NaN) =>
            Args.TryGetValue(key, out var s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        /// <summary>A text argument, or the fallback.</summary>
        public string Text(string key, string fallback = null) => Args.TryGetValue(key, out var s) ? s : fallback;

        /// <inheritdoc/>
        public override string ToString() => $"{Type}#{Id} [{State}] {Feedback}";
    }
}
