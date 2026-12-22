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

        // FlagSeenEdge: a desk edge the ToF inferred (no desk where there should be). Unlike a cliff
        // sensor's edge it is an inference from a tilted view, so a later clear view can take it back.
        // FlagOldEdge: an edge from an earlier session that no sensor has seen again yet. It counts as
        // an edge, but its pose may have been off, so it can be planned through as a last resort and a
        // clear view of desk there erases it.
        // FlagBumpAgain: bumped here a second time this session, so something really is there.
        // FlagOverhang: something the head would hit with clear desk under it (a low monitor). Seen only from a distance:
        // close up the ToF looks under it, so neither a free beam nor a view of the desk takes it back.
        const byte FlagEdge = 1, FlagBump = 2, FlagVisited = 4, FlagLow = 8, FlagSeenEdge = 16, FlagOldEdge = 32,
                   FlagBumpAgain = 64, FlagOverhang = 128;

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
            if ((_flags[i] & (FlagEdge | FlagSeenEdge | FlagOldEdge)) != 0) return CellState.Edge;
            if ((_flags[i] & (FlagBump | FlagLow | FlagOverhang)) != 0 || _logOdds[i] > _cfg.occupiedThreshold) return CellState.Occupied;
            if ((_flags[i] & FlagVisited) != 0 || _logOdds[i] < -_cfg.occupiedThreshold) return CellState.Free;
            return CellState.Unknown;
        }

        /// <summary>An edge only remembered from an earlier session: no sensor has seen it this session.</summary>
        public bool IsRememberedEdge(int ix, int iz)
        {
            if (!InBounds(ix, iz)) return false;
            byte f = _flags[ix + iz * Width];
            return (f & FlagOldEdge) != 0 && (f & (FlagEdge | FlagSeenEdge)) == 0;
        }

        /// <summary>
        /// A low obstacle the robot has good evidence for: the ToF saw it, or it bumped into the same
        /// spot twice. Planned round like any obstacle, while a single bump mark is only dear.
        /// </summary>
        public bool IsConfirmedLow(int ix, int iz)
        {
            if (!InBounds(ix, iz)) return false;
            return (_flags[ix + iz * Width] & (FlagLow | FlagBumpAgain | FlagOverhang)) != 0;
        }

        /// <summary>Occupied only because of a bump mark (the sonar hasn't confirmed anything there).</summary>
        public bool IsBumpOnly(int ix, int iz)
        {
            if (!InBounds(ix, iz)) return false;
            int i = ix + iz * Width;
            return (_flags[i] & (FlagBump | FlagLow | FlagOverhang)) != 0 && _logOdds[i] <= _cfg.occupiedThreshold;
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

        /// <summary>
        /// One narrow beam (LiDAR): cells along it become more free up to the return (or
        /// <paramref name="maxFree"/>), the return cell more occupied. No return: no update, because
        /// a dark or shiny surface also gives none, and "free" through it would be a lie.
        /// <paramref name="markHit"/> false: free space only (a return the caller knows is not an obstacle).
        /// <paramref name="freeLimit"/>: no free space beyond this, though the return still counts (a beam over something low).
        /// </summary>
        public void UpdateBeam(Vector2 origin, float angle, float range, float maxFree, bool markHit = true, float freeLimit = float.PositiveInfinity)
        {
            if (range <= 0f) return;
            var dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            var hitCell = ToCell(origin + dir * range);
            float freeTo = Mathf.Min(Mathf.Min(range, maxFree), freeLimit), step = CellSize * 0.5f;
            int last = -1;
            for (float d = 0f; d < freeTo; d += step)
            {
                var c = ToCell(origin + dir * d);
                if (!InBounds(c.x, c.y)) return;
                int i = c.x + c.y * Width;
                if (i == last || c == hitCell) continue;
                last = i;
                AddLogOdds(i, _cfg.logOddsFree);
            }
            if (markHit && range <= maxFree && InBounds(hitCell.x, hitCell.y))
                AddLogOdds(hitCell.x + hitCell.y * Width, _cfg.logOddsOccupied);
        }

        /// <summary>The ToF saw a low object here (too low for the LiDAR and sonar): avoid, like a bump mark.</summary>
        public void MarkLow(Vector2 p) => SetFlag(p, 0f, FlagLow);

        /// <summary>The ToF saw something here at head height with clear space under it: a wall for the head.</summary>
        public void MarkOverhang(Vector2 p) => SetFlag(p, 0f, FlagOverhang);

        /// <summary>A beam passed at head height from <paramref name="a"/> to <paramref name="b"/>: no overhang on the way.</summary>
        public void ClearOverhang(Vector2 a, Vector2 b)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / (CellSize * 0.5f));
            for (int k = 0; k <= steps; k++)
            {
                var c = ToCell(steps == 0 ? a : Vector2.Lerp(a, b, k / (float)steps));
                if (!InBounds(c.x, c.y)) return;
                int i = c.x + c.y * Width;
                if ((_flags[i] & FlagOverhang) == 0) continue;
                _flags[i] &= unchecked((byte)~FlagOverhang);
                Version++;
            }
        }

        /// <summary>
        /// The ToF saw bare desk here: a low-object mark, a ToF desk-edge mark or an edge remembered
        /// from an earlier session at this cell was wrong (or the thing moved). This session's
        /// cliff-sensor edges stay: those were felt, not inferred.
        /// </summary>
        public void ClearSeenDesk(Vector2 p)
        {
            var c = ToCell(p);
            if (!InBounds(c.x, c.y)) return;
            int i = c.x + c.y * Width;
            // Nothing stands here either: beams passing overhead no longer say so, so without this a mark made from a
            // drifted pose stayed for good, and after a few trips there was "no path" to the dock.
            if (_logOdds[i] > 0f) AddLogOdds(i, _cfg.logOddsFree);
            const byte inferred = FlagLow | FlagSeenEdge | FlagOldEdge;
            if ((_flags[i] & inferred) == 0) return;
            _flags[i] &= unchecked((byte)~inferred);
            Version++;
        }

        /// <summary>
        /// The ToF saw the desk end here: an edge mark that a later clear view can undo. Never on a
        /// cell the robot has driven over: it stood there, so there is desk there, whatever a tipped
        /// sensor says. (Single false edges in the middle of the desk, each walling off a 22 cm circle,
        /// were what left the planner with "no path" after a few trips.)
        /// </summary>
        public void MarkSeenEdge(Vector2 p)
        {
            var c = ToCell(p);
            if (Visited(c.x, c.y)) return;
            SetFlag(p, 0f, FlagSeenEdge);
        }

        /// <summary>A cliff sensor saw no desk at this point: mark a desk edge (permanent until forgotten).</summary>
        public void MarkEdge(Vector2 p) => SetFlag(p, 0f, FlagEdge);

        /// <summary>The robot bumped into something the sonar can't see: mark it as an obstacle.</summary>
        public void MarkBump(Vector2 p, float radius)
        {
            ForDisc(p, radius, i =>
            {
                byte add = (_flags[i] & FlagBump) != 0 ? FlagBumpAgain : FlagBump;
                if ((_flags[i] & add) != 0) return;
                _flags[i] |= add;
                Version++;
            });
        }

        /// <summary>The robot is standing here: the cells under it are free and visited.</summary>
        public void MarkVisited(Vector2 p, float radius)
        {
            ForDisc(p, radius, i =>
            {
                _flags[i] |= FlagVisited;
                if (_logOdds[i] > 0f) { _logOdds[i] = 0f; Version++; }
            });
            // The robot's centre just rolled over these cells, so nothing blocks them: wipe bump
            // marks there (a mark from a drifted pose, or a prop that has since been moved). Only
            // cells right under the centre, never the bumper zone where a new mark has just gone.
            var c = ToCell(p);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int ix = c.x + dx, iz = c.y + dz;
                if (!InBounds(ix, iz) || Vector2.Distance(CellCentre(ix, iz), p) > CellSize) continue;
                int i = ix + iz * Width;
                const byte wrong = FlagBump | FlagBumpAgain | FlagLow | FlagSeenEdge | FlagOldEdge | FlagOverhang;
                if ((_flags[i] & wrong) == 0) continue;
                _flags[i] &= unchecked((byte)~wrong);
                Version++;
            }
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

        /// <summary>
        /// Start a new session from a saved map. Obstacles (sonar, LiDAR, bump and low-object
        /// marks) are dropped: things on a desk get moved between sessions, and the LiDAR sees real
        /// ones again in its first scan. So are the ToF's inferred edges: it sees a real edge again
        /// from 20 cm away, and its false ones (a pitch error at the wrong moment) were walling off
        /// the middle of the desk session after session. Edges the cliff sensors felt stay, as
        /// "remembered" edges: still edges (the
        /// LiDAR can't see where the desk ends, so without them the planner would route off it), but
        /// a clear ToF view of desk there erases one, and when they leave no route the planner may
        /// cross them (see <see cref="CostMap.FallbackMode"/>), because each was placed with
        /// the pose estimate of its moment and one from a drifted pose would otherwise wall the robot
        /// in for good. <paramref name="dropEdges"/>: drop the edges too (a map saved by an older
        /// version, whose edges were recorded with since-fixed bugs). Free space and visited stay.
        /// Returns (obstacle cells dropped, edge cells remembered or dropped).
        /// </summary>
        public Vector2Int StartNewSession(bool dropEdges = false)
        {
            int dropped = 0, edges = 0;
            const byte obstacle = FlagBump | FlagBumpAgain | FlagLow | FlagSeenEdge | FlagOverhang, edge = FlagEdge | FlagOldEdge;
            for (int i = 0; i < _flags.Length; i++)
            {
                if ((_flags[i] & obstacle) != 0 || _logOdds[i] > 0f) dropped++;
                bool wasEdge = (_flags[i] & edge) != 0;
                if (wasEdge) edges++;
                _flags[i] &= unchecked((byte)~(obstacle | edge));
                if (wasEdge && !dropEdges) _flags[i] |= FlagOldEdge;
                if (_logOdds[i] > 0f) _logOdds[i] = 0f;
            }
            Version++;
            return new Vector2Int(dropped, edges);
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
                // The cell holding p always counts: with a small radius, p near a cell corner is
                // further than half a cell from every centre, and the mark would be lost.
                if ((dx != 0 || dz != 0) && Vector2.Distance(CellCentre(ix, iz), p) > radius + CellSize * 0.5f) continue;
                act(ix + iz * Width);
            }
        }
    }
}
