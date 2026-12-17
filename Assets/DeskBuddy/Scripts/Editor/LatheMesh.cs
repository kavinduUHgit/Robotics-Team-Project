using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Revolved ("lathe") meshes: a 2D profile of (radius, height) points spun around the y axis.
    /// Round, smooth parts such as the LiDAR's shell can't be made well from Unity's primitives
    /// (the cylinder has hard rims and only 20 sides), and a lathe profile reads like a moulded
    /// part. Meshes are saved as assets so prefabs keep them; re-running updates the same asset
    /// in place, so nothing that references it breaks.
    /// </summary>
    public static class LatheMesh
    {
        /// <summary>Where generated robot meshes live.</summary>
        public const string Dir = "Assets/DeskBuddy/Models/PerceptBot/Generated";

        // UV units per metre: the CAD meshes' UVs are in centimetres.
        const float UvPerMetre = 100f;

        /// <summary>
        /// Spin <paramref name="profile"/> (x = radius, y = height, bottom to top) around y. A point
        /// with radius 0 closes the shape there. Normals are smooth along the profile except where
        /// it turns by more than <paramref name="creaseDeg"/>, so a rim stays crisp. UVs are in
        /// centimetres (around, along the profile), like the robot's CAD meshes, so the PLA
        /// material's print-layer texture has the same scale on these parts.
        /// </summary>
        public static Mesh Build(string name, IList<Vector2> profile, int sides = 64, float creaseDeg = 50f)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Split the profile into runs at the creases: each run gets its own ring of vertices.
            var runs = new List<List<int>>();
            var run = new List<int> { 0 };
            for (int i = 1; i < profile.Count; i++)
            {
                run.Add(i);
                if (i < profile.Count - 1 && Vector2.Angle(profile[i] - profile[i - 1], profile[i + 1] - profile[i]) > creaseDeg)
                {
                    runs.Add(run);
                    run = new List<int> { i };
                }
            }
            runs.Add(run);

            float length = 0f;
            foreach (var r in runs)
            {
                int ringStart = verts.Count;
                for (int k = 0; k < r.Count; k++)
                {
                    var p = profile[r[k]];
                    var n2 = ProfileNormal(profile, r, k);
                    if (k > 0) length += Vector2.Distance(p, profile[r[k - 1]]);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                        verts.Add(new Vector3(p.x * c, p.y, p.x * sn));
                        normals.Add(new Vector3(n2.x * c, n2.y, n2.x * sn).normalized);
                        uvs.Add(new Vector2(p.x * a * UvPerMetre, length * UvPerMetre));
                    }
                }
                for (int k = 0; k < r.Count - 1; k++)
                for (int s = 0; s < sides; s++)
                {
                    int a = ringStart + k * (sides + 1) + s, b = a + sides + 1;
                    // Wound so the faces look outwards for a profile going up the outside.
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return Save(mesh);
        }

        /// <summary>Outward normal of the profile at point k of a run (x = radial, y = up).</summary>
        static Vector2 ProfileNormal(IList<Vector2> profile, List<int> run, int k)
        {
            var a = profile[run[Mathf.Max(0, k - 1)]];
            var b = profile[run[Mathf.Min(run.Count - 1, k + 1)]];
            var t = (b - a).normalized;
            // Going up the outside (t.y > 0), outwards is to the right of the direction of travel.
            return new Vector2(t.y, -t.x);
        }

        /// <summary>Store the mesh as an asset, updating an existing one in place (keeps its GUID).</summary>
        static Mesh Save(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder(Dir))
            {
                var parent = System.IO.Path.GetDirectoryName(Dir).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(Dir));
            }
            string path = $"{Dir}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            existing.RecalculateTangents();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
    }
}
