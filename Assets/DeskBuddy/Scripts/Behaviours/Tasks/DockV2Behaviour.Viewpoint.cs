using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Motion;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Docking v2, viewpoints: when (by the robot's own pose estimate and memory of the dock) the tag would be too
    /// side-on or too far to read, or a search found nothing, drive to a point in front of the tag first.
    /// </summary>
    public partial class DockV2Behaviour
    {
        /// <summary>By the robot's own pose estimate: would the tag be too side-on or too far to read from here?</summary>
        bool TagHardToSee(BlackBoard bb)
        {
            var tag = TagPoint(bb, out var normal);
            var toRobot = bb.Pose.Position - tag;
            float angle = Vector2.Angle(normal, toRobot);
            return angle > _c.viewpointMaxAngleDeg || toRobot.magnitude > _c.viewpointMaxRange;
        }

        /// <summary>The dock tag's centre and the way it faces, from the dock pose in the robot's memory.</summary>
        static Vector2 TagPoint(BlackBoard bb, out Vector2 normal)
        {
            var dock = bb.DockPose;
            var m = bb.Config.nav.dockMarkers.Length > 0 ? bb.Config.nav.dockMarkers[0] : Vector3.zero;
            var right = new Vector2(Mathf.Cos(dock.Heading), -Mathf.Sin(dock.Heading));
            float facing = dock.Heading + m.z * Mathf.Deg2Rad;
            normal = new Vector2(Mathf.Sin(facing), Mathf.Cos(facing));
            return dock.Position + dock.Forward * m.x + right * m.y;
        }

        /// <summary>
        /// The viewpoint for this trip: the arc points in front of the tag that are on the desk and free on the robot's
        /// own cost map, nearest first; each further trip (an earlier one was cut short) takes the next.
        /// </summary>
        Vector2 PickViewpoint(BlackBoard bb, int trip)
        {
            var tag = TagPoint(bb, out var normal);
            var nav = bb.Config.nav;
            float margin = nav.robotRadius + nav.edgeMargin;
            var free = new System.Collections.Generic.List<Vector2>(3);
            foreach (float a in _c.viewpointAnglesDeg)
            {
                var dir = (Vector2)(Quaternion.Euler(0f, 0f, -a) * normal);
                var p = tag + dir * (_c.viewpointDistance + Mathf.Abs(bb.Config.nav.dockMarkers.Length > 0 ? bb.Config.nav.dockMarkers[0].x : 0f));
                bool onDesk = p.x > nav.deskMin.x + margin && p.x < nav.deskMax.x - margin && p.y > nav.deskMin.y + margin && p.y < nav.deskMax.y - margin;
                if (onDesk && (bb.Costs == null || !bb.Costs.IsBlocked(p))) free.Add(p);
            }
            if (free.Count == 0) return bb.DockPose.Position - bb.DockPose.Forward * _c.viewpointDistance;
            var me = bb.Pose.Position;
            free.Sort((x, y) => Vector2.Distance(me, x).CompareTo(Vector2.Distance(me, y)));
            return free[trip % free.Count];
        }

        /// <summary>Drive (planned path, map clearance) to a viewpoint in front of the tag, facing it; then search.</summary>
        void GoToViewpoint(BlackBoard bb)
        {
            var view = PickViewpoint(bb, _viewpointTrips);
            _viewpointTrips++;
            _travelling = true;
            var tag = TagPoint(bb, out _);
            float face = Mathf.Atan2(tag.x - view.x, tag.y - view.y);
            bb.LookRequest?.Invoke(0f, -5f);
            StartChild(new GoToBehaviour(view, face, bb.Config.robot.speedCareful, "DockViewpoint", DriveMode.Careful), bb);
            EventBus.Publish(RobotEventType.Dock, "DOCKV2_VIEWPOINT", "Docking: driving to where the tag can be seen");
        }
    }
}
