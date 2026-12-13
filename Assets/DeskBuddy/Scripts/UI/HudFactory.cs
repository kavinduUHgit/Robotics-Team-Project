using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Small helpers to build uGUI elements from code (panels, labels, bars), so the HUD
    /// needs no prefabs and is styled from HudConfig in one place.
    /// </summary>
    public static class HudFactory
    {
        static Font s_font;

        /// <summary>Unity's built-in UI font (legacy Text; TMP would need essentials outside Assets/DeskBuddy).</summary>
        public static Font Font => s_font != null ? s_font : (s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Create a child RectTransform anchored to a corner/edge.</summary>
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretch a RectTransform to fill its parent with a margin.</summary>
        public static RectTransform Fill(RectTransform rt, float margin = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margin, margin);
            rt.offsetMax = new Vector2(-margin, -margin);
            return rt;
        }

        /// <summary>A rounded-looking dark translucent panel.</summary>
        public static Image Panel(RectTransform rt, Color colour)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A text label.</summary>
        public static Text Label(RectTransform rt, HudConfig hud, int size, TextAnchor align, Color colour)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = colour;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>A horizontal fill bar (background + fill image); set fill.fillAmount 0..1.</summary>
        public static Image Bar(RectTransform rt, Color background, Color fill)
        {
            Panel(rt, background);
            var f = Panel(Fill(Rect("Fill", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), 2f), fill);
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Horizontal;
            f.sprite = WhiteSprite;
            return f;
        }

        static Sprite s_white;

        // Filled images need a sprite.
        static Sprite WhiteSprite => s_white != null ? s_white
            : (s_white = Sprite.Create(Texture2D.whiteTexture, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        /// <summary>Hex colour for rich text.</summary>
        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Colour for an event type (log colour coding).</summary>
        public static Color EventColour(HudConfig hud, RobotEvent e)
        {
            switch (e.Type)
            {
                case RobotEventType.Veto: return hud.vetoColour;
                case RobotEventType.Command: return hud.commandColour;
                case RobotEventType.Behaviour: return hud.behaviourColour;
                case RobotEventType.Battery:
                case RobotEventType.Dock: return hud.batteryColour;
                default: return hud.otherColour;
            }
        }
    }
}
