using System.Text;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// HUD top-left: robot name, mood (a small face and the word), active behaviour and why,
    /// active command, safety state, focus timer, presence and the status LED colour.
    /// </summary>
    public class StatusPanel : ConfiguredBehaviour
    {
        [Tooltip("The brain shown.")] public RobotBrain brain;
        [Tooltip("Expression (for the LED swatch).")] public ExpressionController expression;

        Text _text;
        Image _led;
        float _next;
        readonly StringBuilder _sb = new StringBuilder();

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            HudFactory.Panel(rt, hud.panelColour);
            var textRt = HudFactory.Fill(HudFactory.Rect("Text", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding);
            _text = HudFactory.Label(textRt, hud, hud.fontSize, TextAnchor.UpperLeft, hud.textColour);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            var ledRt = HudFactory.Rect("LED", rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-hud.padding, -hud.padding), new Vector2(hud.ledSwatchSize, hud.ledSwatchSize));
            _led = HudFactory.Panel(ledRt, Color.cyan, hud.ledSwatchSize * 0.5f);   // round, like the real LED
        }

        void Update()
        {
            if (brain == null || !brain.Ready || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Cfg.hud.statusRefresh;
            var hud = Cfg.hud;
            var bb = brain.BlackBoard;
            var t = bb.Telemetry;
            string dim = HudFactory.Hex(hud.dimTextColour);
            _sb.Clear();

            var mood = bb.Mood != null ? bb.Mood.Mood : Mood.Happy;
            _sb.Append($"<size={hud.titleFontSize}><b>{bb.Memory.Data.robotName}</b></size>   ");
            _sb.Append($"<color={HudFactory.Hex(MoodColour(hud, mood))}><b>{Face(mood)} {mood}</b></color>\n");

            var cur = brain.Arbiter.Current;
            _sb.Append($"<color={dim}>doing</color>  <b>{(cur != null ? cur.Name : "-")}</b>  <color={dim}>{Trim(cur != null ? cur.Reason : "", hud.statusReasonChars)}</color>\n");

            var cmd = brain.Router.Active;
            _sb.Append($"<color={dim}>command</color>  {(cmd != null ? cmd.Describe() : "none")}\n");

            // Red when the firmware is stopping something; amber when it only limits speed.
            bool stopping = (t.Safety & ~SafetyFlags.SpeedCapped) != SafetyFlags.None;
            string safety = t.Safety == SafetyFlags.None ? $"<color={HudFactory.Hex(hud.successColour)}>OK</color>"
                : $"<color={HudFactory.Hex(stopping ? hud.vetoColour : hud.alertColour)}><b>{t.Safety}</b></color>";
            _sb.Append($"<color={dim}>safety</color>  {safety}");
            if (brain.robot != null && brain.robot.EStopLatched) _sb.Append($"  <color={HudFactory.Hex(hud.vetoColour)}><b>E-STOP</b></color>");
            _sb.Append('\n');

            var f = bb.Focus;
            if (f != null && f.State != FocusState.Off)
            {
                float rem = f.Remaining(bb.Time);
                string left = float.IsInfinity(rem) ? "starting" : $"{Mathf.FloorToInt(rem / 60f)}:{Mathf.FloorToInt(rem % 60f):00} left";
                _sb.Append($"<color={dim}>{(f.State == FocusState.Focus ? "focus" : "break")}</color>  {left}   ");
            }
            if (bb.Presence != null) _sb.Append($"<color={dim}>user</color> {(bb.Presence.Present ? "here" : "away")}   ");
            if (bb.PrivacyMode) _sb.Append($"<color={HudFactory.Hex(hud.levelColour)}>mic off</color>   ");
            if (SimClock.DemoMode) _sb.Append($"<color={HudFactory.Hex(hud.alertColour)}>DEMO</color>");
            _text.text = _sb.ToString();

            if (expression != null)
            {
                var c = expression.Colour;
                c.a = 1f;
                _led.color = c.maxColorComponent < hud.ledSwatchMin ? new Color(hud.ledSwatchMin, hud.ledSwatchMin, hud.ledSwatchMin) : c;
            }
        }

        static string Trim(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 1) + "…";

        // A tiny face per mood: the legacy font has no emoji.
        static string Face(Mood m)
        {
            switch (m)
            {
                case Mood.Happy: return "(^‿^)";
                case Mood.Curious: return "(o.O)";
                case Mood.Sleepy: return "(-.-)z";
                case Mood.Lonely: return "(._.)";
                case Mood.Focused: return "(•_•)";
                default: return "(+‿+)";
            }
        }

        static Color MoodColour(HudConfig hud, Mood m)
        {
            switch (m)
            {
                case Mood.Happy: return hud.successColour;
                case Mood.Curious: return hud.alertColour;
                case Mood.Sleepy: return hud.mapPath;
                case Mood.Lonely: return hud.dimTextColour;
                case Mood.Focused: return hud.levelColour;
                default: return hud.batteryColour;
            }
        }
    }
}
