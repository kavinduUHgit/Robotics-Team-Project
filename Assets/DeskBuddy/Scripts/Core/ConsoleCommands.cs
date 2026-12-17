using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// Developer console verbs handled before the natural-language interpreter (e.g. <c>selftest</c>,
    /// <c>fault tof dead</c>). A handler gets the arguments after the verb and returns the reply text.
    /// Safety: nothing registered here may disable the SafetyVeto, cliff veto, servo limits or watchdog.
    /// </summary>
    public static class ConsoleCommands
    {
        static readonly Dictionary<string, Func<string[], string>> s_handlers =
            new Dictionary<string, Func<string[], string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Register (or replace) a verb.</summary>
        public static void Register(string verb, Func<string[], string> handler) => s_handlers[verb] = handler;

        /// <summary>Registered verbs.</summary>
        public static IEnumerable<string> Verbs => s_handlers.Keys;

        /// <summary>Run a console line if its first word is a registered verb.</summary>
        /// <returns>True if handled; <paramref name="reply"/> holds the answer.</returns>
        public static bool TryRun(string line, out string reply)
        {
            reply = null;
            if (string.IsNullOrWhiteSpace(line)) return false;
            var parts = line.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (!s_handlers.TryGetValue(parts[0], out var h)) return false;
            var args = new string[parts.Length - 1];
            Array.Copy(parts, 1, args, 0, args.Length);
            try { reply = h(args); }
            catch (Exception e) { reply = "error: " + e.Message; }
            EventBus.Publish(RobotEventType.System, "CONSOLE", reply ?? "");
            Debug.Log("[Console] " + line + " → " + reply);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_handlers.Clear();
    }
}
