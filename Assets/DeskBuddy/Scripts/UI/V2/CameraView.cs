using System.Collections.Generic;
using DeskBuddy.Bridge.Protocol;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Robot camera (live render texture) with the brain's boxes, names, gestures and tag poses; webcam badge; Take photo.</summary>
    public class CameraView
    {
        // Vision results older than this are not drawn (s).
        const float StaleS = 1.0f;
        readonly ControlPanelV2 _p;
        readonly Image _view;
        readonly Label _badge, _info;
        readonly List<VisualElement> _boxes = new List<VisualElement>();
        long _drawnSeq = -1;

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

        /// <summary>Redraw boxes when new results arrive.</summary>
        public void Refresh()
        {
            var b = _p.bridge;
            var v = b != null && Time.time - b.LastVisionAt < StaleS ? b.LastVision : null;
            _badge.style.display = v != null && v.Source == "webcam" ? DisplayStyle.Flex : DisplayStyle.None;
            bool shut = _p.robotCamera != null && _p.robotCamera.ShutterClosed;
            _view.tintColor = shut ? new Color(0.15f, 0.15f, 0.15f) : Color.white;
            if (v == null)
            {
                Clear();
                _info.text = shut ? "shutter closed" : b != null && b.BrainOnline ? "no detections" : "brain offline: no recognition";
                return;
            }
            if (v.FrameSeq == _drawnSeq) return;
            _drawnSeq = v.FrameSeq;
            Clear();
            if (v.Source == "robotcam")
            {
                foreach (var d in v.Detections)
                {
                    if (d.Bbox == null || d.Bbox.Count < 4) continue;
                    var box = new VisualElement();
                    box.AddToClassList("det-box");
                    box.style.left = Length.Percent((float)d.Bbox[0] * 100f);
                    box.style.top = Length.Percent((float)d.Bbox[1] * 100f);
                    box.style.width = Length.Percent((float)d.Bbox[2] * 100f);
                    box.style.height = Length.Percent((float)d.Bbox[3] * 100f);
                    box.style.borderLeftColor = box.style.borderRightColor = box.style.borderTopColor = box.style.borderBottomColor =
                        d.Label == "face" ? UiKit.Accent : UiKit.Good;
                    box.Add(new Label(string.IsNullOrEmpty(d.Name) ? $"{d.Label} {d.Conf:0.00}" : d.Name));
                    _view.Add(box);
                    _boxes.Add(box);
                }
            }
            var sb = new System.Text.StringBuilder();
            sb.Append($"{v.Detections.Count} detections");
            foreach (var g in v.Gestures) sb.Append($"  ✋ {g.Name}");
            foreach (var t in v.TagPoses) sb.Append($"  tag {t.Id} {t.Range:0.00} m {t.Bearing:+0;-0}°");
            _info.text = sb.ToString();
        }

        void Clear()
        {
            foreach (var e in _boxes) e.RemoveFromHierarchy();
            _boxes.Clear();
        }
    }
}
