namespace DeskBuddy.Core
{
    /// <summary>Progress of a behaviour.</summary>
    public enum BehaviourStatus
    {
        /// <summary>Still working.</summary>
        Running,
        /// <summary>Finished and reached its goal.</summary>
        Succeeded,
        /// <summary>Gave up.</summary>
        Failed
    }
}
