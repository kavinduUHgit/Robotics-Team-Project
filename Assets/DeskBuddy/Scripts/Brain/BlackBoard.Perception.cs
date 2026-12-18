using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>BlackBoard, perception part: the latest detector output.</summary>
    public partial class BlackBoard
    {
        /// <summary>Latest detections from the robot camera (labels, confidences, image boxes only).</summary>
        public IReadOnlyList<Detection> Detections = new Detection[0];

        /// <summary>Time of the latest detections (s).</summary>
        public float DetectionsTime = float.NegativeInfinity;

        /// <summary>
        /// The robot's pose when the camera frame behind <see cref="Detections"/> was taken (null: not
        /// known, use the current pose). Detections arrive a few times a second and the robot keeps
        /// turning meanwhile; placing a detection with the pose of now put a plant 28 cm off and sent
        /// the robot the wrong way.
        /// </summary>
        public Pose2D? DetectionsPose;

        /// <summary>
        /// The neck's own commanded (pan, tilt) in degrees when that frame was taken: the camera rides on the neck (D3),
        /// so a box's bearing and its angle below the horizon depend on where the head was pointing.
        /// </summary>
        public Vector2 DetectionsNeck;

        /// <summary>The neck firmware's current commanded (pan, tilt) in degrees; null on robots without a neck (D2).</summary>
        public System.Func<Vector2> NeckAngles;

        /// <summary>Best current detection of a class (confidence ≥ minimum), if any.</summary>
        public bool TrySee(string label, float minConfidence, out Detection best)
        {
            best = default;
            bool found = false;
            foreach (var d in Detections)
                if (d.Label == label && d.Confidence >= minConfidence && (!found || d.Confidence > best.Confidence))
                { best = d; found = true; }
            return found;
        }
    }
}
