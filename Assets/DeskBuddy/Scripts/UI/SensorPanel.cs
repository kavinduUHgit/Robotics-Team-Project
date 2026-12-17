using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// HUD left: what the robot's sensors report this tick (telemetry only, the same data a
    /// real robot would stream over Bluetooth): sonar raw and filtered with the 6 cm stop and
    /// 12 cm slow thresholds marked, cliff L/R/B, dock IR L/R/near and strength, encoder speeds,
    /// battery V/%/mA and charging.
    /// </summary>
    public class SensorPanel : ConfiguredBehaviour
    {
        [Tooltip("The brain whose telemetry is shown.")] public RobotBrain brain;

        Image _sonarRaw, _sonarFiltered, _battery;
        Image _cliffL, _cliffR, _cliffB, _irL, _irR, _irNear;
        Text _sonarText, _irText, _addOnText, _encText, _batText;
        float _next;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            HudFactory.Panel(rt, hud.panelColour);
            float w = rt.sizeDelta.x - 2f * hud.padding;
            float y = -hud.padding;
            float line = hud.fontSize * 1.35f;

            Title(rt, "SENSORS", ref y);
            _sonarText = Row(rt, ref y, line);
            _sonarRaw = BarRow(rt, ref y, w, hud.sensorBarHeight * 0.5f, hud.dimTextColour);
            _sonarFiltered = BarRow(rt, ref y, w, hud.sensorBarHeight, hud.mapPath);
            // Threshold marks: the sonar bar spans 0..sensorSonarMax metres.
            var sonarBar = (RectTransform)_sonarFiltered.rectTransform.parent;
            Mark(sonarBar, Cfg.safety.stopDistance / hud.sensorSonarMax, hud.vetoColour);
            Mark(sonarBar, Cfg.safety.slowDistance / hud.sensorSonarMax, hud.alertColour);
            y -= hud.padding * 0.5f;

            Label(rt, "cliff", ref y, line, out var cliffRow);
            _cliffL = Dot(cliffRow, 0, "L");
            _cliffR = Dot(cliffRow, 1, "R");
            _cliffB = Dot(cliffRow, 2, "B");

            Label(rt, "dock IR", ref y, line, out var irRow);
            _irL = Dot(irRow, 0, "L");
            _irR = Dot(irRow, 1, "R");
            _irNear = Dot(irRow, 2, "near");
            _irText = Row(rt, ref y, line);
            _addOnText = Row(rt, ref y, line);

            _encText = Row(rt, ref y, line);
            _batText = Row(rt, ref y, line);
            _battery = BarRow(rt, ref y, w, hud.sensorBarHeight, hud.batteryColour);
        }

        void Update()
        {
            if (brain == null || !brain.Ready || Time.unscaledTime < _next) return;
            var hud = Cfg.hud;
            _next = Time.unscaledTime + hud.statusRefresh;
            var t = brain.BlackBoard.Telemetry;
            string dim = HudFactory.Hex(hud.dimTextColour);

            string filtered = t.SonarEcho ? $"{t.SonarFiltered * 100f:0.0} cm" : "no echo";
            _sonarText.text = $"<color={dim}>sonar</color>  {filtered}  <color={dim}>raw {t.SonarRaw * 100f:0.0}</color>";
            SetFill(_sonarRaw, t.SonarRaw / hud.sensorSonarMax);
            SetFill(_sonarFiltered, t.SonarEcho ? t.SonarFiltered / hud.sensorSonarMax : 1f);
            _sonarFiltered.color = !t.SonarEcho || t.SonarFiltered > Cfg.safety.slowDistance ? hud.mapPath
                : t.SonarFiltered > Cfg.safety.stopDistance ? hud.alertColour : hud.vetoColour;

            Light(_cliffL, t.CliffLeft, hud.vetoColour);
            Light(_cliffR, t.CliffRight, hud.vetoColour);
            Light(_cliffB, t.CliffBack, hud.vetoColour);
            Light(_irL, t.Ir.SeesLeft, hud.levelColour);
            Light(_irR, t.Ir.SeesRight, hud.levelColour);
            Light(_irNear, t.Ir.SeesNear, hud.levelColour);
            var bb = brain.BlackBoard;
            bool marker = bb.Time - bb.LastFixTime < 1f;
            string fix = marker ? $"<color={HudFactory.Hex(hud.successColour)}>marker {bb.LastFixRange * 100f:0} cm</color>"
                                : $"<color={dim}>marker –</color>";
            _irText.text = $"<color={dim}>beam</color> {t.Ir.Strength:0.00}  {fix}  <color={dim}>pose ±{bb.PoseSigma * 1000f:0} mm</color>";
            _addOnText.text = AddOnLine(t, dim);
            _encText.text = $"<color={dim}>wheels</color>  L {t.WheelSpeedLeft * 100f:+0.0;-0.0} R {t.WheelSpeedRight * 100f:+0.0;-0.0} cm/s";
            string charging = t.Charging ? $"  <color={HudFactory.Hex(hud.successColour)}><b>⚡ charging</b></color>" : "";
            _batText.text = $"<color={dim}>battery</color>  {t.BatteryVoltage:0.00} V  {t.BatteryPercent:0}%  {t.BatteryCurrent * 1000f:0} mA{charging}";
            SetFill(_battery, t.BatteryPercent / 100f);
            _battery.color = t.BatteryPercent < Cfg.battery.criticalPercent ? hud.vetoColour
                : t.BatteryPercent < Cfg.battery.lowPercent ? hud.alertColour : hud.batteryColour;
        }

        /// <summary>LiDAR returns and nearest return ahead, ToF low objects / drop-offs, gyro heading.</summary>
        string AddOnLine(Telemetry t, string dim)
        {
            var sb = new System.Text.StringBuilder();
            if (t.Lidar?.Ranges != null)
            {
                int hits = 0;
                float ahead = float.PositiveInfinity;
                for (int i = 0; i < t.Lidar.Ranges.Length; i++)
                {
                    float r = t.Lidar.Ranges[i];
                    if (r <= 0f) continue;
                    hits++;
                    float a = t.Lidar.AngleOf(i);
                    if (Mathf.Cos(a) > 0.9f) ahead = Mathf.Min(ahead, r);   // within ±25° of straight ahead
                }
                string near = float.IsPositiveInfinity(ahead) ? "–" : $"{ahead * 100f:0} cm";
                sb.Append($"<color={dim}>lidar</color> {hits}/{t.Lidar.Ranges.Length} ahead {near}  ");
            }
            if (t.Tof != null)
            {
                string col = t.Tof.LowObjects.Length > 0 || t.Tof.DropOffs.Length > 0 ? HudFactory.Hex(Cfg.hud.alertColour) : dim;
                sb.Append($"<color={dim}>tof</color> <color={col}>low {t.Tof.LowObjects.Length} edge {t.Tof.DropOffs.Length}</color>  ");
            }
            if (!float.IsNaN(t.GyroHeading)) sb.Append($"<color={dim}>gyro</color> {Pose2D.WrapAngle(t.GyroHeading) * Mathf.Rad2Deg:0}°");
            return sb.Length > 0 ? sb.ToString() : $"<color={dim}>add-on sensors off</color>";
        }

        static void SetFill(Image bar, float v) => bar.fillAmount = Mathf.Clamp01(v);

        void Light(Image dot, bool on, Color colour) => dot.color = on ? colour : Cfg.hud.sensorOffColour;

        void Title(RectTransform parent, string text, ref float y)
        {
            var hud = Cfg.hud;
            var rt = HudFactory.Rect(text, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(hud.padding, y), new Vector2(300f, hud.fontSize * 1.4f));
            var label = HudFactory.Label(rt, hud, hud.fontSize, TextAnchor.UpperLeft, hud.dimTextColour);
            label.text = $"<b>{text}</b>";
            y -= hud.fontSize * 1.5f;
        }

        Text Row(RectTransform parent, ref float y, float line)
        {
            var hud = Cfg.hud;
            var rt = HudFactory.Rect("Row", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(hud.padding, y),
                new Vector2(parent.sizeDelta.x - 2f * hud.padding, line));
            var t = HudFactory.Label(rt, hud, hud.fontSize, TextAnchor.MiddleLeft, hud.textColour);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            y -= line;
            return t;
        }

        void Label(RectTransform parent, string text, ref float y, float line, out RectTransform row)
        {
            var t = Row(parent, ref y, line);
            t.text = $"<color={HudFactory.Hex(Cfg.hud.dimTextColour)}>{text}</color>";
            row = t.rectTransform;
        }

        // A filled bar (Image.fillAmount) on its own row.
        Image BarRow(RectTransform parent, ref float y, float width, float height, Color fill)
        {
            var hud = Cfg.hud;
            var rt = HudFactory.Rect("Bar", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(hud.padding, y), new Vector2(width, height));
            var bar = HudFactory.Bar(rt, hud.sensorOffColour, fill);
            y -= height + hud.padding * 0.4f;
            return bar;
        }

        // A thin vertical tick across a bar, at a fraction of its length.
        static void Mark(RectTransform bar, float at, Color colour)
        {
            var rt = HudFactory.Rect("Mark", bar, new Vector2(Mathf.Clamp01(at), 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(2f, bar.sizeDelta.y + 6f));
            HudFactory.Panel(rt, colour, 0f);
        }

        // Round indicator with a caption, in slot i of a label row.
        Image Dot(RectTransform row, int i, string caption)
        {
            var hud = Cfg.hud;
            float x = hud.sensorDotStart + i * hud.sensorDotSpacing;
            var rt = HudFactory.Rect(caption, row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(hud.sensorDotSize, hud.sensorDotSize));
            var img = HudFactory.Panel(rt, hud.sensorOffColour, hud.sensorDotSize * 0.5f);   // a round lamp
            var capRt = HudFactory.Rect("Caption", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x + hud.sensorDotSize + 4f, 0f), new Vector2(60f, hud.fontSize * 1.3f));
            var cap = HudFactory.Label(capRt, hud, hud.fontSize - 2, TextAnchor.MiddleLeft, hud.dimTextColour);
            cap.text = caption;
            return img;
        }
    }
}
