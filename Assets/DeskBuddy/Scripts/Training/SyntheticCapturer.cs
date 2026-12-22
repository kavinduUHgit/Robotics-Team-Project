using System.Collections.Generic;
using System.IO;
using DeskBuddy.Perception;
using DeskBuddy.Testing;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Training
{
    /// <summary>
    /// Synthetic detector data (spec 18.3). For each image: randomise the scene (props via RandomDesk, sun/lamp, prop
    /// colours, 0–6 distractors, camera pose = robot pose + neck pose), render the colour image (exposure, noise, blur),
    /// then an ID pass with flat colours to find each labelled object's visible pixels → YOLO boxes (≥ 40 px, ≥ 30 %
    /// visible against the object rendered alone).
    /// This is the synthetic-data labeller: it reads ground truth (transforms, renderers) by design (CLAUDE.md rule 1)
    /// and is never used by robot logic.
    /// </summary>
    public partial class SyntheticCapturer
    {
        class Target { public string Cls; public int ClassId; public Renderer[] Renderers; public Color Id; }

        readonly SyntheticSettings _s;
        readonly Camera _cam;
        readonly RandomDesk _desk;
        readonly Vector2 _deskMin, _deskMax;
        readonly float _deskY;
        readonly LightingPresets _lights;
        readonly List<Target> _targets = new List<Target>();
        readonly List<GameObject> _distractors = new List<GameObject>();
        readonly Dictionary<Renderer, Material[]> _saved = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Renderer, MaterialPropertyBlock> _blocks = new Dictionary<Renderer, MaterialPropertyBlock>();
        readonly System.Random _rng;
        RenderTexture _rt;
        Texture2D _read;
        Material _flat;
        float _sunBase = 1f;

        /// <summary>Images written so far.</summary>
        public int Written { get; private set; }
        /// <summary>Boxes written so far.</summary>
        public int Boxes { get; private set; }

        /// <summary>Set up on the open scene.</summary>
        public SyntheticCapturer(SyntheticSettings s, Vector2 deskMin, Vector2 deskMax, float deskTopY, LightingPresets lights)
        {
            _s = s;
            _rng = new System.Random(s.seed);
            _deskMin = deskMin; _deskMax = deskMax; _deskY = deskTopY;
            _lights = lights;
            var props = GameObject.Find("Environment/Props");
            _desk = props != null ? new RandomDesk(props.transform, deskMin, deskMax) : null;
            var go = new GameObject("_SyntheticCam") { hideFlags = HideFlags.HideAndDontSave };
            _cam = go.AddComponent<Camera>();
            _cam.fieldOfView = s.vFovDeg;
            _cam.nearClipPlane = 0.01f;
            _cam.farClipPlane = 20f;
            _cam.enabled = false;
            _rt = new RenderTexture(s.size.x, s.size.y, 24, RenderTextureFormat.ARGB32);
            _read = new Texture2D(s.size.x, s.size.y, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt;
            _flat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (_lights != null && _lights.sun != null) _sunBase = _lights.sun.intensity;
            CollectTargets();
        }

        void CollectTargets()
        {
            // Ground truth by design: the labeller knows which renderers belong to which object.
            // Found by search, not DetectableObject.All: that list fills up in OnEnable, so in edit mode it is empty and
            // every mug and keyboard went into the data set without a label.
            foreach (var d in Object.FindObjectsByType<DetectableObject>(FindObjectsSortMode.InstanceID))
            {
                string cls = SyntheticSettings.Map(d.label);
                if (cls != null) Add(cls, d.GetComponentsInChildren<Renderer>());
            }
            var dock = GameObject.Find("Environment/Dock");
            if (dock != null) Add("dock", dock.GetComponentsInChildren<Renderer>());
            var avatar = Object.FindFirstObjectByType<UserAvatar>();
            if (avatar != null && avatar.head != null) Add("person_head", avatar.head.GetComponentsInChildren<Renderer>());
        }

        void Add(string cls, Renderer[] rs)
        {
            if (rs.Length == 0) return;
            int id = System.Array.IndexOf(SyntheticSettings.Classes, cls);
            _targets.Add(new Target { Cls = cls, ClassId = id, Renderers = rs, Id = IdColour(_targets.Count).gamma });
        }

        /// <summary>
        /// The n-th ID colour (linear light): channels 0, ½ or 1 with the brightest at 1, so every ID has its own hue. Matched
        /// by hue, because ambient occlusion still darkens the flat pass where an object meets the desk: exact matching
        /// cut the bottom off boxes and dropped the keyboard altogether.
        /// </summary>
        static Color IdColour(int n)
        {
            for (int k = 1; k < 27; k++)
            {
                int r = k % 3, g = k / 3 % 3, b = k / 9;
                if (Mathf.Max(r, Mathf.Max(g, b)) == 2 && n-- == 0) return new Color(r / 2f, g / 2f, b / 2f);
            }
            throw new System.InvalidOperationException("more labelled objects than ID colours (19)");
        }

        /// <summary>Make one image + label file (split "train" or "val"). Returns the number of boxes.</summary>
        public int CaptureOne(string split, int index)
        {
            Randomise();
            string root = Path.Combine(ProjectRoot, _s.outDir);
            string img = Path.Combine(root, "images", split), lab = Path.Combine(root, "labels", split);
            Directory.CreateDirectory(img);
            Directory.CreateDirectory(lab);
            _cam.cullingMask = ~0;
            var colour = RenderColour();
            File.WriteAllBytes(Path.Combine(img, $"{index:00000}.jpg"), colour);
            var lines = Label();
            File.WriteAllText(Path.Combine(lab, $"{index:00000}.txt"), string.Join("\n", lines));
            Written++;
            Boxes += lines.Count;
            return lines.Count;
        }

        /// <summary>Write data.yaml next to the images.</summary>
        public void WriteDataYaml()
        {
            string root = Path.Combine(ProjectRoot, _s.outDir);
            Directory.CreateDirectory(root);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"# desk_synth_v1: {_s.trainCount} train / {_s.valCount} val, Unity domain-randomised (seed {_s.seed})");
            sb.AppendLine($"path: {root.Replace('\\', '/')}");
            sb.AppendLine("train: images/train");
            sb.AppendLine("val: images/val");
            sb.AppendLine("names:");
            for (int i = 0; i < SyntheticSettings.Classes.Length; i++) sb.AppendLine($"  {i}: {SyntheticSettings.Classes[i]}");
            File.WriteAllText(Path.Combine(root, "data.yaml"), sb.ToString());
        }

        /// <summary>Put the scene back and free resources.</summary>
        public void Dispose()
        {
            _desk?.Restore();
            foreach (var d in _distractors) if (d != null) Object.DestroyImmediate(d);
            _distractors.Clear();
            foreach (var kv in _blocks) if (kv.Key != null) kv.Key.SetPropertyBlock(null);
            if (_lights != null) { if (_lights.sun != null) _lights.sun.intensity = _sunBase; _lights.Apply(_lights.Current); }
            if (_cam != null) Object.DestroyImmediate(_cam.gameObject);
            if (_rt != null) { _rt.Release(); Object.DestroyImmediate(_rt); }
            if (_read != null) Object.DestroyImmediate(_read);
            if (_flat != null) Object.DestroyImmediate(_flat);
        }

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        float R(Vector2 v) => R(v.x, v.y);
    }
}
