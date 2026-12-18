using System;
using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Perception
{
    /// <summary>
    /// Companion-app vision: runs the selected object detector on the robot camera at
    /// SimConfig.detectorHz, hands the detections to the brain (which turns them into remembered
    /// positions), and keeps them for the HUD overlay. T switches Simulated ↔ YOLO.
    /// </summary>
    public class PerceptionSystem : ConfiguredBehaviour
    {
        [Tooltip("The brain that receives detections.")] public RobotBrain brain;
        [Tooltip("Sensor-model detector (default for behaviours).")] public SimulatedDetector simulated;
        [Tooltip("Real YOLO detector on the camera image.")] public YoloDetector yolo;
        [Tooltip("Hotkeys, to register T.")] public KeyboardCommandSource keyboard;
        [Tooltip("Start with YOLO instead of the simulated detector.")] public bool startWithYolo;

        readonly ObjectMemory _objectMemory = new ObjectMemory();
        float _next;
        bool _useYolo;

        /// <summary>The detector in use.</summary>
        public IObjectDetector Current => _useYolo && yolo != null && yolo.Available ? yolo : (IObjectDetector)simulated;

        /// <summary>Latest detections (for the overlay).</summary>
        public IReadOnlyList<Detection> Latest { get; private set; } = new Detection[0];

        [Tooltip("Bind T to the detector toggle (D2). Off on D3, where T is 'avatar speaking'.")]
        public bool bindToggleKey = true;

        /// <summary>Detections counted per detector name (for test T7: detections / frames).</summary>
        public readonly Dictionary<string, int> DetectionCounts = new Dictionary<string, int>();

        /// <summary>Raised for each processed frame.</summary>
        public event Action<IReadOnlyList<Detection>> Detected;

        void Start()
        {
            if (yolo != null) yolo.Load();
            _useYolo = startWithYolo;
            if (keyboard != null && bindToggleKey) keyboard.Bind(Key.T, "switch detector (simulated / YOLO)", Toggle);
            if (brain != null && brain.Ready) brain.DescribeView = Describe;
            EventBus.Publish(RobotEventType.System, "DETECTOR",
                $"Object detector: {Current.DetectorName}" + (yolo != null && !yolo.Available ? $" (YOLO {yolo.Status})" : ""));
        }

        /// <summary>Switch between the simulated detector and YOLO.</summary>
        public void Toggle() => Use(!_useYolo);

        /// <summary>Select YOLO (true) or the simulated detector (false).</summary>
        public void Use(bool useYolo)
        {
            if (useYolo && (yolo == null || !yolo.Available))
            {
                Toasts.Show("YOLO isn't available" + (yolo != null ? ": " + yolo.Status : ""), ToastKind.Refused);
                return;
            }
            _useYolo = useYolo;
            Latest = new Detection[0];
            EventBus.Publish(RobotEventType.System, "DETECTOR", $"Object detector: {Current.DetectorName}");
            Toasts.Show($"Detector: {Current.DetectorName}");
        }

        void Update()
        {
            if (brain == null || !brain.Ready || Current == null) return;
            if (SimClock.Now < _next) return;
            _next = SimClock.Now + 1f / Cfg.sim.detectorHz;
            var detector = Current;
            var takenAt = brain.BlackBoard.Pose;   // the robot's own pose estimate as the frame is taken
            var neckAt = brain.BlackBoard.NeckAngles?.Invoke() ?? Vector2.zero;   // and where the head pointed
            detector.Detect(d => OnDetections(detector, d, takenAt, neckAt));
        }

        void OnDetections(IObjectDetector detector, IReadOnlyList<Detection> detections, Pose2D takenAt, Vector2 neckAt)
        {
            if (detector != Current) return;   // switched while it was thinking
            Latest = detections;
            DetectionCounts.TryGetValue(detector.DetectorName, out int n);
            DetectionCounts[detector.DetectorName] = n + detections.Count;
            var bb = brain.BlackBoard;
            bb.Detections = detections;
            bb.DetectionsTime = SimClock.Now;
            bb.DetectionsPose = takenAt;
            bb.DetectionsNeck = neckAt;
            _objectMemory.Update(bb, detections);
            Detected?.Invoke(detections);
        }

        /// <summary>"What do you see?"</summary>
        public string Describe()
        {
            var shown = Latest.Where(d => d.Confidence >= Cfg.perception.memoryMinConfidence)
                              .OrderByDescending(d => d.Confidence).ToList();
            if (shown.Count == 0) return $"I can't see anything I recognise ({Current.DetectorName})";
            return $"I see: {string.Join(", ", shown.Select(d => $"{d.Label} ({d.Confidence:0.00})"))} ({Current.DetectorName})";
        }
    }
}
