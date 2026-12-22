using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// The optional sensor view on top of the slim HUD: ToF heatmap, proximity, cliffs, touch and mic under the status card;
    /// the robot camera with recognised objects, the room and the map on the right. Switched from the HUD button or the web
    /// panel. Display only: it reads the same sensor values as the developer views.
    /// </summary>
    public class SensorOverlay
    {
        const int Parts = 3;
        readonly ControlPanelV2 _p;
        readonly VisualElement _left, _right;
        readonly SensorView _sensors;
        readonly CameraView _camera;
        readonly MapView _map;
        readonly Label _room, _body;
        readonly float[] _due = new float[Parts];
        int _next;

        /// <summary>Showing?</summary>
        public bool Visible { get; private set; }

        /// <summary>Build the left part under the status card (<paramref name="leftColumn"/>) and the right column in the HUD.</summary>
        public SensorOverlay(ControlPanelV2 p, VisualElement leftColumn, VisualElement hud)
        {
            _p = p;
            _left = new VisualElement();
            _left.AddToClassList("hud-sensors");
            leftColumn.Add(_left);
            _sensors = new SensorView(p, _left);
            _right = new VisualElement();
            _right.AddToClassList("hud-right");
            hud.Add(_right);
            _camera = new CameraView(p, _right);
            var room = UiKit.Section(_right, "Room & computer");
            _room = UiKit.Label(room);
            _body = UiKit.Label(room, "", "muted");
            _map = new MapView(p, _right);
            Show(false);
        }

        /// <summary>Show or hide.</summary>
        public void Show(bool on)
        {
            Visible = on;
            _left.style.display = _right.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Update at most one part per call, each at most every <paramref name="period"/> seconds.</summary>
        public void Refresh(float now, float period)
        {
            if (!Visible) return;
            for (int k = 0; k < Parts; k++)
            {
                int i = (_next + k) % Parts;
                if (now < _due[i]) continue;
                _due[i] = now + period;
                _next = (i + 1) % Parts;
                if (i == 0) _sensors.Refresh();
                else if (i == 1) _camera.Refresh();
                else { _map.Refresh(false); Room(); }
                return;
            }
        }

        void Room()
        {
            if (_p.room != null)
            {
                var r = _p.room.Read();   // the robot's own room sensors (noisy), not ground truth
                _room.text = $"{r.TempC:0.0} °C   {r.Rh:0}% humidity   CO₂ {r.Co2:0}   {r.Lux:0} lx";
            }
            var th = _p.thermal != null ? _p.thermal.Model : null;
            if (th != null) _body.text = $"computer {th.TempC:0} °C, fan {th.FanLevel}{(th.Throttled ? ", slowed down" : "")}";
        }
    }
}
