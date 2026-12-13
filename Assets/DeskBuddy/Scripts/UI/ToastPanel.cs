using System.Collections.Generic;
using System.Text;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Short messages at the top centre of the screen ("Found your phone!", "Not now: focus mode
    /// is on"). Each stays for HudConfig.toastSeconds of real time.
    /// </summary>
    public class ToastPanel : ConfiguredBehaviour
    {
        struct Entry { public string Text; public ToastKind Kind; public float Until; }

        readonly List<Entry> _entries = new List<Entry>();
        readonly StringBuilder _sb = new StringBuilder();
        Text _text;
        Image _bg;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            _bg = HudFactory.Panel(rt, hud.toastColour);
            _text = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Text", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding),
                hud, hud.titleFontSize, TextAnchor.MiddleCenter, hud.textColour);
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _bg.enabled = _text.enabled = false;
        }

        void OnEnable() => Toasts.Shown += OnToast;

        void OnDisable() => Toasts.Shown -= OnToast;

        void OnToast(string message, ToastKind kind)
        {
            _entries.Add(new Entry { Text = message, Kind = kind, Until = Time.unscaledTime + Cfg.hud.toastSeconds });
            while (_entries.Count > Cfg.hud.maxToasts) _entries.RemoveAt(0);
            Redraw();
        }

        void Update()
        {
            if (_entries.RemoveAll(e => Time.unscaledTime > e.Until) > 0) Redraw();
        }

        void Redraw()
        {
            var hud = Cfg.hud;
            _sb.Clear();
            foreach (var e in _entries)
            {
                if (_sb.Length > 0) _sb.Append('\n');
                var c = e.Kind == ToastKind.Success ? hud.successColour
                      : e.Kind == ToastKind.Alert ? hud.alertColour
                      : e.Kind == ToastKind.Refused ? hud.vetoColour
                      : hud.textColour;
                _sb.Append("<color=").Append(HudFactory.Hex(c)).Append('>').Append(e.Text).Append("</color>");
            }
            _text.text = _sb.ToString();
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, _entries.Count * hud.titleFontSize * 1.4f + 2f * hud.padding);
            _bg.enabled = _text.enabled = _entries.Count > 0;
        }
    }
}
