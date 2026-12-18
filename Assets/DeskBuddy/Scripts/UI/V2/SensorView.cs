using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Sensors: ToF 8×8 heatmap with obstacle (orange) and drop-off (red) outlines, IR bars, cliff dots on a footprint,
    /// IMU tilt + picked-up, encoders, touch pads, mic level + direction of arrival.
    /// </summary>
    public class SensorView
    {
        const int Zones = 64, Side = 8;
        // Heatmap range (mm): near = hot, far / no target = dark. Display only.
        const float NearMm = 60f, FarMm = 800f;
        // ToF floor-model thresholds (m), spec 6.4: obstacle if 15 mm shorter than the empty desk, drop-off if 40 mm longer.
        const float ObstacleDeltaM = -0.015f, DropDeltaM = 0.04f;

        readonly ControlPanelV2 _p;
        readonly VisualElement[] _cells = new VisualElement[Zones];
        readonly Color32[] _cellColour = new Color32[Zones];   // last colour set: unchanged cells aren't restyled
        readonly byte[] _cellClass = new byte[Zones];          // 0 none, 1 obstacle, 2 drop-off
        int _touchMask = -1;
        readonly VisualElement _irL, _irR, _mic;
        readonly VisualElement _cliffFL, _cliffFR, _cliffB;
        readonly Label _imu, _enc, _touch, _doa;

        /// <summary>Build into the left column.</summary>
        public SensorView(ControlPanelV2 p, VisualElement col)
        {
            _p = p;
            var tof = UiKit.Section(col, "ToF 8×8");
            var grid = new VisualElement();
            grid.AddToClassList("tof-grid");
            for (int i = 0; i < Zones; i++)
            {
                var c = new VisualElement();
                c.AddToClassList("tof-cell");
                grid.Add(c);
                _cells[i] = c;
            }
            tof.Add(grid);

            var prox = UiKit.Section(col, "Proximity & cliffs");
            _irL = UiKit.Bar(prox, "IR left");
            _irR = UiKit.Bar(prox, "IR right");
            var fp = new VisualElement();
            fp.AddToClassList("footprint");
            _cliffFL = Dot(fp, 8, 6);
            _cliffFR = Dot(fp, 66, 6);
            _cliffB = Dot(fp, 37, 88);
            var row = UiKit.Row(prox);
            row.Add(fp);
            var info = new VisualElement();
            row.Add(info);
            _imu = UiKit.Label(info);
            _enc = UiKit.Label(info, "", "muted");

            var io = UiKit.Section(col, "Touch & mic");
            _touch = UiKit.Label(io);
            _mic = UiKit.Bar(io, "mic level");
            _doa = UiKit.Label(io, "", "muted");
        }

        static VisualElement Dot(VisualElement parent, float x, float y)
        {
            var d = new VisualElement();
            d.AddToClassList("cliff-dot");
            d.style.left = x;
            d.style.top = y;
            parent.Add(d);
            return d;
        }

        /// <summary>Update from the latest sensor readings.</summary>
        public void Refresh()
        {
            HeatMap();
            if (_p.irLeft != null) UiKit.SetBar(_irL, _p.irLeft.Latest / _p.irFullScaleCounts, _p.irLeft.Near ? UiKit.Bad : UiKit.Accent);
            if (_p.irRight != null) UiKit.SetBar(_irR, _p.irRight.Latest / _p.irFullScaleCounts, _p.irRight.Near ? UiKit.Bad : UiKit.Accent);
            if (_p.firmware != null)
            {
                var t = _p.firmware.Latest;
                _cliffFL.EnableInClassList("on", t.CliffLeft);
                _cliffFR.EnableInClassList("on", t.CliffRight);
                _cliffB.EnableInClassList("on", t.CliffBack);
                _enc.text = $"enc L {t.TicksLeft}  R {t.TicksRight}\nv {t.WheelSpeedLeft:+0.00;-0.00} / {t.WheelSpeedRight:+0.00;-0.00} m/s";
            }
            if (_p.imu != null)
            {
                var s = _p.imu.Latest;
                _imu.text = $"tilt {s.TiltDeg:0}°{(_p.imu.PickedUp ? "  PICKED UP" : "")}";
                UiKit.Status(_imu, _p.imu.PickedUp ? "warn" : s.TiltDeg > 20f ? "bad" : null);
            }
            if (_p.touch != null)
            {
                int mask = 0;
                for (int i = 0; i < 4; i++) if (_p.touch.IsTouched(_p.touch.PadName(i))) mask |= 1 << i;
                if (mask != _touchMask)
                {
                    _touchMask = mask;
                    var sb = new System.Text.StringBuilder("touch ");
                    for (int i = 0; i < 4; i++)
                    {
                        string n = _p.touch.PadName(i);
                        sb.Append((mask & (1 << i)) != 0 ? $"[{n}] " : $"{n} ");
                    }
                    _touch.text = sb.ToString();
                }
            }
            if (_p.mics != null)
            {
                var d = _p.mics.Latest;
                UiKit.SetBar(_mic, d.Active ? Mathf.Clamp01(d.Confidence) : 0.05f, _p.mics.Muted ? UiKit.Muted : UiKit.Good);
                _doa.text = _p.mics.Muted ? "muted" : d.Active ? $"voice from {d.Theta:+0;-0}° (or {d.Mirror:+0;-0}°)" : "quiet";
            }
        }

        void HeatMap()
        {
            if (_p.tof == null) return;
            var f = _p.tof.Latest;
            if (f == null) return;
            var floor = _p.tof.Floor;
            if (f.RangeMm == null || f.Status == null) return;
            int side = f.Zones == 16 ? 4 : Side;
            for (int i = 0; i < Zones; i++)
            {
                // Map the 8×8 display grid onto 4×4 frames by doubling cells. Row 0 is drawn at the top (far rows).
                int r = i / Side, c = i % Side;
                int zi = side == Side ? i : (r / 2) * 4 + c / 2;
                var cell = _cells[i];
                bool valid = zi < f.Zones && f.Status[zi] == TofZoneStatus.Valid;
                float mm = valid ? f.RangeMm[zi] : FarMm;
                float k = 1f - Mathf.InverseLerp(NearMm, FarMm, mm);
                Color32 col = valid ? Color.Lerp(new Color(0.08f, 0.1f, 0.14f), UiKit.Accent, k) : new Color(0.04f, 0.05f, 0.07f);
                if (!col.Equals(_cellColour[i])) { _cellColour[i] = col; cell.style.backgroundColor = (Color)col; }
                var st = zi < f.Zones ? f.Status[zi] : TofZoneStatus.NoTarget;
                float m = zi < f.Zones ? f.RangeMm[zi] * 0.001f : 0f;
                bool ok = floor != null && floor.Zones == side;
                bool obstacle = ok && floor.IsObstacle(zi, m, st, ObstacleDeltaM);
                bool drop = ok && floor.IsDropOff(zi, m, st, DropDeltaM);
                byte cls = (byte)(drop ? 2 : obstacle ? 1 : 0);
                if (cls == _cellClass[i]) continue;
                _cellClass[i] = cls;
                cell.EnableInClassList("obstacle", cls == 1);
                cell.EnableInClassList("dropoff", cls == 2);
            }
        }
    }
}
