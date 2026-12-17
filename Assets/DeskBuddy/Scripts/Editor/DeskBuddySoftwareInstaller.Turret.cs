using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        // LiDAR turret profiles: (radius, height above the bracket top) in metres, bottom to top.
        // The scanner inside is an LD06-class unit (38.6 mm across, 33.5 mm tall): the shell is a
        // 1 mm skin around it, and the visor sits exactly where its laser looks out, so the scan
        // plane is where it was with the bare module (24.5 mm above the bracket). The base tapers
        // in by 1 mm towards the top so it reads as one moulded shape, not a can; at the bottom it
        // is as wide as the status LED behind it allows (0.5 mm clear).
        static readonly Vector2[] TurretBase =
        {
            new Vector2(0f, 0f), new Vector2(0.0196f, 0f), new Vector2(0.0206f, 0.0008f), new Vector2(0.0210f, 0.0024f),
            new Vector2(0.0207f, 0.0090f), new Vector2(0.0203f, 0.0152f), new Vector2(0.0200f, 0.0162f), new Vector2(0.0192f, 0.0166f),
        };
        static readonly Vector2[] TurretAccent =
        {
            new Vector2(0.0190f, 0.0164f), new Vector2(0.0207f, 0.0166f), new Vector2(0.0209f, 0.0175f),
            new Vector2(0.0207f, 0.0184f), new Vector2(0.0190f, 0.0186f),
        };
        static readonly Vector2[] TurretVisor =
        {
            new Vector2(0.0185f, 0.0184f), new Vector2(0.0197f, 0.0185f), new Vector2(0.0197f, 0.0305f), new Vector2(0.0185f, 0.0306f),
        };
        static readonly Vector2[] TurretCap =
        {
            new Vector2(0.0190f, 0.0304f), new Vector2(0.0202f, 0.0306f), new Vector2(0.0203f, 0.0316f), new Vector2(0.0199f, 0.0328f),
            new Vector2(0.0188f, 0.0340f), new Vector2(0.0168f, 0.0350f), new Vector2(0.0135f, 0.0357f), new Vector2(0.0090f, 0.0361f),
            new Vector2(0f, 0.0363f),
        };
        // Simplified outline for the collider (convex, few faces).
        static readonly Vector2[] TurretHull =
        {
            new Vector2(0f, 0f), new Vector2(0.0205f, 0f), new Vector2(0.0209f, 0.0300f), new Vector2(0.0150f, 0.0357f), new Vector2(0f, 0.0363f),
        };
        const int TurretHullSides = 16;
        const float TurretScanHeight = 0.0245f;   // scan plane above the bracket top (m)
        const float TurretTop = 0.0363f;          // top of the cap above the bracket top (m)

        /// <summary>
        /// The LiDAR's turret: a body-coloured base, a thin orange band, a smoked visor where the
        /// laser looks out, and a domed cap. Same materials as the robot's printed parts, so it
        /// reads as part of the robot instead of a module stuck on top. Replaces the earlier bare
        /// module (plate, box housing, black cylinder head), whose parts are removed.
        /// </summary>
        static void BuildLidarTurret(GameObject lidar, Transform root, Vector3 baseLocal)
        {
            foreach (var old in new[] { "MountPlate", "Housing", "Head", "Window" })
            {
                var t = lidar.transform.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            TurretPart(lidar, root, baseLocal, "Shell_Base", TurretBase, "M_PLA_Body");
            TurretPart(lidar, root, baseLocal, "Shell_Accent", TurretAccent, "M_PLA_Accent");
            TurretPart(lidar, root, baseLocal, "Visor", TurretVisor, "M_Lidar_Visor");
            TurretPart(lidar, root, baseLocal, "Shell_Cap", TurretCap, "M_PLA_Body");

            // One convex collider for the whole turret: it raises the robot's height, so it must
            // not slip under the laptop's overhang. Same layer as the robot, so its own sensors
            // don't see it.
            var hull = EnsureChild(lidar, "Collision");
            PlaceAt(hull.transform, root, baseLocal);
            hull.layer = root.gameObject.layer;
            var mc = Ensure<MeshCollider>(hull);
            mc.sharedMesh = LatheMesh.Build("LidarTurret_Hull", TurretHull, TurretHullSides);
            mc.convex = true;
        }

        static void TurretPart(GameObject lidar, Transform root, Vector3 baseLocal, string name, Vector2[] profile, string material)
        {
            var go = EnsureChild(lidar, name);
            PlaceAt(go.transform, root, baseLocal);
            go.layer = root.gameObject.layer;
            Ensure<MeshFilter>(go).sharedMesh = LatheMesh.Build("LidarTurret_" + name, profile);
            Ensure<MeshRenderer>(go).sharedMaterial = DeskBuddyMaterials.M(material);
            NoCollider(go);
        }

        /// <summary>Put a part's origin at a point in the robot root's frame, unscaled, axes as the root's.</summary>
        static void PlaceAt(Transform t, Transform root, Vector3 rootLocal)
        {
            t.SetPositionAndRotation(root.TransformPoint(rootLocal), root.rotation);
            t.localScale = Vector3.one;
        }
    }
}
