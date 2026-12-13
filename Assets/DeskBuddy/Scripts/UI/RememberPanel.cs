using System.Text;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// "What do you remember?": stats, last-seen objects (with how long ago) and a mood-history
    /// sparkline (energy, curiosity, social). Pops up on the REMEMBER event for a few seconds.
    /// </summary>
    public class RememberPanel : ConfiguredBehaviour
    {
        [Tooltip("The brain whose memory is shown.")] public RobotBrain brain;
        [Tooltip("Sparkline texture size (px).")] public Vector2Int sparkSize = new Vector2Int(400, 90);

        GameObject _root;
        Text _text;
        RawImage _spark;
        Texture2D _tex;
        float _hideAt;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            _root = HudFactory.Fill(HudFactory.Rect("Root", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
            var root = (RectTransform)_root.transform;
            HudFactory.Panel(root, hud.panelColour);
            var textRt = HudFactory.Fill(HudFactory.Rect("Text", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding);
            textRt.offsetMin = new Vector2(hud.padding, hud.padding * 2f + sparkSize.y);
            _text = HudFactory.Label(textRt, hud, hud.fontSize, TextAnchor.UpperLeft, hud.textColour);
            var sp = HudFactory.Rect("Sparkline", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(hud.padding, hud.padding), sparkSize);
            _spark = sp.gameObject.AddComponent<RawImage>();
            _tex = new Texture2D(sparkSize.x, sparkSize.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            _spark.texture = _tex;
            _root.SetActive(false);
        }

        void OnEnable() => EventBus.Published += OnEvent;

        void OnDisable() => EventBus.Published -= OnEvent;

        void OnDestroy() { if (_tex != null) Destroy(_tex); }

        void OnEvent(RobotEvent e)
        {
            if (e.Code != "REMEMBER" || brain == null || !brain.Ready) return;
            Show();
        }

        /// <summary>Show the panel now.</summary>
        public void Show()
        {
            _hideAt = Time.unscaledTime + Cfg.personality.rememberPanelSeconds;
            _root.SetActive(true);
            Redraw();
        }

        void Update()
        {
            if (_root.activeSelf && Time.unscaledTime > _hideAt) _root.SetActive(false);
        }

        void Redraw()
        {
            var hud = Cfg.hud;
            var bb = brain.BlackBoard;
            var m = bb.Memory.Data;
            var s = m.stats;
            string dim = HudFactory.Hex(hud.dimTextColour);
            var sb = new StringBuilder();
            sb.Append($"<size={hud.titleFontSize}><b>What {m.robotName} remembers</b></size>\n");
            sb.Append($"Day {bb.Memory.DaysTogether + 1} together · {s.distanceDriven:F1} m driven · {s.docks} docks · " +
                      $"{s.commands} commands · {s.fallsPrevented} falls prevented\n");
            sb.Append($"Mood now: <b>{bb.Mood.Mood}</b>  <color={dim}>energy {bb.Mood.Energy:0.00} · curiosity {bb.Mood.Curiosity:0.00} · social {bb.Mood.Social:0.00}</color>\n\n");
            sb.Append("<b>Last seen</b>\n");
            if (m.objects.Count == 0) sb.Append($"<color={dim}>nothing yet</color>\n");
            foreach (var o in m.objects)
                sb.Append($"{o.name}  <color={dim}>({o.x:F2}, {o.z:F2}) · {Ago(bb.Memory.AgeSeconds(o))}</color>\n");
            sb.Append($"\n<color={dim}>Mood history:</color> <color=#5ad16b>energy</color> <color=#ffd24a>curiosity</color> <color=#5bc8ff>social</color>");
            _text.text = sb.ToString();
            DrawSparkline(bb.Mood);
        }

        static string Ago(double seconds) =>
            double.IsInfinity(seconds) ? "?" : seconds < 90 ? $"{seconds:0} s ago" : seconds < 5400 ? $"{seconds / 60:0} min ago" : $"{seconds / 3600:0.#} h ago";

        void DrawSparkline(MoodModel mood)
        {
            var px = new Color32[_tex.width * _tex.height];
            var bg = (Color32)new Color(1f, 1f, 1f, 0.05f);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            var h = mood.History;
            if (h.Count >= 2)
            {
                Line(px, h, s => s.Energy, new Color32(90, 209, 107, 255));
                Line(px, h, s => s.Curiosity, new Color32(255, 210, 74, 255));
                Line(px, h, s => s.Social, new Color32(91, 200, 255, 255));
            }
            _tex.SetPixels32(px);
            _tex.Apply(false);
        }

        void Line(Color32[] px, System.Collections.Generic.IReadOnlyList<MoodModel.Sample> h, System.Func<MoodModel.Sample, float> f, Color32 c)
        {
            int w = _tex.width, ht = _tex.height;
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1) * (h.Count - 1);
                int i = Mathf.Min((int)u, h.Count - 2);
                float v = Mathf.Lerp(f(h[i]), f(h[i + 1]), u - i);
                int y = Mathf.Clamp(Mathf.RoundToInt(v * (ht - 3)) + 1, 0, ht - 1);
                for (int dy = -1; dy <= 1; dy++)
                {
                    int yy = Mathf.Clamp(y + dy, 0, ht - 1);
                    px[yy * w + x] = c;
                }
            }
        }
    }
}
