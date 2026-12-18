using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Bottom row: timers / alarms / reminders with cancel, the to-do list, colour-coded event log, minimap.
    /// Cheap to refresh: log lines are a fixed pool of labels; the minimap's grid layer is redrawn only when the map
    /// changes (its version), and the pose / path overlay at <see cref="MapHz"/>.
    /// </summary>
    public class BottomView
    {
        const int LogLines = 9, MapPx = 128;
        const float MapHz = 5f;
        readonly ControlPanelV2 _p;
        readonly VisualElement _timers, _todos;
        readonly Label[] _logLines = new Label[LogLines];
        readonly Image _map;
        Texture2D _tex;
        Color32[] _px, _base;
        int _logCount = -1, _mapVersion = -1;
        float _nextMap, _nextBase;
        string _timerKey = "", _todoKey = "";

        /// <summary>Build into the bottom row.</summary>
        public BottomView(ControlPanelV2 p, VisualElement row)
        {
            _p = p;
            _timers = UiKit.Section(row, "Timers · alarms · reminders");
            _todos = UiKit.Section(row, "To-do");
            var log = UiKit.Section(row, "Events");
            for (int i = 0; i < LogLines; i++) _logLines[i] = UiKit.Label(log, "", "log-line");
            var mp = UiKit.Section(row, "Map");
            mp.name = "minimap-panel";
            _map = new Image { scaleMode = ScaleMode.ScaleToFit };
            _map.style.width = _map.style.height = MapPx + 20;
            mp.Add(_map);
        }

        /// <summary>Update lists and the map.</summary>
        public void Refresh(bool debug)
        {
            Timers();
            Todos();
            Log();
            if (Time.unscaledTime >= _nextMap)
            {
                _nextMap = Time.unscaledTime + 1f / MapHz;
                Map(debug);
            }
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

        void Map(bool debug)
        {
            var bb = _p.brain != null ? _p.brain.BlackBoard : null;
            var grid = bb != null ? bb.Map : null;
            if (grid == null) return;
            if (_tex == null)
            {
                _tex = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Minimap" };
                _px = new Color32[grid.Width * grid.Height];
                _base = new Color32[_px.Length];
                _map.image = _tex;
            }
            // The grid layer only when the map changed; the pose dots and path go on top every map refresh.
            // (The version changes when a cell becomes occupied or an edge; cells turning free don't bump it, hence the 1 s
            // backstop.)
            if (grid.Version != _mapVersion || Time.unscaledTime >= _nextBase)
            {
                _mapVersion = grid.Version;
                _nextBase = Time.unscaledTime + 1f;
                for (int z = 0; z < grid.Height; z++)
                    for (int x = 0; x < grid.Width; x++)
                    {
                        var s = grid.Get(x, z);
                        _base[z * grid.Width + x] = grid.IsRememberedEdge(x, z) ? new Color32(0xFF, 0x5A, 0x5F, 0xFF)
                            : s == CellState.Occupied ? new Color32(0xE9, 0xEE, 0xF5, 0xFF)
                            : s == CellState.Free ? new Color32(0x24, 0x2C, 0x36, 0xFF) : new Color32(0x0E, 0x11, 0x16, 0xFF);
                    }
            }
            {
                System.Array.Copy(_base, _px, _px.Length);
                Path(grid, bb.CurrentPath);
                Dot(grid, bb.Pose.Position, new Color32(0xFF, 0x7A, 0x1A, 0xFF));   // the robot's own estimate
                if (debug && SimulationOracle.Instance != null)
                    Dot(grid, SimulationOracle.Instance.TruePose.Position, new Color32(0x3D, 0xDC, 0x97, 0xFF));   // GROUND TRUTH: debug display only, never fed back
                _tex.SetPixels32(_px);
                _tex.Apply(false);
            }
        }

        void Path(OccupancyGrid g, IReadOnlyList<Vector2> path)
        {
            if (path == null) return;
            foreach (var w in path) Put(g, w, new Color32(0xFF, 0xC1, 0x45, 0xFF));
        }

        void Dot(OccupancyGrid g, Vector2 p, Color32 c)
        {
            var cell = g.ToCell(p);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (g.InBounds(cell.x + dx, cell.y + dz)) _px[(cell.y + dz) * g.Width + cell.x + dx] = c;
        }

        void Put(OccupancyGrid g, Vector2 p, Color32 c)
        {
            var cell = g.ToCell(p);
            if (g.InBounds(cell.x, cell.y)) _px[cell.y * g.Width + cell.x] = c;
        }
    }
}
