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

        /// <summary>A translucent panel with rounded corners (radius in canvas px; 0 = square).</summary>
        public static Image Panel(RectTransform rt, Color colour, float radius = DefaultRadius)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = colour;
            img.raycastTarget = false;
            Round(img, radius);
            return img;
        }

        // Panels' corner radius unless the caller gives one (HudConfig.cornerRadius matches it).
        const float DefaultRadius = 10f;
        // The rounded sprite's corner radius in texture pixels; images scale it to the radius asked for.
        const int SpriteRadius = 32;
        static Sprite s_round;

        /// <summary>Give an image rounded corners (a 9-sliced sprite, so any size keeps round corners).</summary>
        public static void Round(Image img, float radius)
        {
            if (radius <= 0f) return;
            img.sprite = RoundSprite;
            img.type = Image.Type.Sliced;
            // The sprite's border is SpriteRadius px at 100 px/unit, the canvas' reference: scale it to the radius.
            img.pixelsPerUnitMultiplier = SpriteRadius / radius;
        }

        // A white rounded square, anti-aliased, made once at run time (no texture asset to keep in step).
        static Sprite RoundSprite
        {
            get
            {
                if (s_round != null) return s_round;
                int size = SpriteRadius * 2 + 2;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[size * size];
                float c = SpriteRadius;   // corner circle centre, from each edge
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(c - (x + 0.5f), (x + 0.5f) - (size - c)));
                    float dy = Mathf.Max(0f, Mathf.Max(c - (y + 0.5f), (y + 0.5f) - (size - c)));
                    float a = Mathf.Clamp01(SpriteRadius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    px[x + y * size] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply();
                s_round = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(SpriteRadius, SpriteRadius, SpriteRadius, SpriteRadius));
                return s_round;
            }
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
            Panel(rt, background, rt.sizeDelta.y * 0.5f);   // pill-shaped track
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
