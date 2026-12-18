using System;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Perception
{
    /// <summary>
    /// Sensor simulator for the dock's ArUco marker seen through the robot camera: what OpenCV's
    /// detectMarkers + solvePnP give on the real robot. A marker decodes only if:
    /// - all four corners (plus margin) are inside the frame: ArUco needs the whole square;
    /// - it is big enough in pixels (range limit) and not seen too side-on;
    /// - every corner has a clear line of sight (a prop in the way hides it);
    /// - the camera isn't turning fast (motion blur).
    /// The result carries range, bearing and marker-yaw noise that grow with distance, and a small
    /// random miss rate. Ground truth (the true camera and marker transforms) is used here only to
    /// simulate the measurement, as in every sensor simulator; the brain gets the noisy sighting.
    /// </summary>
    public class MarkerDetector : ConfiguredBehaviour
    {
        [Tooltip("The robot's camera.")] public Camera robotCamera;
        [Tooltip("The dock's marker quads, indexed by id (each visible face points along -forward).")] public Transform[] markers;
        [Tooltip("The brain that receives sightings.")] public RobotBrain brain;
        [Tooltip("D3: the neck firmware. Bearings are reported relative to the body using the robot's own pan command.")]
        public DeskBuddy.Firmware.NeckFirmware neck;

        readonly Vector3[] _corners = new Vector3[4];
        System.Random _rng;
        float _next, _lastYaw = float.NaN, _lastYawTime;

        /// <summary>Sightings so far (for the HUD and tests).</summary>
        public int Sightings { get; private set; }
        /// <summary>The last sighting, if any.</summary>
        public MarkerSighting? Last { get; private set; }
        /// <summary>Why the last frame had no sighting ("" if it had one): for the HUD.</summary>
        public string LastMiss { get; private set; } = "";

        void Awake() => _rng = SimRandom.CreateStream("marker");

        void Update()
        {
            if (robotCamera == null || markers == null || brain == null || !brain.Ready) return;
            if (SimClock.Now < _next) return;
            _next = SimClock.Now + 1f / Cfg.perception.markerHz;
            var s = Detect(out string miss);
            LastMiss = miss;
            if (!s.HasValue) return;
            Last = s;
            Sightings++;
            brain.BlackBoard.PendingMarker = s;
        }

        /// <summary>
        /// Simulate one camera frame: the clearest (largest in the image) marker that decodes, or
        /// null with the reason the nearest-to-decoding one failed.
        /// </summary>
        public MarkerSighting? Detect(out string miss)
        {
            if (_rng == null) _rng = SimRandom.CreateStream("marker");   // also usable outside Play (tests)
            // Ground truth (sensor simulation): the camera's real heading, for blur and bearing.
            var fwd = robotCamera.transform.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z);
            float turnRate = TurnRate(yaw);
            MarkerSighting? best = null;
            float bestPixels = 0f;
            miss = "no marker in view";
            for (int id = 0; id < markers.Length; id++)
            {
                if (markers[id] == null) continue;
                var s = DetectOne(markers[id], id, yaw, turnRate, out string why, out float pixels);
                if (s.HasValue && pixels > bestPixels) { best = s; bestPixels = pixels; }
                else if (!s.HasValue && why != "seen too side-on or from behind" && why != "not all of it in view") miss = why;
            }
            if (!best.HasValue) return null;
            if (_rng.NextDouble() < Cfg.perception.markerMissRate) { miss = "missed this frame"; return null; }
            miss = "";
            return best;
        }

        MarkerSighting? DetectOne(Transform marker, int id, float yaw, float turnRate, out string miss, out float pixels)
        {
            var p = Cfg.perception;
            var cam = robotCamera;
            pixels = 0f;
            // Ground truth (sensor simulation): the camera's real position and the marker's real corners.
            Vector3 camPos = cam.transform.position;
            Vector3 centre = marker.position, normal = -marker.forward;
            Vector3 right = marker.right * (p.markerSize * 0.5f), up = marker.up * (p.markerSize * 0.5f);
            _corners[0] = centre - right - up; _corners[1] = centre + right - up;
            _corners[2] = centre + right + up; _corners[3] = centre - right + up;

            if (Vector3.Angle(normal, camPos - centre) > p.markerMaxViewAngle) { miss = "seen too side-on or from behind"; return null; }

            float m = p.markerEdgeMargin, minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var c in _corners)
            {
                var v = cam.WorldToViewportPoint(c);
                if (v.z <= cam.nearClipPlane || v.x < m || v.x > 1f - m || v.y < m || v.y > 1f - m) { miss = "not all of it in view"; return null; }
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
            }
            pixels = Mathf.Min((maxX - minX) * cam.pixelWidth, (maxY - minY) * cam.pixelHeight);
            if (pixels < p.markerMinPixels) { miss = "too far: too few pixels"; return null; }

            foreach (var c in _corners)
            {
                Vector3 d = c - camPos;
                float len = d.magnitude;
                if (Physics.Raycast(camPos, d / len, len - 0.005f, PhysicsLayers.SensorMask, QueryTriggerInteraction.Ignore))
                { miss = "something is in the way"; return null; }
            }
            if (Mathf.Abs(turnRate) > p.markerMaxTurnRate) { miss = "motion blur (turning)"; return null; }

            // The measurement, in the desk plane, then noise as a small-marker pose solve has it.
            var flat = new Vector2(centre.x - camPos.x, centre.z - camPos.z);
            float range = flat.magnitude;
            float sight = Mathf.Atan2(flat.x, flat.y);
            float facing = Mathf.Atan2(normal.x, normal.z);
            float rangeSigma = p.markerRangeNoise.x + p.markerRangeNoise.y * range;
            float yawSigma = (p.markerYawNoiseDeg.x + p.markerYawNoiseDeg.y * range) * Mathf.Deg2Rad;
            float bearingSigma = p.markerBearingNoiseDeg * Mathf.Deg2Rad;
            if (p.markerCornerNoisePx > 0f)
            {
                // AprilTag: the corners are found to ~1.5 px; propagate that through the 4-corner pose solve.
                float f = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
                float px = Mathf.Max(1f, pixels), n = p.markerCornerNoisePx;
                rangeSigma = Mathf.Sqrt(rangeSigma * rangeSigma + Sq(range * n / px));
                bearingSigma = Mathf.Sqrt(bearingSigma * bearingSigma + Sq(n / (2f * f)));
                yawSigma = Mathf.Sqrt(yawSigma * yawSigma + Sq(2f * range * n / (px * p.markerSize)));
            }
            miss = "";
            return new MarkerSighting
            {
                Id = id,
                Range = range + Gaussian() * rangeSigma,
                // Camera bearing + the pan the robot commanded itself (known to it) = bearing from the body.
                Bearing = Pose2D.WrapAngle(sight - yaw + (neck != null ? neck.PanCommand * Mathf.Deg2Rad : 0f)) + Gaussian() * bearingSigma,
                RelativeYaw = Pose2D.WrapAngle(facing - sight - Mathf.PI) + Gaussian() * yawSigma,
                Time = SimClock.Now
            };
        }

        // Camera turn rate between frames (rad/s): sensor simulation of motion blur.
        float TurnRate(float yaw)
        {
            float now = SimClock.Now, rate = 0f;
            if (!float.IsNaN(_lastYaw) && now > _lastYawTime) rate = Pose2D.WrapAngle(yaw - _lastYaw) / (now - _lastYawTime);
            _lastYaw = yaw;
            _lastYawTime = now;
            return rate;
        }

        static float Sq(float x) => x * x;

        float Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }
    }
}
