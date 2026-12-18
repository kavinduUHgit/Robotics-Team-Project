using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Spec 17 palette (the same values as ControlPanelV2.uss) and small element builders.</summary>
    public static class UiKit
    {
        /// <summary>Accent orange #FF7A1A.</summary>
        public static readonly Color Accent = new Color32(0xFF, 0x7A, 0x1A, 0xFF);
        /// <summary>Text #E9EEF5.</summary>
        public static readonly Color Text = new Color32(0xE9, 0xEE, 0xF5, 0xFF);
        /// <summary>Muted #8FA3B8.</summary>
        public static readonly Color Muted = new Color32(0x8F, 0xA3, 0xB8, 0xFF);
        /// <summary>Good #3DDC97.</summary>
        public static readonly Color Good = new Color32(0x3D, 0xDC, 0x97, 0xFF);
        /// <summary>Warn #FFC145.</summary>
        public static readonly Color Warn = new Color32(0xFF, 0xC1, 0x45, 0xFF);
        /// <summary>Bad #FF5A5F.</summary>
        public static readonly Color Bad = new Color32(0xFF, 0x5A, 0x5F, 0xFF);
        /// <summary>Panel #0E1116.</summary>
        public static readonly Color Panel = new Color32(0x0E, 0x11, 0x16, 0xFF);

        /// <summary>A titled panel box added to <paramref name="parent"/>.</summary>
        public static VisualElement Section(VisualElement parent, string title)
        {
            var p = new VisualElement();
            p.AddToClassList("panel");
            var t = new Label(title.ToUpperInvariant());
            t.AddToClassList("title");
            p.Add(t);
            parent.Add(p);
            return p;
        }

        /// <summary>A label with optional classes.</summary>
        public static Label Label(VisualElement parent, string text = "", string cls = null)
        {
            var l = new Label(text);
            if (cls != null) l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        /// <summary>A labelled horizontal bar; returns the fill element (set its width in %).</summary>
        public static VisualElement Bar(VisualElement parent, string name)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            Label(row, name, "bar-label");
            var bg = new VisualElement();
            bg.AddToClassList("bar-bg");
            var fill = new VisualElement();
            fill.AddToClassList("bar-fill");
            bg.Add(fill);
            row.Add(bg);
            parent.Add(row);
            return fill;
        }

        /// <summary>Set a bar's fill (0..1) and colour.</summary>
        public static void SetBar(VisualElement fill, float k, Color? colour = null)
        {
            fill.style.width = Length.Percent(Mathf.Clamp01(k) * 100f);
            if (colour.HasValue) fill.style.backgroundColor = colour.Value;
        }

        /// <summary>Swap the status class (good / warn / bad) on a label.</summary>
        public static void Status(VisualElement e, string cls)
        {
            e.RemoveFromClassList("good");
            e.RemoveFromClassList("warn");
            e.RemoveFromClassList("bad");
            if (!string.IsNullOrEmpty(cls)) e.AddToClassList(cls);
        }

        /// <summary>A row container.</summary>
        public static VisualElement Row(VisualElement parent)
        {
            var r = new VisualElement();
            r.AddToClassList("row");
            parent.Add(r);
            return r;
        }
    }
}
