using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Turns detections into remembered desk positions, using only what the robot knows: its pose
    /// estimate, its camera's field of view and the sonar. Bearing comes from the box centre;
    /// range from the sonar when the object is near the image centre (the sonar points the same
    /// way), otherwise from the box size and the class's typical size.
    /// </summary>
    public class ObjectMemory
    {
        readonly HashSet<string> _announced = new HashSet<string>();

        /// <summary>Process one frame of detections.</summary>
        public void Update(BlackBoard bb, IReadOnlyList<Detection> detections)
        {
            var p = bb.Config.perception;
            foreach (var d in detections)
            {
                if (d.Confidence < p.memoryMinConfidence) continue;
                if (!Estimate(bb, d, out Vector2 position, out string how)) continue;
                Merge(bb, d.Label, position, d.Confidence);
                if (_announced.Add(d.Label))
                    EventBus.Publish(RobotEventType.Personality, "SEEN",
                        $"Saw a {d.Label} ({d.Confidence:0.00}) at ({position.x:F2}, {position.y:F2}) [{how}]");
            }
        }

        /// <summary>Estimate where a detected object is on the desk.</summary>
        public static bool Estimate(BlackBoard bb, Detection d, out Vector2 position, out string how)
        {
            var r = bb.Config.robot;
            var p = bb.Config.perception;
            position = default;
            how = null;
            float vHalf = r.cameraVerticalFov * 0.5f * Mathf.Deg2Rad;
            float tanV = Mathf.Tan(vHalf);
            float tanH = tanV * r.cameraAspect;
            // + bearing = to the right, the same sign as heading.
            float bearing = Mathf.Atan((d.Box.center.x - 0.5f) * 2f * tanH);

            float range;
            float m = p.borderMargin;
            p.TryGetSize(d.Label, out var size);
            // Angle of the box's bottom edge below the horizon (the camera looks level).
            float tanDown = (0.5f - d.Box.yMin) * 2f * tanV;
            bool tall = size.label != null && size.height >= p.flatObjectHeight;
            if (tall && Mathf.Abs(bearing) <= p.sonarBearingWindow * Mathf.Deg2Rad && bb.SonarDistance < p.sonarMaxRange)
            {
                // The sonar sits a little behind the camera; its range is to the object's near face.
                // (Flat objects are under the sonar beam: the echo would come from something else.)
                range = bb.SonarDistance + r.sonarForward - r.cameraForward;
                how = "sonar";
            }
            else if (d.Box.yMin > m && tanDown > Mathf.Tan(p.minGroundAngle * Mathf.Deg2Rad))
            {
                // Ground plane: everything rests on the desk, so the box's bottom edge is where the
                // object touches it. Depth along the camera axis = camera height / tan(angle down);
                // the off-centre bearing stretches that into the planar distance.
                float depth = r.cameraHeight / tanDown;
                range = depth / Mathf.Cos(bearing) + Mathf.Min(size.width * 0.5f, p.maxHalfDepth);
                how = "ground plane";
            }
            else
            {
                if (size.label == null) return false;
                bool clipped = d.Box.xMin < m || d.Box.xMax > 1f - m || d.Box.yMin < m || d.Box.yMax > 1f - m;
                if (clipped) return false;          // a cut-off box says nothing about distance
                range = size.height >= p.flatObjectHeight
                    ? size.height / (2f * tanV * Mathf.Max(d.Box.height, 1e-3f))
                    : size.width / (2f * tanH * Mathf.Max(d.Box.width, 1e-3f));
                how = "box size";
            }
            var pose = bb.Pose;
            Vector2 cam = pose.Position + pose.Forward * r.cameraForward;
            float h = pose.Heading + bearing;
            position = cam + new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * Mathf.Max(0f, range);
            return true;
        }

        static void Merge(BlackBoard bb, string label, Vector2 position, float confidence)
        {
            var p = bb.Config.perception;
            var mem = bb.Memory;
            if (mem.TryRecall(label, out var old))
            {
                var prev = new Vector2(old.x, old.z);
                // Same place again: average to smooth out the estimate; somewhere new: it moved.
                if (Vector2.Distance(prev, position) < p.mergeDistance)
                    position = Vector2.Lerp(prev, position, p.mergeWeight);
            }
            mem.Remember(label, position, confidence);
        }
    }
}
