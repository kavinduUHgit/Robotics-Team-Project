using System.Collections.Generic;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// The robot's own map of the desk with its estimated position and path. The grid layer is redrawn only when the map
    /// changes (its version), the pose / path overlay at <see cref="MapHz"/>.
    /// </summary>
    public class MapView
    {
        const int MapPx = 148;
        const float MapHz = 5f;
        readonly ControlPanelV2 _p;
        readonly Image _map;
        Texture2D _tex;
        Color32[] _px, _base;
        int _mapVersion = -1;
        float _nextMap, _nextBase;

        /// <summary>Build a "Map" section in <paramref name="parent"/>.</summary>
        public MapView(ControlPanelV2 p, VisualElement parent)
        {
            _p = p;
            var section = UiKit.Section(parent, "Map");
            section.name = "minimap-panel";
            _map = new Image { scaleMode = ScaleMode.ScaleToFit };
            _map.style.width = _map.style.height = MapPx;
            section.Add(_map);
        }

        /// <summary>Redraw if due; <paramref name="debug"/> adds the true position.</summary>
        public void Refresh(bool debug)
        {
            if (Time.unscaledTime < _nextMap) return;
            _nextMap = Time.unscaledTime + 1f / MapHz;
            Draw(debug);
        }

        void Draw(bool debug)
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
