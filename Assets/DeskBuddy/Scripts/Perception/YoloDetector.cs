using System;
using System.Collections.Generic;
using DeskBuddy.Core;
using Unity.InferenceEngine;
using UnityEngine;

namespace DeskBuddy.Perception
{
    /// <summary>
    /// Real object detection: YOLOv8n on the robot camera image (RT_RobotCam) with Unity
    /// Inference Engine on GPUCompute, following Unity's RunYOLO sample (non-maximum suppression
    /// built into the graph). Results are read back asynchronously so the simulation never waits.
    /// The props are built from primitives, so YOLO may detect them poorly: that sim-to-real gap
    /// is measured in test T7, not hidden.
    /// </summary>
    public class YoloDetector : ConfiguredBehaviour, IObjectDetector
    {
        [Tooltip("yolov8n.onnx")] public ModelAsset model;
        [Tooltip("classes.txt (COCO labels, one per line).")] public TextAsset classes;
        [Tooltip("The robot camera's render texture.")] public RenderTexture source;
        [Tooltip("Inference backend (GPUCompute runs on Metal on a Mac).")] public BackendType backend = BackendType.GPUCompute;

        Worker _worker;
        string[] _labels;
        RenderTexture _input;
        bool _busy;
        string _status = "not loaded";

        /// <inheritdoc/>
        public string DetectorName => model != null && model.name.StartsWith("desk") ? "Desk YOLO11n" : "YOLOv8n";
        /// <inheritdoc/>
        public bool Available { get; private set; }
        /// <inheritdoc/>
        public int Frames { get; private set; }
        /// <summary>Load status.</summary>
        public string Status => _status;

        /// <summary>A model's class name → the label the robot uses (COCO's), so its own desk model and YOLOv8n are interchangeable.</summary>
        public static string RobotLabel(string name)
        {
            switch (name)
            {
                case "mug": return "cup";
                case "phone": return "cell phone";
                case "plant": return "potted plant";
                case "tv monitor": case "tvmonitor": return "tv";
                default: return name;
            }
        }

        /// <summary>Load the model. Returns false (Status says why) on failure.</summary>
        public bool Load()
        {
            if (Available) return true;
            try
            {
                if (model == null || classes == null || source == null) throw new Exception("model, classes or camera texture missing");
                _labels = classes.text.Split('\n');
                for (int i = 0; i < _labels.Length; i++)
                {
                    _labels[i] = _labels[i].Trim();
                    _labels[i] = RobotLabel(_labels[i]);
                }
                var p = Cfg.perception;
                var net = ModelLoader.Load(model);
                // Boxes come out as centre/size; NMS wants corners.
                var toCorners = new Tensor<float>(new TensorShape(4, 4), new float[]
                {
                    1, 0, 1, 0,
                    0, 1, 0, 1,
                    -0.5f, 0, 0.5f, 0,
                    0, -0.5f, 0, 0.5f
                });
                var graph = new FunctionalGraph();
                var inputs = graph.AddInputs(net);
                var output = Functional.Forward(net, inputs)[0];                 // (1, 4 + classes, 8400)
                var boxes = output[0, 0..4, ..].Transpose(0, 1);                 // (8400, 4) cx, cy, w, h
                var classScores = output[0, 4.., ..];                            // (classes, 8400)
                var scores = Functional.ReduceMax(classScores, 0);               // (8400)
                var classIds = Functional.ArgMax(classScores, 0);                // (8400)
                var corners = Functional.MatMul(boxes, Functional.Constant(toCorners));
                var keep = Functional.NMS(corners, scores, p.yoloIouThreshold, p.yoloScoreThreshold);
                _worker = new Worker(graph.Compile(
                    Functional.IndexSelect(boxes, 0, keep),
                    Functional.IndexSelect(classIds, 0, keep),
                    Functional.IndexSelect(scores, 0, keep)), backend);
                toCorners.Dispose();
                _input = new RenderTexture(p.yoloInputSize, p.yoloInputSize, 0);
                Available = true;
                _status = "ready";
            }
            catch (Exception e)
            {
                _status = "failed to load: " + e.Message;
                Debug.LogWarning("[DeskBuddy] YOLO " + _status);
                Available = false;
            }
            return Available;
        }

        /// <inheritdoc/>
        public async void Detect(Action<IReadOnlyList<Detection>> done)
        {
            if (!Available || _busy) return;           // still working on the last frame: skip this one
            _busy = true;
            var results = new List<Detection>();
            try
            {
                int size = Cfg.perception.yoloInputSize;
                // The 4:3 camera image is stretched to the square input; normalised coordinates
                // come out the same, so boxes map straight back onto the camera image.
                Graphics.Blit(source, _input);
                using var input = new Tensor<float>(new TensorShape(1, 3, size, size));
                TextureConverter.ToTensor(_input, input, default);
                _worker.Schedule(input);
                using var coords = await (_worker.PeekOutput("output_0") as Tensor<float>).ReadbackAndCloneAsync();
                using var ids = await (_worker.PeekOutput("output_1") as Tensor<int>).ReadbackAndCloneAsync();
                using var scores = await (_worker.PeekOutput("output_2") as Tensor<float>).ReadbackAndCloneAsync();
                int n = coords.shape[0];
                for (int i = 0; i < n; i++)
                {
                    float cx = coords[i, 0] / size, cy = coords[i, 1] / size;
                    float w = coords[i, 2] / size, h = coords[i, 3] / size;
                    int id = ids[i];
                    results.Add(new Detection
                    {
                        Label = id >= 0 && id < _labels.Length ? _labels[id] : "?",
                        Confidence = scores[i],
                        // Model y runs downwards from the top; ours runs up from the bottom.
                        Box = new Rect(cx - w / 2f, 1f - cy - h / 2f, w, h)
                    });
                }
                Frames++;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DeskBuddy] YOLO frame failed: " + e.Message);
            }
            finally
            {
                _busy = false;
            }
            done?.Invoke(results);
        }

        void OnDestroy()
        {
            _worker?.Dispose();
            if (_input != null) _input.Release();
        }
    }
}
