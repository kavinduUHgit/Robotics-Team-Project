using System.Collections;
using System.Collections.Generic;
using System.Text;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>One docking trial's outcome (scored with ground truth).</summary>
    public struct DockTrialResult
    {
        /// <summary>Start pose (x, z, heading in degrees).</summary>
        public Vector3 Start;
        /// <summary>True if the robot ended up charging on the dock.</summary>
        public bool Success;
        /// <summary>Time from command to DOCKED (s), or the timeout.</summary>
        public float Seconds;
        /// <summary>Back-off retries during the trial.</summary>
        public int Retries;
        /// <summary>Final sideways offset from the dock axis (mm, ground truth).</summary>
        public float LateralMm;
        /// <summary>Final yaw error to the dock axis (deg, ground truth).</summary>
        public float YawDeg;

        /// <summary>One CSV-style line.</summary>
        public override string ToString() =>
            $"{Start.x:F2},{Start.y:F2},{Start.z:F0},{(Success ? 1 : 0)},{Seconds:F1},{Retries},{LateralMm:F1},{YawDeg:F1}";
    }

    /// <summary>
    /// Test harness: teleports the robot to each start pose, sends Dock, and waits for the result.
    /// Ground truth (teleporting, true final pose) is allowed here: this is the experimenter, not the robot.
    /// The robot gets the same start pose estimate a user would give it when placing it on the desk.
    /// </summary>
    public class DockTrialRunner : MonoBehaviour
    {
        /// <summary>Results so far.</summary>
        public readonly List<DockTrialResult> Results = new List<DockTrialResult>();

        /// <summary>True while trials are running.</summary>
        public bool Running { get; private set; }

        /// <summary>Run docking trials from the given starts (x, z, heading deg); timeout per trial in seconds.</summary>
        public void Run(IList<Vector3> starts, float timeout)
        {
            if (Running) return;
            StartCoroutine(RunAll(starts, timeout));
        }

        /// <summary>CSV text of the results so far, with a header.</summary>
        public string Csv()
        {
            var sb = new StringBuilder("x,z,heading_deg,success,seconds,retries,lateral_mm,yaw_deg\n");
            foreach (var r in Results) sb.AppendLine(r.ToString());
            return sb.ToString();
        }

        IEnumerator RunAll(IList<Vector3> starts, float timeout)
        {
            Running = true;
            Results.Clear();
            var brain = FindFirstObjectByType<RobotBrain>();
            var fw = FindFirstObjectByType<FirmwareLoop>();
            var dock = FindFirstObjectByType<DockStation>();
            foreach (var s in starts)
            {
                // Ground truth: the experimenter places the robot (allowed: test harness).
                var root = fw.GetComponent<ArticulationBody>();
                brain.Router.CancelAll("trial reset");
                root.TeleportRoot(new Vector3(s.x, root.transform.position.y, s.y), Quaternion.Euler(0f, s.z, 0f));
                fw.ResetAfterTeleport();
                brain.SetPoseEstimate(new Pose2D(s.x, s.y, s.z * Mathf.Deg2Rad));
                yield return new WaitForFixedUpdate();

                int retries = 0;
                bool done = false, ok = false;
                void OnEvent(RobotEvent e)
                {
                    if (e.Code == "DOCK_BACKOFF") retries++;
                    if (e.Code == "DOCKED") { done = true; ok = true; }
                    if (e.Code == "DOCK_FAILED") done = true;
                }
                EventBus.Published += OnEvent;
                float t0 = Time.time;
                brain.Submit(new Command(CommandType.Dock, CommandSource.Test));
                while (!done && Time.time - t0 < timeout) yield return null;
                EventBus.Published -= OnEvent;

                // Ground truth: final pose relative to the dock, for scoring only.
                Vector3 local = dock.transform.InverseTransformPoint(fw.transform.position);
                float yaw = Mathf.DeltaAngle(dock.transform.eulerAngles.y + 180f, fw.transform.eulerAngles.y);
                Results.Add(new DockTrialResult
                {
                    Start = s, Success = ok, Seconds = Time.time - t0, Retries = retries,
                    LateralMm = local.x * 1000f, YawDeg = yaw
                });
            }
            brain.Router.CancelAll("trials finished");
            Running = false;
        }
    }
}
