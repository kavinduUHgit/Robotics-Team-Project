using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>Demo captions: a title and one line of explanation, top centre.</summary>
    public class CaptionPanel : ConfiguredBehaviour
    {
        [Tooltip("Hide this long after the demo ends (s, real time).")] public float hideAfter = 6f;

        GameObject _root;
        Text _text;
        float _hideAt = float.PositiveInfinity;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            _root = HudFactory.Fill(HudFactory.Rect("Root", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
            HudFactory.Panel((RectTransform)_root.transform, hud.toastColour);
            _text = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Text", _root.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding),
                hud, hud.captionFontSize, TextAnchor.MiddleCenter, hud.textColour);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _root.SetActive(false);
        }

        void OnEnable() => EventBus.Published += OnEvent;

        void OnDisable() => EventBus.Published -= OnEvent;

        void OnEvent(RobotEvent e)
        {
            if (e.Code == "DEMO_END") _hideAt = Time.unscaledTime + hideAfter;
        }

        /// <summary>Show a caption.</summary>
        public void Show(string title, string text)
        {
            var hud = Cfg.hud;
            _hideAt = float.PositiveInfinity;
            _root.SetActive(true);
            _text.text = $"<b>{title}</b>\n<size={hud.fontSize + 2}><color={HudFactory.Hex(hud.dimTextColour)}>{text}</color></size>";
        }

        void Update()
        {
            if (_root.activeSelf && Time.unscaledTime > _hideAt) _root.SetActive(false);
        }
    }
}
