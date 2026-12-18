using System.Text;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Motion
{
    /// <summary>
    /// Console verbs for the action server: <c>action &lt;type&gt; key=value ...</c>, <c>actions</c>,
    /// <c>cancel &lt;id&gt;</c>, <c>prims</c>. Example: <c>action look_at pan_deg=40 tilt_deg=10 seconds=3</c>,
    /// <c>action play_clip name=nod_yes</c>, <c>action move_distance metres=0.1</c>.
    /// </summary>
    public class ActionConsole : MonoBehaviour
    {
        public ActionServer server;

        void Start()
        {
            ConsoleCommands.Register("action", Run);
            ConsoleCommands.Register("actions", _ => List());
            ConsoleCommands.Register("cancel", a => a.Length > 0 && server != null && server.Cancel(a[0]) ? "cancelled " + a[0] : "no such running action");
            ConsoleCommands.Register("prims", _ => server == null ? "no action server" : string.Join(", ", server.Primitives.Keys));
        }

        string Run(string[] args)
        {
            if (server == null) return "no action server";
            if (args.Length == 0) return "usage: action <type> key=value ...";
            var a = RobotAction.Make(args[0], ActionPriority.User);
            for (int i = 1; i < args.Length; i++)
            {
                int eq = args[i].IndexOf('=');
                if (eq > 0) a.With(args[i].Substring(0, eq), args[i].Substring(eq + 1));
            }
            return server.Submit(a, out string error) ? $"started {a.Type}#{a.Id}" : "rejected: " + error;
        }

        string List()
        {
            if (server == null) return "no action server";
            var sb = new StringBuilder();
            sb.Append("motion: ").Append(server.CurrentMotion?.ToString() ?? "-").Append(" | neck: ").Append(server.CurrentNeck?.ToString() ?? "-");
            foreach (var a in server.History) sb.Append("\n  ").Append(a.Type).Append('#').Append(a.Id).Append(' ').Append(a.State).Append(": ").Append(a.Result);
            return sb.ToString();
        }
    }
}
