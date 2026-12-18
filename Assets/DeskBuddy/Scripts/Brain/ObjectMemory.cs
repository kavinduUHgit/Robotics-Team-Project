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
        readonly List<Vector4> _extents = new List<Vector4>();

        /// <summary>Where each object may have moved to: place, agreeing sightings, first of them (s).</summary>
        readonly Dictionary<string, (Vector2 at, int count, float since)> _moves = new Dictionary<string, (Vector2, int, float)>();

        /// <summary>
        /// Objects lower than the sonar beam (phone, mouse, keyboard, notebook) are invisible to
        /// it, and a phone is just tall enough to high-centre the robot. So each remembered
        /// compact low object (phone, mouse) becomes keep-out squares on the cost map, at its
        /// current best estimate (never accumulated, so a few bad sightings can't fill the map).
        /// The camera gives a centre but not which way the object lies: the square of its shorter
        /// side is certainly object (a wall); out to its longer side it may be (dear, not a wall),
        /// until the ToF sees the real outline up close. One square of the longer side closed the
        /// gap between the phone and the mug; one of the shorter side let the robot nose into the
        /// ends of the mouse.
        /// </summary>
        public void UpdateKeepOuts(BlackBoard bb)
        {
            if (bb.Costs == null) return;
            var p = bb.Config.perception;
            _keepOuts.Clear();
            _extents.Clear();
            foreach (var o in bb.Memory.Data.objects)
            {
                if (p.TryGetSize(o.name, out var held) && held.standSize > 0f)
                {
                    // Held up on a stand (monitor): keep out of the base. Placed from the panel, which is
                    // a few cm in front of the base's centre: the margin covers that and the estimate's error.
                    float half = held.standSize * 0.5f;
                    _keepOuts.Add(new Vector4(o.x, o.z, half, half));
                    _extents.Add(new Vector4(o.x, o.z, half + p.standMargin, half + p.standMargin));
                    continue;
                }
                // Compact objects only. Long ones (keyboard, laptop, notebook) are placed towards
                // their visible end, up to ~20 cm off along their length: as full-size rectangles
                // they walled off half the desk in testing, which is worse than finding them by
                // bumping (stall detection marks the map).
                if (!p.TryGetSize(o.name, out var size) || size.height >= p.flatObjectHeight || size.Long > 2f * p.maxHalfDepth) continue;
                float core = size.Short * 0.5f, extent = size.Long * 0.5f;
                _keepOuts.Add(new Vector4(o.x, o.z, core, core));
                _extents.Add(new Vector4(o.x, o.z, extent, extent));
            }
            bb.Costs.SetKeepOuts(_keepOuts, _extents);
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
                Observe(bb, d.Label, position, d.Confidence);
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
            // + bearing = to the right, the same sign as heading; relative to the body (the head may be panned).
            CameraPose(r, bb.DetectionsNeck, out float camForward, out float camSide, out float camHeight, out float pitchDeg, out float panRad);
            float bearing = panRad + Mathf.Atan((d.Box.center.x - 0.5f) * 2f * tanH);

            float range = 0f;
            float m = p.borderMargin;
            p.TryGetSize(d.Label, out var size);
            // Angle of the box's bottom edge below the horizon: below the optical axis, minus the
            // camera's calibrated upward pitch.
            float tanDown = Mathf.Tan(Mathf.Atan((0.5f - d.Box.yMin) * 2f * tanV) - pitchDeg * Mathf.Deg2Rad);
            bool tall = size.label != null && size.height >= p.flatObjectHeight;
            bool ground = d.Box.yMin > m && tanDown > Mathf.Tan(p.minGroundAngle * Mathf.Deg2Rad);
            if (ground)
            {
                // Ground plane: everything rests on the desk, so the box's bottom edge is where the
                // object touches it. Depth along the camera axis = camera height / tan(angle down);
                // the off-centre bearing stretches that into the planar distance.
                float depth = camHeight / tanDown;
                range = depth / Mathf.Cos(bearing - panRad) + Mathf.Min(size.width * 0.5f, p.maxHalfDepth);
                how = HowGroundPlane;
            }
            // Held up on a stand (a monitor): a cut-off view is the overhanging panel's end, and its box
            // bottom is desk under the panel, not where it stands. Such views placed the monitor at the
            // pen cup and the robot drove onto the real stand: only whole views are used.
            bool cut = d.Box.xMin < m || d.Box.xMax > 1f - m || d.Box.yMin < m || d.Box.yMax > 1f - m;
            if (size.standSize > 0f && cut) return false;
            bool sized = BoxSizeRange(d, size, p, tanV, tanH, out float boxRange);
            if (tall && Mathf.Abs(bearing) <= p.sonarBearingWindow * Mathf.Deg2Rad && bb.SonarDistance < p.sonarMaxRange)
            {
                // The sonar sits a little behind the camera; its range is to the object's near face.
                // It is more precise, but only if the echo is from this object, so it must agree with
                // an independent range: the ground plane, else the box size. With neither it is not
                // used: a monitor's panel is held up above the beam, which passed under it to the plant
                // behind, and the monitor was remembered 43 cm off. Flat objects are under the beam.
                float sonar = bb.SonarDistance + r.sonarForward - camForward;
                float check = ground ? range : boxRange;
                if ((ground || sized) && Mathf.Abs(sonar - check) <= p.sonarAgreement * check)
                {
                    range = sonar;
                    how = "sonar";
                }
            }
            if (how == null)
            {
                if (!sized) return false;
                range = boxRange;
                how = "box size";
            }
            var pose = bb.DetectionsPose ?? bb.Pose;   // where the robot was when the frame was taken
            var right = new Vector2(pose.Forward.y, -pose.Forward.x);
            Vector2 cam = pose.Position + pose.Forward * camForward + right * camSide;
            float h = pose.Heading + bearing;
            position = cam + new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * Mathf.Max(0f, range);
            return true;
        }

        /// <summary>
        /// Where the camera is (body frame: forward, right, height, m) and how it points (pitch deg, pan rad) for a neck
        /// pose (pan, tilt deg). The config's camera numbers are at pan = tilt = 0; a fixed camera (D2) ignores the neck.
        /// </summary>
        public static void CameraPose(RobotConfig r, Vector2 neckDeg, out float forward, out float side, out float height,
                                      out float pitchDeg, out float panRad)
        {
            forward = r.cameraForward;
            side = 0f;
            height = r.cameraHeight;
            pitchDeg = r.cameraPitchUpDeg;
            panRad = 0f;
            if (r.neckTiltPivotHeight <= 0f) return;
            // Tilt swings the lens about the tilt pivot (+ = up), then pan swings that about the pan axis (+ = right).
            float t = neckDeg.y * Mathf.Deg2Rad, ct = Mathf.Cos(t), st = Mathf.Sin(t);
            float f0 = r.cameraForward - r.neckTiltPivotForward, u0 = r.cameraHeight - r.neckTiltPivotHeight;
            float f = r.neckTiltPivotForward + f0 * ct - u0 * st - r.neckPanAxisForward;
            height = r.neckTiltPivotHeight + f0 * st + u0 * ct;
            panRad = neckDeg.x * Mathf.Deg2Rad;
            forward = r.neckPanAxisForward + f * Mathf.Cos(panRad);
            side = f * Mathf.Sin(panRad);
            pitchDeg = r.cameraPitchUpDeg + neckDeg.y;
        }

        /// <summary>Range from the box's size and the class's typical size; false if unknown or cut off.</summary>
        static bool BoxSizeRange(Detection d, PerceptionConfig.ClassSize size, PerceptionConfig p, float tanV, float tanH, out float range)
        {
            range = 0f;
            float m = p.borderMargin;
            if (size.label == null) return false;
            bool clipped = d.Box.xMin < m || d.Box.xMax > 1f - m || d.Box.yMin < m || d.Box.yMax > 1f - m;
            if (clipped) return false;          // a cut-off box says nothing about distance
            range = size.height >= p.flatObjectHeight
                ? size.height / (2f * tanV * Mathf.Max(d.Box.height, 1e-3f))
                : size.width / (2f * tanH * Mathf.Max(d.Box.width, 1e-3f));
            return true;
        }

        /// <summary>
        /// Fold one sighting into memory. The same place again is averaged in to smooth the
        /// estimate. Somewhere else, the object is only moved once <c>moveConfirmations</c>
        /// sightings over <c>moveConfirmTime</c> agree on the new place (data association with a
        /// gate, as trackers do): a single bad estimate used to drag the remembered object across
        /// the desk, and every plan after it went wrong.
        /// </summary>
        public void Observe(BlackBoard bb, string label, Vector2 position, float confidence)
        {
            var p = bb.Config.perception;
            var mem = bb.Memory;
            if (mem.TryRecall(label, out var old))
            {
                var prev = new Vector2(old.x, old.z);
                if (Vector2.Distance(prev, position) < p.mergeDistance)
                {
                    _moves.Remove(label);
                    position = Vector2.Lerp(prev, position, p.mergeWeight);
                }
                else
                {
                    var c = _moves.TryGetValue(label, out var seen) && Vector2.Distance(seen.at, position) < p.mergeDistance
                        ? (Vector2.Lerp(seen.at, position, 1f / (seen.count + 1)), seen.count + 1, seen.since)
                        : (position, 1, bb.Time);
                    if (c.Item2 < p.moveConfirmations || bb.Time - c.Item3 < p.moveConfirmTime) { _moves[label] = c; return; }
                    _moves.Remove(label);
                    position = c.Item1;
                }
            }
            mem.Remember(label, position, confidence);
        }
    }
}
