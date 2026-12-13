// Geometry helpers for the DeskBuddy scene builder.
// Shapes are made with ProBuilder (bevelled boxes, rounded slabs, cylinders, pipes, torus,
// icosphere, wedge) and then baked into plain Mesh assets in Models/Props/Generated. Prefabs then
// don't depend on ProBuilder components, and identical shapes share one mesh asset.
// UVs from ProBuilder are planar per face in local metres, so material tiling = 1 / tile size in metres.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using Object = UnityEngine.Object;

namespace DeskBuddy.EditorTools
{
    public static class DBGeo
    {
        public const string MeshDir = "Assets/DeskBuddy/Models/Props/Generated";
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();
        static readonly Dictionary<PrimitiveType, Mesh> Prims = new Dictionary<PrimitiveType, Mesh>();

        public static void BeginBuild()
        {
            Cache.Clear();
            Directory.CreateDirectory(MeshDir);
        }

        static string F(float v) => Mathf.RoundToInt(v * 10000f).ToString(); // 0.1 mm resolution

        // ============================================================ shapes
        /// <summary>Box centred on the origin with all 12 edges bevelled (chamfer distance in metres).</summary>
        public static Mesh BevelBox(Vector3 s, float bevel)
        {
            return Cached($"BevelBox_{F(s.x)}x{F(s.y)}x{F(s.z)}_b{F(bevel)}", () =>
            {
                var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, s);
                if (bevel > 0f)
                {
                    var edges = new List<Edge>();
                    foreach (var f in pb.faces) edges.AddRange(f.edges);
                    Bevel.BevelEdges(pb, edges, bevel);
                }
                return Bake(pb, true);
            });
        }

        /// <summary>Slab with rounded corners in plan view (XZ), centred on the origin.</summary>
        public static Mesh RoundedSlab(float w, float h, float d, float r, int seg = 6)
        {
            r = Mathf.Min(r, Mathf.Min(w, d) * 0.5f - 0.0005f);
            return Cached($"RSlab_{F(w)}x{F(h)}x{F(d)}_r{F(r)}", () =>
            {
                var pts = new List<Vector3>();
                float hx = w * 0.5f - r, hz = d * 0.5f - r;
                var centres = new[] { new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz), new Vector2(hx, -hz) };
                for (int c = 0; c < 4; c++)
                {
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                        pts.Add(new Vector3(centres[c].x + Mathf.Cos(a) * r, 0f, centres[c].y + Mathf.Sin(a) * r));
                    }
                }
                var pb = ProBuilderMesh.Create();
                pb.CreateShapeFromPolygon(pts, h, false);
                return Bake(pb, true);
            });
        }

        /// <summary>Solid cylinder along Y, centred on the origin.</summary>
        public static Mesh Cylinder(float r, float h, int sides = 32)
        {
            return Cached($"Cyl_{F(r)}x{F(h)}_s{sides}", () =>
            {
                var pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, sides, r, h, 0, 1);
                return Bake(pb, true);
            });
        }

        /// <summary>
        /// Crowned (barrel-shaped) tyre along X, centred on the origin: full radius in the middle,
        /// <paramref name="crown"/> less at the edges. It touches a flat floor at one point, like a
        /// real rubber tyre, instead of along a flat patch that scrubs when the robot pivots.
        /// </summary>
        public static Mesh CrownedTyre(float r, float width, float crown, int sides = 48, int rings = 5)
        {
            return Cached($"Tyre_{F(r)}x{F(width)}_c{F(crown)}_s{sides}_r{rings}", () =>
            {
                var verts = new List<Vector3>();
                var tris = new List<int>();
                for (int i = 0; i < rings; i++)
                {
                    float u = (float)i / (rings - 1) * 2f - 1f;          // -1..1 across the width
                    float ring = r - crown * u * u;
                    for (int k = 0; k < sides; k++)
                    {
                        float a = 2f * Mathf.PI * k / sides;
                        verts.Add(new Vector3(u * width * 0.5f, Mathf.Sin(a) * ring, Mathf.Cos(a) * ring));
                    }
                }
                for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * sides + k, b = i * sides + (k + 1) % sides, c = a + sides, d = b + sides;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
                // Caps (fans to centre points).
                int c0 = verts.Count; verts.Add(new Vector3(-width * 0.5f, 0f, 0f));
                int c1 = verts.Count; verts.Add(new Vector3(width * 0.5f, 0f, 0f));
                int last = (rings - 1) * sides;
                for (int k = 0; k < sides; k++)
                {
                    int k2 = (k + 1) % sides;
                    tris.AddRange(new[] { c0, k2, k });
                    tris.AddRange(new[] { c1, last + k, last + k2 });
                }
                var m = new Mesh();
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>
        /// Hollow tube along Y, centred on the origin. Optional taper (bottom/top radius scale) and
        /// inner faces on sub-mesh 1 (for a different inside material).
        /// </summary>
        public static Mesh Pipe(float rOuter, float h, float thick, int sides = 40, float bottomScale = 1f,
            float topScale = 1f, bool innerSubmesh = false)
        {
            return Cached($"Pipe_{F(rOuter)}x{F(h)}_t{F(thick)}_s{sides}_b{F(bottomScale)}_t{F(topScale)}_{(innerSubmesh ? 2 : 1)}", () =>
            {
                var pb = ShapeGenerator.GeneratePipe(PivotLocation.Center, rOuter, h, thick, sides, 0);
                var pos = new List<Vector3>(pb.positions);
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var p in pos) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
                if (!Mathf.Approximately(bottomScale, 1f) || !Mathf.Approximately(topScale, 1f))
                {
                    // the pipe's axis is at the bounds centre in XZ
                    var c = Centre(pos);
                    for (int i = 0; i < pos.Count; i++)
                    {
                        float t = Mathf.InverseLerp(minY, maxY, pos[i].y);
                        float s = Mathf.Lerp(bottomScale, topScale, t);
                        var p = pos[i];
                        pos[i] = new Vector3(c.x + (p.x - c.x) * s, p.y, c.z + (p.z - c.z) * s);
                    }
                    pb.positions = pos;
                }
                foreach (var f in pb.faces) f.smoothingGroup = 0;
                var centre = Centre(pos);
                foreach (var f in pb.faces)
                {
                    var ix = f.indexes;
                    Vector3 a = pos[ix[0]], b = pos[ix[1]], cc = pos[ix[2]];
                    var n = Vector3.Cross(b - a, cc - a).normalized;
                    var mid = (a + b + cc) / 3f;
                    // inner vs outer wall by distance from the axis (robust to ProBuilder's winding)
                    float t01 = Mathf.InverseLerp(minY, maxY, mid.y);
                    float rHere = rOuter * Mathf.Lerp(bottomScale, topScale, t01);
                    float rMid = new Vector2(mid.x - centre.x, mid.z - centre.z).magnitude;
                    bool inner = rMid < rHere - thick * 0.5f;
                    if (Mathf.Abs(n.y) < 0.9f) f.smoothingGroup = inner ? 2 : 1; // smooth walls
                    if (innerSubmesh && inner && Mathf.Abs(n.y) < 0.9f) f.submeshIndex = 1;
                }
                return Bake(pb, true);
            });
        }

        /// <summary>
        /// Partial torus standing in the XY plane, with the arc centred on +X and the ring centre at the origin
        /// (a mug handle). arcDeg is the angle covered.
        /// </summary>
        public static Mesh HandleTorus(float majorR, float tubeR, float arcDeg, int rows = 12, int cols = 28)
        {
            return Cached($"Torus_{F(majorR)}x{F(tubeR)}_a{Mathf.RoundToInt(arcDeg)}", () =>
            {
                var pb = ShapeGenerator.GenerateTorus(PivotLocation.Center, rows, cols, majorR + tubeR, tubeR, true, arcDeg, 360f);
                // GenerateTorus lies in XZ (axis Y) and sweeps from +X towards -Z. Undo SetPivot (Bake keeps the
                // transform), centre the arc on +X, then stand it up in the XY plane.
                var rot = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, -arcDeg * 0.5f, 0f));
                return Bake(pb, false, rot);
            });
        }

        /// <summary>Crumpled ball: icosphere with deterministic vertex jitter.</summary>
        public static Mesh CrumpledBall(float r, float jitter, int seed)
        {
            return Cached($"Crumple_{F(r)}_j{F(jitter)}_{seed}", () =>
            {
                var pb = ShapeGenerator.GenerateIcosahedron(PivotLocation.Center, r, 2, true, false);
                var pos = new List<Vector3>(pb.positions);
                var c = Centre(pos);
                for (int i = 0; i < pos.Count; i++)
                {
                    var p = pos[i] - c;
                    // hash the rounded position so coincident vertices move together (no cracks)
                    int h = Mathf.RoundToInt(p.x * 1e5f) * 73856093 ^ Mathf.RoundToInt(p.y * 1e5f) * 19349663 ^
                            Mathf.RoundToInt(p.z * 1e5f) * 83492791 ^ seed;
                    float n = ((h & 0xFFFF) / 65535f) * 2f - 1f;
                    pos[i] = c + p * (1f + n * jitter);
                }
                pb.positions = pos;
                foreach (var f in pb.faces) f.smoothingGroup = 0;
                return Bake(pb, true);
            });
        }

        /// <summary>Wedge (ramp): full height h at -Z, sloping to 0 at +Z over length l, width w along X. Centred.</summary>
        public static Mesh Wedge(float w, float h, float l)
        {
            return Cached($"Wedge_{F(w)}x{F(h)}x{F(l)}", () =>
            {
                var pts = new List<Vector3> { new Vector3(0, 0, 0), new Vector3(0, h, 0), new Vector3(0, 0, l) };
                var pb = ProBuilderMesh.Create();
                pb.CreateShapeFromPolygon(pts, w, false);
                return Bake(pb, true);
            });
        }

        /// <summary>Keycaps for a keyboard, combined into one mesh. Returns mesh plus key count.</summary>
        public static Mesh CombinedKeycaps(List<Matrix4x4> placements, Vector3 capSize, float bevel, string key)
        {
            return Cached("Keycaps_" + key, () =>
            {
                var cap = BevelBoxRaw(capSize, bevel);
                var ci = new CombineInstance[placements.Count];
                for (int i = 0; i < placements.Count; i++) ci[i] = new CombineInstance { mesh = cap, transform = placements[i] };
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(ci, true, true);
                Object.DestroyImmediate(cap);
                FixDegenerateNormals(m);
                m.RecalculateBounds();
                return m;
            });
        }

        /// <summary>Like BevelBox but not cached or saved (for combining).</summary>
        static Mesh BevelBoxRaw(Vector3 s, float bevel)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, s);
            var edges = new List<Edge>();
            foreach (var f in pb.faces) edges.AddRange(f.edges);
            Bevel.BevelEdges(pb, edges, bevel);
            return Bake(pb, true);
        }

        /// <summary>Unity built-in primitive mesh (Sphere, Capsule, Quad, ...). UVs 0..1.</summary>
        public static Mesh Primitive(PrimitiveType t)
        {
            if (Prims.TryGetValue(t, out var m) && m) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            Prims[t] = m;
            return m;
        }

        // ============================================================ baking + caching
        static Vector3 Centre(List<Vector3> pos)
        {
            var b = new Bounds(pos[0], Vector3.zero);
            foreach (var p in pos) b.Encapsulate(p);
            return b.center;
        }

        static Mesh Bake(ProBuilderMesh pb, bool recentre, Matrix4x4? extra = null)
        {
            // ToMesh clamps face.submeshIndex to the renderer's material count, so give it enough slots
            int subs = 1;
            foreach (var f in pb.faces) subs = Mathf.Max(subs, f.submeshIndex + 1);
            var pr = pb.GetComponent<MeshRenderer>();
            if (pr != null && subs > 1)
            {
                var mats = new Material[subs];
                for (int i = 0; i < subs; i++) mats[i] = pr.sharedMaterial;
                pr.sharedMaterials = mats;
            }
            pb.ToMesh();
            pb.Refresh();
            var src = pb.GetComponent<MeshFilter>().sharedMesh;
            var m = Object.Instantiate(src);
            var xf = pb.transform.localToWorldMatrix;
            Object.DestroyImmediate(pb.gameObject);
            if (extra.HasValue) xf = extra.Value * xf;

            var v = m.vertices; var n = m.normals;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = xf.MultiplyPoint3x4(v[i]);
                if (n.Length == v.Length) n[i] = xf.MultiplyVector(n[i]).normalized;
            }
            if (recentre)
            {
                var b = new Bounds(v[0], Vector3.zero);
                foreach (var p in v) b.Encapsulate(p);
                for (int i = 0; i < v.Length; i++) v[i] -= b.center;
            }
            m.vertices = v;
            if (n.Length == v.Length) m.normals = n;
            EnsureOutward(m);
            FixDegenerateNormals(m);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>
        /// ProBuilder computes face normals with Vector3.normalized, which returns zero for the tiny
        /// cross products of mm-scale faces (bevel corners, small parts). Zero normals become NaN in
        /// lighting and bloom turns them into white blobs, so replace any bad normal with the area-weighted
        /// (outward) normal of the triangles that use it.
        /// </summary>
        static void FixDegenerateNormals(Mesh m)
        {
            var v = m.vertices;
            var n = m.normals;
            if (n.Length != v.Length) { m.RecalculateNormals(); return; }
            var acc = new Vector3[v.Length];
            bool any = false;
            for (int i = 0; i < n.Length; i++)
                if (float.IsNaN(n[i].x) || n[i].sqrMagnitude < 0.5f) { any = true; n[i] = Vector3.zero; }
            if (!any) return;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    for (int k = 0; k < 3; k++) acc[t[i + k]] += fn;
                }
            }
            for (int i = 0; i < n.Length; i++)
            {
                if (n[i] != Vector3.zero) continue;
                // Vector3.normalized returns zero below 1e-5, and mm-scale triangles have tiny cross
                // products, so normalise by hand in double precision.
                double x = acc[i].x, y = acc[i].y, z = acc[i].z, len = System.Math.Sqrt(x * x + y * y + z * z);
                n[i] = len > 1e-30 ? new Vector3((float)(x / len), (float)(y / len), (float)(z / len)) : Vector3.up;
            }
            m.normals = n;
        }

        /// <summary>Flip winding (and normals) if the closed mesh has negative signed volume.</summary>
        static void EnsureOutward(Mesh m)
        {
            var v = m.vertices;
            double vol = 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                    vol += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
            }
            if (vol >= 0) return;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                m.SetTriangles(t, s);
            }
            var n = m.normals;
            for (int i = 0; i < n.Length; i++) n[i] = -n[i];
            m.normals = n;
        }

        static Mesh Cached(string key, Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var hit) && hit) return hit;
            var mesh = make();
            mesh.name = key;
            var path = $"{MeshDir}/{key}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = key;
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            Cache[key] = mesh;
            return mesh;
        }

        // ============================================================ scene object helpers
        public static GameObject Empty(string name, Transform parent, Vector3 localPos, Vector3 localEuler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            return go;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos,
            Vector3 localEuler = default, Vector3? scale = null)
        {
            var go = Empty(name, parent, localPos, localEuler);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        public static GameObject PartMulti(string name, Transform parent, Mesh mesh, Material[] mats, Vector3 localPos,
            Vector3 localEuler = default)
        {
            var go = Part(name, parent, mesh, mats[0], localPos, localEuler);
            go.GetComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        /// <summary>Cylinder rod between two local points.</summary>
        public static GameObject Rod(string name, Transform parent, Vector3 a, Vector3 b, float r, Material mat, int sides = 16)
        {
            var d = b - a;
            var go = Part(name, parent, Cylinder(r, d.magnitude, sides), mat, (a + b) * 0.5f);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            return go;
        }

        public static BoxCollider Box(GameObject go, Vector3 center, Vector3 size, PhysicsMaterial pm = null)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center; c.size = size; c.sharedMaterial = pm;
            return c;
        }

        public static CapsuleCollider Capsule(GameObject go, Vector3 center, float r, float h, int dir, PhysicsMaterial pm = null)
        {
            var c = go.AddComponent<CapsuleCollider>();
            c.center = center; c.radius = r; c.height = h; c.direction = dir; c.sharedMaterial = pm;
            return c;
        }

        public static SphereCollider Sphere(GameObject go, Vector3 center, float r, PhysicsMaterial pm = null)
        {
            var c = go.AddComponent<SphereCollider>();
            c.center = center; c.radius = r; c.sharedMaterial = pm;
            return c;
        }

        public static MeshCollider ConvexMesh(GameObject go, Mesh mesh, PhysicsMaterial pm = null)
        {
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = mesh; c.convex = true; c.sharedMaterial = pm;
            return c;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        public static void SetTagRecursive(GameObject go, string tag)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.tag = tag;
        }

        public static void NoShadows(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
