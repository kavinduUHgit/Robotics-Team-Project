using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// One object detection in a camera frame: class label, confidence, and bounding box in
    /// normalised image coordinates (0..1, origin bottom-left). This is all the brain gets.
    /// </summary>
    public struct Detection
    {
        /// <summary>COCO class label ("cup", "cell phone"...).</summary>
        public string Label;
        /// <summary>Confidence 0..1.</summary>
        public float Confidence;
        /// <summary>Bounding box, normalised image coordinates (origin bottom-left).</summary>
        public Rect Box;

        /// <inheritdoc/>
        public override string ToString() => $"{Label} ({Confidence:0.00})";
    }
}
