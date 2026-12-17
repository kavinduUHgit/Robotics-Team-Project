using System.IO;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Perception;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const string MarkerTextureDir = DeskBuddyMaterials.MatDir + "/Textures";
        const string MarkerCubeMaterialPath = DeskBuddyMaterials.MatDir + "/M_DockMarkerCube.mat";
        const float MarkerBorder = 0.005f;   // white quiet zone round each marker (m)
        // The cube sits on a post so the camera (6 cm up) sees it over mugs and cups beside the dock.
        const float MarkerPostHeight = 0.07f;
        const float MarkerPostWidth = 0.008f;

        // 4×4 data bits inside the black border (1 = white), one per face: 0 front, 1 left, 2 right.
        // On the real dock print OpenCV's DICT_4X4_50 ids 0-2 instead (cv2.aruco.generateImageMarker);
        // the simulation only needs the look, the detector model works from geometry.
        static readonly int[][,] MarkerBits =
        {
            new[,] { { 1, 0, 1, 1 }, { 0, 1, 0, 1 }, { 0, 0, 1, 1 }, { 0, 0, 1, 0 } },
            new[,] { { 0, 1, 1, 0 }, { 1, 0, 0, 1 }, { 1, 1, 0, 0 }, { 0, 1, 0, 1 } },
            new[,] { { 1, 1, 0, 0 }, { 0, 0, 1, 1 }, { 1, 0, 1, 0 }, { 1, 0, 0, 1 } },
        };

        /// <summary>
        /// The dock's "indoor GPS": a 60 mm cube on a 7 cm post on the dock's back wall, with a 50 mm
        /// ArUco-style marker on its front, left and right faces, so the robot can recognise the dock
        /// (and work out where it is) from anywhere on the desk; plus the detector that watches for
        /// the markers through the robot camera. No colliders, so the dock's physics, sonar echo and
        /// IR are unchanged. Each marker's pose relative to the docked robot is written into
        /// NavConfig, as you would measure it once on the real dock.
        /// </summary>
        static void InstallDockMarker(DeskBuddyConfig cfg, GameObject app, GameObject robot)
        {
            var dock = GameObject.Find("Environment/Dock");
            if (dock == null) { Debug.LogWarning("[DeskBuddy] Dock not found: no marker installed"); return; }
            foreach (var old in new[] { "MarkerCard", "DockMarker" })   // the first single-marker version
            {
                var t = dock.transform.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            if (IsD3) { InstallAprilTagMarkerD3(cfg, app, robot, dock); return; }
            var backWall = dock.transform.Find("BackWall");
            var wall = backWall != null ? backWall.GetComponent<Renderer>().bounds : new Bounds(dock.transform.position, Vector3.zero);

            float size = cfg.perception.markerSize, cube = size + 2f * MarkerBorder;
            // Out of the dock = from the back wall towards the dock centre (where the robot comes from).
            var outward = dock.transform.position - new Vector3(dock.transform.position.x, dock.transform.position.y, wall.center.z);
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.back;
            var right = Vector3.Cross(Vector3.up, -outward);   // the docked robot's right
            float faceZ = outward.z < 0f ? wall.min.z : wall.max.z;
            // On a post on the wall top, front face flush with the wall's inner face, overhanging behind.
            var centre = new Vector3(dock.transform.position.x, wall.max.y + MarkerPostHeight + cube * 0.5f, faceZ) - outward * (cube * 0.5f);

            var post = EnsureChild(dock, "MarkerPost");
            MeshFrom(post, PrimitiveType.Cube);
            post.transform.SetPositionAndRotation(new Vector3(centre.x, wall.max.y + MarkerPostHeight * 0.5f, wall.center.z), Quaternion.identity);
            post.transform.localScale = Vector3.one;
            SetWorldScale(post.transform, new Vector3(MarkerPostWidth, MarkerPostHeight, MarkerPostWidth));
            Ensure<MeshRenderer>(post).sharedMaterial = DeskBuddyMaterials.M("M_Plastic_Black_Matte");
            NoCollider(post);

            var cubeGo = EnsureChild(dock, "MarkerCube");
            MeshFrom(cubeGo, PrimitiveType.Cube);
            cubeGo.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-outward, Vector3.up));
            cubeGo.transform.localScale = Vector3.one;
            SetWorldScale(cubeGo.transform, Vector3.one * cube);
            Ensure<MeshRenderer>(cubeGo).sharedMaterial = MarkerMaterial(MarkerCubeMaterialPath, null);
            NoCollider(cubeGo);

            var nav = cfg.nav;
            var dockPose = new Pose2D(nav.dockPose.x, nav.dockPose.y, nav.dockHeadingDeg * Mathf.Deg2Rad);
            var dockRight = new Vector2(Mathf.Cos(dockPose.Heading), -Mathf.Sin(dockPose.Heading));
            var normals = new[] { outward, -right, right };   // front, left, right
            var quads = new Transform[normals.Length];
            nav.dockMarkers = new Vector3[normals.Length];
            for (int id = 0; id < normals.Length; id++)
            {
                var n = normals[id];
                var go = EnsureChild(dock, "DockMarker_" + id);
                MeshFrom(go, PrimitiveType.Quad);
                go.transform.SetPositionAndRotation(centre + n * (cube * 0.5f + 0.0005f), Quaternion.LookRotation(-n, Vector3.up));
                go.transform.localScale = Vector3.one;
                SetWorldScale(go.transform, new Vector3(size, size, 1f));
                Ensure<MeshRenderer>(go).sharedMaterial =
                    MarkerMaterial($"{DeskBuddyMaterials.MatDir}/M_DockMarker_{id}.mat", MarkerTexture(id));
                NoCollider(go);
                quads[id] = go.transform;

                // "Measured once on the real dock": marker centre and facing relative to the docked pose.
                var offset = new Vector2(go.transform.position.x, go.transform.position.z) - dockPose.Position;
                float facing = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg - nav.dockHeadingDeg;
                nav.dockMarkers[id] = new Vector3(Vector2.Dot(offset, dockPose.Forward), Vector2.Dot(offset, dockRight),
                                                  Mathf.Repeat(facing, 360f));
            }
            EditorUtility.SetDirty(nav);

            var detector = Ensure<MarkerDetector>(app);
            detector.config = cfg;
            detector.robotCamera = robot != null ? robot.GetComponentInChildren<Camera>(true) : null;
            detector.markers = quads;
            detector.brain = app.GetComponent<RobotBrain>();
        }

        static void MeshFrom(GameObject go, PrimitiveType type)
        {
            if (go.GetComponent<MeshFilter>() != null) return;
            var tmp = GameObject.CreatePrimitive(type);
            Ensure<MeshFilter>(go).sharedMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
        }

        static void NoCollider(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            var p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / p.x, world.y / p.y, world.z / p.z);
        }

        static Material MarkerMaterial(string path, Texture2D texture)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                // Unlit: a printed marker is matte paper; the detector model doesn't depend on lighting.
                m = new Material(Shader.Find(texture != null ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            if (texture != null) { m.SetTexture("_BaseMap", texture); m.SetColor("_BaseColor", Color.white); }
            else { m.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.93f)); m.SetFloat("_Smoothness", 0.1f); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D MarkerTexture(int id)
        {
            const int cell = 32, cells = 6;   // black border + 4×4 data
            string path = $"{MarkerTextureDir}/T_DockMarker_{id}.png";
            var bits = MarkerBits[id];
            if (!File.Exists(path))
            {
                var tex = new Texture2D(cell * cells, cell * cells, TextureFormat.RGB24, false);
                for (int y = 0; y < cells * cell; y++)
                for (int x = 0; x < cells * cell; x++)
                {
                    int cx = x / cell, cy = cells - 1 - y / cell;   // row 0 at the top
                    bool white = cx > 0 && cy > 0 && cx < cells - 1 && cy < cells - 1 && bits[cy - 1, cx - 1] == 1;
                    tex.SetPixel(x, y, white ? Color.white : Color.black);
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
