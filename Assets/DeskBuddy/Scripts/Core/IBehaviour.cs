using DeskBuddy.Brain;

namespace DeskBuddy.Core
{
    /// <summary>
    /// One thing the robot can do (dock, explore, spin...). The BehaviourArbiter runs the
    /// highest-priority behaviour that wants control (subsumption style). Behaviours read the
    /// BlackBoard (sensor snapshot, pose estimate, battery, command...) and return a MotorRequest.
    /// </summary>
    public interface IBehaviour
    {
        /// <summary>Name shown in the HUD and the log.</summary>
        string Name { get; }

        /// <summary>Higher runs first. Only meaningful for behaviours registered with the arbiter.</summary>
        int Priority { get; }

        /// <summary>Progress of the current run.</summary>
        BehaviourStatus Status { get; }

        /// <summary>Why the behaviour wants (or wanted) control, or what it is doing. For the log/HUD.</summary>
        string Reason { get; }

        /// <summary>True if this behaviour wants to drive right now.</summary>
        bool WantsControl(BlackBoard bb);

        /// <summary>Called when the behaviour takes control.</summary>
        void OnEnter(BlackBoard bb);

        /// <summary>One brain tick (10 Hz). Returns what the motors should do.</summary>
        MotorRequest Tick(BlackBoard bb, float dt);

        /// <summary>Called when the behaviour loses control (finished or pre-empted).</summary>
        void OnExit(BlackBoard bb);
    }
}
