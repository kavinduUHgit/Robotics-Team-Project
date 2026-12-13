using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Mapping, planning and path-following values, plus the named places on the desk.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Navigation", fileName = "NavConfig")]
    public class NavConfig : ScriptableObject
    {
        [Header("Occupancy grid")]
        [Tooltip("Cell size (m).")] public float cellSize = 0.02f;
        [Tooltip("World-space minimum corner (x, z) the grid covers (m). Larger than the desk: the robot does not know the desk size.")]
        public Vector2 gridMin = new Vector2(-1.0f, -0.7f);
        [Tooltip("World-space maximum corner (x, z) (m).")] public Vector2 gridMax = new Vector2(1.0f, 0.7f);
        [Tooltip("Log-odds added to the hit cell for a valid sonar echo.")] public float logOddsOccupied = 0.85f;
        [Tooltip("Log-odds added (negative) to cells the beam passed through.")] public float logOddsFree = -0.4f;
        [Tooltip("Log-odds clamp.")] public float logOddsClamp = 4f;
        [Tooltip("Log-odds above which a cell counts as occupied.")] public float occupiedThreshold = 1.0f;
        [Tooltip("Cells are only marked free up to this range when there is no echo (m).")] public float maxFreeRange = 0.5f;
        [Tooltip("Radius of the obstacle marked where the robot bumped into something the sonar missed (m).")]
        public float bumpMarkRadius = 0.03f;
        [Tooltip("Half-angle of the sonar cone (deg): an echo marks the whole arc at its range, as the sensor can't tell where in the cone it came from.")]
        public float sonarMarkHalfAngle = 7.5f;

        [Header("Desk bounds (tests only)")]
        [Tooltip("If true the desk edges are put in the map at start (used by some tests). Default: learn them.")]
        public bool assumeDeskBoundsKnown = false;
        public Vector2 deskMin = new Vector2(-0.70f, -0.35f);
        public Vector2 deskMax = new Vector2(0.70f, 0.35f);

        [Header("Planner")]
        [Tooltip("Robot radius used to inflate obstacles (m).")] public float robotRadius = 0.06f;
        [Tooltip("Extra keep-out distance from learnt edges (m).")] public float edgeMargin = 0.05f;
        [Tooltip("Beyond the keep-out zone, a band this wide (m) costs extra, so paths keep clear when they can.")]
        public float clearanceMargin = 0.04f;
        [Tooltip("Cost of a cell in that clearance band.")] public float clearanceCost = 4f;
        [Tooltip("Cost multiplier for unknown cells (allowed but avoided).")] public float unknownCost = 3f;
        [Tooltip("Cost multiplier for cells seen free by sonar but never driven over.")] public float seenFreeCost = 1.5f;
        [Tooltip("Planner gives up after expanding this many nodes.")] public int maxExpansions = 40000;

        [Header("Path follower (pure pursuit)")]
        [Tooltip("Look-ahead distance (m).")] public float lookahead = 0.06f;
        [Tooltip("Heading PID gains.")] public float headingKp = 3.0f;
        public float headingKi = 0.0f;
        public float headingKd = 0.15f;
        [Tooltip("Arrive when this close to the goal (m).")] public float goalTolerance = 0.02f;
        [Tooltip("Turn on the spot first if the path heading error is larger than this (deg).")]
        public float turnInPlaceAngle = 50f;
        [Tooltip("Replan if no progress along the path for this long (s).")] public float replanAfterStuck = 2.5f;
        [Tooltip("Replan when the map shows the path blocked within this distance ahead (m).")]
        public float replanLookahead = 0.15f;
        [Tooltip("Give up a trip after this many replans.")] public int maxReplans = 12;

        [Header("Exploration")]
        [Tooltip("Directions sampled when picking where to explore next.")] public int frontierRays = 16;
        [Tooltip("How far along each direction to look for unvisited cells (m).")] public float frontierRange = 0.35f;
        [Tooltip("Slowest speed when driving to a point (m/s); above the motor deadband.")] public float minDriveSpeed = 0.03f;
        [Tooltip("Speed falls off by this gain times the remaining distance near a goal (1/s).")]
        public float approachSlowGain = 1.2f;
        [Tooltip("Largest turn rate the path follower asks for (rad/s).")] public float maxTurnRate = 2.0f;

        [Header("Named places (map frame = desk frame; metres / degrees)")]
        [Tooltip("Where the robot waits to face the user (x, z). Just behind the keyboard.")]
        public Vector2 frontSpot = new Vector2(0f, -0.12f);
        [Tooltip("Heading at the front spot: 180 = facing the user (-Z).")] public float frontHeadingDeg = 180f;
        public Vector2 centre = new Vector2(0f, 0f);
        [Tooltip("Point in front of the dock to aim for before IR homing.")] public Vector2 dockApproach = new Vector2(0.56f, 0.05f);
        [Tooltip("Pose of the robot when docked (x, z). Used to re-localise odometry on the dock.")]
        public Vector2 dockPose = new Vector2(0.56f, 0.195f);
        [Tooltip("Heading when docked (deg). 0 = facing +Z into the dock.")] public float dockHeadingDeg = 0f;
    }
}
