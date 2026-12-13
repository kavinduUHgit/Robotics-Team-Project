using System.Text;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// HUD event log: the last few RobotEvents, colour-coded (veto red, command white,
    /// behaviour cyan, battery/dock green). Listens to the EventBus; builds its own UI.
    /// </summary>
    public class EventLogPanel : ConfiguredBehaviour
    {
        Text _text;
        bool _dirty = true;
        readonly StringBuilder _sb = new StringBuilder();

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = transform as RectTransform;
            if (rt == null) return;
            HudFactory.Panel(rt, hud.panelColour);
            var textRt = HudFactory.Fill(HudFactory.Rect("Text", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding);
            _text = HudFactory.Label(textRt, hud, hud.fontSize, TextAnchor.LowerLeft, hud.textColour);
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        void OnEnable() => EventBus.Published += OnEvent;

        void OnDisable() => EventBus.Published -= OnEvent;

        void OnEvent(RobotEvent e) => _dirty = true;

        void LateUpdate()
        {
            if (!_dirty || _text == null) return;
            _dirty = false;
            var hud = Cfg.hud;
            var history = EventBus.History;
            _sb.Clear();
            int start = Mathf.Max(0, history.Count - hud.logLines);
            for (int i = start; i < history.Count; i++)
            {
                var e = history[i];
                if (i > start) _sb.Append('\n');
                _sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(HudFactory.EventColour(hud, e))).Append('>');
                _sb.Append(e.Time.ToString("0.0").PadLeft(6)).Append("  ").Append(e.Code).Append("  ");
                _sb.Append(Escape(e.Message)).Append("</color>");
            }
            _text.text = _sb.ToString();
        }

        // Rich text would treat "<" in a message as a tag.
        static string Escape(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("<", "‹").Replace(">", "›");
    }
}
