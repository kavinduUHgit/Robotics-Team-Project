using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Navigation;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// The brain's shared working memory, rebuilt every 10 Hz tick: the latest sensor snapshot
    /// (telemetry), the pose estimate, battery, active command and links to the longer-lived
    /// services (map, memory, mood...). Behaviours read and write it; they never read Unity
    /// transforms, which is what keeps the robot honest.
    /// </summary>
    public partial class BlackBoard
    {
        /// <summary>All configs.</summary>
        public DeskBuddyConfig Config;

        /// <summary>Link to the robot (send motor requests, read telemetry).</summary>
        public IRobotLink Link;

        /// <summary>
        /// Ask the neck to look at (pan, tilt) in degrees (+ = right, + = up); the neck firmware clamps and
        /// rate-limits it. Null on robots without a neck (D2).
        /// </summary>
        public System.Action<float, float> LookRequest;

        /// <summary>Latest telemetry from the firmware.</summary>
        public Telemetry Telemetry;

        /// <summary>Dead-reckoning pose estimate from the wheel encoders.</summary>
        public Odometry Odometry;

        /// <summary>Simulation time of this tick (s).</summary>
        public float Time;

        /// <summary>Seconds since the previous tick.</summary>
        public float Dt;

        /// <summary>Random numbers for behaviours (seeded, so test runs repeat).</summary>
        public System.Random Random;

        /// <summary>Command router (current and queued commands).</summary>
        public CommandRouter Router;

        /// <summary>The motion command being worked on (null if none).</summary>
        public Command ActiveCommand;

        /// <summary>A human is holding a WASD key.</summary>
        public bool ManualActive;

        /// <summary>The human's WASD request.</summary>
        public MotorRequest ManualRequest;

        /// <summary>Last cliff/stall the firmware vetoed.</summary>
        public HazardInfo Hazard;

        /// <summary>Set by a behaviour (e.g. the final dock approach) to stop SafetyRecover interrupting it.</summary>
        public bool SuppressSafetyRecover;

        /// <summary>
        /// Last time a planned trip (GoTo) was driving. SafetyRecover then only backs off and hands
        /// back: the trip replans round the spot itself.
        /// </summary>
        public float PlannedDriveTime = float.NegativeInfinity;

        /// <summary>The robot is asleep (no fidgets, LED breathing).</summary>
        public bool Sleeping;

        /// <summary>After "stop", the robot stays still until this time (or the next command).</summary>
        public float StopHoldUntil = float.NegativeInfinity;

        /// <summary>Safety flags seen by the firmware since the previous brain tick (OR of 50 Hz frames).</summary>
        public SafetyFlags RecentFlags;

        /// <summary>Known dock pose in the map frame (from memory/config): used for seeking and re-localising.</summary>
        public Pose2D DockPose;

        /// <summary>True while the robot must stay still after a "stop".</summary>
        public bool StopHeld => Time < StopHoldUntil;

        /// <summary>A command is active or waiting (charging and idling should give way).</summary>
        public bool CommandWaiting => Router != null && Router.HasWork;

        /// <summary>Pose estimate (shortcut).</summary>
        public Pose2D Pose => Odometry != null ? Odometry.Pose : default;

        /// <summary>Estimated battery charge (0..100 %).</summary>
        public float BatteryPercent => Telemetry.BatteryPercent;

        /// <summary>The charge pads touch the dock contacts.</summary>
        public bool OnDock => Telemetry.OnDockContacts;

        /// <summary>Most recent filtered sonar distance (m), or +∞ without an echo.</summary>
        public float SonarDistance => Telemetry.SonarEcho ? Telemetry.SonarFiltered : float.PositiveInfinity;
    }
}
