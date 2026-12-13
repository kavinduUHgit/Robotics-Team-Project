using System;
using System.Collections.Generic;
using DeskBuddy.Core;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Priority-based (subsumption-style) arbiter: every tick, the highest-priority behaviour
    /// whose WantsControl() is true gets to drive. A switch calls OnExit on the old behaviour and
    /// OnEnter on the new one, and is logged with the new behaviour's reason.
    /// Pure C#, so priority and pre-emption are unit tested.
    /// </summary>
    public class BehaviourArbiter
    {
        readonly List<IBehaviour> _behaviours = new List<IBehaviour>();

        /// <summary>Raised on every switch: (from, to, reason). "from" may be null.</summary>
        public event Action<IBehaviour, IBehaviour, string> Switched;

        /// <summary>The behaviour that ran last tick.</summary>
        public IBehaviour Current { get; private set; }

        /// <summary>All registered behaviours, highest priority first.</summary>
        public IReadOnlyList<IBehaviour> Behaviours => _behaviours;

        /// <summary>Register a behaviour. The list stays sorted by priority (highest first).</summary>
        public void Add(IBehaviour behaviour)
        {
            _behaviours.Add(behaviour);
            // Stable sort: equal priorities keep the order they were added in.
            var sorted = new List<IBehaviour>(_behaviours);
            _behaviours.Clear();
            for (int p = 0; p < sorted.Count; p++)
            {
                int best = -1;
                for (int i = 0; i < sorted.Count; i++)
                    if (sorted[i] != null && (best < 0 || sorted[i].Priority > sorted[best].Priority)) best = i;
                _behaviours.Add(sorted[best]);
                sorted[best] = null;
            }
        }

        /// <summary>Find a registered behaviour by type.</summary>
        public T Get<T>() where T : class, IBehaviour
        {
            foreach (var b in _behaviours)
                if (b is T t) return t;
            return null;
        }

        /// <summary>Pick the behaviour for this tick and run it.</summary>
        public MotorRequest Tick(BlackBoard bb, float dt)
        {
            IBehaviour chosen = null;
            foreach (var b in _behaviours)
            {
                if (b.WantsControl(bb)) { chosen = b; break; }
            }
            if (chosen == Current) return Current != null ? Current.Tick(bb, dt) : MotorRequest.Stop;

            var from = Current;
            from?.OnExit(bb);
            Current = chosen;
            chosen?.OnEnter(bb);
            // Tick once before reporting, so the logged reason is the new behaviour's, not a stale one.
            var request = chosen != null ? chosen.Tick(bb, dt) : MotorRequest.Stop;
            Switched?.Invoke(from, chosen, chosen != null ? chosen.Reason : "nothing wants control");
            return request;
        }
    }
}
