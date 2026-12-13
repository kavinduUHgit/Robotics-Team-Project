using System.Collections.Generic;
using DeskBuddy.Core;

namespace DeskBuddy.Brain
{
    /// <summary>BlackBoard, perception part: the latest detector output.</summary>
    public partial class BlackBoard
    {
        /// <summary>Latest detections from the robot camera (labels, confidences, image boxes only).</summary>
        public IReadOnlyList<Detection> Detections = new Detection[0];

        /// <summary>Time of the latest detections (s).</summary>
        public float DetectionsTime = float.NegativeInfinity;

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
