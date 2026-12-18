using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Top bar: name, mode chip, brain link + heartbeat age, battery, SoC temp + fan, room, mic, camera, clock.</summary>
    public class TopBarView
    {
        readonly ControlPanelV2 _p;
        readonly Label _name, _chip, _link, _battery, _soc, _room, _mic, _cam, _fps, _clock;

        /// <summary>Build into the top-bar element.</summary>
        public TopBarView(ControlPanelV2 p, VisualElement bar)
        {
            _p = p;
            _name = UiKit.Label(bar, "PerceptBot D3", "accent");
            _name.style.unityFontStyleAndWeight = FontStyle.Bold;
            _chip = UiKit.Label(bar, "OFFLINE", "chip");
            _link = UiKit.Label(bar);
            _battery = UiKit.Label(bar);
            _soc = UiKit.Label(bar);
            _room = UiKit.Label(bar, "", "muted");
            _mic = UiKit.Label(bar);
            _cam = UiKit.Label(bar);
            var spacer = new VisualElement();
            spacer.AddToClassList("grow");
            bar.Add(spacer);
            _fps = UiKit.Label(bar, "", "muted");
            _clock = UiKit.Label(bar, "", "muted");
        }

        /// <summary>Update the labels.</summary>
        public void Refresh()
        {
            var b = _p.bridge;
            bool online = b != null && b.BrainOnline;
            bool demo = Mathf.Abs(Time.timeScale - 1f) > 0.01f;
            _chip.text = demo ? $"DEMO ×{Time.timeScale:0.#}" : online ? "ONLINE" : "OFFLINE";
            _chip.EnableInClassList("chip-demo", demo);
            _chip.EnableInClassList("chip-online", online && !demo);
            _chip.EnableInClassList("chip-offline", !online && !demo);
            _link.text = b == null ? "brain: —" : online ? $"brain ♥ {b.HeartbeatAgeMs:0} ms" : b.Linked ? "brain: no heartbeat" : "brain: not linked";
            UiKit.Status(_link, online ? "good" : b != null && b.Linked ? "warn" : null);

            if (_p.firmware != null)
            {
                var t = _p.firmware.Latest;
                _battery.text = $"🔋 {t.BatteryPercent:0}%{(t.Charging ? " ⚡" : "")}";
                UiKit.Status(_battery, t.BatteryPercent < 15f ? "bad" : t.BatteryPercent < 30f ? "warn" : "good");
            }
            var th = _p.thermal != null ? _p.thermal.Model : null;
            if (th != null)
            {
                _soc.text = $"SoC {th.TempC:0}°C fan {th.FanLevel}{(th.Throttled ? " THROTTLED" : "")}";
                UiKit.Status(_soc, th.Throttled ? "bad" : th.TempC > 70f ? "warn" : null);
            }
            if (_p.room != null)
            {
                var r = _p.room.Read();   // the robot's own SHT45/SCD41/VEML7700 reading (noisy), not ground truth
                _room.text = $"{r.TempC:0.0}°C  {r.Rh:0}%  CO₂ {r.Co2:0}  {r.Lux:0} lx";
            }
            bool muted = _p.mics != null && _p.mics.Muted;
            _mic.text = muted ? "mic muted" : _p.mics != null && _p.mics.Latest.Active ? "mic ● voice" : "mic on";
            UiKit.Status(_mic, muted ? "bad" : null);
            bool shut = _p.robotCamera != null && _p.robotCamera.ShutterClosed;
            _cam.text = shut ? "camera shutter closed" : b != null && b.Streaming ? "camera ● streaming" : "camera on";
            UiKit.Status(_cam, shut ? "warn" : null);
            float ms = _p.FrameMs;
            _fps.text = $"{1000f / Mathf.Max(0.1f, ms):0} fps  {ms:0.0} ms";
            UiKit.Status(_fps, ms > 1000f / 30f ? "bad" : ms > 1000f / 59f ? "warn" : null);
            double s = Time.timeAsDouble;
            _clock.text = $"sim {(int)(s / 3600):00}:{(int)(s / 60) % 60:00}:{(int)s % 60:00}  {System.DateTime.Now:HH:mm}";
        }
    }
}
