using System;
using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Object detection, object memory and "find" values.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Perception", fileName = "PerceptionConfig")]
    public class PerceptionConfig : ScriptableObject
    {
        /// <summary>Typical size of a class, for the box-size range estimate.</summary>
        [Serializable]
        public struct ClassSize
        {
            /// <summary>COCO label.</summary>
            public string label;
            /// <summary>Typical height (m).</summary>
            public float height;
            /// <summary>Typical width (m).</summary>
            public float width;
        }

        [Header("Simulated detector (sensor model)")]
        [Tooltip("Objects further than this are not detected (m).")] public float maxRange = 1.0f;
        [Tooltip("Chance of missing a visible object each frame.")] [Range(0f, 1f)] public float falseNegativeRate = 0.05f;
        [Tooltip("Confidence noise (1 sigma).")] public float confidenceNoise = 0.05f;
        [Tooltip("Confidence at point-blank range, centred and unoccluded.")] public float baseConfidence = 0.95f;
        [Tooltip("Confidence lost per metre of distance.")] public float confidencePerMetre = 0.35f;
        [Tooltip("Confidence lost at the edge of the image (fraction).")] public float edgePenalty = 0.2f;
        [Tooltip("Rays used to estimate occlusion.")] public int occlusionRays = 5;
        [Tooltip("More occluded than this: not detected.")] [Range(0f, 1f)] public float maxOcclusion = 0.75f;

        [Header("YOLO")]
        [Tooltip("Square input size of the model (px).")] public int yoloInputSize = 640;
        [Tooltip("Score threshold for non-maximum suppression.")] [Range(0f, 1f)] public float yoloScoreThreshold = 0.25f;
        [Tooltip("IoU threshold for non-maximum suppression.")] [Range(0f, 1f)] public float yoloIouThreshold = 0.5f;

        [Header("Object memory")]
        [Tooltip("Ignore detections below this confidence.")] public float memoryMinConfidence = 0.4f;
        [Tooltip("Use the sonar range when the object is within this bearing of the centre (deg).")] public float sonarBearingWindow = 5f;
        [Tooltip("Ignore sonar ranges beyond this (m): the echo is probably something else.")] public float sonarMaxRange = 1.0f;
        [Tooltip("A new sighting closer than this to the stored one is averaged in (m).")] public float mergeDistance = 0.15f;
        [Tooltip("Weight of a new sighting when averaging.")] [Range(0f, 1f)] public float mergeWeight = 0.3f;
        [Tooltip("Boxes within this fraction of the image edge are cut off: no box-size range.")] public float borderMargin = 0.02f;
        [Tooltip("Typical object sizes for the box-size range heuristic.")]
        public ClassSize[] sizes =
        {
            new ClassSize { label = "cup", height = 0.095f, width = 0.08f },
            new ClassSize { label = "cell phone", height = 0.008f, width = 0.145f },
            new ClassSize { label = "keyboard", height = 0.025f, width = 0.44f },
            new ClassSize { label = "mouse", height = 0.037f, width = 0.07f },
            new ClassSize { label = "laptop", height = 0.02f, width = 0.31f },
            new ClassSize { label = "book", height = 0.03f, width = 0.24f },
            new ClassSize { label = "potted plant", height = 0.2f, width = 0.12f },
            new ClassSize { label = "tv", height = 0.35f, width = 0.55f },
        };
        [Tooltip("Objects shorter than this use the width for the range estimate (m).")] public float flatObjectHeight = 0.05f;
        [Tooltip("Ground-plane range needs the box bottom at least this far below the horizon (deg).")] public float minGroundAngle = 2f;
        [Tooltip("Don't update object memory while turning faster than this (rad/s).")] public float memoryMaxTurnRate = 0.6f;
        [Tooltip("Only remember sightings within this range (m).")] public float memoryMaxRange = 0.7f;
        [Tooltip("Sonar range is used for an object only if it agrees with the ground-plane range within this fraction.")] public float sonarAgreement = 0.3f;
        [Tooltip("Largest half-depth added to reach an object's centre from its near edge (m).")] public float maxHalfDepth = 0.08f;

        [Header("Find")]
        [Tooltip("A remembered position younger than this is trusted (s).")] public float recallMaxAge = 600f;
        [Tooltip("Stop this far from the object (m).")] public float findStopDistance = 0.08f;
        [Tooltip("Scan turn step (deg).")] public float scanStep = 45f;
        [Tooltip("Pause after each scan step, to let the detector look (s).")] public float scanPause = 0.8f;
        [Tooltip("Explore for at most this long before giving up (s).")] public float findExploreTime = 60f;
        [Tooltip("A detection must reach this confidence to count as found.")] public float findConfidence = 0.5f;
        [Tooltip("Re-aim the approach if a new sighting moves the object by more than this (m).")] public float retargetDistance = 0.04f;
        [Tooltip("At most one re-aim per this many seconds.")] public float retargetInterval = 1f;
        [Tooltip("A box cut off at the bottom within this distance of the image centre (fraction) means the object is right in front.")] public float rightInFrontHalfWidth = 0.2f;
        [Tooltip("Wiggle angle (deg).")] public float wiggleAngle = 15f;
        [Tooltip("Wiggle repeats.")] public int wiggleCount = 3;
        [Tooltip("Heading that faces the user (deg; the user sits at the front, -Z).")] public float faceUserHeading = 180f;

        /// <summary>Typical size of a class, or false if unknown.</summary>
        public bool TryGetSize(string label, out ClassSize size)
        {
            foreach (var s in sizes) if (s.label == label) { size = s; return true; }
            size = default;
            return false;
        }
    }
}
