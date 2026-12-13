using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Planning costs derived from the occupancy grid: obstacles inflated by the robot radius,
    /// learnt edges by the radius plus an edge margin (both impassable), and a per-cell cost
    /// that prefers cells driven before over ones only seen, and those over unknown ones.
    /// Remembered low objects (below the sonar beam) add one keep-out rectangle each.
    /// Rebuilt only when the grid or the keep-outs change.
    /// </summary>
    public class CostMap
    {
        /// <summary>Cost of an impassable cell.</summary>
        public const float Blocked = float.PositiveInfinity;

        readonly OccupancyGrid _grid;
        readonly NavConfig _cfg;
        readonly float[] _cost;
        int _builtVersion = -1;
        readonly System.Collections.Generic.List<Vector4> _keepOuts = new System.Collections.Generic.List<Vector4>();
        int _keepOutVersion, _builtKeepOutVersion = -1;

        /// <summary>The grid this cost map is built on.</summary>
        public OccupancyGrid Grid => _grid;

        /// <summary>Create a cost map for a grid.</summary>
        public CostMap(OccupancyGrid grid, NavConfig cfg)
        {
            _grid = grid;
            _cfg = cfg;
            _cost = new float[grid.Width * grid.Height];
        }

        /// <summary>Cost to enter a cell (1 = cheapest, <see cref="Blocked"/> = impassable, out of bounds = blocked).</summary>
        public float Cost(int ix, int iz)
        {
            Refresh();
            return _grid.InBounds(ix, iz) ? _cost[ix + iz * _grid.Width] : Blocked;
        }

        /// <summary>True if the robot's centre may not be in this cell.</summary>
        public bool IsBlocked(int ix, int iz) => float.IsPositiveInfinity(Cost(ix, iz));

        /// <summary>True if the robot's centre may not be at this world point.</summary>
        public bool IsBlocked(Vector2 p)
        {
            var c = _grid.ToCell(p);
            return IsBlocked(c.x, c.y);
        }

        /// <summary>True if the straight segment a→b only crosses passable cells no dearer than <paramref name="maxCost"/>.</summary>
        public bool LineClear(Vector2 a, Vector2 b, float maxCost = Blocked)
        {
            float len = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / (_grid.CellSize * 0.5f)));
            for (int i = 0; i <= steps; i++)
            {
                var c = _grid.ToCell(Vector2.Lerp(a, b, i / (float)steps));
                float cost = Cost(c.x, c.y);
                if (float.IsPositiveInfinity(cost) || cost > maxCost) return false;
            }
            return true;
        }

        /// <summary>
        /// Replace the keep-out rectangles: (x, z, half-width x, half-depth z) in metres, grown by
        /// the robot radius. Used for objects the camera has placed but the sonar can't see.
        /// </summary>
        public void SetKeepOuts(System.Collections.Generic.IReadOnlyList<Vector4> boxes)
        {
            bool same = boxes.Count == _keepOuts.Count;
            for (int i = 0; same && i < boxes.Count; i++) same = boxes[i] == _keepOuts[i];
            if (same) return;
            _keepOuts.Clear();
            _keepOuts.AddRange(boxes);
            _keepOutVersion++;
        }

        void Refresh()
        {
            if (_builtVersion == _grid.Version && _builtKeepOutVersion == _keepOutVersion) return;
            _builtVersion = _grid.Version;
            _builtKeepOutVersion = _keepOutVersion;
            int w = _grid.Width, h = _grid.Height;
            for (int iz = 0; iz < h; iz++)
            for (int ix = 0; ix < w; ix++)
            {
                var s = _grid.Get(ix, iz);
                _cost[ix + iz * w] = _grid.Visited(ix, iz) ? 1f
                    : s == CellState.Free ? _cfg.seenFreeCost
                    : _cfg.unknownCost;
            }
            float obstacleR = _cfg.robotRadius;
            float edgeR = _cfg.robotRadius + _cfg.edgeMargin;
            for (int iz = 0; iz < h; iz++)
            for (int ix = 0; ix < w; ix++)
            {
                var s = _grid.Get(ix, iz);
                if (s == CellState.Occupied) { Inflate(ix, iz, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost); Inflate(ix, iz, obstacleR, Blocked); }
                else if (s == CellState.Edge) { Inflate(ix, iz, edgeR + _cfg.clearanceMargin, _cfg.clearanceCost); Inflate(ix, iz, edgeR, Blocked); }
            }
            foreach (var k in _keepOuts)
            {
                InflateBox(k, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost);
                InflateBox(k, obstacleR, Blocked);
            }
        }

        // Raise cells within a rectangle grown by a margin to at least the given cost.
        void InflateBox(Vector4 k, float grow, float cost)
        {
            var lo = _grid.ToCell(new Vector2(k.x - k.z - grow, k.y - k.w - grow));
            var hi = _grid.ToCell(new Vector2(k.x + k.z + grow, k.y + k.w + grow));
            for (int iz = lo.y; iz <= hi.y; iz++)
            for (int ix = lo.x; ix <= hi.x; ix++)
            {
                if (!_grid.InBounds(ix, iz)) continue;
                int i = ix + iz * _grid.Width;
                if (_cost[i] < cost) _cost[i] = cost;
            }
        }

        // Raise cells within the radius to at least the given cost (Blocked = impassable). Soft
        // clearance first, then the hard keep-out, so paths keep some distance when they can.
        void Inflate(int cx, int cz, float radius, float cost)
        {
            int r = Mathf.CeilToInt(radius / _grid.CellSize);
            float r2 = (radius / _grid.CellSize) * (radius / _grid.CellSize);
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dz * dz > r2) continue;
                int ix = cx + dx, iz = cz + dz;
                if (!_grid.InBounds(ix, iz)) continue;
                int i = ix + iz * _grid.Width;
                if (_cost[i] < cost) _cost[i] = cost;
            }
        }
    }
}
