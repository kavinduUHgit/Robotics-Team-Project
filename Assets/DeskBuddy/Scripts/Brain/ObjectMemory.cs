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
        /// <summary>The "how" tag of a ground-plane estimate.</summary>
        public const string HowGroundPlane = "ground plane";

        readonly HashSet<string> _announced = new HashSet<string>();

        readonly List<Vector4> _keepOuts = new List<Vector4>();

        /// <summary>
        /// Objects lower than the sonar beam (phone, mouse, keyboard, notebook) are invisible to
        /// it, and a phone is just tall enough to high-centre the robot. So each remembered
        /// compact low object (phone, mouse) becomes one keep-out square on the cost map, at its
        /// current best estimate (never accumulated, so a few bad sightings can't fill the map).
        /// </summary>
        public void UpdateKeepOuts(BlackBoard bb)
        {
            if (bb.Costs == null) return;
            var p = bb.Config.perception;
            _keepOuts.Clear();
            foreach (var o in bb.Memory.Data.objects)
            {
                // Compact objects only. Long ones (keyboard, laptop, notebook) are placed towards
                // their visible end, up to ~20 cm off along their length: as full-size rectangles
                // they walled off half the desk in testing, which is worse than finding them by
                // bumping (stall detection marks the map).
                if (!p.TryGetSize(o.name, out var size) || size.height >= p.flatObjectHeight || size.width > 2f * p.maxHalfDepth) continue;
                float half = size.width * 0.5f;
                _keepOuts.Add(new Vector4(o.x, o.z, half, half));
            }
            bb.Costs.SetKeepOuts(_keepOuts);
        }

        /// <summary>Process one frame of detections.</summary>
        public void Update(BlackBoard bb, IReadOnlyList<Detection> detections)
        {
            var p = bb.Config.perception;
            // While turning quickly the frame and the pose disagree (motion blur and latency on
            // a real camera too): don't let those sightings move what we remember.
            bool steady = Mathf.Abs(bb.Telemetry.Applied.Angular) <= p.memoryMaxTurnRate;
            foreach (var d in detections)
            {
                if (!steady) break;
                if (d.Confidence < p.memoryMinConfidence) continue;
                // A box cut off at the side has its centre in the wrong place (wrong bearing):
                // don't remember it. (Find still uses it, to turn towards the object.)
                if (d.Box.xMin < p.borderMargin || d.Box.xMax > 1f - p.borderMargin) continue;
                if (!Estimate(bb, d, out Vector2 position, out string how)) continue;
                // Far away a pixel is centimetres of range: only remember close sightings.
                if (Vector2.Distance(position, bb.Pose.Position) > p.memoryMaxRange) continue;
                // Things on the desk are on the desk: an estimate off the map is a bad one.
                if (bb.Map != null) { var cell = bb.Map.ToCell(position); if (!bb.Map.InBounds(cell.x, cell.y)) continue; }
                Merge(bb, d.Label, position, d.Confidence);
                if (_announced.Add(d.Label))
                    EventBus.Publish(RobotEventType.Personality, "SEEN",
                        $"Saw a {d.Label} ({d.Confidence:0.00}) at ({position.x:F2}, {position.y:F2}) [{how}]");
            }
            UpdateKeepOuts(bb);   // every frame, so "forget everything" clears them too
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

            float range = 0f;
            float m = p.borderMargin;
            p.TryGetSize(d.Label, out var size);
            // Angle of the box's bottom edge below the horizon: below the optical axis, minus the
            // camera's calibrated upward pitch.
            float tanDown = Mathf.Tan(Mathf.Atan((0.5f - d.Box.yMin) * 2f * tanV) - r.cameraPitchUpDeg * Mathf.Deg2Rad);
            bool tall = size.label != null && size.height >= p.flatObjectHeight;
            bool ground = d.Box.yMin > m && tanDown > Mathf.Tan(p.minGroundAngle * Mathf.Deg2Rad);
            if (ground)
            {
                // Ground plane: everything rests on the desk, so the box's bottom edge is where the
                // object touches it. Depth along the camera axis = camera height / tan(angle down);
                // the off-centre bearing stretches that into the planar distance.
                float depth = r.cameraHeight / tanDown;
                range = depth / Mathf.Cos(bearing) + Mathf.Min(size.width * 0.5f, p.maxHalfDepth);
                how = HowGroundPlane;
            }
            if (tall && Mathf.Abs(bearing) <= p.sonarBearingWindow * Mathf.Deg2Rad && bb.SonarDistance < p.sonarMaxRange)
            {
                // The sonar sits a little behind the camera; its range is to the object's near face.
                // It is more precise, but only if the echo is from this object: it must agree with
                // the ground-plane estimate (when there is one). Flat objects are under the beam.
                float sonar = bb.SonarDistance + r.sonarForward - r.cameraForward;
                if (!ground || Mathf.Abs(sonar - range) <= p.sonarAgreement * range)
                {
                    range = sonar;
                    how = "sonar";
                }
            }
            if (how == null)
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
