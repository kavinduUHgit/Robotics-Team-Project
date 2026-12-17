using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Changes to the desk props made after the scene was first built. The scene builder makes new
    /// scenes this way; <see cref="Apply"/> brings an existing scene up to date (the installer calls it).
    /// </summary>
    public static class DeskBuddySceneUpgrades
    {
        /// <summary>Mouse pad: 250 × 210 mm, 3 mm thick.</summary>
        public static readonly Vector3 MousePadSize = new Vector3(0.25f, 0.003f, 0.21f);

        /// <summary>
        /// How far in from each side the pad's top face starts (m): its edge slopes up over this run,
        /// about 27° for 3 mm. A real neoprene pad's edge is soft and rounded, and squashes under a
        /// 400 g robot. As a rigid box with a square 3 mm edge, it was a wall to the robot's 4 mm front
        /// skid whenever braking dipped the nose: the robot jammed there, pushing (several stalls a trip).
        /// </summary>
        public const float MousePadBevel = 0.006f;

        /// <summary>Bring the open scene's props up to date. Safe to call repeatedly.</summary>
        public static void Apply()
        {
            var pad = GameObject.Find("MousePad");
            if (pad != null) BevelMousePad(pad);
        }

        /// <summary>Give the pad a bevelled convex collider instead of a box.</summary>
        public static void BevelMousePad(GameObject pad)
        {
            var box = pad.GetComponent<BoxCollider>();
            var material = box != null ? box.sharedMaterial : null;
            var hull = pad.GetComponent<MeshCollider>();
            if (hull != null && hull.sharedMesh != null && hull.sharedMesh.name == SlabName) return;
            if (hull != null) material = hull.sharedMaterial;
            if (box != null) Object.DestroyImmediate(box);
            if (hull == null) hull = pad.AddComponent<MeshCollider>();
            hull.sharedMesh = BevelledSlab();
            hull.convex = true;
            hull.sharedMaterial = material;
            EditorUtility.SetDirty(pad);
        }

        const string SlabName = "MousePad_BevelledSlab";
        const string MeshPath = DBGeo.MeshDir + "/" + SlabName + ".asset";

        // Eight corners: the full-size bottom and the inset top, centred on the pad's origin.
        static Mesh BevelledSlab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (existing != null) return existing;
            float hx = MousePadSize.x * 0.5f, hy = MousePadSize.y * 0.5f, hz = MousePadSize.z * 0.5f;
            float tx = hx - MousePadBevel, tz = hz - MousePadBevel;
            var mesh = new Mesh
            {
                name = SlabName,
                vertices = new[]
                {
                    new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz),
                    new Vector3(-tx, hy, -tz), new Vector3(tx, hy, -tz), new Vector3(tx, hy, tz), new Vector3(-tx, hy, tz),
                },
                // Only the hull matters to PhysX (convex); the triangles just have to cover it.
                triangles = new[]
                {
                    0, 1, 2, 0, 2, 3,   4, 6, 5, 4, 7, 6,
                    0, 4, 5, 0, 5, 1,   1, 5, 6, 1, 6, 2,
                    2, 6, 7, 2, 7, 3,   3, 7, 4, 3, 4, 0,
                },
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MeshPath));
            AssetDatabase.CreateAsset(mesh, MeshPath);
            return mesh;
        }
    }
}
