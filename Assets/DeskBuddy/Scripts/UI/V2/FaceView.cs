using DeskBuddy.Motion;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Face mirror (the OLED render texture, 2× or 4× in Debug, with a pixel grid), emotion / clip, neck dials
    /// (drag to look: a user override, limits shaded by the slider range), mood bars, active action + progress,
    /// attention target + score.
    /// </summary>
    public class FaceView
    {
        const int OledW = 128, OledH = 64, GridScale = 4;
        readonly ControlPanelV2 _p;
        readonly Image _mirror;
        readonly Label _emotion, _action, _attention, _arbiter;
        readonly Slider _pan, _tilt;
        readonly VisualElement _energy, _curiosity, _social, _progress;
        bool _dragging;

        /// <summary>Build into the centre-left column.</summary>
        public FaceView(ControlPanelV2 p, VisualElement col)
        {
            _p = p;
            var fs = UiKit.Section(col, "Face");
            _mirror = new Image { name = "face-mirror", scaleMode = ScaleMode.StretchToFill };
            if (p.face != null && p.face.oled != null) _mirror.image = p.face.oled.faceRT;
            var grid = new Image { name = "face-grid", image = GridTexture(), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            _mirror.Add(grid);
            fs.Add(_mirror);
            _emotion = UiKit.Label(fs);

            var ns = UiKit.Section(col, "Neck");
            var hw = p.neck != null ? p.neck.hardware : null;
            Vector2 panLim = hw != null ? hw.neck.panSoftDeg : new Vector2(-88f, 88f);
            Vector2 tiltLim = hw != null ? hw.neck.tiltSoftDeg : new Vector2(-19f, 29f);
            _pan = Dial(ns, "pan", panLim);
            _tilt = Dial(ns, "tilt", tiltLim);
            var centre = new Button(() => p.lookAt?.Override(0f, 0f)) { text = "centre (O)" };
            ns.Add(centre);

            var ms = UiKit.Section(col, "Mood & action");
            _energy = UiKit.Bar(ms, "energy");
            _curiosity = UiKit.Bar(ms, "curiosity");
            _social = UiKit.Bar(ms, "social");
            _action = UiKit.Label(ms);
            _progress = UiKit.Bar(ms, "progress");
            _attention = UiKit.Label(ms, "", "muted");
            _arbiter = UiKit.Label(ms, "", "muted");
        }

        Slider Dial(VisualElement parent, string name, Vector2 limits)
        {
            var row = new VisualElement();
            row.AddToClassList("dial-row");
            UiKit.Label(row, name, "bar-label");
            var s = new Slider(limits.x, limits.y) { value = 0f };
            // Dragging is a user command: LookAt Override, still clamped by the servo limits in firmware.
            s.RegisterCallback<PointerDownEvent>(_ => _dragging = true, TrickleDown.TrickleDown);
            s.RegisterCallback<PointerUpEvent>(_ => _dragging = false, TrickleDown.TrickleDown);
            s.RegisterCallback<PointerCaptureOutEvent>(_ => _dragging = false);
            s.RegisterValueChangedCallback(_ => { if (_dragging) _p.lookAt?.Override(_pan.value, _tilt.value); });
            row.Add(s);
            parent.Add(row);
            return s;
        }

        static Texture2D GridTexture()
        {
            int w = OledW * GridScale, h = OledH * GridScale;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "OLED pixel grid" };
            var px = new Color32[w * h];
            var line = new Color32(0, 0, 0, 110);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = x % GridScale == 0 || y % GridScale == 0 ? line : new Color32(0, 0, 0, 0);
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Update labels, bars and dials.</summary>
        public void Refresh(bool debug)
        {
            int scale = debug ? 4 : 2;
            _mirror.style.width = OledW * scale;
            _mirror.style.height = OledH * scale;
            if (_p.face != null)
            {
                var e = _p.face.Engine;
                var clip = e.Clips.Current;
                _emotion.text = $"{e.EmotionName}  ·  {e.Mode}{(clip != null ? "  ·  clip " + clip.name : "")}" + (debug && _p.face.LastLatencyMs >= 0f ? $"  ·  {_p.face.LastLatencyMs:0.0} ms" : "");
            }
            if (_p.neck != null && !_dragging)
            {
                _pan.SetValueWithoutNotify(_p.neck.Pan.CommandedAngle);
                _tilt.SetValueWithoutNotify(_p.neck.Tilt.CommandedAngle);
            }
            var mood = _p.brain != null && _p.brain.BlackBoard != null ? _p.brain.BlackBoard.Mood : null;
            if (mood != null)
            {
                UiKit.SetBar(_energy, mood.Energy, mood.Energy < 0.25f ? UiKit.Warn : UiKit.Good);
                UiKit.SetBar(_curiosity, mood.Curiosity);
                UiKit.SetBar(_social, mood.Social);
            }
            RobotAction a = _p.actions != null ? _p.actions.CurrentMotion ?? _p.actions.CurrentNeck : null;
            if (a != null && !a.Done)
            {
                _action.text = $"▶ {a.Type} ({a.Channel}, p{a.Priority}) {a.Feedback}";
                float k = a.TimeoutS > 0f ? (Time.time - a.StartTime) / a.TimeoutS : 0f;
                UiKit.SetBar(_progress, k);
            }
            else
            {
                _action.text = "idle";
                UiKit.SetBar(_progress, 0f);
            }
            if (_p.attention != null)
            {
                var c = _p.attention.Current;
                _attention.text = string.IsNullOrEmpty(c.Name) ? "attention: —" : $"attention: {c.Name} ({c.Pan:+0;-0}°, {c.Tilt:+0;-0}°) score {c.Score:0.00}";
            }
            var cur = _p.brain != null && _p.brain.Arbiter != null ? _p.brain.Arbiter.Current : null;
            _arbiter.text = cur != null ? $"behaviour: {cur.Name}" : "behaviour: —";
        }
    }
}
