using UnityEngine;

namespace DeskBuddy.Training
{
    /// <summary>Synthetic detector data settings (spec 18.3). Serialized on <see cref="SyntheticDataCapture"/>.</summary>
    [System.Serializable]
    public class SyntheticSettings
    {
        [Tooltip("Output folder relative to the project root.")] public string outDir = "Brain/training/vision/datasets/desk_synth_v1";
        [Tooltip("Training images.")] public int trainCount = 1200;
        [Tooltip("Validation images.")] public int valCount = 200;
        [Tooltip("Image size (the robot camera stream).")] public Vector2Int size = new Vector2Int(640, 480);
        [Tooltip("Vertical FOV of the IMX708 head camera (deg).")] public float vFovDeg = 48.8f;
        [Tooltip("Smallest box side kept (px). A phone lying flat half a metre away is only ~20 px high: with 40 it stayed in " +
                 "the picture without a label, which teaches the detector to ignore phones.")] public int minBoxPx = 12;
        [Tooltip("Smallest visible fraction kept.")] public float minVisible = 0.30f;
        [Tooltip("Camera height above the desk (m): head camera range over neck tilt and track bounce.")] public Vector2 camHeight = new Vector2(0.10f, 0.16f);
        [Tooltip("Neck tilt range (deg, + = up).")] public Vector2 tiltDeg = new Vector2(-19f, 29f);
        [Tooltip("Share of pictures that look towards an object (the rest look anywhere).")] public float aimShare = 0.85f;
        [Tooltip("Distance to that object (m).")] public Vector2 aimDistance = new Vector2(0.18f, 0.75f);
        [Tooltip("Aim error (± deg), so objects aren't always in the middle.")] public float aimJitterDeg = 25f;
        [Tooltip("Highest neck tilt when looking at something on the desk (deg).")] public float aimMaxTiltDeg = 6f;
        [Tooltip("Distractor primitives per image.")] public Vector2Int distractors = new Vector2Int(0, 6);
        [Tooltip("Gaussian blur radius range (px).")] public Vector2 blurPx = new Vector2(0f, 2f);
        [Tooltip("Exposure gain range.")] public Vector2 exposure = new Vector2(0.7f, 1.3f);
        [Tooltip("Pixel noise σ (0..1).")] public float noiseSigma = 0.02f;
        [Tooltip("Material colour jitter (HSV value ±).")] public float colourJitter = 0.15f;
        [Tooltip("Sun intensity range relative to the preset.")] public Vector2 sunFactor = new Vector2(0.2f, 1.4f);
        [Tooltip("Random seed.")] public int seed = 1701;
        [Tooltip("JPEG quality.")] public int jpegQuality = 92;

        /// <summary>Spec classes, in YOLO index order.</summary>
        public static readonly string[] Classes = { "mug", "phone", "keyboard", "mouse", "laptop", "book", "plant", "toy", "dock", "person_head" };

        /// <summary>DetectableObject label (COCO-style) → spec class, or null.</summary>
        public static string Map(string label)
        {
            switch (label)
            {
                case "cup": case "mug": return "mug";
                case "cell phone": case "phone": return "phone";
                case "keyboard": return "keyboard";
                case "mouse": return "mouse";
                case "laptop": return "laptop";
                case "book": return "book";
                case "potted plant": case "plant": return "plant";
                case "toy": return "toy";
                default: return null;
            }
        }
    }
}
