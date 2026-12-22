using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Planning costs derived from the occupancy grid: obstacles are walls out to the robot's
    /// half-width and dear out to its radius (it fits there only driving straight); edges are walls
    /// out to the radius plus an edge margin. Single bump marks are "avoid if you can"; so, when there
    /// is no other way, are remembered edges and confirmed low objects (see <see cref="FallbackMode"/>). A per-cell cost
    /// prefers cells driven before over ones only seen, and those over unknown ones. Objects the
    /// camera placed, and the robot's own dock, add keep-out rectangles.
    /// Rebuilt only when the grid, the keep-outs or the mode change.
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
        readonly System.Collections.Generic.List<Vector4> _extents = new System.Collections.Generic.List<Vector4>();
        readonly System.Collections.Generic.List<Vector2> _detours = new System.Collections.Generic.List<Vector2>();
        int _keepOutVersion, _builtKeepOutVersion = -1;
        // Keep-outs that never change in a session (the robot's own dock), kept apart from the
        // per-frame object keep-outs so SetKeepOuts can't wipe them.
        readonly System.Collections.Generic.List<Vector4> _fixedKeepOuts = new System.Collections.Generic.List<Vector4>();

        bool _fallbackMode;

        /// <summary>
        /// Fallback planning, when the normal plan finds no route. Edges remembered from an earlier
        /// session (not seen again yet), low objects the ToF saw and spots bumped twice are walls
        /// normally; in this mode they only cost <see cref="NavConfig.bumpCost"/>, so marks placed from a
        /// drifted pose can't wall the robot in (the cliff sensors and stall detection still guard it).
        /// This session's ToF edges stay walls even then: they are often the only warning of the real
        /// edge (softening them sent the robot along the desk's edge until a wheel went over).
        /// </summary>
        public bool FallbackMode
        {
            get => _fallbackMode;
            set { if (_fallbackMode != value) { _fallbackMode = value; _builtVersion = -1; } }
        }

        bool _squeeze;

        /// <summary>
        /// Plan with the hard limit round obstacles at <see cref="NavConfig.squeezeRadius"/>, for a gap that map blur has closed.
        /// Edges keep their full margin, and the band in between stays dear, so the route runs down the middle of the gap.
        /// </summary>
        public bool Squeeze
        {
            get => _squeeze;
            set { if (_squeeze != value) { _squeeze = value; _builtVersion = -1; } }
        }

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
        /// <summary>
        /// True if the straight line avoids walls and known bump marks (cost below
        /// <see cref="NavConfig.bumpCost"/>): for "can I just drive there?" checks.
        /// </summary>
        public bool LineSafe(Vector2 a, Vector2 b) => LineClear(a, b, _cfg.bumpCost - 0.01f);

        /// <summary>True if the whole body fits along the line with room to turn (no wall, bump or tight cell).</summary>
        public bool LineRoomy(Vector2 a, Vector2 b) => LineClear(a, b, _cfg.tightCost - 0.01f);

        /// <summary>
        /// The nearest thing within <paramref name="radius"/> of <paramref name="p"/> that the robot must not
        /// touch: an obstacle, bump or low-object mark, an edge, or a keep-out box (the box itself, not
        /// its inflation; an object's possible extent counts too). Used before turning on the spot.
        /// </summary>
        public bool NearestHazard(Vector2 p, float radius, out Vector2 where)
        {
            where = default;
            float best = float.MaxValue;
            var lo = _grid.ToCell(p - Vector2.one * radius);
            var hi = _grid.ToCell(p + Vector2.one * radius);
            for (int iz = lo.y; iz <= hi.y; iz++)
            for (int ix = lo.x; ix <= hi.x; ix++)
            {
                var s = _grid.Get(ix, iz);
                if (s != CellState.Occupied && s != CellState.Edge) continue;
                var c = _grid.CellCentre(ix, iz);
                float d = Vector2.Distance(c, p);
                if (d <= radius && d < best) { best = d; where = c; }
            }
            foreach (var list in new[] { _keepOuts, _extents, _fixedKeepOuts })
                foreach (var k in list)
                {
                    var c = new Vector2(Mathf.Clamp(p.x, k.x - k.z, k.x + k.z), Mathf.Clamp(p.y, k.y - k.w, k.y + k.w));
                    float d = Vector2.Distance(c, p);
                    if (d <= radius && d < best) { best = d; where = c; }
                }
            return best < float.MaxValue;
        }

        /// <summary>True if the cell is a wall or a known bump: worth replanning around.</summary>
        public bool IsAvoided(Vector2 p)
        {
            var c = _grid.ToCell(p);
            return Cost(c.x, c.y) >= _cfg.bumpCost;
        }

        /// <summary>
        /// Add a fixed keep-out: a box given in a frame at <paramref name="origin"/> facing
        /// <paramref name="heading"/> (rad) as (ahead m, right m, half-length m, half-width m).
        /// Stored as its axis-aligned bounds in the map frame.
        /// </summary>
        public void AddFixedKeepOut(Pose2D origin, Vector4 box)
        {
            var fwd = origin.Forward;
            var right = new Vector2(fwd.y, -fwd.x);
            var centre = origin.Position + fwd * box.x + right * box.y;
            float hx = Mathf.Abs(fwd.x) * box.z + Mathf.Abs(right.x) * box.w;
            float hz = Mathf.Abs(fwd.y) * box.z + Mathf.Abs(right.y) * box.w;
            _fixedKeepOuts.Add(new Vector4(centre.x, centre.y, hx, hz));
            _keepOutVersion++;
        }

        /// <summary>
        /// Replace the object keep-outs (map-frame boxes: centre x, centre z, half x, half z): walls,
        /// as obstacles are. <paramref name="extents"/>: where the objects may also reach (their
        /// orientation unknown), dear but passable, like the tight band.
        /// </summary>
        public void SetKeepOuts(System.Collections.Generic.IReadOnlyList<Vector4> boxes,
                                System.Collections.Generic.IReadOnlyList<Vector4> extents = null)
        {
            bool changed = Replace(_keepOuts, boxes);
            changed |= Replace(_extents, extents);
            if (changed) _keepOutVersion++;
        }

        /// <summary>
        /// "I got stuck here": avoid this spot for the rest of the current command. Without it a
        /// replan after a failed attempt found the very same route and the robot tried it again and
        /// again. Not a wall (if there is no other way the planner may still go there); the oldest
        /// is dropped beyond <see cref="NavConfig.maxDetours"/>.
        /// </summary>
        public void AddDetour(Vector2 at)
        {
            if (_detours.Count >= _cfg.maxDetours) _detours.RemoveAt(0);
            _detours.Add(at);
            _keepOutVersion++;
        }

        /// <summary>Forget the stuck spots (a new command starts).</summary>
        public void ClearDetours()
        {
            if (_detours.Count == 0) return;
            _detours.Clear();
            _keepOutVersion++;
        }

        /// <summary>Stuck spots being avoided in this command.</summary>
        public int DetourCount => _detours.Count;

        static bool Replace(System.Collections.Generic.List<Vector4> list, System.Collections.Generic.IReadOnlyList<Vector4> with)
        {
            int n = with?.Count ?? 0;
            bool same = n == list.Count;
            for (int i = 0; same && i < n; i++) same = with[i] == list[i];
            if (same) return false;
            list.Clear();
            for (int i = 0; i < n; i++) list.Add(with[i]);
            return true;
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
            float wallR = _squeeze || _fallbackMode ? Mathf.Min(_cfg.squeezeRadius, _cfg.inscribedRadius) : _cfg.inscribedRadius;
            float edgeR = _cfg.robotRadius + _cfg.edgeMargin;
            for (int iz = 0; iz < h; iz++)
            for (int ix = 0; ix < w; ix++)
            {
                var s = _grid.Get(ix, iz);
                // A single bump mark (the sonar never saw anything there): expensive, not a wall. It was
                // placed from a pose that may have drifted, so it must not cut the robot off. A low object
                // the ToF saw, or a spot bumped twice, is a wall like any obstacle (dear-only, the planner
                // kept sending the robot back into the same pocket); in the fallback plan, soft again.
                if (s == CellState.Occupied && _grid.IsBumpOnly(ix, iz) && (_fallbackMode || !_grid.IsConfirmedLow(ix, iz)))
                {
                    Inflate(ix, iz, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost);
                    Inflate(ix, iz, obstacleR, _cfg.bumpCost);
                }
                else if (s == CellState.Occupied)
                {
                    Inflate(ix, iz, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost);
                    Inflate(ix, iz, obstacleR, _cfg.tightCost);
                    Inflate(ix, iz, wallR, Blocked);
                }
                else if (s == CellState.Edge)
                {
                    Inflate(ix, iz, edgeR + _cfg.clearanceMargin, _cfg.clearanceCost);
                    Inflate(ix, iz, edgeR, _fallbackMode && _grid.IsRememberedEdge(ix, iz) ? _cfg.bumpCost : Blocked);
                }
            }
            foreach (var k in _extents)
            {
                InflateBox(k, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost);
                InflateBox(k, obstacleR, _cfg.tightCost);
                // Where the robot would touch the object if it lies that way: avoid unless there is no
                // other way. Tight cost alone was cheaper than a detour, so routes went over the end
                // of a phone lying across them and the robot wedged against it. Still not a wall:
                // the object may lie the other way, and that keeps the corridor beside it open.
                InflateBox(k, _cfg.inscribedRadius, _cfg.bumpCost);
            }
            foreach (var k in _keepOuts) InflateKeepOut(k, obstacleR);
            foreach (var k in _fixedKeepOuts) InflateKeepOut(k, obstacleR);
            foreach (var d in _detours)
            {
                var c = _grid.ToCell(d);
                Inflate(c.x, c.y, _cfg.detourRadius, _cfg.detourCost);
            }
        }

        // A keep-out box: clearance band, then the "fits only going straight" band, then the hard limit.
        void InflateKeepOut(Vector4 k, float obstacleR)
        {
            InflateBox(k, obstacleR + _cfg.clearanceMargin, _cfg.clearanceCost);
            InflateBox(k, obstacleR, _cfg.tightCost);
            InflateBox(k, _cfg.inscribedRadius, Blocked);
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
