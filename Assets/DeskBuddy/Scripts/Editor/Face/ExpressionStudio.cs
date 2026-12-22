using System.IO;
using System.Linq;
using DeskBuddy.Choreography;
using DeskBuddy.Face;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Window ▸ DeskBuddy ▸ Expression Studio (spec 9.6): plays emotions and clips in Edit mode on a 4× preview of the
    /// 128×64 face, scrubs clips, edits the emotion assets (Data/Emotions) and exports 4 s of frames as PNGs plus a
    /// contact sheet to docs/expressions/. Also builds the 14-emotion screenshot grid.
    /// </summary>
    public class ExpressionStudio : EditorWindow
    {
        const int Scale = 4;
        FaceEngine _engine;
        Texture2D _tex;
        double _t0;
        bool _playing = true, _scrubbing;
        float _scrub;
        string _clip = "";
        Vector2 _scroll;
        EmotionDef _selected;
        Editor _inspector;

        [MenuItem("Window/DeskBuddy/Expression Studio")]
        static void Open() => GetWindow<ExpressionStudio>("Expression Studio");

        void OnEnable()
        {
            _engine = NewEngine();
            _tex = new Texture2D(128, 64, TextureFormat.R8, false) { filterMode = FilterMode.Point };
            _t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        void OnDisable() => EditorApplication.update -= Tick;

        static FaceEngine NewEngine() => new FaceEngine(EmotionAssets.LoadAll(), new System.Random(7));

        float Now => (float)(EditorApplication.timeSinceStartup - _t0);

        void Tick()
        {
            if (!_playing || _scrubbing) return;
            _engine.Tick(Now);
            Upload(_engine.Canvas, _tex);
            Repaint();
        }

        static void Upload(FaceCanvas c, Texture2D tex)
        {
            var raw = tex.GetPixelData<byte>(0);
            for (int y = 0; y < c.Height; y++)
                Unity.Collections.NativeArray<byte>.Copy(c.Pixels, y * c.Width, raw, (c.Height - 1 - y) * c.Width, c.Width);
            tex.Apply(false);
        }

        void OnGUI()
        {
            var r = GUILayoutUtility.GetRect(128 * Scale, 64 * Scale, GUILayout.ExpandWidth(false));
            EditorGUI.DrawRect(r, Color.black);
            GUI.DrawTexture(r, _tex, ScaleMode.StretchToFill, false);
            EditorGUILayout.LabelField($"Emotion: {_engine.EmotionName}   Mode: {_engine.Mode}   Clip: {_engine.Clips.Current?.name ?? "-"}");
            using (new EditorGUILayout.HorizontalScope())
            {
                _playing = GUILayout.Toggle(_playing, "Play", "Button", GUILayout.Width(60));
                if (GUILayout.Button("Reset", GUILayout.Width(60))) { _engine = NewEngine(); _t0 = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("Export 4 s PNG", GUILayout.Width(120))) Export(_clip != "" ? _clip : _engine.EmotionName, _clip != "");
                if (GUILayout.Button("Emotion grid", GUILayout.Width(100))) EmotionGrid();
                if (GUILayout.Button("Build assets", GUILayout.Width(100))) EmotionAssets.BuildMissing();
            }
            if (_clip != "")
            {
                EditorGUI.BeginChangeCheck();
                _scrub = EditorGUILayout.Slider("Scrub " + _clip, _scrub, 0f, ExpressionClip.MaxDuration);
                if (EditorGUI.EndChangeCheck()) Scrub(_clip, _scrub);
                _scrubbing = Event.current.type == EventType.MouseDrag;
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Emotions", EditorStyles.boldLabel);
            Grid(_engine.Emotions.Keys.ToArray(), n => { _clip = ""; _engine.SetEmotion(n); _selected = EmotionAssets.Find(n); });
            EditorGUILayout.LabelField("Clips", EditorStyles.boldLabel);
            Grid(_engine.ClipLibraryMap.Keys.ToArray(), n => { _clip = n; _scrub = 0f; _engine.PlayClip(n); });
            EditorGUILayout.LabelField("Modes", EditorStyles.boldLabel);
            Grid(System.Enum.GetNames(typeof(FaceMode)), n =>
            {
                FaceController.TryParseMode(n, out var m);
                _engine.SetMode(m, m == FaceMode.Qr ? "PERCEPTBOT D3" : m == FaceMode.Timer ? "90/120" : m == FaceMode.Text ? "HELLO THERE\nI AM PERCY" : m == FaceMode.IconCaption ? "battery_2|LOW BATTERY, GOING HOME" : m == FaceMode.Alert ? "alarm|07:30|WAKE UP" : "");
            });
            if (_selected != null)
            {
                EditorGUILayout.LabelField("Edit " + _selected.emotionName, EditorStyles.boldLabel);
                Editor.CreateCachedEditor(_selected, null, ref _inspector);
                EditorGUI.BeginChangeCheck();
                _inspector.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) { _engine = NewEngine(); _engine.SetEmotion(_selected.emotionName); }
                if (GUILayout.Button("Save")) AssetDatabase.SaveAssets();
            }
            EditorGUILayout.EndScrollView();
        }

        static void Grid(string[] names, System.Action<string> click)
        {
            const int perRow = 5;
            for (int i = 0; i < names.Length; i += perRow)
                using (new EditorGUILayout.HorizontalScope())
                    for (int j = i; j < Mathf.Min(names.Length, i + perRow); j++)
                        if (GUILayout.Button(names[j], GUILayout.Width(118))) click(names[j]);
        }

        void Scrub(string clip, float t)
        {
            _engine = NewEngine();
            _engine.Tick(0f);
            _engine.PlayClip(clip);
            for (float s = 0f; s <= t; s += 1f / 30f) _engine.Tick(s);
            Upload(_engine.Canvas, _tex);
            Repaint();
        }

        /// <summary>Render 4 s (10 fps) of an emotion or clip to docs/expressions/&lt;name&gt;/ plus a contact sheet.</summary>
        public static string Export(string name, bool isClip)
        {
            var e = NewEngine();
            e.Tick(0f);
            if (isClip) e.PlayClip(name); else e.SetEmotion(name);
            string dir = Path.Combine(Application.dataPath, "..", "docs", "expressions", name);
            Directory.CreateDirectory(dir);
            var tex = new Texture2D(128, 64, TextureFormat.R8, false);
            var sheet = new Texture2D(128 * 5, 64 * 8, TextureFormat.RGB24, false);
            int f = 0;
            for (float t = 0f; t < 4f; t += 0.1f, f++)
            {
                e.Tick(t);
                Upload(e.Canvas, tex);
                File.WriteAllBytes(Path.Combine(dir, $"frame_{f:000}.png"), tex.EncodeToPNG());
                Blit(e.Canvas, sheet, (f % 5) * 128, (7 - f / 5) * 64);
            }
            sheet.Apply();
            string path = Path.Combine(dir, "sheet.png");
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return path;
        }

        /// <summary>The 14 core emotions (plus the 4 extra) in a grid: docs/screenshots/p05_emotions_grid.png.</summary>
        public static string EmotionGrid()
        {
            var names = EmotionLibrary.Names;
            int cols = 6, rows = (names.Length + cols - 1) / cols, cw = 128 + 4, ch = 64 + 14;
            var sheet = new Texture2D(cols * cw, rows * ch, TextureFormat.RGB24, false);
            var px = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(30, 30, 30, 255);
            sheet.SetPixels32(px);
            for (int i = 0; i < names.Length; i++)
            {
                var e = NewEngine();
                e.Tick(0f);
                e.SetEmotion(names[i]);
                e.Tick(1f);
                var label = new FaceCanvas(128, 10);
                label.Text(names[i], 2, 1);
                int x = (i % cols) * cw + 2, y = sheet.height - ((i / cols) + 1) * ch;
                Blit(e.Canvas, sheet, x, y + 12);
                Blit(label, sheet, x, y + 1);
            }
            sheet.Apply();
            string path = Path.Combine(Application.dataPath, "..", "docs", "screenshots", "p05_emotions_grid.png");
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            return path;
        }

        static void Blit(FaceCanvas c, Texture2D dst, int x0, int y0)
        {
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                {
                    byte v = c.Pixels[y * c.Width + x];
                    // OLED look: cyan-white on black.
                    dst.SetPixel(x0 + x, y0 + c.Height - 1 - y, new Color32((byte)(v * 0.75f), v, v, 255));
                }
        }
    }
}
