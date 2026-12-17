using System.Collections.Generic;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Draws detection boxes, labels and confidences over a RawImage showing the robot camera:
    /// the HUD's camera panel, or the full-screen camera-4 view (taken from the CameraSwitcher).
    /// Boxes are anchored in normalised image coordinates, so they fit any size of view.
    /// </summary>
    public class DetectionOverlay : ConfiguredBehaviour
    {
        [Tooltip("Where the detections come from.")] public PerceptionSystem perception;
        [Tooltip("The camera image to draw over (or leave empty and set a switcher).")] public RawImage target;
        [Tooltip("Use the full-screen robot-camera view of this switcher as the target.")] public CameraSwitcher switcher;
        [Tooltip("Box line thickness (px).")] public float lineWidth = 2f;

        readonly List<RectTransform> _boxes = new List<RectTransform>();
        RectTransform _layer;
        Text _header;

        void LateUpdate()
        {
            if (target == null && switcher != null) target = switcher.FeedImage;
            if (target == null || perception == null) return;
            if (_layer == null) Build();
            var dets = perception.Latest;
            int n = 0;
            foreach (var d in dets)
            {
                if (n >= _boxes.Count) _boxes.Add(MakeBox());
                var b = _boxes[n++];
                b.gameObject.SetActive(true);
                b.anchorMin = new Vector2(d.Box.xMin, d.Box.yMin);
                b.anchorMax = new Vector2(d.Box.xMax, d.Box.yMax);
                b.offsetMin = b.offsetMax = Vector2.zero;
                var colour = Colour(d.Confidence);
                foreach (var img in b.GetComponentsInChildren<Image>()) img.color = colour;
                var label = b.GetComponentInChildren<Text>();
                label.text = $"{d.Label} {d.Confidence:0.00}";
                label.color = colour;
            }
            for (int i = n; i < _boxes.Count; i++) _boxes[i].gameObject.SetActive(false);
            if (_header != null)
                _header.text = perception.Current != null ? $"{perception.Current.DetectorName}  ·  {dets.Count} objects  (T to switch)" : "";
        }

        Color Colour(float confidence)
        {
            var hud = Cfg.hud;
            return confidence >= Cfg.perception.findConfidence ? hud.successColour : hud.alertColour;
        }

        void Build()
        {
            _layer = HudFactory.Fill(HudFactory.Rect("Detections", target.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero));
            var hud = Cfg.hud;
            var h = HudFactory.Rect("Header", _layer, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(600f, hud.fontSize * 1.4f));
            _header = HudFactory.Label(h, hud, hud.fontSize - 2, TextAnchor.UpperLeft, hud.textColour);
        }

        RectTransform MakeBox()
        {
            var box = HudFactory.Rect("Box", _layer, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Edge(box, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, lineWidth));
            Edge(box, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, lineWidth));
            Edge(box, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(lineWidth, 0f));
            Edge(box, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(lineWidth, 0f));
            var hud = Cfg.hud;
            var l = HudFactory.Rect("Label", box, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 2f), new Vector2(220f, hud.fontSize * 1.3f));
            var t = HudFactory.Label(l, hud, hud.fontSize - 3, TextAnchor.LowerLeft, Color.white);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.gameObject.AddComponent<Shadow>();
            return box;
        }

        static void Edge(RectTransform box, Vector2 min, Vector2 max, Vector2 size)
        {
            var e = HudFactory.Rect("Edge", box, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            e.anchorMin = min;
            e.anchorMax = max;
            e.sizeDelta = size;
            e.anchoredPosition = Vector2.zero;
            HudFactory.Panel(e, Color.white, 0f);   // thin box edges: square
        }
    }
}
