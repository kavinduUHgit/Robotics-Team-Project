using System.Collections.Generic;

namespace DeskBuddy.Core
{
    /// <summary>
    /// An object detector looking through the robot camera. Implementations: the simulated
    /// detector (sensor model) and YOLO (real inference on the camera image).
    /// </summary>
    public interface IObjectDetector
    {
        /// <summary>Name for the HUD.</summary>
        string DetectorName { get; }

        /// <summary>True if it can run (YOLO needs its model).</summary>
        bool Available { get; }

        /// <summary>Frames processed so far.</summary>
        int Frames { get; }

        /// <summary>
        /// Start processing the current camera frame. <paramref name="done"/> receives the
        /// detections (possibly a frame or two later, for GPU inference).
        /// </summary>
        void Detect(System.Action<IReadOnlyList<Detection>> done);
    }
}
