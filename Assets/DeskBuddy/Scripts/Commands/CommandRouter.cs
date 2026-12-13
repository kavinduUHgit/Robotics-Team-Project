using System;
using System.Collections.Generic;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Receives every Command (keyboard, console, voice, schedule, demo, tests), validates it,
    /// and decides what happens: "stop" always wins; a motion command becomes the active one,
    /// pre-empting a lower-or-equal priority one or queuing behind a higher one; other commands
    /// are handed to listeners through <see cref="Dispatched"/>. Pure C# so it can be unit tested.
    /// </summary>
    public class CommandRouter
    {
        readonly List<Command> _queue = new List<Command>();

        /// <summary>Accepted (it will be carried out).</summary>
        public event Action<Command> Accepted;
        /// <summary>Rejected (Detail says why).</summary>
        public event Action<Command> Rejected;
        /// <summary>Finished successfully.</summary>
        public event Action<Command> Completed;
        /// <summary>Tried and failed.</summary>
        public event Action<Command> Failed;
        /// <summary>Replaced, or removed by "stop".</summary>
        public event Action<Command> Cancelled;
        /// <summary>Every accepted command, motion or not, so subsystems (battery report, focus timer...) can act.</summary>
        public event Action<Command> Dispatched;

        /// <summary>
        /// Optional gate (focus mode uses it). Returns null to allow, or the reason to reject.
        /// </summary>
        public Func<Command, string> Gate;

        /// <summary>The motion command being carried out, or null.</summary>
        public Command Active { get; private set; }

        /// <summary>Motion commands waiting their turn.</summary>
        public int QueueCount => _queue.Count;

        /// <summary>True if a motion command is active or queued.</summary>
        public bool HasWork => Active != null || _queue.Count > 0;

        /// <summary>Most recent command of any kind (for the HUD).</summary>
        public Command Last { get; private set; }

        /// <summary>Route a command. Returns the same command with its Status set.</summary>
        public Command Submit(Command c)
        {
            if (c == null) return null;
            Last = c;
            if (c.Type == CommandType.Unknown)
                return Reject(c, "not understood");

            string blocked = Gate?.Invoke(c);
            if (blocked != null) return Reject(c, blocked);

            if (c.Type == CommandType.Stop)
            {
                // Stop always wins: drop the queue and the active command.
                foreach (var q in _queue) SetCancelled(q, "stopped");
                _queue.Clear();
                if (Active != null) { SetCancelled(Active, "stopped"); Active = null; }
                Accept(c);
                Dispatched?.Invoke(c);
                Finish(c, true, "stopped");
                return c;
            }

            if (!c.IsMotion)
            {
                Accept(c);
                Dispatched?.Invoke(c);
                if (c.Status == CommandStatus.Accepted) Finish(c, true, c.Detail ?? "done");
                return c;
            }

            Accept(c);
            if (Active == null || c.Priority >= Active.Priority)
            {
                if (Active != null) SetCancelled(Active, "replaced by " + c.Type);
                Activate(c);
            }
            else
            {
                c.Status = CommandStatus.Queued;
                c.Detail = "waiting for " + Active.Type;
                _queue.Add(c);
            }
            Dispatched?.Invoke(c);
            return c;
        }

        /// <summary>Report that the active command finished. Starts the next queued one, if any.</summary>
        public void Complete(Command c, bool success, string detail)
        {
            if (c == null || c != Active) return;
            Active = null;
            Finish(c, success, detail);
            if (_queue.Count > 0)
            {
                var next = _queue[0];
                _queue.RemoveAt(0);
                Activate(next);
            }
        }

        /// <summary>Cancel the active command (manual override, E-STOP, critical battery...).</summary>
        public void CancelActive(string reason)
        {
            if (Active == null) return;
            var c = Active;
            Active = null;
            SetCancelled(c, reason);
            if (_queue.Count > 0)
            {
                var next = _queue[0];
                _queue.RemoveAt(0);
                Activate(next);
            }
        }

        /// <summary>Cancel everything, active and queued.</summary>
        public void CancelAll(string reason)
        {
            foreach (var q in _queue) SetCancelled(q, reason);
            _queue.Clear();
            if (Active != null) { SetCancelled(Active, reason); Active = null; }
        }

        void Activate(Command c)
        {
            Active = c;
            c.Status = CommandStatus.Active;
        }

        void Accept(Command c)
        {
            c.Status = CommandStatus.Accepted;
            Accepted?.Invoke(c);
        }

        Command Reject(Command c, string why)
        {
            c.Status = CommandStatus.Rejected;
            c.Detail = why;
            Rejected?.Invoke(c);
            return c;
        }

        void Finish(Command c, bool success, string detail)
        {
            c.Status = success ? CommandStatus.Completed : CommandStatus.Failed;
            c.Detail = detail;
            if (success) Completed?.Invoke(c); else Failed?.Invoke(c);
        }

        void SetCancelled(Command c, string why)
        {
            c.Status = CommandStatus.Cancelled;
            c.Detail = why;
            Cancelled?.Invoke(c);
        }
    }
}
