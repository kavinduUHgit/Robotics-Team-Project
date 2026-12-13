using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// A tiny global publish/subscribe hub for RobotEvents. Producers (veto, arbiter, router...)
    /// do not need to know who listens (HUD, logger, tests): this keeps the layers decoupled.
    /// </summary>
    public static class EventBus
    {
        /// <summary>How many recent events are kept for late subscribers (e.g. the HUD).</summary>
        public const int HistoryLimit = 256;

        /// <summary>Raised for every published event.</summary>
        public static event Action<RobotEvent> Published;

        static readonly List<RobotEvent> s_history = new List<RobotEvent>(HistoryLimit);

        /// <summary>The most recent events, oldest first.</summary>
        public static IReadOnlyList<RobotEvent> History => s_history;

        /// <summary>Publish an event to all listeners.</summary>
        public static void Publish(RobotEvent e)
        {
            if (s_history.Count >= HistoryLimit) s_history.RemoveAt(0);
            s_history.Add(e);
            Published?.Invoke(e);
        }

        /// <summary>Publish an event stamped with the current simulation time.</summary>
        public static void Publish(RobotEventType type, string code, string message)
        {
            Publish(new RobotEvent(SimClock.Now, type, code, message));
        }

        /// <summary>Forget the history (used by tests and when Play starts).</summary>
        public static void ClearHistory() => s_history.Clear();

        // Domain reload is disabled for faster Play mode, so static state must be reset by hand.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Published = null;
            s_history.Clear();
        }
    }
}
