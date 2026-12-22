using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Tuning for the brain and its behaviours.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Behaviour", fileName = "BehaviourConfig")]
    public class BehaviourConfig : ScriptableObject
    {
        [Header("Brain")]
        [Tooltip("Brain tick rate (Hz).")] public float brainHz = 10f;

        [Header("Manual drive (WASD)")]
        [Tooltip("Turn rate while A/D is held (rad/s).")] public float manualTurnRate = 1.6f;
        [Tooltip("After 'stop', stay still this long unless a new command arrives (s).")] public float stopHoldTime = 15f;
        [Tooltip("How long a \"forget everything\" waits for \"confirm\" (s).")] public float confirmWindow = 15f;
        [Tooltip("A forward request blocked by the sonar veto this long counts as a hazard (s).")]
        public float blockedHazardTime = 1.0f;
        [Tooltip("Wait this long with the motors stopped before reading the result of a motion (s).")]
        public float settleTime = 0.3f;

        [Header("Idle")]
        public float idleFidgetMinInterval = 10f;
        public float idleFidgetMaxInterval = 30f;
        [Tooltip("Size of an idle fidget turn (deg).")] public float idleFidgetAngle = 12f;

        [Header("Turning (Spin / MoveExact)")]
        [Tooltip("Turn rate far from the target (rad/s).")] public float spinSpeed = 2.0f;
        [Tooltip("Slowest turn rate near the target (rad/s); must beat the motor deadband.")] public float spinMinSpeed = 0.6f;
        [Tooltip("Proportional gain on the remaining angle (1/s).")] public float spinKp = 3.0f;
        [Tooltip("Stop when within this angle (deg).")] public float spinTolerance = 1.5f;
        [Tooltip("Forward speed for MoveExact (m/s).")] public float moveSpeed = 0.10f;
        [Tooltip("Slowest speed near the end of a MoveExact (m/s).")] public float moveMinSpeed = 0.035f;
        [Tooltip("Stop when within this distance (m).")] public float moveTolerance = 0.003f;
        [Tooltip("Stop early by measured speed × this (s): the drive keeps rolling after the stop request (D3 tracks ≈ 8 mm at the end of a move). 0 = off.")]
        public float moveStopLead = 0f;
        [Tooltip("Proportional gain on the remaining distance (1/s).")] public float moveKp = 2.0f;
        [Tooltip("Heading-hold gain while driving straight (1/s).")] public float headingHoldKp = 3.0f;
        [Tooltip("Fail a move if the veto blocks it this long (s).")] public float moveBlockedTimeout = 1.5f;
        [Tooltip("Give up a spin/move after this long (s).")] public float motionTimeout = 15f;

        [Header("Explore")]
        public float exploreSpeed = 0.12f;
        [Tooltip("Sonar distance where the robot starts avoiding (m).")] public float avoidDistance = 0.20f;
        [Tooltip("Look this far ahead of the robot's centre on the map for room for its whole body (m).")] public float exploreRoomAhead = 0.16f;
        [Tooltip("Before turning next to something, ease this far away from it (m).")] public float exploreEaseStep = 0.03f;
        [Tooltip("Turns in a row without room ahead before it drives on carefully anyway.")] public int exploreMaxTurns = 1;
        [Tooltip("...at most this many times before one turn.")] public int exploreMaxEases = 3;
        [Tooltip("Look left/right this far to find the open side (deg).")] public float lookAngle = 30f;
        [Tooltip("How far ahead to score unvisited cells (m).")] public float exploreGoalRange = 0.35f;
        [Tooltip("Pick a new exploration goal after this long (s).")] public float exploreGoalTimeout = 8f;
        [Tooltip("Wait this long after a look turn so the median-filtered sonar settles (s).")]
        public float exploreLookSettle = 0.35f;
        [Tooltip("Turn towards the open side by at least this much (deg).")] public float exploreTurnMinDeg = 45f;
        [Tooltip("... and at most this much (deg).")] public float exploreTurnMaxDeg = 110f;
        [Tooltip("Random heading change while wandering in the open (deg, +/-).")] public float exploreWanderDeg = 35f;

        [Header("Safety recover")]
        public float recoverBackoff = 0.04f;
        public float recoverTurnMinDeg = 90f;
        public float recoverTurnMaxDeg = 150f;
        [Tooltip("After turning away, drive this far to get round the hazard before resuming (m).")]
        public float recoverDetour = 0.08f;
        [Tooltip("A hazard within this long (s) of a planned trip driving: only back off, then the trip replans round it. " +
                 "The blind turn-and-drive-round bumped into the next thing, which started another recovery: the robot " +
                 "spent most of a minute recovering and its planner never got a turn.")]
        public float recoverPlannedWindow = 0.5f;
        [Tooltip("A new hazard within this time of the last counts as 'still stuck': try the other directions (s).")]
        public float recoverRepeatWindow = 8f;
        [Tooltip("After this many recoveries in a row at the same spot, back off further (stuck in a gap).")]
        public int recoverEscalateAfter = 2;
        [Tooltip("Back-off multiplier once escalated.")] public float recoverEscalateBackoff = 2.5f;
        [Tooltip("Turn angles tried (deg, smallest first) when choosing a way out that the map says is clear.")]
        public float[] recoverTurnCandidates = { 90f, 120f, 150f, 180f, 60f };

        [Header("Dock")]
        [Tooltip("Rotation speed while scanning for the beacon (rad/s).")] public float dockSearchSpeed = 1.0f;
        [Tooltip("Below this position uncertainty (m, 1σ) the pose is trusted enough to plan a trip straight to the dock.")]
        public float dockFixMaxSigma = 0.05f;
        [Tooltip("Further than this (m) from the approach point, a fixed pose plans a trip there instead of chasing a weak beam.")]
        public float dockTripMinDistance = 0.1f;
        [Tooltip("Speed while crossing towards the centre band (m/s).")] public float dockAlignSpeed = 0.06f;
        [Tooltip("Angle to turn away from the beacon to cross into the centre band (deg).")] public float dockAlignTurnDeg = 55f;
        [Tooltip("Approach speed before the near field (m/s).")] public float dockApproachSpeed = 0.07f;
        [Tooltip("Steering rate while approaching (rad/s).")] public float dockSteer = 0.5f;
        [Tooltip("Largest heading swing away from the approach start heading (deg).")]
        public float dockApproachMaxSwing = 15f;
        [Tooltip("In the centre band, turn back towards the approach start heading at this gain (1/s).")]
        public float dockSteerReturnGain = 1.5f;
        [Tooltip("Beam this strong in the centre band (about 13 cm out): stop steering on codes, drive straight in.")]
        public float dockHoldHeadingStrength = 0.6f;
        [Tooltip("The straight-in heading may differ from the approach start heading by at most this (deg).")]
        public float dockHoldMaxOffset = 5f;
        [Tooltip("Back off and retry if no contact this long after the near field (s).")] public float dockContactTimeout = 3f;
        [Tooltip("Back-off distance on retry (m).")] public float dockBackoff = 0.10f;
        public int dockMaxRetries = 3;
        [Tooltip("Search again after seeking for this long (s).")] public float dockSeekRescanInterval = 6f;
        [Tooltip("Give up docking after this long (s).")] public float dockTimeout = 120f;
        [Tooltip("A scan has passed the beacon when strength drops below this fraction of the peak.")]
        public float dockPeakDropFraction = 0.8f;
        [Tooltip("Half-width of a local scan around the current heading (deg).")] public float dockSweepHalfAngle = 70f;
        [Tooltip("Local sweep half-angle right in front of the dock (deg): narrower so the corners miss the ramp.")]
        public float dockSweepHalfAngleNear = 35f;
        [Tooltip("Lose the beam this long during the approach and scan again (s).")] public float dockLostSignalTime = 1.5f;
        [Tooltip("Stop crossing towards the centre band after this long (s).")] public float dockAlignTimeout = 8f;
        [Tooltip("When the turn-out alone swung the receiver across the band, drive just this far (m).")]
        public float dockAlignSmallStep = 0.02f;
        [Tooltip("Beam this strong means right in front of the dock (about 15 cm): sweep narrowly, handle bumps in the dock behaviour, back off before aligning.")]
        public float dockNearStrength = 0.45f;
        [Tooltip("Arrive at the remembered approach point within this distance (m).")] public float dockSeekTolerance = 0.04f;
        [Tooltip("Beam weaker than this (= far from the dock, about 0.3 m): home in on it before aligning on the codes.")]
        public float dockAlignMinStrength = 0.12f;
        [Tooltip("Drive this far towards a weak beam before scanning again (m).")] public float dockHomeInStep = 0.15f;
        [Tooltip("Stay on the dock until this charge (%).")] public float chargeUntilPercent = 95f;
        [Tooltip("After a critical-battery dock, commands may interrupt charging once the battery is this far above critical (%).")]
        public float batteryHysteresis = 5f;
        [Tooltip("Reverse this far to leave the dock (m): far enough that turning on the spot clears the ramp and rails.")]
        public float undockDistance = 0.15f;
        [Tooltip("Tries at reversing off the dock. Coming off the ramp the front skid can snag in the crease where the ramp " +
                 "meets the base plate (about 1 undock in 3 stalled): each retry rolls forward a little and reverses again at " +
                 "full drive power, instead of handing the snag to the general back-off-and-turn recovery.")]
        public int undockAttempts = 5;
        [Tooltip("Roll forward this far before retrying the undock (m), to free the skid from the crease.")]
        public float undockNudge = 0.01f;

        [Header("Go to / come here")]
        [Tooltip("Arrive within this distance (m).")] public float gotoTolerance = 0.03f;
        [Tooltip("Give up a trip after this long (s), safety stops included (a trip resumes after one rather than " +
                 "starting its clock again). Two progress checks fit inside it.")] public float gotoTimeout = 60f;

        [Header("Dance")]
        [Tooltip("Turn rate of a dance wiggle (rad/s).")] public float danceTurnRate = 2.5f;
        [Tooltip("Length of one wiggle step (s).")] public float danceStepTime = 0.25f;
        [Tooltip("Number of left-right wiggles.")] public int danceRepeats = 3;

        [Header("Find")]
        [Tooltip("Remembered positions younger than this are trusted (s).")] public float findMemoryMaxAge = 300f;
        [Tooltip("Stop this far from the found object (m).")] public float findStopDistance = 0.08f;
        [Tooltip("Scan step (deg).")] public float findScanStep = 45f;
        [Tooltip("Pause at each scan step (s).")] public float findScanPause = 0.6f;
        [Tooltip("Give up after this long (s).")] public float findTimeout = 60f;
    }
}
