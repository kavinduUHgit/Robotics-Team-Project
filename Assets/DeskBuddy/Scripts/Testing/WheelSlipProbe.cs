using DeskBuddy.Firmware;
using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Diagnostic (ground truth allowed: test tool, never read by the brain). Compares the yaw the
    /// wheels imply (joint rotation × radius / track) with the body's true yaw, split by how fast
    /// the robot was asked to turn, to find where tyre slip happens.
    /// </summary>
    public class WheelSlipProbe : MonoBehaviour
    {
        [Tooltip("Robot firmware (for wheel joints and the current request).")]
        public FirmwareLoop robot;

        /// <summary>Bucket upper limits of |requested turn rate| (rad/s).</summary>
        public static readonly float[] Buckets = { 0.05f, 0.5f, 1.0f, 1.5f, 2.5f, 100f };

        /// <summary>Wheel-implied yaw per bucket (deg).</summary>
        public readonly float[] WheelYaw = new float[6];

        /// <summary>True body yaw per bucket (deg).</summary>
        public readonly float[] BodyYaw = new float[6];

        float _lastYaw;

        void OnEnable()
        {
            if (robot != null) _lastYaw = robot.transform.eulerAngles.y;
        }

        /// <summary>Clear the sums.</summary>
        public void ResetSums()
        {
            System.Array.Clear(WheelYaw, 0, WheelYaw.Length);
            System.Array.Clear(BodyYaw, 0, BodyYaw.Length);
        }

        void FixedUpdate()
        {
            if (robot == null) return;
            var cfg = robot.config != null ? robot.config.robot : Core.DeskBuddyBootstrap.Active.robot;
            float dt = Time.fixedDeltaTime;
            float wl = robot.wheelLeft.jointVelocity[0], wr = robot.wheelRight.jointVelocity[0];
            float wheelYaw = (wl - wr) * cfg.wheelRadius / cfg.trackWidth * dt * Mathf.Rad2Deg;
            float yaw = robot.transform.eulerAngles.y;
            float bodyYaw = Mathf.DeltaAngle(_lastYaw, yaw);
            _lastYaw = yaw;
            float req = Mathf.Abs(robot.Latest.Applied.Angular);
            int b = 0;
            while (b < Buckets.Length - 1 && req > Buckets[b]) b++;
            WheelYaw[b] += wheelYaw;
            BodyYaw[b] += bodyYaw;
        }

        /// <summary>One line per bucket.</summary>
        public string Report()
        {
            var sb = new System.Text.StringBuilder();
            float lo = 0f;
            for (int i = 0; i < Buckets.Length; i++)
            {
                sb.AppendLine($"|w| {lo:F2}-{Buckets[i]:F2}: wheels {WheelYaw[i]:F1}°, body {BodyYaw[i]:F1}°");
                lo = Buckets[i];
            }
            return sb.ToString();
        }
    }
}
