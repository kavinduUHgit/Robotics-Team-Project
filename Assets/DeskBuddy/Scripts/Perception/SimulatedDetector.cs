using System;
using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Perception
{
    /// <summary>
    /// Simulated object detector: a sensor model of a good camera detector. An object is detected
    /// if it is in the RobotCam frustum, within range and not too occluded; confidence falls with
    /// distance, off-centre angle and occlusion, plus noise; 5 % of visible objects are missed.
    /// Boxes come from projecting each object's renderer bounds into the camera.
    /// GROUND TRUTH IS ALLOWED HERE: this class *is* the sensor simulator (like the sonar's
    /// raycasts). Its output is only labels, confidences and image boxes, the same as YOLO's.
    /// </summary>
    public class SimulatedDetector : ConfiguredBehaviour, IObjectDetector
    {
        [Tooltip("The robot's camera.")] public Camera robotCamera;

        readonly List<Detection> _results = new List<Detection>();
        readonly Vector3[] _corners = new Vector3[8];
        System.Random _rng;

        /// <inheritdoc/>
        public string DetectorName => "Simulated";
        /// <inheritdoc/>
        public bool Available => robotCamera != null;
        /// <inheritdoc/>
        public int Frames { get; private set; }

        void Awake() => _rng = SimRandom.CreateStream("detector");

        /// <inheritdoc/>
        public void Detect(Action<IReadOnlyList<Detection>> done)
        {
            _results.Clear();
            if (robotCamera != null)
                foreach (var obj in DetectableObject.All) TryDetect(obj);
            Frames++;
            done?.Invoke(_results.ToArray());
        }

        void TryDetect(DetectableObject obj)
        {
            var p = Cfg.perception;
            var cam = robotCamera;
            var b = obj.Bounds;
            Vector3 camPos = cam.transform.position;
            float distance = Vector3.Distance(camPos, b.ClosestPoint(camPos));
            if (distance > p.maxRange) return;

            if (!Project(b, out Rect box)) return;

            float occlusion = Occlusion(obj, b, camPos);
            if (occlusion > p.maxOcclusion) return;
            if (_rng.NextDouble() < p.falseNegativeRate) return;

            float offCentre = Mathf.Abs(box.center.x - 0.5f) * 2f;
            float conf = p.baseConfidence - p.confidencePerMetre * distance - p.edgePenalty * offCentre;
            conf *= 1f - occlusion;
            conf += Gaussian() * p.confidenceNoise;
            conf = Mathf.Clamp01(conf);
            if (conf <= 0.05f) return;
            _results.Add(new Detection { Label = obj.label, Confidence = conf, Box = box });
        }

        // Project the bounds' corners into the camera; false if nothing is in front of it.
        bool Project(Bounds b, out Rect box)
        {
            Vector3 c = b.center, e = b.extents;
            int k = 0;
            for (int i = 0; i < 8; i++)
                _corners[k++] = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            bool any = false;
            foreach (var corner in _corners)
            {
                var v = robotCamera.WorldToViewportPoint(corner);
                if (v.z <= robotCamera.nearClipPlane) continue;
                any = true;
                xMin = Mathf.Min(xMin, v.x); xMax = Mathf.Max(xMax, v.x);
                yMin = Mathf.Min(yMin, v.y); yMax = Mathf.Max(yMax, v.y);
            }
            box = default;
            if (!any) return false;
            xMin = Mathf.Clamp01(xMin); xMax = Mathf.Clamp01(xMax);
            yMin = Mathf.Clamp01(yMin); yMax = Mathf.Clamp01(yMax);
            if (xMax - xMin < 0.005f || yMax - yMin < 0.005f) return false;   // outside the frame
            box = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        // Fraction of sight lines (centre and points around it) blocked by something else.
        float Occlusion(DetectableObject obj, Bounds b, Vector3 camPos)
        {
            int rays = Mathf.Max(1, Cfg.perception.occlusionRays);
            int blocked = 0;
            for (int i = 0; i < rays; i++)
            {
                Vector3 target = b.center;
                if (i > 0)
                {
                    float a = (i - 1) * Mathf.PI * 2f / (rays - 1);
                    target += new Vector3(Mathf.Cos(a) * b.extents.x * 0.6f, b.extents.y * 0.5f, Mathf.Sin(a) * b.extents.z * 0.6f);
                }
                Vector3 d = target - camPos;
                float len = d.magnitude;
                if (Physics.Raycast(camPos, d / len, out var hit, len, PhysicsLayers.SensorMask, QueryTriggerInteraction.Ignore)
                    && !obj.Owns(hit.collider) && hit.distance < len - 0.01f)
                    blocked++;
            }
            return blocked / (float)rays;
        }

        float Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }
    }
}
