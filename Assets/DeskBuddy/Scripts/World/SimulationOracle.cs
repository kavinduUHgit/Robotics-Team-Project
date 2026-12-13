using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// Ground truth about the robot, for metrics, tests and the minimap's "ghost" pose ONLY.
    /// The robot's brain never reads this (see the "no cheating" rule): it is the experimenter's
    /// view of the world, used to score how well the robot's own estimates do.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class SimulationOracle : MonoBehaviour
    {
        [Tooltip("The robot root.")]
        public Transform robot;

        [Tooltip("Below this height (m) the robot has fallen off the desk.")]
        public float fallHeight = 0.6f;

        /// <summary>The one oracle in the scene (null if none).</summary>
        public static SimulationOracle Instance { get; private set; }

        /// <summary>True pose (ground truth; scoring only).</summary>
        public Pose2D TruePose { get; private set; }

        /// <summary>True heading change since the last ResetCounters, not wrapped (deg).</summary>
        public float TotalYawDeg { get; private set; }

        /// <summary>True distance driven since the last ResetCounters (m).</summary>
        public float TotalDistance { get; private set; }

        /// <summary>Number of times the robot fell below the desk since the last ResetCounters.</summary>
        public int Falls { get; private set; }

        float _lastYaw;
        Vector3 _lastPos;
        bool _fallen;

        void OnEnable()
        {
            Instance = this;
            ResetCounters();
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Zero the yaw/distance/fall counters (start of a trial).</summary>
        public void ResetCounters()
        {
            if (robot == null) return;
            // Ground truth: allowed here, this is the oracle.
            _lastYaw = robot.eulerAngles.y;
            _lastPos = robot.position;
            TotalYawDeg = 0f;
            TotalDistance = 0f;
            Falls = 0;
            _fallen = robot.position.y < fallHeight;
            TruePose = Pose2D.FromTransform(robot);
        }

        void FixedUpdate()
        {
            if (robot == null) return;
            // Ground truth: allowed here, this is the oracle.
            float yaw = robot.eulerAngles.y;
            TotalYawDeg += Mathf.DeltaAngle(_lastYaw, yaw);
            _lastYaw = yaw;
            var p = robot.position;
            TotalDistance += Vector2.Distance(new Vector2(p.x, p.z), new Vector2(_lastPos.x, _lastPos.z));
            _lastPos = p;
            TruePose = Pose2D.FromTransform(robot);

            bool fallen = p.y < fallHeight;
            if (fallen && !_fallen) Falls++;
            _fallen = fallen;
        }

        // Domain reload is disabled: clear the static on entering Play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;
    }
}
