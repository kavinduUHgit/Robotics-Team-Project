using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// A* on the cost map (8-connected, no corner cutting), then line-of-sight smoothing.
    /// If the robot is already inside an inflated zone (it just backed off an obstacle) it may
    /// leave it at a penalty; a blocked goal is moved to the nearest passable cell nearby.
    /// </summary>
    public class AStarPlanner
    {
        const float Diagonal = 1.41421356f;
        const float EscapePenalty = 20f;     // per cell, to leave an inflated zone the robot is already in

        readonly CostMap _map;
        readonly NavConfig _cfg;
        readonly MinHeap _open = new MinHeap();
        float[] _g;
        int[] _parent;
        bool[] _closed;

        /// <summary>Why the last plan failed (or "ok").</summary>
        public string LastResult { get; private set; } = "ok";

        /// <summary>Nodes expanded by the last plan (for the HUD/tests).</summary>
        public int LastExpansions { get; private set; }

        /// <summary>Create a planner over a cost map.</summary>
        public AStarPlanner(CostMap map, NavConfig cfg)
        {
            _map = map;
            _cfg = cfg;
        }

        /// <summary>
        /// Plan from start to goal (world, m). Returns waypoints (start excluded, goal last) or null.
        /// If there is no way, or only one far longer than the straight line, look for a tight way through (see
        /// <see cref="CostMap.Squeeze"/>): blurred marks closed the gap in the middle of the desk, and the robot went all round
        /// it, four metres on a 1.4 m desk, and got stuck on the way. If edges remembered from an earlier session leave no route, plan once more with them as
        /// "avoid if you can": they may be wrong, and the cliff sensors still guard the real edge.
        /// </summary>
        public List<Vector2> Plan(Vector2 start, Vector2 goal)
        {
            var path = PlanOnce(start, goal);
            if (_map.FallbackMode) return path;
            string why = LastResult;
            float straight = Vector2.Distance(start, goal), length = path != null ? Length(start, path) : float.PositiveInfinity;
            if (length > straight * _cfg.longDetourFactor && length > straight + _cfg.longDetourMin)
            {
                List<Vector2> tight;
                _map.Squeeze = true;
                try { tight = PlanOnce(start, goal); }
                finally { _map.Squeeze = false; }
                if (tight != null && Length(start, tight) * _cfg.longDetourFactor < length) { LastResult = "ok (a tight way through)"; return tight; }
                LastResult = why;
            }
            if (path != null) return path;
            _map.FallbackMode = true;
            try { path = PlanOnce(start, goal); }
            finally { _map.FallbackMode = false; }
            LastResult = path != null ? "ok (through remembered edges or low objects: no other way)" : why;
            return path;
        }

        static float Length(Vector2 start, List<Vector2> path)
        {
            float sum = 0f;
            foreach (var p in path) { sum += Vector2.Distance(start, p); start = p; }
            return sum;
        }

        List<Vector2> PlanOnce(Vector2 start, Vector2 goal)
        {
            var grid = _map.Grid;
            int n = grid.Width * grid.Height;
            if (_g == null || _g.Length != n) { _g = new float[n]; _parent = new int[n]; _closed = new bool[n]; }
            var s = grid.ToCell(start);
            var g = grid.ToCell(goal);
            if (!grid.InBounds(s.x, s.y) || !grid.InBounds(g.x, g.y)) { LastResult = "outside the map"; return null; }
            if (_map.IsBlocked(g.x, g.y) && !NearestFree(g, out g)) { LastResult = "the goal is blocked"; return null; }

            float escapeR = (_cfg.robotRadius + _cfg.edgeMargin) / grid.CellSize + 1f;
            for (int i = 0; i < n; i++) { _g[i] = float.PositiveInfinity; _parent[i] = -1; _closed[i] = false; }
            _open.Clear();
            int si = s.x + s.y * grid.Width, gi = g.x + g.y * grid.Width;
            _g[si] = 0f;
            _open.Push(si, Heuristic(s, g));
            LastExpansions = 0;
            while (_open.Count > 0)
            {
                int cur = _open.Pop(out _);
                if (_closed[cur]) continue;
                _closed[cur] = true;
                if (cur == gi) break;
                if (++LastExpansions > _cfg.maxExpansions) { LastResult = "search too large"; return null; }
                int cx = cur % grid.Width, cz = cur / grid.Width;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cx + dx, nz = cz + dz;
                    if (!grid.InBounds(nx, nz)) continue;
                    int ni = nx + nz * grid.Width;
                    if (_closed[ni]) continue;
                    float cost = StepCost(nx, nz, s, escapeR);
                    if (float.IsPositiveInfinity(cost)) continue;
                    // No squeezing diagonally between two blocked cells.
                    if (dx != 0 && dz != 0 && (float.IsPositiveInfinity(StepCost(cx + dx, cz, s, escapeR))
                                               || float.IsPositiveInfinity(StepCost(cx, cz + dz, s, escapeR)))) continue;
                    float ng = _g[cur] + cost * (dx != 0 && dz != 0 ? Diagonal : 1f);
                    if (ng >= _g[ni]) continue;
                    _g[ni] = ng;
                    _parent[ni] = cur;
                    _open.Push(ni, ng + Heuristic(new Vector2Int(nx, nz), g));
                }
            }
            if (!_closed[gi]) { LastResult = "no path"; return null; }

            var cells = new List<Vector2>();
            for (int c = gi; c != -1 && c != si; c = _parent[c]) cells.Add(grid.CellCentre(c % grid.Width, c / grid.Width));
            cells.Reverse();
            if (cells.Count > 0) cells[cells.Count - 1] = _map.IsBlocked(goal) ? cells[cells.Count - 1] : goal;
            LastResult = "ok";
            return Smooth(start, cells);
        }

        float StepCost(int ix, int iz, Vector2Int start, float escapeR)
        {
            float c = _map.Cost(ix, iz);
            if (!float.IsPositiveInfinity(c)) return c;
            // Inside an inflated zone near the start: allowed (at a price) so the robot can get out,
            // but never onto a cell that is itself an obstacle or an edge.
            var state = _map.Grid.Get(ix, iz);
            if (state == CellState.Occupied || state == CellState.Edge) return float.PositiveInfinity;
            return WithinEscape(ix, iz, start, escapeR) ? EscapePenalty : float.PositiveInfinity;
        }

        static bool WithinEscape(int ix, int iz, Vector2Int start, float escapeR) =>
            (ix - start.x) * (ix - start.x) + (iz - start.y) * (iz - start.y) <= escapeR * escapeR;

        static float Heuristic(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dz = Mathf.Abs(a.y - b.y);
            return Mathf.Max(dx, dz) + (Diagonal - 1f) * Mathf.Min(dx, dz);
        }

        bool NearestFree(Vector2Int from, out Vector2Int found)
        {
            int r = Mathf.CeilToInt(_cfg.robotRadius * 2f / _map.Grid.CellSize);
            float best = float.MaxValue;
            found = from;
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int d2 = dx * dx + dz * dz;
                if (d2 >= best || _map.IsBlocked(from.x + dx, from.y + dz)) continue;
                best = d2;
                found = new Vector2Int(from.x + dx, from.y + dz);
            }
            return best < float.MaxValue;
        }

        List<Vector2> Smooth(Vector2 start, List<Vector2> cells)
        {
            var result = new List<Vector2>();
            var anchor = start;
            int i = 0;
            while (i < cells.Count)
            {
                // Jump to the furthest waypoint still in plain sight, without crossing dearer ground
                // than the A* path itself used at either end of the jump.
                int j = cells.Count - 1;
                for (; j > i; j--)
                {
                    float limit = Mathf.Max(CostAt(anchor), CostAt(cells[j]));
                    if (_map.LineClear(anchor, cells[j], limit)) break;
                }
                result.Add(cells[j]);
                anchor = cells[j];
                i = j + 1;
            }
            return result;
        }

        float CostAt(Vector2 p)
        {
            var c = _map.Grid.ToCell(p);
            float cost = _map.Cost(c.x, c.y);
            return float.IsPositiveInfinity(cost) ? EscapePenalty : cost;
        }
    }
}
