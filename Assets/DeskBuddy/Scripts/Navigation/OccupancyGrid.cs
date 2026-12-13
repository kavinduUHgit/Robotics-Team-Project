using System;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// 2 cm occupancy grid over an area larger than the desk (the robot does not know the desk size).
    /// Sonar updates log-odds (free along the beam, occupied at the echo); cliff detections set a
    /// permanent "edge" flag; bumps that the sonar cannot see (a phone lying flat) set a "bump" flag;
    /// cells the robot drove over are "visited". Everything is in the robot's own map frame, placed
    /// with its odometry pose estimate.
    /// </summary>
    public class OccupancyGrid
    {
        /// <summary>Log-odds are stored in memory as sbyte = round(L × this).</summary>
        public const float LogOddsScale = 16f;

        const byte FlagEdge = 1, FlagBump = 2, FlagVisited = 4;

        readonly NavConfig _cfg;
        readonly float[] _logOdds;
        readonly byte[] _flags;

        /// <summary>Cells in X.</summary>
        public int Width { get; }
        /// <summary>Cells in Z.</summary>
        public int Height { get; }
        /// <summary>Cell size (m).</summary>
        public float CellSize { get; }
        /// <summary>World position of the grid's minimum corner (x, z).</summary>
        public Vector2 Min { get; }
        /// <summary>Goes up on every change that can affect planning (edges, bumps, occupancy flips).</summary>
        public int Version { get; private set; }

        /// <summary>Create an empty (all unknown) grid from the navigation config.</summary>
        public OccupancyGrid(NavConfig cfg)
        {
            _cfg = cfg;
            CellSize = cfg.cellSize;
            Min = cfg.gridMin;
            Width = Mathf.CeilToInt((cfg.gridMax.x - cfg.gridMin.x) / CellSize);
            Height = Mathf.CeilToInt((cfg.gridMax.y - cfg.gridMin.y) / CellSize);
            _logOdds = new float[Width * Height];
            _flags = new byte[Width * Height];
        }

        /// <summary>True if (ix, iz) is inside the grid.</summary>
        public bool InBounds(int ix, int iz) => ix >= 0 && iz >= 0 && ix < Width && iz < Height;

        /// <summary>Cell index of a world point (may be out of bounds).</summary>
        public Vector2Int ToCell(Vector2 p) =>
            new Vector2Int(Mathf.FloorToInt((p.x - Min.x) / CellSize), Mathf.FloorToInt((p.y - Min.y) / CellSize));

        /// <summary>World centre of a cell.</summary>
        public Vector2 CellCentre(int ix, int iz) => new Vector2(Min.x + (ix + 0.5f) * CellSize, Min.y + (iz + 0.5f) * CellSize);

        /// <summary>What the robot believes about a cell (out of bounds counts as unknown).</summary>
        public CellState Get(int ix, int iz)
        {
            if (!InBounds(ix, iz)) return CellState.Unknown;
            int i = ix + iz * Width;
            if ((_flags[i] & FlagEdge) != 0) return CellState.Edge;
            if ((_flags[i] & FlagBump) != 0 || _logOdds[i] > _cfg.occupiedThreshold) return CellState.Occupied;
            if ((_flags[i] & FlagVisited) != 0 || _logOdds[i] < -_cfg.occupiedThreshold) return CellState.Free;
            return CellState.Unknown;
        }

        /// <summary>True if the robot has driven over this cell.</summary>
        public bool Visited(int ix, int iz) => InBounds(ix, iz) && (_flags[ix + iz * Width] & FlagVisited) != 0;

        /// <summary>Raw log-odds of a cell (0 = unknown).</summary>
        public float LogOdds(int ix, int iz) => InBounds(ix, iz) ? _logOdds[ix + iz * Width] : 0f;

        /// <summary>
        /// Sonar reading from a sensor at <paramref name="origin"/> pointing along <paramref name="heading"/>:
        /// cells along the beam become more free, the echo cell more occupied. Without an echo, the beam
        /// is only trusted to <see cref="NavConfig.maxFreeRange"/>.
        /// </summary>
        public void UpdateSonar(Vector2 origin, float heading, float range, bool echo)
        {
            float freeTo = echo ? Mathf.Min(range, _cfg.maxFreeRange) : _cfg.maxFreeRange;
            var dir = new Vector2(Mathf.Sin(heading), Mathf.Cos(heading));
            int last = -1;
            float step = CellSize * 0.5f;
            var hitCell = ToCell(origin + dir * range);
            for (float d = 0f; d < freeTo; d += step)
            {
                var c = ToCell(origin + dir * d);
                if (!InBounds(c.x, c.y)) return;
                int i = c.x + c.y * Width;
                if (i == last || c == hitCell) continue;
                last = i;
                AddLogOdds(i, _cfg.logOddsFree);
            }
            if (!echo || range > _cfg.maxFreeRange) return;
            // The echo could have come from anywhere across the cone: mark the whole arc at that range.
            float half = _cfg.sonarMarkHalfAngle * Mathf.Deg2Rad;
            int arcSteps = Mathf.Max(1, Mathf.CeilToInt(2f * half * range / step));
            last = -1;
            for (int k = 0; k <= arcSteps; k++)
            {
                float a = heading - half + 2f * half * k / arcSteps;
                var c = ToCell(origin + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * range);
                if (!InBounds(c.x, c.y)) continue;
                int i = c.x + c.y * Width;
                if (i == last) continue;
                last = i;
                AddLogOdds(i, _cfg.logOddsOccupied);
            }
        }

        /// <summary>A cliff sensor saw no desk at this point: mark a desk edge (permanent until forgotten).</summary>
        public void MarkEdge(Vector2 p) => SetFlag(p, 0f, FlagEdge);

        /// <summary>The robot bumped into something the sonar can't see: mark it as an obstacle.</summary>
        public void MarkBump(Vector2 p, float radius) => SetFlag(p, radius, FlagBump);

        /// <summary>The robot is standing here: the cells under it are free and visited.</summary>
        public void MarkVisited(Vector2 p, float radius)
        {
            ForDisc(p, radius, i =>
            {
                _flags[i] |= FlagVisited;
                if (_logOdds[i] > 0f) { _logOdds[i] = 0f; Version++; }
            });
        }

        /// <summary>Tests only (assumeDeskBoundsKnown): put the desk outline in as edges.</summary>
        public void AddKnownBounds(Vector2 min, Vector2 max)
        {
            for (float x = min.x; x <= max.x; x += CellSize * 0.5f)
            {
                MarkEdge(new Vector2(x, min.y - CellSize * 0.5f));
                MarkEdge(new Vector2(x, max.y + CellSize * 0.5f));
            }
            for (float z = min.y; z <= max.y; z += CellSize * 0.5f)
            {
                MarkEdge(new Vector2(min.x - CellSize * 0.5f, z));
                MarkEdge(new Vector2(max.x + CellSize * 0.5f, z));
            }
        }

        /// <summary>Forget everything (all cells back to unknown).</summary>
        public void Clear()
        {
            Array.Clear(_logOdds, 0, _logOdds.Length);
            Array.Clear(_flags, 0, _flags.Length);
            Version++;
        }

        /// <summary>Counts for the HUD and tests: cells driven over, and cells known (not unknown).</summary>
        public void Count(out int visited, out int known)
        {
            visited = known = 0;
            for (int iz = 0; iz < Height; iz++)
            for (int ix = 0; ix < Width; ix++)
            {
                if (Visited(ix, iz)) visited++;
                if (Get(ix, iz) != CellState.Unknown) known++;
            }
        }

        /// <summary>Export for saving.</summary>
        public GridData ToData()
        {
            var q = new byte[_logOdds.Length];
            for (int i = 0; i < q.Length; i++)
                q[i] = (byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(_logOdds[i] * LogOddsScale), sbyte.MinValue, sbyte.MaxValue);
            return new GridData
            {
                width = Width, height = Height, cellSize = CellSize, minX = Min.x, minZ = Min.y,
                logOdds = Convert.ToBase64String(q), flags = Convert.ToBase64String(_flags)
            };
        }

        /// <summary>Import a saved grid. Returns false (and leaves the grid empty) if it doesn't match this layout.</summary>
        public bool FromData(GridData d)
        {
            if (d == null || d.width != Width || d.height != Height || !Mathf.Approximately(d.cellSize, CellSize)
                || !Mathf.Approximately(d.minX, Min.x) || !Mathf.Approximately(d.minZ, Min.y)) return false;
            var q = Convert.FromBase64String(d.logOdds ?? "");
            var f = Convert.FromBase64String(d.flags ?? "");
            if (q.Length != _logOdds.Length || f.Length != _flags.Length) return false;
            for (int i = 0; i < q.Length; i++) _logOdds[i] = (sbyte)q[i] / LogOddsScale;
            Array.Copy(f, _flags, f.Length);
            Version++;
            return true;
        }

        void AddLogOdds(int i, float delta)
        {
            var before = _logOdds[i] > _cfg.occupiedThreshold;
            _logOdds[i] = Mathf.Clamp(_logOdds[i] + delta, -_cfg.logOddsClamp, _cfg.logOddsClamp);
            if (before != _logOdds[i] > _cfg.occupiedThreshold) Version++;
        }

        void SetFlag(Vector2 p, float radius, byte flag)
        {
            ForDisc(p, radius, i =>
            {
                if ((_flags[i] & flag) != 0) return;
                _flags[i] |= flag;
                Version++;
            });
        }

        void ForDisc(Vector2 p, float radius, Action<int> act)
        {
            var c = ToCell(p);
            int r = Mathf.CeilToInt(radius / CellSize);
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int ix = c.x + dx, iz = c.y + dz;
                if (!InBounds(ix, iz)) continue;
                if (Vector2.Distance(CellCentre(ix, iz), p) > radius + CellSize * 0.5f) continue;
                act(ix + iz * Width);
            }
        }
    }
}
