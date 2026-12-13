namespace DeskBuddy.Commands
{
    /// <summary>Life cycle of a command.</summary>
    public enum CommandStatus
    {
        /// <summary>Created, not yet routed.</summary>
        New,
        /// <summary>Validated and accepted.</summary>
        Accepted,
        /// <summary>Waiting behind another command.</summary>
        Queued,
        /// <summary>Being carried out.</summary>
        Active,
        /// <summary>Done.</summary>
        Completed,
        /// <summary>Tried but failed.</summary>
        Failed,
        /// <summary>Not allowed (e.g. during focus) or invalid.</summary>
        Rejected,
        /// <summary>Replaced by a newer command or stopped.</summary>
        Cancelled
    }
}
