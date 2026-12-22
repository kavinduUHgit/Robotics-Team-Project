using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using DeskBuddy.UI;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const string YoloFolder = "Assets/DeskBuddy/Models/ML/YOLO/";
        const string RobotCamTexturePath = "Assets/DeskBuddy/RenderTextures/RT_RobotCam.renderTexture";

        // Prop (path under Environment/Props) → COCO class label.
        static readonly (string path, string label)[] DetectableProps =
        {
            ("CoffeeMug", "cup"), ("Phone", "cell phone"), ("Keyboard", "keyboard"), ("MouseAndPad/Mouse", "mouse"),
            ("Laptop", "laptop"), ("BookStack", "book"), ("Notebook", "book"), ("Plant", "potted plant"), ("Monitor", "tv"),
        };

        /// <summary>Detectable props, both detectors, the perception system, the camera panel and overlays.</summary>
        static void InstallPerception(DeskBuddyConfig cfg, GameObject systems, GameObject app, GameObject robot)
        {
            var props = GameObject.Find("Environment/Props");
            if (props != null)
                foreach (var (path, label) in DetectableProps)
                {
                    var t = props.transform.Find(path);
                    if (t == null) { Debug.LogWarning($"[DeskBuddy] prop not found: {path}"); continue; }
                    Ensure<DetectableObject>(t.gameObject).label = label;
                }

            var cam = robot != null ? robot.GetComponentInChildren<Camera>(true) : null;
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RobotCamTexturePath);
            var sim = Ensure<SimulatedDetector>(app);
            sim.config = cfg;
            sim.robotCamera = cam;
            var yolo = Ensure<YoloDetector>(app);
            yolo.config = cfg;
            // The detector trained on this desk (make train-vision) when there is one, else the stock COCO model.
            var desk = AssetDatabase.LoadAssetAtPath<ModelAsset>(YoloFolder + "desk_yolo11n.onnx");
            yolo.model = desk != null ? desk : AssetDatabase.LoadAssetAtPath<ModelAsset>(YoloFolder + "yolov8n.onnx");
            yolo.classes = AssetDatabase.LoadAssetAtPath<TextAsset>(YoloFolder + (desk != null ? "desk_classes.txt" : "classes.txt"));
            yolo.source = rt;
            var perception = Ensure<PerceptionSystem>(app);
            perception.config = cfg;
            perception.brain = app.GetComponent<RobotBrain>();
            perception.simulated = sim;
            perception.yolo = yolo;
            perception.keyboard = app.GetComponent<KeyboardCommandSource>();

            // HUD right column: robot camera with detections, minimap underneath.
            var hud = EnsureChild(systems, "HUD");
            var size = cfg.hud.robotCamSize;
            var camPanel = Place(EnsureChild(hud, "RobotCam"), new Vector2(1f, 1f), new Vector2(-16f, -16f), size);
            var raw = Ensure<RawImage>(camPanel);
            raw.texture = rt;
            raw.raycastTarget = false;
            var overlay = Ensure<DetectionOverlay>(camPanel);
            overlay.config = cfg;
            overlay.perception = perception;
            overlay.target = raw;
            var minimap = hud.transform.Find("Minimap");
            if (minimap != null) ((RectTransform)minimap).anchoredPosition = new Vector2(-16f, -16f - size.y - 8f);

            // Same boxes on the full-screen robot camera view (key 4).
            var switcher = Object.FindFirstObjectByType<CameraSwitcher>();
            if (switcher != null)
            {
                var full = Ensure<DetectionOverlay>(switcher.gameObject);
                full.config = cfg;
                full.perception = perception;
                full.switcher = switcher;
            }
        }
    }
}
