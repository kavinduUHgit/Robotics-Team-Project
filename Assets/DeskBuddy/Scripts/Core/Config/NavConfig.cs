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
        [Tooltip("Robot radius used to inflate obstacles (m): the planner keeps the centre this far from them when it can.")]
        public float robotRadius = 0.06f;
        [Tooltip("Half the robot's width (m): D2 91 mm at the tyres, D3 122 mm over the track pods. Closer than this to an obstacle the robot overlaps it even driving " +
                 "straight: the hard limit. Between this and robotRadius it fits going straight but could touch if it turned " +
                 "there (the ROS inscribed / circumscribed costmap idea), so those cells cost tightCost instead of being walls.")]
        public float inscribedRadius = 0.046f;
        [Tooltip("8x8 ToF range noise used for mapping: x = fixed (m), y = share of the range (VL53L5CX: 3 mm + 1.5 %).")]
        public Vector2 tofMapNoise = new Vector2(0.003f, 0.015f);
        [Tooltip("A zone must read this many noise sigmas short of the bare desk before it is drawn on the map as an object.")]
        public float tofMapSigmas = 3f;
        [Tooltip("Body wobble allowed for as well (deg): far out the beam skims the desk, so a small tilt moves the reading a lot.")]
        public float tofMapWobbleDeg = 0.5f;
        [Tooltip("Hard limit when the normal plan finds no way, or only an absurdly long one (m): a little under inscribedRadius, because map marks are " +
                 "a cell or so fatter than the things they stand for, which closed gaps the robot fits through. Never applies to edges.")]
        public float squeezeRadius = 0.046f;
        [Tooltip("A route longer than this many times the straight line is absurd: look for a tight way through instead...")]
        public float longDetourFactor = 2f;
        [Tooltip("...if it is also at least this much longer (m).")] public float longDetourMin = 0.5f;
        [Tooltip("Cost of a cell where the robot fits only driving straight (between inscribedRadius and robotRadius): used for " +
                 "a narrow gap when there is no roomier way, below bumpCost so it doesn't trigger replans.")]
        public float tightCost = 15f;
        [Tooltip("Extra keep-out distance from learnt edges (m).")] public float edgeMargin = 0.05f;
        [Tooltip("Beyond the keep-out zone, a band this wide (m) costs extra, so paths keep clear when they can.")]
        public float clearanceMargin = 0.04f;
        [Tooltip("Cost of a cell in that clearance band.")] public float clearanceCost = 4f;
        [Tooltip("Cost of a cell near a bump mark. Bump marks are placed from the pose estimate, which may have drifted, " +
                 "so they are 'avoid if you can' rather than walls: a wrong mark can then never cut the robot off.")]
        public float bumpCost = 30f;
        [Tooltip("Cost multiplier for unknown cells (allowed but avoided).")] public float unknownCost = 3f;
        [Tooltip("Cost multiplier for cells seen free by sonar but never driven over.")] public float seenFreeCost = 1.5f;
        [Tooltip("Planner gives up after expanding this many nodes.")] public int maxExpansions = 40000;

        [Header("Path follower (pure pursuit)")]
        [Tooltip("Look-ahead distance (m).")] public float lookahead = 0.06f;
        [Tooltip("Heading PID gains.")] public float headingKp = 3.0f;
        public float headingKi = 0.0f;
        public float headingKd = 0.15f;
        [Tooltip("Arrive when this close to the goal (m).")] public float goalTolerance = 0.02f;
        [Tooltip("Also arrive when the sonar stops the robot this close to the goal (m): something is in front of the " +
                 "spot, so it is as close as the robot can get. The front spot is ~4 cm nearer the keyboard than the sonar's stop distance allows.")]
        public float blockedArrivalDistance = 0.06f;
        [Tooltip("Don't map a cliff while the body is tilted more than this from rest (deg, IMU): riding over an eraser or a " +
                 "phone lifts the cliff sensors off the desk, and those false edges walled off the middle of the desk.")]
        public float cliffMarkMaxTiltDeg = 4f;
        [Tooltip("...nor for this long after (s): the body is still settling.")] public float cliffMarkTiltHold = 0.5f;
        [Tooltip("A ToF drop-off becomes a map edge only when the same cell shows one again at least this long after (s). " +
                 "The IMU's tilt is smoothed, so the first frames of riding over something slip past its check; a real " +
                 "edge stays in view for seconds as the robot comes up to it.")]
        public float tofEdgeConfirmTime = 0.3f;
        [Tooltip("...and within this long of the first sighting (s); after that the first sighting is forgotten.")]
        public float tofEdgeConfirmWindow = 3f;
        [Tooltip("Turn on the spot first if the path heading error is larger than this (deg).")]
        public float turnInPlaceAngle = 50f;
        [Tooltip("Radius swept by the robot's corners when it turns on the spot (m): half the footprint's diagonal (D2 91 × 108 mm, D3 122 × 108 mm). Before turning " +
                 "on the spot the follower checks the map within this radius, and if something is there it eases straight " +
                 "away from it first, so the turn doesn't swing a corner into it.")]
        public float turnClearRadius = 0.072f;
        [Tooltip("Longest it eases away before a turn (s of easing, at the minimum drive speed); after that it turns where it is. Between two " +
                 "things it eased forward, then back, then forward again, until the trip gave up.")]
        public float turnEaseMaxTime = 1.2f;
        [Tooltip("Overhangs (a low monitor): the head's height (m) plus a margin. The ToF marks what it sees between bodyHeight and " +
                 "this with clear space under it. 0 = off (a robot without a raised head).")]
        public float headClearHeight = 0f;
        [Tooltip("A beam passing within this below headClearHeight (m) without a return clears an overhang mark.")]
        public float headTopBand = 0.015f;
        [Tooltip("Top of the body, under the head (m).")] public float bodyHeight = 0.07f;
        [Tooltip("Clear space under an overhang: a lower zone of the same column sees this much further (m).")]
        public float overhangGap = 0.05f;
        [Tooltip("Tracks slipping while turning: the encoders turn at least this much in one brain tick (deg)...")]
        public float slipMinTurnDeg = 1.2f;
        [Tooltip("...while the gyro sees less than this share of it. The pose is then held instead of creeping away.")]
        public float slipGyroShare = 0.3f;
        [Tooltip("Slipping like that for this long (s) = jammed: back off and try another way.")] public float jamTime = 0.6f;
        [Tooltip("Replan if no progress along the path for this long (s).")] public float replanAfterStuck = 2.5f;
        [Tooltip("Replan when the map shows the path blocked within this distance ahead (m).")]
        public float replanLookahead = 0.15f;
        [Tooltip("Give up a trip after this many replans.")] public int maxReplans = 12;
        [Tooltip("A trip that hasn't got this much closer to its goal (m)...")] public float progressDistance = 0.05f;
        [Tooltip("...within this long (s), recoveries included, avoids where it is and replans; after progressStrikes of those it " +
                 "gives up so the task can choose something else. Giving up at the first one (20 s) turned slow successes into failures.")]
        public float progressTimeout = 30f;
        [Tooltip("Times a trip may go progressTimeout without getting closer before it gives up.")] public int progressStrikes = 2;
        [Tooltip("Radius of a 'stuck here' spot the planner avoids for the rest of the command (m).")] public float detourRadius = 0.07f;
        [Tooltip("Cost of a cell in a stuck spot: well above a bump mark, so the replan really goes another way, but not a wall.")]
        public float detourCost = 60f;
        [Tooltip("Most stuck spots remembered in one command (oldest dropped).")] public int maxDetours = 8;

        [Header("Exploration")]
        [Tooltip("Directions sampled when picking where to explore next.")] public int frontierRays = 16;
        [Tooltip("How far along each direction to look for unvisited cells (m).")] public float frontierRange = 0.35f;
        [Tooltip("Slowest speed when driving to a point (m/s); above the motor deadband.")] public float minDriveSpeed = 0.03f;
        [Tooltip("Speed falls off by this gain times the remaining distance near a goal (1/s).")]
        public float approachSlowGain = 1.2f;
        [Tooltip("Largest turn rate the path follower asks for (rad/s).")] public float maxTurnRate = 2.0f;

        [Header("Named places (map frame = desk frame; metres / degrees)")]
        [Tooltip("\"Come here\": where the robot waits facing the user (x, z): the middle of the desk, clear of the keyboard and the monitor stand.")]
        public Vector2 frontSpot = new Vector2(0f, 0f);
        [Tooltip("Heading at the front spot: 180 = facing the user (-Z).")] public float frontHeadingDeg = 180f;
        public Vector2 centre = new Vector2(0f, 0f);
        [Tooltip("Point in front of the dock to aim for before IR homing.")] public Vector2 dockApproach = new Vector2(0.56f, 0.05f);
        [Tooltip("Pose of the robot when docked (x, z). Used to re-localise odometry on the dock.")]
        public Vector2 dockPose = new Vector2(0.56f, 0.195f);
        [Tooltip("Between the dock's rails: within this of its centre line (m) and facing it to within dockLaneMaxTurnDeg. " +
                 "There the robot must finish backing out before it turns.")]
        public float dockLaneHalfWidth = 0.03f;
        [Tooltip("See dockLaneHalfWidth (deg).")] public float dockLaneMaxTurnDeg = 25f;
        [Tooltip("Heading when docked (deg). 0 = facing +Z into the dock.")] public float dockHeadingDeg = 0f;

        [Header("Dock marker (camera re-localisation)")]
        [Tooltip("The dock's markers, indexed by id: (ahead of the docked robot centre m, to its right m, facing deg relative " +
                 "to the dock heading: 180 = looking out of the dock, 270 = to the left, 90 = to the right). Measured once on the real dock.")]
        public Vector3[] dockMarkers =
        {
            new Vector3(0.0725f, 0f, 180f),
            new Vector3(0.1025f, -0.03f, 270f),
            new Vector3(0.1025f, 0.03f, 90f),
        };
        [Tooltip("Assumed marker range noise: a + b × range (m). Calibrated against the detector, like a real camera.")]
        public Vector2 markerRangeSigma = new Vector2(0.003f, 0.015f);
        [Tooltip("Assumed marker bearing noise (deg).")] public float markerBearingSigmaDeg = 0.6f;
        [Tooltip("Assumed marker yaw noise: a + b × range (deg). A small marker's tilt is the least certain part of the fix.")]
        public Vector2 markerYawSigmaDeg = new Vector2(1.5f, 4f);
        [Tooltip("Extra yaw σ that grows with range² (rad per m²): a small tag's facing comes from perspective across a few pixels, " +
                 "σ ≈ 2·n / (f·s²) for corner noise n px, focal length f px and tag size s m. D3 (30 mm tag, f ≈ 529 px, n 1.5 px): 6.3. 0 = off.")]
        public float markerYawSigmaPerM2 = 0f;
        [Tooltip("Odometry uncertainty growth per metre driven: position (m) and heading (deg). From T6 (about 6 cm/m).")]
        public Vector2 odometryDriftPerMetre = new Vector2(0.06f, 5f);
        [Tooltip("Uncertainty added by each stall (position m, heading deg): wheels slip when pushing.")]
        public Vector2 odometryDriftPerStall = new Vector2(0.02f, 8f);
        [Tooltip("With the gyro: heading uncertainty growth per minute (deg), instead of per metre and per stall.")]
        public float gyroDriftPerMinuteDeg = 2f;
        [Tooltip("LiDAR beams used for the map (every n-th beam: 2 → 180 per scan).")] public int lidarMapStride = 2;
        [Tooltip("LiDAR: cells are marked free up to this range when there is no return (m).")] public float lidarMaxFreeRange = 1.2f;
        [Tooltip("No low-object, bump or cliff marks this close to the docked pose (m): the ramp and rails are not obstacles (the planner keeps out of them from dockFootprint).")]
        public float dockClearRadius = 0.13f;
        [Tooltip("The dock's solid parts the robot must not drive into, from the dock's drawing: boxes (ahead of the docked " +
                 "robot centre m, to its right m, half-length m, half-width m). Guide rails with their entry flares, and the back " +
                 "wall. Too low for the LiDAR and ignored by the ToF near the dock, so the map can't learn them; the planner " +
                 "keeps out of them like any wall (the IR homing drives in between the rails without the planner).")]
        public Vector4[] dockFootprint =
        {
            new Vector4(0.001f, 0.0715f, 0.052f, 0.0185f),    // right rail + flare
            new Vector4(0.001f, -0.0715f, 0.052f, 0.0185f),   // left rail + flare
            new Vector4(0.079f, 0f, 0.006f, 0.07f),           // back wall
        };
        [Tooltip("Corrections larger than this (m) are announced as RELOCALISED events.")] public float relocaliseReportDistance = 0.02f;
    }
}
