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
            /// <summary>
            /// Typical size along the other horizontal axis (m); 0 = the same as the width. Lying on a desk
            /// an object can face any way, so its keep-out is certain only out to the shorter side.
            /// </summary>
            public float depth;
            /// <summary>
            /// Side of the base it stands on (m), for objects held up off the desk (a monitor); 0 = none.
            /// The panel is above the sonar beam and its flat base is under it, taller than the robot
            /// can climb: without this the robot drove up onto the base and stuck there.
            /// </summary>
            public float standSize;

            /// <summary>Shorter horizontal side (m).</summary>
            public float Short => depth > 0f ? Mathf.Min(width, depth) : width;

            /// <summary>Longer horizontal side (m).</summary>
            public float Long => depth > 0f ? Mathf.Max(width, depth) : width;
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
        [Tooltip("A remembered object is only moved after this many sightings agree on its new place. One sighting " +
                 "somewhere else is more often a bad estimate (the wrong echo, a look-alike) than a moved object: single " +
                 "sightings moved the monitor 43 cm and the robot planned straight through its stand.")]
        public int moveConfirmations = 3;
        [Tooltip("...spread over at least this long (s), so one bad view repeated frame after frame doesn't count.")]
        public float moveConfirmTime = 1f;
        [Tooltip("Keep-out added round a stand's square for the error in where the object was placed (m).")]
        public float standMargin = 0.04f;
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
            new ClassSize { label = "tv", height = 0.35f, width = 0.55f, standSize = 0.2f },
        };
        [Tooltip("Objects shorter than this use the width for the range estimate (m).")] public float flatObjectHeight = 0.05f;
        [Tooltip("Ground-plane range needs the box bottom at least this far below the horizon (deg).")] public float minGroundAngle = 2f;
        [Tooltip("Don't update object memory while turning faster than this (rad/s).")] public float memoryMaxTurnRate = 0.6f;
        [Tooltip("Only remember sightings within this range (m).")] public float memoryMaxRange = 0.7f;
        [Tooltip("Sonar range is used for an object only if it agrees with the ground-plane range within this fraction.")] public float sonarAgreement = 0.3f;
        [Tooltip("Largest half-depth added to reach an object's centre from its near edge (m).")] public float maxHalfDepth = 0.08f;

        [Header("Find")]
        [Tooltip("A remembered position younger than this is checked first (s). Things on a desk mostly stay put, so " +
                 "driving to where it was last seen is quicker than a full search even days later; if it isn't there, " +
                 "the robot scans from that spot. 7 days.")]
        public float recallMaxAge = 604800f;
        [Tooltip("Stop this far from the object (m).")] public float findStopDistance = 0.08f;
        [Tooltip("\"Go near the mug\": arrived when the robot's centre is this close to the object's (m).")] public float nearDistance = 0.2f;
        [Tooltip("If it can't get nearer, this close still counts as near (m).")] public float nearEnoughDistance = 0.28f;
        [Tooltip("Scan turn step (deg).")] public float scanStep = 45f;
        [Tooltip("Pause after each scan step, to let the detector look (s).")] public float scanPause = 0.8f;
        [Tooltip("Explore for at most this long before giving up (s).")] public float findExploreTime = 60f;
        [Tooltip("A whole 'find' gives up after this long (s), saying where it saw the object if it did.")] public float findTimeout = 120f;
        [Tooltip("Ways to try to reach a seen object (each from a different side) before saying it can't get there.")]
        public int findApproachAttempts = 3;
        [Tooltip("Each new attempt comes at the object this much further round (deg), alternating sides.")] public float findApproachTurnDeg = 60f;
        [Tooltip("A detection must reach this confidence to count as found.")] public float findConfidence = 0.5f;
        [Tooltip("Separate camera frames that must show it before the robot acts on it (one can be a false alarm).")] public int findConfirmFrames = 2;
        [Tooltip("...within this time (s).")] public float findConfirmWindow = 2.5f;
        [Tooltip("After a first glimpse it stands still this long for a second look (s; the real detector runs at about 2 Hz).")] public float findConfirmPause = 1.2f;
        [Tooltip("Re-aim the approach if a new sighting moves the object by more than this (m).")] public float retargetDistance = 0.04f;
        [Tooltip("At most one re-aim per this many seconds.")] public float retargetInterval = 1f;
        [Tooltip("A box cut off at the bottom within this distance of the image centre (fraction) means the object is right in front.")] public float rightInFrontHalfWidth = 0.2f;
        [Tooltip("Searching with a neck (D3): hold the head straight ahead and tilted this much (deg, - = down), so the image's " +
                 "bottom edge meets the desk near the robot (a box cut off there really is right in front) and attention can't " +
                 "swing the camera mid-search. 0 = leave the neck to attention.")]
        public float findNeckTiltDeg = 0f;
        [Tooltip("Greeting wiggle angle (deg).")] public float wiggleAngle = 15f;
        [Tooltip("Wiggle repeats: greeting swings, and twist pairs in the quick found-it wiggle.")] public int wiggleCount = 2;
        [Tooltip("Heading that faces the user (deg; the user sits at the front, -Z).")] public float faceUserHeading = 180f;

        /// <summary>Typical size of a class, or false if unknown.</summary>
        public bool TryGetSize(string label, out ClassSize size)
        {
            foreach (var s in sizes) if (s.label == label) { size = s; return true; }
            size = default;
            return false;
        }

        [Header("Dock marker detector (ArUco on the dock, through the robot camera)")]
        [Tooltip("Marker side length (m). The printed markers on the real dock are 50 mm, on three faces of a 60 mm cube.")]
        public float markerSize = 0.05f;
        [Tooltip("Marker detection rate (Hz).")] public float markerHz = 5f;
        [Tooltip("Smallest marker side in the image (px) that still decodes. About 1.4 m for 50 mm at 640×480.")]
        public float markerMinPixels = 14f;
        [Tooltip("Largest angle between the marker's face and the line of sight (deg) that still decodes.")]
        public float markerMaxViewAngle = 65f;
        [Tooltip("Frame edge margin (fraction of the image): the whole marker plus its white border must be in view.")]
        public float markerEdgeMargin = 0.02f;
        [Tooltip("Above this turn rate (rad/s) motion blur smears the marker and it doesn't decode.")]
        public float markerMaxTurnRate = 1.3f;
        [Tooltip("Chance a fully visible marker is still missed (glare, blur).")] public float markerMissRate = 0.05f;
        [Tooltip("Range noise of the pose solve: a + b × range (m, 1 σ).")] public Vector2 markerRangeNoise = new Vector2(0.002f, 0.01f);
        [Tooltip("Bearing noise (deg, 1 σ).")] public float markerBearingNoiseDeg = 0.4f;
        [Tooltip("D3 AprilTag: corner noise in pixels (1 σ). Adds the pose noise a 4-corner solve gets from it " +
                 "(range σ = r·σpx/px, bearing σ = σpx/2f, yaw σ = 2·r·σpx/(px·s)). 0 = off (D2).")]
        public float markerCornerNoisePx = 0f;
        [Tooltip("Marker yaw noise: a + b × range (deg, 1 σ).")] public Vector2 markerYawNoiseDeg = new Vector2(1f, 3f);
    }
}
