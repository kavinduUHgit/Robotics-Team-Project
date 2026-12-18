using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Side of the black tag square inside the 37.5 mm AprilTag quad (8 of its 10 cells) (m).</summary>
        const float D3TagSize = 0.030f;

        /// <summary>
        /// D3: the dock's AprilTag (36h11 id 0, 45 mm up on the back wall) is the pose marker. Until P4's AprilTag
        /// detector, the existing marker detector stands in for it (same geometry checks, same sightings).
        /// The D2 ArUco cube on its post is removed.
        /// </summary>
        static void InstallAprilTagMarkerD3(DeskBuddyConfig cfg, GameObject app, GameObject robot, GameObject dock)
        {
            foreach (var old in new[] { "MarkerPost", "MarkerCube", "DockMarker_0", "DockMarker_1", "DockMarker_2" })
            {
                var t = dock.transform.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            var tag = dock.transform.Find("AprilTag_36h11_0");
            if (tag == null) { Debug.LogWarning("[DeskBuddy] D3 dock has no AprilTag: no marker installed"); return; }

            cfg.perception.markerSize = D3TagSize;
            EditorUtility.SetDirty(cfg.perception);

            var nav = cfg.nav;
            var dockPose = new Pose2D(nav.dockPose.x, nav.dockPose.y, nav.dockHeadingDeg * Mathf.Deg2Rad);
            var dockRight = new Vector2(Mathf.Cos(dockPose.Heading), -Mathf.Sin(dockPose.Heading));
            var n = -tag.forward;   // the visible face points along -forward
            // "Measured once on the real dock": tag centre and facing relative to the docked pose.
            var offset = new Vector2(tag.position.x, tag.position.z) - dockPose.Position;
            float facing = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg - nav.dockHeadingDeg;
            nav.dockMarkers = new[] { new Vector3(Vector2.Dot(offset, dockPose.Forward), Vector2.Dot(offset, dockRight), Mathf.Repeat(facing, 360f)) };
            EditorUtility.SetDirty(nav);

            var detector = Ensure<MarkerDetector>(app);
            detector.config = cfg;
            detector.robotCamera = robot != null ? robot.GetComponentInChildren<Camera>(true) : null;
            detector.markers = new[] { tag };
            detector.brain = app.GetComponent<RobotBrain>();

            var link = Ensure<NeckLink>(app);
            link.brain = app.GetComponent<RobotBrain>();
            link.neck = robot != null ? robot.GetComponent<DeskBuddy.Firmware.NeckFirmware>() : null;
            detector.neck = link.neck;
            InstallMotionD3(cfg, app, robot, link);
        }
    }
}
