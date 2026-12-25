using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Generated meshes of the realistic environment (saved as assets, updated in place on a rebuild).</summary>
    public static class RealismMeshes
    {
        const string Dir = "Assets/DeskBuddy/Models/Props/Realism";
        const string LayoutPath = "Assets/DeskBuddy/Materials/Textures/Realism/keyboard_layout.txt";

        /// <summary>Key pitch (m) and layout size in key units.</summary>
        public const float KeyUnit = 0.0185f, KeysWide = 22.5f, KeysDeep = 6.25f;

        /// <summary>Growing mesh buffers.</summary>
        class Buf
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public void Quad(int a, int b, int c, int d) { T.Add(a); T.Add(b); T.Add(c); T.Add(a); T.Add(c); T.Add(d); }

            public Mesh Save(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V);
                m.SetUVs(0, Uv);
                if (Facing() < 0f) for (int i = 0; i < T.Count; i += 3) (T[i], T[i + 1]) = (T[i + 1], T[i]);
                m.SetTriangles(T, 0);
                return Store(m, true);
            }

            // Positive when the triangles face outwards (signed volume seen from below, so flat plates face up).
            float Facing()
            {
                var b = new Bounds(V[0], Vector3.zero);
                foreach (var v in V) b.Encapsulate(v);
                var p = b.center + Vector3.down * 0.01f;
                float sum = 0f;
                for (int i = 0; i < T.Count; i += 3)
                    sum += Vector3.Dot(V[T[i]] - p, Vector3.Cross(V[T[i + 1]] - V[T[i]], V[T[i + 2]] - V[T[i]]));
                return sum;
            }
        }

        static Mesh Store(Mesh m, bool normals)
        {
            if (normals) m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            Directory.CreateDirectory(Dir);
            string path = $"{Dir}/{m.name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
            old.Clear();
            EditorUtility.CopySerialized(m, old);
            EditorUtility.SetDirty(old);
            return old;
        }

        /// <summary>
        /// A box whose UVs are world metres / <paramref name="tile"/>, projected per side with the wood grain (texture v) along
        /// x, so one scan runs over the top and wraps down the edges like solid timber.
        /// </summary>
        public static Mesh GrainBox(string name, Mesh source, float tile)
        {
            var m = UnityEngine.Object.Instantiate(source);
            m.name = name;
            var v = m.vertices; var n = m.normals; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                float across = a.y >= a.z || a.x > a.z ? v[i].z : v[i].z + v[i].y;
                float along = a.x > a.y && a.x > a.z ? v[i].x + v[i].y : v[i].x;
                uv[i] = new Vector2(across / tile + 0.31f, along / tile + 0.45f);
            }
            m.uv = uv;
            return Store(m, false);
        }

        /// <summary>One key rectangle (metres, centred on the board; z towards the back).</summary>
        static IEnumerable<Rect> Keys()
        {
            foreach (var line in File.ReadAllLines(LayoutPath))
            {
                var p = line.Split(' ');
                if (p.Length < 4) continue;
                float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                yield return new Rect((F(0) - KeysWide / 2f) * KeyUnit, (KeysDeep / 2f - F(1) - F(3)) * KeyUnit, F(2) * KeyUnit, F(3) * KeyUnit);
            }
        }

        static Vector2 BoardUv(float x, float z) => new Vector2(x / (KeysWide * KeyUnit) + 0.5f, z / (KeysDeep * KeyUnit) + 0.5f);

        // Rounded rectangle ring (counter-clockwise from above), always the same number of points so rings stitch.
        static void Ring(Buf b, Rect r, float inset, float radius, float y, float dish)
        {
            const int Seg = 4;
            float hx = r.width / 2f - inset, hz = r.height / 2f - inset;
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? 1f : -1f, sz = c < 2 ? 1f : -1f;
                for (int i = 0; i <= Seg; i++)
                {
                    float a = (c + (float)i / Seg) * Mathf.PI / 2f;
                    float x = sx * (hx - radius) + Mathf.Cos(a) * radius, z = sz * (hz - radius) + Mathf.Sin(a) * radius;
                    float k = hx > 0f ? x / hx : 0f;
                    b.V.Add(new Vector3(r.center.x + x, y + dish * k * k, r.center.y + z));
                    b.Uv.Add(BoardUv(r.center.x + x, r.center.y + z));
                }
            }
        }

        const int RingN = 20;

        /// <summary>
        /// Sculpted keycaps of the 104-key board: tapered sides, rounded corners and a shallow dish. With
        /// <paramref name="topsOnly"/> just the tops, lifted a hair, for the glowing legends.
        /// </summary>
        public static Mesh Keycaps(bool topsOnly)
        {
            var b = new Buf();
            const float gap = 0.0006f, h = 0.0085f, taper = 0.0022f, lift = 0.00012f;
            foreach (var r in Keys())
            {
                int first = b.V.Count, rings = 0;
                if (!topsOnly)
                {
                    Ring(b, r, gap, 0.0008f, 0f, 0f);
                    Ring(b, r, gap + taper * 0.75f, 0.0018f, h - 0.0012f, 0f);
                    Ring(b, r, gap + taper, 0.0022f, h - 0.0003f, 0.0003f);
                    rings = 3;
                    for (int k = 0; k < rings - 1; k++)
                        for (int i = 0; i < RingN; i++)
                        {
                            int j = (i + 1) % RingN, lo = first + k * RingN, hi = lo + RingN;
                            b.Quad(lo + i, hi + i, hi + j, lo + j);
                        }
                }
                // Top: its own vertices, so the rim stays crisp.
                int top = b.V.Count;
                float y = h + (topsOnly ? lift : 0f);
                Ring(b, r, gap + taper + 0.0003f, 0.002f, y - 0.0004f, 0.0006f);
                b.V.Add(new Vector3(r.center.x, y - 0.0004f, r.center.y));
                b.Uv.Add(BoardUv(r.center.x, r.center.y));
                for (int i = 0; i < RingN; i++)
                {
                    int j = (i + 1) % RingN;
                    if (rings > 0) b.Quad(first + 2 * RingN + i, top + i, top + j, first + 2 * RingN + j);
                    b.T.Add(top + RingN); b.T.Add(top + j); b.T.Add(top + i);
                }
            }
            return b.Save(topsOnly ? "KeyLegendTops104" : "Keycaps104");
        }

        /// <summary>The lit plate under the keys (light leaking between the caps).</summary>
        public static Mesh KeyPlate()
        {
            var b = new Buf();
            foreach (var r in Keys())
            {
                int k = b.V.Count;
                foreach (var c in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) })
                {
                    b.V.Add(new Vector3(c.x, 0f, c.y));
                    b.Uv.Add(BoardUv(c.x, c.y));
                }
                b.Quad(k, k + 1, k + 2, k + 3);
            }
            return b.Save("KeyPlate104");
        }

        // Mouse outline at t = 0 (back) .. 1 (front): half width and height in metres. Pinched waist, high palm hump.
        static float MouseHalfWidth(float t)
        {
            float cap = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(2f * t - 1f), 5f)), 0.42f);
            return (0.0315f - 0.0045f * Mathf.Exp(-Mathf.Pow((t - 0.6f) / 0.17f, 2f)) - 0.0015f * t) * cap;
        }

        static float MouseHeight(float t)
        {
            float hump = Mathf.Lerp(0.0385f, 0.0215f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f)));
            float cap = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(1f - Mathf.Min(1f, t / 0.38f), 2.4f)), 0.55f);
            float nose = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, (t - 0.9f) / 0.1f), 3f)), 0.5f);
            return hump * cap * nose;
        }

        /// <summary>Height of the shell above the pad on the centre line, z from -0.0575 (back) to 0.0575 (front).</summary>
        public static float MouseTop(float z) => MouseHeight(z / MouseLength + 0.5f);

        const float MouseLength = 0.118f;

        /// <summary>Modern ergonomic mouse shell (118 × 63 × 38 mm) with the split between its two main buttons moulded in.</summary>
        public static Mesh MouseShell()
        {
            const int nt = 110, na = 96;
            var b = new Buf();
            for (int i = 0; i <= nt; i++)
            {
                float t = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / nt);   // finer at the ends, where it curves most
                float w = MouseHalfWidth(t), h = MouseHeight(t);
                for (int k = 0; k <= na; k++)
                {
                    float a = Mathf.PI * k / na, c = Mathf.Cos(a), s = Mathf.Max(0f, Mathf.Sin(a));   // sin(π) is a hair below 0: Pow would give NaN
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.72f) * w;
                    float y = Mathf.Pow(s, 0.62f) * h;
                    if (t > 0.52f && s > 0.3f)
                    {
                        y -= 0.0011f * Mathf.Exp(-Mathf.Pow(x / 0.00055f, 2f));                    // gap between the buttons
                        y -= 0.0009f * Mathf.Exp(-Mathf.Pow((t - 0.535f) / 0.006f, 2f));           // seam behind them
                    }
                    b.V.Add(new Vector3(x, y, (t - 0.5f) * MouseLength));
                    b.Uv.Add(new Vector2(x, (t - 0.5f) * MouseLength) * 10f);
                }
            }
            for (int i = 0; i < nt; i++)
                for (int k = 0; k < na; k++)
                {
                    int p = i * (na + 1) + k;
                    b.Quad(p, p + 1, p + na + 2, p + na + 1);
                }
            return b.Save("MouseShell");
        }

        /// <summary>The light strip around the foot of the mouse (u runs around it).</summary>
        public static Mesh MouseStrip()
        {
            const int n = 120;
            var b = new Buf();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * 2f * i / n, t = Mathf.Clamp(0.5f + 0.5f * Mathf.Cos(a), 0.012f, 0.988f);
                float x = Mathf.Sign(Mathf.Sin(a)) * (MouseHalfWidth(t) + 0.0004f), z = (t - 0.5f) * (MouseLength + 0.0008f);
                b.V.Add(new Vector3(x, 0.0012f, z)); b.Uv.Add(new Vector2((float)i / n, 0f));
                b.V.Add(new Vector3(x, 0.0030f, z)); b.Uv.Add(new Vector2((float)i / n, 1f));
            }
            for (int i = 0; i < n; i++) b.Quad(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1);
            return b.Save("MouseStrip");
        }

        /// <summary>Mug handle: an oval tube swept along a D-shaped loop beside a mug of outer radius <paramref name="r"/> (m), in the XY plane.</summary>
        public static Mesh MugHandle(float r)
        {
            const int n = 48, m = 20;
            const float mid = 0.049f, half = 0.026f, reach = 0.0285f;
            var b = new Buf();
            Vector3 P(float t)
            {
                float a = Mathf.Lerp(90f, -90f, t) * Mathf.Deg2Rad, c = Mathf.Max(0f, Mathf.Cos(a)), s = Mathf.Sin(a);
                return new Vector3(r - 0.0025f + reach * Mathf.Pow(c, 0.7f), mid + half * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.85f), 0f);
            }
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                var p = P(t);
                var d = (P(Mathf.Min(1f, t + 0.01f)) - P(Mathf.Max(0f, t - 0.01f))).normalized;
                var side = new Vector3(-d.y, d.x, 0f);
                float flare = 1f + 0.35f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 6f);   // thicker where it meets the cup
                for (int k = 0; k <= m; k++)
                {
                    float a = 2f * Mathf.PI * k / m;
                    b.V.Add(p + (side * (Mathf.Cos(a) * 0.0038f) + Vector3.forward * (Mathf.Sin(a) * 0.0060f)) * flare);
                    b.Uv.Add(new Vector2(t, (float)k / m));
                }
            }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < m; k++)
                {
                    int q = i * (m + 1) + k;
                    b.Quad(q, q + 1, q + m + 2, q + m + 1);
                }
            return b.Save("MugHandle");
        }

        /// <summary>A pleated curtain panel hanging in the YZ plane from y = 0 down; its origin is the rail.</summary>
        public static Mesh Curtain(string name, float width, float drop, int pleats)
        {
            const int ny = 24;
            int nz = pleats * 10;
            var b = new Buf();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nz; i++)
                {
                    float u = (float)i / nz, v = (float)j / ny;
                    float depth = Mathf.Lerp(0.012f, 0.024f, v);
                    float x = Mathf.Sin(u * pleats * Mathf.PI * 2f + 0.5f * Mathf.Sin(u * 9f)) * depth;
                    b.V.Add(new Vector3(x, -v * drop, (u - 0.5f) * width));
                    b.Uv.Add(new Vector2(u * width * 6f, v * drop * 3f));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nz; i++)
                {
                    int p = j * (nz + 1) + i;
                    b.Quad(p, p + 1, p + nz + 2, p + nz + 1);
                }
            return b.Save(name);
        }

        /// <summary>Rounded-corner plate standing in the XY plane, facing -Z (monitor panel, picture).</summary>
        public static Quaternion StandUp => Quaternion.Euler(-90f, 0f, 0f);

        /// <summary>A lathe profile sampled from pairs of (radius, height) in millimetres.</summary>
        public static Vector2[] Profile(params float[] mm)
        {
            if (mm.Length % 2 != 0) throw new ArgumentException("pairs of radius, height expected");
            var p = new Vector2[mm.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(mm[2 * i], mm[2 * i + 1]) * 0.001f;
            return p;
        }
    }
}
