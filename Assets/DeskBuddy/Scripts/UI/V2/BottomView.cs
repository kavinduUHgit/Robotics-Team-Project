using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Bottom row: timers / alarms / reminders with cancel, the to-do list, colour-coded event log, minimap.
    /// Cheap to refresh: log lines are a fixed pool of labels.
    /// </summary>
    public class BottomView
    {
        const int LogLines = 9;
        readonly ControlPanelV2 _p;
        readonly VisualElement _timers, _todos;
        readonly Label[] _logLines = new Label[LogLines];
        readonly MapView _map;
        int _logCount = -1;
        string _timerKey = "", _todoKey = "";

        /// <summary>Build into the bottom row.</summary>
        public BottomView(ControlPanelV2 p, VisualElement row)
        {
            _p = p;
            _timers = UiKit.Section(row, "Timers · alarms · reminders");
            _todos = UiKit.Section(row, "To-do");
            var log = UiKit.Section(row, "Events");
            for (int i = 0; i < LogLines; i++) _logLines[i] = UiKit.Label(log, "", "log-line");
            _map = new MapView(p, row);
        }

        /// <summary>Update lists and the map.</summary>
        public void Refresh(bool debug)
        {
            Timers();
            Todos();
            Log();
            _map.Refresh(debug);
        }

        void Timers()
        {
            var panel = _p.bridge != null && _p.bridge.BrainOnline ? _p.bridge.Panel : null;
            string key = panel == null ? "" : string.Join("|", panel.Timers) + string.Join("|", panel.Alarms) + string.Join("|", panel.Reminders);
            if (key == _timerKey) return;
            _timerKey = key;
            while (_timers.childCount > 1) _timers.RemoveAt(1);
            if (panel == null) { UiKit.Label(_timers, "brain offline (timers live in the brain)", "muted"); return; }
            foreach (var t in panel.Timers) Item("⏱", t, "timer", $"{Fmt((int?)t["remaining_s"] ?? 0)} left");
            foreach (var a in panel.Alarms) Item("⏰", a, "alarm", (string)a["time"] ?? "");
            foreach (var r in panel.Reminders) Item("📌", r, null, When(r));
            if (_timers.childCount == 1) UiKit.Label(_timers, "nothing scheduled", "muted");
        }

        void Todos()
        {
            var panel = _p.bridge != null && _p.bridge.BrainOnline ? _p.bridge.Panel : null;
            var items = panel != null ? panel.Todos : null;
            string key = items == null ? "-" : string.Join("|", items.Select(t => (string)t["text"]));
            if (key == _todoKey) return;
            _todoKey = key;
            while (_todos.childCount > 1) _todos.RemoveAt(1);
            if (items == null) { UiKit.Label(_todos, "brain offline (the list lives in the brain)", "muted"); return; }
            if (items.Count == 0) { UiKit.Label(_todos, "nothing to do: say \"add milk to my list\"", "muted"); return; }
            foreach (var t in items)
            {
                var row = UiKit.Row(_todos);
                string text = (string)t["text"] ?? "";
                UiKit.Label(row, $"☐ {text}").AddToClassList("grow");
                // Ticking off goes through the brain like the spoken request ("mark … as done").
                row.Add(new Button(() => _p.bridge.SendSay($"mark {text} as done")) { text = "done" });
            }
        }

        void Item(string icon, JObject o, string kind, string detail)
        {
            var row = UiKit.Row(_timers);
            string label = (string)o["label"] ?? (string)o["text"] ?? "";
            var l = UiKit.Label(row, $"{icon} {label}  {detail}");
            l.AddToClassList("grow");
            if (kind != null) row.Add(new Button(() => _p.bridge.SendUi("timers", $"cancel:{kind}:{label}")) { text = "cancel" });
        }

        // The brain sends a reminder's due time (Unix s) or its "on_return" trigger.
        static string When(JObject r)
        {
            if ((string)r["trigger"] == "on_return") return "when you're back";
            double? due = (double?)r["due"];
            return due.HasValue ? System.DateTimeOffset.FromUnixTimeSeconds((long)due.Value).ToLocalTime().ToString("ddd HH:mm") : "";
        }

        static string Fmt(int s) => s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";

        void Log()
        {
            var h = EventBus.History;
            if (h.Count == _logCount) return;
            _logCount = h.Count;
            int first = Mathf.Max(0, h.Count - LogLines);
            for (int k = 0; k < LogLines; k++)
            {
                var l = _logLines[k];
                int i = first + k;
                if (i >= h.Count) { l.text = ""; continue; }
                var e = h[i];
                l.text = $"{e.Time,7:0.0}  {e.Code}  {e.Message}";
                string c = e.Type.ToString();
                l.style.color = c.Contains("Safety") || c.Contains("Error") || c.Contains("Fault") ? UiKit.Bad
                    : c.Contains("Warn") || c.Contains("Battery") ? UiKit.Warn
                    : c.Contains("User") || c.Contains("Command") ? UiKit.Accent : UiKit.Text;
            }
        }
    }
}
