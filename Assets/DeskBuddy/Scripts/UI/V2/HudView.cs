using DeskBuddy.Bridge;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// The slim HUD (default panel mode): a small status card (brain online, battery, what it's doing, mood, safety) and a
    /// compact action dock. Everything else lives in the web control panel (laptop or phone); Tab shows the developer views.
    /// Buttons go through the same command router as the keyboard, so the SafetyVeto, cliff veto and watchdog always apply.
    /// </summary>
    public class HudView
    {
        readonly ControlPanelV2 _p;
        readonly VisualElement _root;
        readonly Label _chip, _link, _battery, _doing, _mood, _safety, _heard;
        readonly VisualElement _batteryFill;
        readonly Button _panel, _panelOff, _sensorsBtn;
        readonly SensorOverlay _sensors;

        /// <summary>Build into the "hud" element.</summary>
        public HudView(ControlPanelV2 p, VisualElement root)
        {
            _p = p;
            _root = root;
            var card = new VisualElement();
            card.AddToClassList("hud-card");
            var left = new VisualElement();
            left.AddToClassList("hud-left");
            root.Add(left);
            left.Add(card);
            var head = UiKit.Row(card);
            UiKit.Label(head, "PerceptBot D3", "hud-title");
            var grow = new VisualElement();
            grow.AddToClassList("grow");
            head.Add(grow);
            _chip = UiKit.Label(head, "OFFLINE", "chip");
            _link = UiKit.Label(card, "", "hud-sub");
            var batt = UiKit.Row(card);
            _battery = UiKit.Label(batt, "", "hud-line");
            var bg = new VisualElement();
            bg.AddToClassList("hud-bar");
            _batteryFill = new VisualElement();
            _batteryFill.AddToClassList("hud-bar-fill");
            bg.Add(_batteryFill);
            batt.Add(bg);
            _doing = UiKit.Label(card, "", "hud-line");
            _mood = UiKit.Label(card, "", "hud-sub");
            _safety = UiKit.Label(card, "", "hud-line");
            _heard = UiKit.Label(card, "", "hud-alert");

            var web = UiKit.Row(card);
            web.style.marginTop = 10;
            _link.style.whiteSpace = WhiteSpace.Normal;
            BrainLauncher.RestartIfOutdated();
            _panel = Btn(web, "", BrainLauncher.TurnOn, "hud-btn-accent");
            _panel.style.flexGrow = 1;
            _panel.style.marginLeft = 0;
            _panelOff = Btn(web, "Turn off", BrainLauncher.TurnOff);
            _panelOff.style.marginRight = 0;

            _sensors = new SensorOverlay(p, left, root);
            _sensorsBtn = Btn(card, "", () => ShowSensors(!_sensors.Visible));
            _sensorsBtn.style.marginTop = 8;
            _sensorsBtn.style.marginLeft = _sensorsBtn.style.marginRight = 0;
            ShowSensors(false);

            var dock = new VisualElement();
            dock.AddToClassList("hud-dock");
            root.Add(dock);
            var buttons = UiKit.Row(dock);
            Btn(buttons, "■  Stop", () => Command(CommandType.Stop), "hud-btn-stop");
            Btn(buttons, "E-STOP", () => Command(CommandType.EStopToggle), "hud-btn-stop");
            Btn(buttons, "Dock", () => Command(CommandType.Dock));
            Btn(buttons, "Come here", () => Command(CommandType.ComeHere));
            Btn(buttons, "Find phone", () => Command(CommandType.Find, float.NaN, "cell phone"));
            Btn(buttons, "Ring phone", RingPhone, "hud-btn-accent");
            UiKit.Label(dock, $"Full control: {p.webPanelUrl}   ·   Tab: developer views   ·   H: keys", "hud-hint");
        }

        /// <summary>Show or hide.</summary>
        public void SetVisible(bool on) => _root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Is the sensor view on?</summary>
        public bool SensorsVisible => _sensors.Visible;

        /// <summary>Show or hide the sensor view, and tell the web panel.</summary>
        public void ShowSensors(bool on)
        {
            _sensors.Show(on);
            _sensorsBtn.text = on ? "Hide sensors" : "Show sensors";
            ReportSensors();
        }

        /// <summary>Tell the brain (so the web panel's switch matches this screen).</summary>
        public void ReportSensors()
        {
            if (_p.bridge != null && _p.bridge.BrainOnline) _p.bridge.SendUi("sensors", _sensors.Visible ? "on" : "off");
        }

        /// <summary>Update the sensor view (at most one part per frame).</summary>
        public void RefreshSensors(float now, float period) => _sensors.Refresh(now, period);

        /// <summary>Update the labels.</summary>
        public void Refresh()
        {
            var b = _p.bridge;
            bool online = b != null && b.BrainOnline;
            _chip.text = online ? "BRAIN ONLINE" : "OFFLINE MODE";
            _chip.EnableInClassList("chip-online", online);
            _chip.EnableInClassList("chip-offline", !online);
            _link.text = b == null ? "no brain link in this scene" : online ? $"heartbeat {b.HeartbeatAgeMs:0} ms" : b.Linked ? "linked, no heartbeat" : "runs on its own";
            RefreshPanelButton();

            if (_p.firmware != null)
            {
                var t = _p.firmware.Latest;
                _battery.text = $"Battery {t.BatteryPercent:0}%{(t.Charging ? "  charging" : "")}";
                var c = t.BatteryPercent < 15f ? UiKit.Bad : t.BatteryPercent < 30f ? UiKit.Warn : UiKit.Good;
                UiKit.SetBar(_batteryFill, t.BatteryPercent / 100f, c);
                bool estop = t.Has(SafetyFlags.EStop);
                _safety.text = estop ? "E-STOP latched (Space to release)" : t.Safety != SafetyFlags.None ? $"Safety: {t.Safety}" : "Safety: all clear";
                UiKit.Status(_safety, estop ? "bad" : t.Safety != SafetyFlags.None ? "warn" : "good");
            }
            var brain = _p.brain;
            if (brain != null && brain.Ready)
            {
                var cur = brain.Arbiter?.Current;
                _doing.text = cur == null ? "Idle" : string.IsNullOrEmpty(cur.Reason) ? cur.Name : $"{cur.Name}: {cur.Reason}";
                var mood = brain.BlackBoard.Mood;
                string emotion = _p.face != null && _p.face.Engine != null ? _p.face.Engine.EmotionName : "";
                _mood.text = mood != null ? $"Mood {mood.Mood}{(string.IsNullOrEmpty(emotion) ? "" : $"  ·  face {emotion}")}" : "";
            }
            var phone = World.PhoneNotifier.Active;
            bool heard = _p.mics != null && _p.mics.LatestSound.Active;
            _heard.text = heard ? "♪ hearing a phone ring" : phone != null && phone.CallRinging ? "phone ringing (sim)" : "";
            _heard.style.display = _heard.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void RefreshPanelButton()
        {
            var s = BrainLauncher.Poll();
            _panel.text = s == BrainLauncher.Status.On ? "Open control panel" : s == BrainLauncher.Status.Starting ? "Starting…" : "Turn on control panel";
            _panel.SetEnabled(s != BrainLauncher.Status.Starting);
            _panelOff.style.display = s == BrainLauncher.Status.On && BrainLauncher.Owned ? DisplayStyle.Flex : DisplayStyle.None;
            if (s == BrainLauncher.Status.Failed) _link.text = BrainLauncher.Error;
        }

        void RingPhone()
        {
            var phone = World.PhoneNotifier.Active;
            if (phone == null) { Toasts.Show("No phone on this desk", ToastKind.Alert); return; }
            if (phone.CallRinging) phone.Silence();
            else phone.Ring(0f);   // the world rings; the robot has to hear it
        }

        Button Btn(VisualElement row, string text, System.Action onClick, string cls = null)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("hud-btn");
            if (cls != null) b.AddToClassList(cls);
            row.Add(b);
            return b;
        }

        void Command(CommandType type, float value = float.NaN, string target = null)
        {
            if (_p.brain == null || _p.brain.Router == null) return;
            var c = _p.brain.Router.Submit(new Command(type, CommandSource.Keyboard, value, target));
            Toasts.Show($"{type}: {c.Status}", ToastKind.Info);
        }
    }
}
