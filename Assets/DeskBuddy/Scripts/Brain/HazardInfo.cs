using DeskBuddy.Core;

namespace DeskBuddy.Brain
{
    /// <summary>The last hazard the firmware vetoed (cliff, stall), remembered until SafetyRecover handles it.</summary>
    public struct HazardInfo
    {
        /// <summary>Veto code, e.g. "CLIFF_FRONT" or "STALLED".</summary>
        public string Code;
        /// <summary>Human-readable reason from the veto.</summary>
        public string Message;
        /// <summary>When it happened (s).</summary>
        public float Time;
        /// <summary>Estimated pose when it happened.</summary>
        public Pose2D Pose;
        /// <summary>Front-left cliff was on at the time.</summary>
        public bool CliffLeft;
        /// <summary>Front-right cliff was on at the time.</summary>
        public bool CliffRight;
        /// <summary>What the brain was asking for when it happened (to back away from that motion).</summary>
        public MotorRequest Requested;
        /// <summary>True until a recovery has dealt with it.</summary>
        public bool Pending;
    }
}
