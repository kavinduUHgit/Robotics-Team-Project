using System.Collections.Generic;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Bottom row: timers / alarms / reminders with cancel, colour-coded event log, minimap.</summary>
    public class BottomView
    {
        const int LogLines = 9, MapPx = 128;
        readonly ControlPanelV2 _p;
        readonly VisualElement _timers, _log;
        readonly Image _map;
        Texture2D _tex;
        Color32[] _px;
        int _logCount = -1;
        string _timerKey = "";

        /// <summary>Build into the bottom row.</summary>
        public BottomView(ControlPanelV2 p, VisualElement row)
        {
            _p = p;
            _timers = UiKit.Section(row, "Timers · alarms · reminders");
            _log = UiKit.Section(row, "Events");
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
            Log();
            Map(debug);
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
            foreach (var r in panel.Reminders) Item("📌", r, null, (string)r["when"] ?? "");
            if (_timers.childCount == 1) UiKit.Label(_timers, "nothing scheduled", "muted");
        }

        void Item(string icon, JObject o, string kind, string detail)
        {
            var row = UiKit.Row(_timers);
            string label = (string)o["label"] ?? (string)o["text"] ?? "";
            var l = UiKit.Label(row, $"{icon} {label}  {detail}");
            l.AddToClassList("grow");
            if (kind != null) row.Add(new Button(() => _p.bridge.SendUi("timers", $"cancel:{kind}:{label}")) { text = "cancel" });
        }

        static string Fmt(int s) => s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";

        void Log()
        {
            var h = EventBus.History;
            if (h.Count == _logCount) return;
            _logCount = h.Count;
            while (_log.childCount > 1) _log.RemoveAt(1);
            for (int i = Mathf.Max(0, h.Count - LogLines); i < h.Count; i++)
            {
                var e = h[i];
                var l = UiKit.Label(_log, $"{e.Time,7:0.0}  {e.Code}  {e.Message}", "log-line");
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
                _map.image = _tex;
            }
            // Redrawn every refresh: the pose dots move even when the grid itself has not changed.
            {
                for (int z = 0; z < grid.Height; z++)
                    for (int x = 0; x < grid.Width; x++)
                    {
                        var s = grid.Get(x, z);
                        _px[z * grid.Width + x] = grid.IsRememberedEdge(x, z) ? new Color32(0xFF, 0x5A, 0x5F, 0xFF)
                            : s == CellState.Occupied ? new Color32(0xE9, 0xEE, 0xF5, 0xFF)
                            : s == CellState.Free ? new Color32(0x24, 0x2C, 0x36, 0xFF) : new Color32(0x0E, 0x11, 0x16, 0xFF);
                    }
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
