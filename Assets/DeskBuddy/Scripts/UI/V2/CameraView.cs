using System.Collections.Generic;
using DeskBuddy.Bridge.Protocol;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Robot camera (live render texture) with the brain's boxes, names, gestures and tag poses (the robot's own detector while the brain sends none); webcam badge; Take photo.</summary>
    public class CameraView
    {
        // Vision results older than this are not drawn (s).
        const float StaleS = 1.0f;
        // A box this close to the top of the view (fraction) has its label inside.
        const float LabelRoom = 0.08f;
        readonly ControlPanelV2 _p;
        readonly Image _view;
        readonly Label _badge, _info;
        readonly List<VisualElement> _boxes = new List<VisualElement>();
        long _drawnSeq = -2;
        IReadOnlyList<Detection> _drawnOwn;
        readonly HashSet<string> _labels = new HashSet<string>();

        /// <summary>Build into the centre-right column.</summary>
        public CameraView(ControlPanelV2 p, VisualElement col)
        {
            _p = p;
            var cs = UiKit.Section(col, "Robot camera");
            _view = new Image { name = "camera-view", scaleMode = ScaleMode.ScaleAndCrop };
            if (p.robotCamera != null) _view.image = p.robotCamera.stream;
            _badge = new Label("WEBCAM");
            _badge.AddToClassList("badge");
            _view.Add(_badge);
            cs.Add(_view);
            _info = UiKit.Label(cs, "", "muted");
            var row = UiKit.Row(cs);
            var photo = new Button(() => p.bridge?.TakePhoto()) { text = "Take photo (P)" };
            photo.AddToClassList("primary");
            row.Add(photo);
            row.Add(new Button(() => { if (p.robotCamera != null) p.robotCamera.SetShutter(!p.robotCamera.ShutterClosed); }) { text = "Shutter (X)" });
        }

        /// <summary>
        /// Redraw boxes when new results arrive: the brain's, plus any object only the robot's own detector sees.
        /// </summary>
        public void Refresh()
        {
            var b = _p.bridge;
            var v = b != null && Time.time - b.LastVisionAt < StaleS ? b.LastVision : null;
            bool webcam = v != null && v.Source == "webcam";
            _badge.style.display = webcam ? DisplayStyle.Flex : DisplayStyle.None;
            bool shut = _p.robotCamera != null && _p.robotCamera.ShutterClosed;
            _view.tintColor = shut ? new Color(0.15f, 0.15f, 0.15f) : Color.white;
            var own = shut || _p.perception == null ? null : _p.perception.Latest;
            long seq = v != null ? v.FrameSeq : -1;
            if (seq == _drawnSeq && ReferenceEquals(own, _drawnOwn)) return;
            _drawnSeq = seq;
            _drawnOwn = own;
            Clear();
            _labels.Clear();
            if (v != null && v.Source == "robotcam")
                foreach (var d in v.Detections)
                {
                    if (d.Bbox == null || d.Bbox.Count < 4) continue;
                    _labels.Add(d.Label);
                    Box((float)d.Bbox[0], (float)d.Bbox[1], (float)d.Bbox[2], (float)d.Bbox[3],
                        string.IsNullOrEmpty(d.Name) ? $"{d.Label} {d.Conf:0.00}" : d.Name, d.Label == "face" ? UiKit.Accent : UiKit.Good);
                }
            if (own != null)
                foreach (var d in own)   // these boxes start bottom-left, the view's top-left
                    if (!_labels.Contains(Friendly(d.Label)))
                        Box(d.Box.xMin, 1f - d.Box.yMax, d.Box.width, d.Box.height, $"{Friendly(d.Label)} {d.Confidence:0.00}", UiKit.Good);
            if (shut) { _info.text = "shutter closed"; return; }
            int count = webcam ? v.Detections.Count : _boxes.Count;
            var sb = new System.Text.StringBuilder(count == 0 ? "nothing recognised" : count == 1 ? "1 object" : $"{count} objects");
            if (v != null)
            {
                foreach (var g in v.Gestures) sb.Append($"  ✋ {g.Name}");
                foreach (var t in v.TagPoses) sb.Append($"  tag {t.Id} {t.Range:0.00} m {t.Bearing:+0;-0}°");
            }
            _info.text = sb.ToString();
        }

        // Detector class names → the brain's everyday names (percy/vision/objects.py).
        static string Friendly(string label) => label switch
        {
            "cup" => "mug", "cell phone" => "phone", "tv" => "monitor", "potted plant" => "plant", _ => label
        };

        void Box(float x, float y, float w, float h, string text, Color colour)
        {
            var box = new VisualElement();
            box.AddToClassList("det-box");
            box.style.left = Length.Percent(x * 100f);
            box.style.top = Length.Percent(y * 100f);
            box.style.width = Length.Percent(w * 100f);
            box.style.height = Length.Percent(h * 100f);
            box.style.borderLeftColor = box.style.borderRightColor = box.style.borderTopColor = box.style.borderBottomColor = colour;
            var label = new Label(text);
            if (y < LabelRoom) label.style.top = 0;   // no room above the box: inside it
            box.Add(label);
            _view.Add(box);
            _boxes.Add(box);
        }

        void Clear()
        {
            foreach (var e in _boxes) e.RemoveFromHierarchy();
            _boxes.Clear();
        }
    }
}
