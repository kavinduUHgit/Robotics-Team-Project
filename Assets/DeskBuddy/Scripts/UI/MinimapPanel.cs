using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using DeskBuddy.World;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// HUD minimap: the robot's own occupancy grid (unknown / free / visited / occupied / edge),
    /// the planned path, the dock, remembered objects, the robot's pose estimate (orange) and, as a
    /// faint ghost, its true pose from the SimulationOracle so odometry drift is visible.
    /// </summary>
    public class MinimapPanel : ConfiguredBehaviour
    {
        [Tooltip("The brain whose map is drawn.")] public RobotBrain brain;

        Texture2D _tex;
        Color32[] _px;
        int _ppc, _w, _h;
        float _nextDraw;

        void Start()
        {
            var hud = Cfg.hud;
            var rt = transform as RectTransform;
            if (rt == null || brain == null || !brain.Ready) { enabled = false; return; }
            var grid = brain.BlackBoard.Map;
            _ppc = Mathf.Max(1, hud.minimapPixelsPerCell);
            _w = grid.Width * _ppc;
            _h = grid.Height * _ppc;
            _tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _px = new Color32[_w * _h];
            var img = HudFactory.Fill(HudFactory.Rect("Map", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), 0f)
                .gameObject.AddComponent<RawImage>();
            img.texture = _tex;
        }

        void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }

        void LateUpdate()
        {
            if (_tex == null || Time.unscaledTime < _nextDraw) return;
            _nextDraw = Time.unscaledTime + Cfg.hud.minimapRefresh;
            Draw();
        }

        void Draw()
        {
            var hud = Cfg.hud;
            var bb = brain.BlackBoard;
            var grid = bb.Map;
            for (int iz = 0; iz < grid.Height; iz++)
            for (int ix = 0; ix < grid.Width; ix++)
            {
                var s = grid.Get(ix, iz);
                Color c = s == CellState.Edge ? hud.mapEdge
                    : s == CellState.Occupied ? hud.mapOccupied
                    : grid.Visited(ix, iz) ? hud.mapVisited
                    : s == CellState.Free ? hud.mapFree
                    : hud.mapUnknown;
                FillCell(ix, iz, c);
            }

            var path = bb.CurrentPath;
            if (path != null)
                for (int i = 0; i + 1 < path.Count; i++) Line(grid, path[i], path[i + 1], hud.mapPath);

            Dot(grid, bb.DockPose.Position, 2, hud.mapDock);
            foreach (var o in bb.Memory.Data.objects) Dot(grid, new Vector2(o.x, o.z), 2, hud.mapObject);

            // Debug ghost: ground truth from the oracle. Allowed here (HUD visualisation only); the
            // brain never sees it.
            var oracle = SimulationOracle.Instance;
            if (oracle != null) Robot(grid, oracle.TruePose, hud.mapGhost);
            Robot(grid, bb.Pose, hud.mapPose);

            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }

        void FillCell(int ix, int iz, Color c)
        {
            Color32 c32 = c;
            for (int y = 0; y < _ppc; y++)
            {
                int row = (iz * _ppc + y) * _w + ix * _ppc;
                for (int x = 0; x < _ppc; x++) _px[row + x] = c32;
            }
        }

        Vector2Int ToPixel(OccupancyGrid g, Vector2 p) =>
            new Vector2Int(Mathf.FloorToInt((p.x - g.Min.x) / g.CellSize * _ppc), Mathf.FloorToInt((p.y - g.Min.y) / g.CellSize * _ppc));

        void Plot(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= _w || y >= _h) return;
            int i = y * _w + x;
            _px[i] = c.a >= 1f ? (Color32)c : (Color32)Color.Lerp(_px[i], c, c.a);
        }

        void Dot(OccupancyGrid g, Vector2 p, int r, Color c)
        {
            var q = ToPixel(g, p);
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r) Plot(q.x + x, q.y + y, c);
        }

        void Line(OccupancyGrid g, Vector2 a, Vector2 b, Color c)
        {
            var p = ToPixel(g, a);
            var q = ToPixel(g, b);
            int n = Mathf.Max(Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y), 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Plot(Mathf.RoundToInt(Mathf.Lerp(p.x, q.x, t)), Mathf.RoundToInt(Mathf.Lerp(p.y, q.y, t)), c);
            }
        }

        void Robot(OccupancyGrid g, Pose2D pose, Color c)
        {
            float radius = Cfg.robot.footprintRadius * 2f;
            Dot(g, pose.Position, Mathf.Max(2, Mathf.RoundToInt(radius / g.CellSize * _ppc * 0.5f)), c);
            Line(g, pose.Position, pose.Position + pose.Forward * radius * 1.5f, c);
        }
    }
}
