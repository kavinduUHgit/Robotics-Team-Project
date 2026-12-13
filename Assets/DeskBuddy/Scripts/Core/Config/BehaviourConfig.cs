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

        [Header("Idle")]
        public float idleFidgetMinInterval = 10f;
        public float idleFidgetMaxInterval = 30f;

        [Header("Turning (Spin / MoveExact)")]
        [Tooltip("Turn rate far from the target (rad/s).")] public float spinSpeed = 2.0f;
        [Tooltip("Slowest turn rate near the target (rad/s); must beat the motor deadband.")] public float spinMinSpeed = 0.6f;
        [Tooltip("Proportional gain on the remaining angle (1/s).")] public float spinKp = 3.0f;
        [Tooltip("Stop when within this angle (deg).")] public float spinTolerance = 1.5f;
        [Tooltip("Forward speed for MoveExact (m/s).")] public float moveSpeed = 0.10f;
        [Tooltip("Slowest speed near the end of a MoveExact (m/s).")] public float moveMinSpeed = 0.035f;
        [Tooltip("Stop when within this distance (m).")] public float moveTolerance = 0.003f;
        [Tooltip("Give up a spin/move after this long (s).")] public float motionTimeout = 15f;

        [Header("Explore")]
        public float exploreSpeed = 0.12f;
        [Tooltip("Sonar distance where the robot starts avoiding (m).")] public float avoidDistance = 0.20f;
        [Tooltip("Look left/right this far to find the open side (deg).")] public float lookAngle = 30f;
        [Tooltip("How far ahead to score unvisited cells (m).")] public float exploreGoalRange = 0.35f;
        [Tooltip("Pick a new exploration goal after this long (s).")] public float exploreGoalTimeout = 8f;

        [Header("Safety recover")]
        public float recoverBackoff = 0.04f;
        public float recoverTurnMinDeg = 90f;
        public float recoverTurnMaxDeg = 150f;

        [Header("Dock")]
        [Tooltip("Rotation speed while scanning for the beacon (rad/s).")] public float dockSearchSpeed = 1.0f;
        [Tooltip("Speed while crossing towards the centre band (m/s).")] public float dockAlignSpeed = 0.06f;
        [Tooltip("Angle to turn away from the beacon to cross into the centre band (deg).")] public float dockAlignTurnDeg = 55f;
        [Tooltip("Approach speed before the near field (m/s).")] public float dockApproachSpeed = 0.07f;
        [Tooltip("Steering rate while approaching (rad/s).")] public float dockSteer = 0.5f;
        [Tooltip("Back off and retry if no contact this long after the near field (s).")] public float dockContactTimeout = 3f;
        [Tooltip("Back-off distance on retry (m).")] public float dockBackoff = 0.10f;
        public int dockMaxRetries = 3;
        [Tooltip("Search again after seeking for this long (s).")] public float dockSeekRescanInterval = 6f;
        [Tooltip("Give up docking after this long (s).")] public float dockTimeout = 120f;
        [Tooltip("Stay on the dock until this charge (%).")] public float chargeUntilPercent = 95f;
        [Tooltip("Reverse this far to leave the dock (m).")] public float undockDistance = 0.10f;

        [Header("Find")]
        [Tooltip("Remembered positions younger than this are trusted (s).")] public float findMemoryMaxAge = 300f;
        [Tooltip("Stop this far from the found object (m).")] public float findStopDistance = 0.08f;
        [Tooltip("Scan step (deg).")] public float findScanStep = 45f;
        [Tooltip("Pause at each scan step (s).")] public float findScanPause = 0.6f;
        [Tooltip("Give up after this long (s).")] public float findTimeout = 60f;
    }
}
