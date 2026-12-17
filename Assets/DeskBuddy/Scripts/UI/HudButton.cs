using System;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// A flat, rounded HUD button: label, optional key-hint chip, hover / pressed / switched-on
    /// looks. Built from code like the rest of the HUD. Unlike uGUI's Button it reports press and
    /// release separately, which the hold-to-talk button needs, and it can show a live on/off
    /// state (E-STOP latched, asleep, mic muted...) from a function it polls.
    /// </summary>
    public class HudButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>Clicked (pointer released over the button).</summary>
        public event Action Clicked;
        /// <summary>Pointer went down on the button.</summary>
        public event Action Pressed;
        /// <summary>Pointer came up after a press (wherever it is).</summary>
        public event Action Released;
        /// <summary>Pointer entered (true) or left (false).</summary>
        public event Action<bool> Hovered;

        /// <summary>Shown switched on (accent colour) while this returns true.</summary>
        public Func<bool> IsOn;
        /// <summary>Greyed out and inert while this returns false.</summary>
        public Func<bool> IsAvailable;

        // How much a solid face lightens under the pointer and while pressed (0..1 towards white).
        const float HoverLighten = 0.12f, PressedLighten = 0.25f;
        // Key-hint letters: readable, but quieter than the label.
        const float KeyTextAlpha = 0.75f;

        Image _face;
        Text _label;
        HudConfig _hud;
        Color _base, _on;
        bool _hover, _down;

        /// <summary>The label text.</summary>
        public string Label { get => _label.text; set => _label.text = value; }

        /// <summary>
        /// Make a button filling <paramref name="rt"/>. <paramref name="key"/> (may be null) is
        /// shown in a small chip on the right. <paramref name="baseColour"/> overrides the face
        /// colour (the red E-STOP); <paramref name="onColour"/> the switched-on colour.
        /// </summary>
        public static HudButton Create(RectTransform rt, HudConfig hud, string label, string key,
                                       Color? baseColour = null, Color? onColour = null, int fontSize = 0)
        {
            var b = rt.gameObject.AddComponent<HudButton>();
            b._hud = hud;
            b._base = baseColour ?? hud.buttonColour;
            b._on = onColour ?? hud.accentColour;
            b._face = HudFactory.Panel(rt, b._base, hud.cornerRadius * 0.8f);
            b._face.raycastTarget = true;   // the face takes the clicks; everything on it lets them through

            float chip = string.IsNullOrEmpty(key) ? 0f : Mathf.Max(hud.fontSize * 1.4f, key.Length * hud.fontSize * 0.62f + 10f);
            var labelRt = HudFactory.Fill(HudFactory.Rect("Label", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), 0f);
            labelRt.offsetMin = new Vector2(hud.padding, 0f);
            labelRt.offsetMax = new Vector2(-(hud.padding + (chip > 0f ? chip + 6f : 0f)), 0f);
            b._label = HudFactory.Label(labelRt, hud, fontSize > 0 ? fontSize : hud.fontSize - 1, TextAnchor.MiddleLeft, hud.textColour);
            b._label.horizontalOverflow = HorizontalWrapMode.Overflow;
            b._label.text = label;

            if (chip > 0f)
            {
                float h = hud.fontSize * 1.3f;
                var chipRt = HudFactory.Rect("Key", rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-hud.padding * 0.6f, 0f), new Vector2(chip, h));
                HudFactory.Panel(chipRt, hud.keyChipColour, 4f);
                var keyText = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Text", chipRt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)),
                    hud, hud.fontSize - 4, TextAnchor.MiddleCenter, hud.textColour * new Color(1f, 1f, 1f, KeyTextAlpha));
                keyText.text = key;
            }
            return b;
        }

        void LateUpdate()
        {
            if (_face == null) return;
            bool available = IsAvailable == null || IsAvailable();
            bool on = IsOn != null && IsOn();
            bool down = available && _down, hover = available && _hover;
            Color c;
            if (!on && _base == _hud.buttonColour)
                c = down ? _hud.buttonPressedColour : hover ? _hud.buttonHoverColour : _hud.buttonColour;
            else
            {
                // Solid faces (switched on, the red E-STOP) get lighter instead.
                c = on ? _on : _base;
                if (down) c = Color.Lerp(c, Color.white, PressedLighten);
                else if (hover) c = Color.Lerp(c, Color.white, HoverLighten);
            }
            _face.color = c;
            _label.color = available ? _hud.textColour : _hud.dimTextColour * new Color(1f, 1f, 1f, 0.6f);
        }

        /// <inheritdoc/>
        public void OnPointerEnter(PointerEventData e) { _hover = true; Hovered?.Invoke(true); }

        /// <inheritdoc/>
        public void OnPointerExit(PointerEventData e) { _hover = false; Hovered?.Invoke(false); }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || (IsAvailable != null && !IsAvailable())) return;
            _down = true;
            Pressed?.Invoke();
        }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData e)
        {
            if (!_down) return;
            _down = false;
            Released?.Invoke();
            if (_hover) Clicked?.Invoke();
        }
    }
}
