using System;
using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Put this on a large trigger volume under the desk ("FallZone").
    /// When any part of the robot enters it, it logs "ROBOT FELL OFF DESK" with a timestamp
    /// and teleports the robot back to the pose it had when Play started.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FallDetector : MonoBehaviour
    {
        [Tooltip("Root ArticulationBody of the robot. Found by name if left empty.")]
        public ArticulationBody robotRoot;
        public string robotName = "PerceptBot";
        [Tooltip("Ignore repeated trigger events for this long after a reset (s).")]
        public float cooldown = 0.5f;

        public int FallCount { get; private set; }
        public event Action<int> OnRobotFell;

        Vector3 _startPos;
        Quaternion _startRot;
        float _lastReset = -10f;

        void Start()
        {
            if (robotRoot == null)
            {
                var go = GameObject.Find(robotName);
                if (go) robotRoot = go.GetComponent<ArticulationBody>();
            }
            if (robotRoot == null)
            {
                Debug.LogWarning("[FallDetector] No robot ArticulationBody found.", this);
                enabled = false;
                return;
            }
            _startPos = robotRoot.transform.position;
            _startRot = robotRoot.transform.rotation;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!enabled || robotRoot == null) return;
            if (!other.transform.IsChildOf(robotRoot.transform)) return;
            if (Time.time - _lastReset < cooldown) return;
            _lastReset = Time.time;
            FallCount++;

            Debug.LogWarning($"[FallDetector] ROBOT FELL OFF DESK at {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} " +
                             $"(sim t = {Time.time:F2} s, fall #{FallCount}, last pos {robotRoot.transform.position:F3})");
            ResetRobot();
            OnRobotFell?.Invoke(FallCount);
        }

        /// <summary>Teleport the robot back to its start pose and zero all velocities.</summary>
        public void ResetRobot()
        {
            robotRoot.TeleportRoot(_startPos, _startRot);
            robotRoot.linearVelocity = Vector3.zero;
            robotRoot.angularVelocity = Vector3.zero;
            foreach (var ab in robotRoot.GetComponentsInChildren<ArticulationBody>())
            {
                if (ab == robotRoot) continue;
                ab.linearVelocity = Vector3.zero;
                ab.angularVelocity = Vector3.zero;
                if (ab.dofCount > 0)
                {
                    var v = ab.jointVelocity;
                    for (int i = 0; i < ab.dofCount; i++) v[i] = 0f;
                    ab.jointVelocity = v;
                }
            }
        }
    }
}
