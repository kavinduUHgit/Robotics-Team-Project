using System.Text;
using System.Text.RegularExpressions;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.World
{
    /// <summary>
    /// The picture on the desk monitor: a code editor someone is typing in, a terminal with the robot's real event log and a
    /// clock, drawn with UI Toolkit into a RenderTexture. Goes dark when <see cref="RoomEnvironment.MonitorOn"/> is off, and
    /// typing pauses while the user is away. A world prop: nothing in the robot reads it.
    /// </summary>
    public class MonitorDesktop : MonoBehaviour
    {
        [Tooltip("Screen quad; its material instance gets the picture as emission.")] public Renderer screen;
        [Tooltip("UI theme (fonts and base styles).")] public ThemeStyleSheet theme;
        [Tooltip("Source shown in the editor.")] public TextAsset source;
        [Tooltip("Keyboard lighting that ripples as keys are typed (optional).")] public RgbLighting rgb;
        [Tooltip("Light the screen throws on the desk (optional).")] public Light glow;
        [Tooltip("Picture size (px), same shape as the screen.")] public Vector2Int size = new Vector2Int(1600, 960);
        [Tooltip("Screen brightness (HDR emission).")] public float brightness = 1.1f;
        [Tooltip("Typing speed (characters per second).")] public float charsPerSecond = 9f;

        const int VisibleLines = 27, LogLines = 7;
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap"), EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly Regex Token = new Regex(
            @"(?<c>//.*)|(?<s>""[^""]*""?)|(?<k>\b(using|namespace|public|private|protected|override|class|struct|enum|void|float|int|bool|string|const|static|readonly|return|if|else|for|foreach|in|new|var|null|true|false|this|event|get|set|switch|case|break|out|ref)\b)|(?<n>\b\d+(\.\d+)?f?\b)|(?<t>\b[A-Z]\w+\b)",
            RegexOptions.Compiled);

        RenderTexture _rt;
        PanelSettings _panel;
        Material _mat;
        Label _code, _numbers, _log, _clock, _status;
        string[] _lines;
        readonly string[] _done = new string[VisibleLines];
        readonly StringBuilder _sb = new StringBuilder(4096);
        readonly System.Random _rng = new System.Random(7);
        int _line, _col, _shownSecond = -1;
        float _nextChar;
        bool _on = true, _logDirty = true;

        void Start()
        {
            if (screen == null || theme == null || source == null) { enabled = false; return; }
            _lines = source.text.Replace("\r", "").Replace("\t", "    ").Split('\n');
            _rt = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = "MonitorDesktop", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.themeStyleSheet = theme;
            _panel.targetTexture = _rt;
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panel.clearColor = true;
            _panel.colorClearValue = new Color(0.11f, 0.12f, 0.15f);
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = _panel;
            Build(doc.rootVisualElement);
            _mat = screen.material;
            _mat.SetTexture(EmissionMap, _rt);
            _mat.SetColor(EmissionColor, Color.white * brightness);
            _line = Mathf.Min(64, _lines.Length - 1);   // open with some code already there
            for (int i = 0; i < VisibleLines; i++) _done[i] = Colour(LineAt(_line - VisibleLines + i));
            EventBus.Published += OnEvent;
            Redraw();
        }

        void OnDestroy()
        {
            EventBus.Published -= OnEvent;
            if (_mat != null) Destroy(_mat);
            if (_panel != null) Destroy(_panel);
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
        }

        void OnEvent(RobotEvent e) => _logDirty = true;

        string LineAt(int i) => i < 0 ? "" : _lines[i % _lines.Length];

        void Update()
        {
            var room = RoomEnvironment.Active;
            bool on = room == null || room.MonitorOn;
            if (on != _on)
            {
                _on = on;
                _mat.SetColor(EmissionColor, on ? Color.white * brightness : Color.black);
                if (glow != null) glow.enabled = on;
            }
            if (!_on) return;
            bool typing = room == null || room.user == null || room.user.Present;
            if (typing && Time.time >= _nextChar) TypeOne();
            if (_logDirty) DrawLog();
            var now = System.DateTime.Now;
            if (now.Second == _shownSecond) return;
            _shownSecond = now.Second;
            _clock.text = now.ToString("ddd d MMM   HH:mm:ss");
        }

        void TypeOne()
        {
            string line = LineAt(_line);
            // Indentation comes in one go, like a real editor.
            if (_col == 0) while (_col < line.Length && line[_col] == ' ') _col++;
            float pause = 1f / Mathf.Max(1f, charsPerSecond);
            if (_col >= line.Length)
            {
                for (int i = 0; i < VisibleLines - 1; i++) _done[i] = _done[i + 1];
                _done[VisibleLines - 1] = Colour(line);
                _line++;
                _col = 0;
                pause *= 4f;
            }
            else { _col++; pause *= 0.4f + 1.4f * (float)_rng.NextDouble(); }
            if (rgb != null) rgb.Hit(new Vector2(0.06f + 0.55f * (float)_rng.NextDouble(), 0.12f + 0.55f * (float)_rng.NextDouble()));
            _nextChar = Time.time + pause;
            Redraw();
        }

        void Redraw()
        {
            _sb.Clear();
            for (int i = 1; i < VisibleLines; i++) _sb.Append(_done[i]).Append('\n');
            string line = LineAt(_line);
            _sb.Append(Colour(line.Substring(0, Mathf.Min(_col, line.Length)))).Append("<color=#ffb86c>|</color>");
            _code.text = _sb.ToString();
            _sb.Clear();
            int n = _line % _lines.Length + 1;
            for (int i = n - VisibleLines + 1; i <= n; i++) _sb.Append(i > 0 ? i.ToString() : "").Append('\n');
            _numbers.text = _sb.ToString();
            _status.text = $"  main   ✓ no problems                                   Ln {n}, Col {_col + 1}    C#    UTF-8";
        }

        void DrawLog()
        {
            _logDirty = false;
            var h = EventBus.History;
            _sb.Clear();
            for (int i = Mathf.Max(0, h.Count - LogLines); i < h.Count; i++)
            {
                string c = h[i].Type == RobotEventType.Veto ? "#ff7b72" : h[i].Type == RobotEventType.Command ? "#7ee787" : "#8b98a9";
                _sb.Append($"<color=#5b6675>{h[i].Time,7:0.0}</color>  <color={c}>{h[i].Code}</color>  <noparse>{h[i].Message}</noparse>\n");
            }
            if (h.Count == 0) _sb.Append("<color=#5b6675>percy: waiting for events…</color>");
            _log.text = _sb.ToString();
        }

        static string Colour(string s) => Token.Replace(s, m =>
        {
            string c = m.Groups["c"].Success ? "#6a7a8c" : m.Groups["s"].Success ? "#a5d6a7" : m.Groups["k"].Success ? "#c792ea"
                : m.Groups["n"].Success ? "#f78c6c" : "#82cfff";
            // Angle brackets inside a token (comments) must not read as rich-text tags.
            return $"<color={c}><noparse>{m.Value}</noparse></color>";
        });

        // ---------------------------------------------------------------- layout
        static VisualElement Box(VisualElement parent, Color bg, bool row = false)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.backgroundColor = bg;
            e.style.flexDirection = row ? FlexDirection.Row : FlexDirection.Column;
            parent.Add(e);
            return e;
        }

        static Label Text(VisualElement parent, string s, int px, Color c)
        {
            var l = new Label(s) { pickingMode = PickingMode.Ignore, enableRichText = true };
            l.style.fontSize = px;
            l.style.color = c;
            l.style.whiteSpace = WhiteSpace.Pre;
            l.style.overflow = Overflow.Hidden;
            parent.Add(l);
            return l;
        }

        void Build(VisualElement root)
        {
            Color bg = new Color(0.075f, 0.085f, 0.11f), side = new Color(0.055f, 0.062f, 0.082f), bar = new Color(0.10f, 0.115f, 0.15f);
            Color text = new Color(0.84f, 0.87f, 0.92f), dim = new Color(0.42f, 0.48f, 0.56f), accent = new Color(1f, 0.48f, 0.10f);
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            var top = Box(root, bar, true);
            top.style.height = 40;
            top.style.alignItems = Align.Center;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.paddingLeft = top.style.paddingRight = 18;
            Text(top, "PerceptBot D3   File   Edit   View   Run   Terminal", 17, text);
            _clock = Text(top, "", 17, text);
            var mid = Box(root, bg, true);
            mid.style.flexGrow = 1;
            var files = Box(mid, side);
            files.style.width = 270;
            files.style.paddingLeft = 20;
            files.style.paddingTop = 16;
            Text(files, "EXPLORER\n", 14, dim);
            Text(files, "▾ Scripts\n    Attention\n    Behaviours\n    Brain\n    Choreography\n    Face\n  ▾ Firmware", 17, text);
            Text(files, "      " + source.name + ".cs", 17, accent);
            Text(files, "    Hardware\n    Motion\n    Navigation\n    Perception\n    World\n▸ Config\n▸ Scenes\n▸ Tests", 17, text);
            var main = Box(mid, bg);
            main.style.flexGrow = 1;
            var tabs = Box(main, side, true);
            tabs.style.height = 38;
            var tab = Box(tabs, bg);
            tab.style.paddingLeft = tab.style.paddingRight = 22;
            tab.style.justifyContent = Justify.Center;
            tab.style.borderTopWidth = 3;
            tab.style.borderTopColor = accent;
            Text(tab, source.name + ".cs", 16, text);
            var edit = Box(main, bg, true);
            edit.style.flexGrow = 1;
            edit.style.overflow = Overflow.Hidden;
            edit.style.paddingTop = 8;
            _numbers = Text(edit, "", 17, dim);
            _numbers.style.width = 62;
            _numbers.style.unityTextAlign = TextAnchor.UpperRight;
            _numbers.style.marginRight = 18;
            _code = Text(edit, "", 17, text);
            _code.style.flexGrow = 1;
            var term = Box(main, side);
            term.style.height = 206;
            term.style.paddingLeft = 22;
            term.style.paddingTop = 10;
            term.style.borderTopWidth = 1;
            term.style.borderTopColor = new Color(0.2f, 0.23f, 0.29f);
            Text(term, "TERMINAL — robot event log", 14, dim);
            _log = Text(term, "", 16, text);
            var foot = Box(root, accent);
            foot.style.height = 28;
            foot.style.justifyContent = Justify.Center;
            _status = Text(foot, "", 14, Color.black);
        }
    }
}
