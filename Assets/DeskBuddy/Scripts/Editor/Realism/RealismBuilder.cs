using System.IO;
using DeskBuddy.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using CameraSwitcher = DeskBuddy.UI.CameraSwitcher;
using R = DeskBuddy.EditorTools.RealismMaterials;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Makes the D3 scene's room and desk realistic: scanned materials and plants, a live monitor, RGB keyboard and mouse,
    /// a garden outside the window, ray-traced bounce light and reflections. Visual only: colliders, labels, layers and the
    /// robot are not touched. Safe to run again.
    /// </summary>
    public static class RealismBuilder
    {
        const string RoomExtras = "Realism";
        const string SourcePath = "Assets/DeskBuddy/Data/MonitorSource/SafetyVeto.txt";

        /// <summary>Upgrade the open D3 scene.</summary>
        [MenuItem("DeskBuddy/D3/Make Environment Realistic")]
        public static void Apply()
        {
            var env = GameObject.Find("Environment");
            if (env == null || GameObject.Find("PerceptBot_D3") == null)
            {
                Debug.LogError("[Realism] Open the D3 scene (DeskBuddy.unity) first.");
                return;
            }
            if (Application.isPlaying) { Debug.LogError("[Realism] Stop Play mode first."); return; }
            R.CreateAll();
            RealismRendering.Apply();
            var rgb = env.GetComponent<RgbLighting>();
            if (rgb == null) rgb = env.AddComponent<RgbLighting>();
            RealismProps.Apply(env.transform.Find("Props"), rgb);
            Surfaces(env.transform);
            Extras(env.transform);
            Lighting(env.transform);
            RoomCamera();
            EditorUtility.SetDirty(rgb);
            EditorSceneManager.MarkSceneDirty(env.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Realism] Environment upgraded.");
        }

        /// <summary>The code shown on the monitor: a copy of the real safety veto (scripts can't be read as text in a build).</summary>
        public static TextAsset MonitorSource()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SourcePath));
            File.Copy("Assets/DeskBuddy/Scripts/Firmware/SafetyVeto.cs", SourcePath, true);
            AssetDatabase.ImportAsset(SourcePath);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(SourcePath);
        }

        static void Surfaces(Transform env)
        {
            var top = env.Find("Desk/DeskTop");
            top.GetComponent<MeshFilter>().sharedMesh =
                RealismMeshes.GrainBox("DeskTop_Walnut", DBGeo.BevelBox(new Vector3(1.4f, 0.03f, 0.7f), 0.003f), R.WalnutTile);
            top.GetComponent<MeshRenderer>().sharedMaterial = R.Get("Walnut");
            foreach (var r in env.Find("Desk").GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("Leg") || r.name.StartsWith("Rail") || r.name.StartsWith("Tray")) r.sharedMaterial = R.Get("PowderBlack");
            foreach (Transform t in env.Find("Room"))
            {
                if (!t.TryGetComponent(out MeshRenderer r)) continue;
                if (t.name == "Floor") r.sharedMaterial = R.Get("Floor");
                else if (t.name.StartsWith("Wall_")) r.sharedMaterial = R.Get("Wall");
                else if (t.name.StartsWith("Ceiling"))
                {
                    r.sharedMaterial = R.Get("Ceiling");
                    r.shadowCastingMode = ShadowCastingMode.On;   // a real ceiling: traced light needs a closed room
                }
            }
        }

        // Things that only dress the room. No colliders: the robot's sensors see the same world as before.
        static void Extras(Transform env)
        {
            var old = env.Find(RoomExtras);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = DBGeo.Empty(RoomExtras, env, Vector3.zero).transform;
            DBGeo.Part("Wall_Front", root, DBGeo.BevelBox(new Vector3(3.2f, 2.6f, 0.1f), 0f), R.Get("Wall"), new Vector3(0f, 1.3f, -2.05f));

            // Curtains either side of the window.
            var rod = DBGeo.Part("CurtainRod", root, DBGeo.Cylinder(0.009f, 1.6f, 24), R.Get("PowderBlack"), new Vector3(-1.43f, 2.12f, -0.1f), new Vector3(90f, 0f, 0f));
            DBGeo.NoShadows(rod);
            foreach (float z in new[] { -0.70f, 0.46f })
            {
                var c = DBGeo.Part(z < 0f ? "Curtain_Front" : "Curtain_Back", root, RealismMeshes.Curtain("CurtainPanel", 0.26f, 1.42f, 6), R.Get("Linen"), new Vector3(-1.43f, 2.11f, z));
                c.AddComponent<CurtainSway>();
            }

            // Shelf over the monitor with books and a second plant; two framed prints.
            var shelf = DBGeo.Empty("Shelf", root, new Vector3(0.05f, 1.56f, 0.51f)).transform;
            DBGeo.Part("Board", shelf, RealismMeshes.GrainBox("Shelf_Walnut", DBGeo.BevelBox(new Vector3(0.9f, 0.025f, 0.18f), 0.002f), R.WalnutTile), R.Get("Walnut"), Vector3.zero);
            string[] covers = { "M_Book_1", "M_Notebook_Cover", "M_Book_2", "M_Book_3", "M_Book_1", "M_Paper" };
            float x = -0.38f;
            for (int i = 0; i < covers.Length; i++)
            {
                float w = 0.02f + 0.006f * (i * 7 % 3), h = 0.17f + 0.012f * (i * 5 % 4);
                DBGeo.Part("ShelfBook_" + i, shelf, DBGeo.BevelBox(new Vector3(w, h, 0.12f), 0.001f), DeskBuddyMaterials.M(covers[i]),
                    new Vector3(x + w / 2f, 0.0125f + h / 2f, 0.005f));
                x += w + 0.001f;
            }
            RealismProps.Succulent(DBGeo.Empty("ShelfPlant", shelf, new Vector3(0.32f, 0.0125f, 0f), new Vector3(0f, 130f, 0f)).transform, 0.7f);
            Poster(root, "Poster1", new Vector3(0.86f, 1.62f, 0.585f));
            Poster(root, "Poster2", new Vector3(-0.78f, 1.62f, 0.585f));

            var plant = DBGeo.Empty("FloorPlant", root, new Vector3(1.1f, 0f, 0.2f), new Vector3(0f, 40f, 0f)).transform;
            var model = RealismProps.Model(plant, "potted_plant_02", 0.85f, n => R.Get(n.Contains("leaves") ? "PlantLeaves" : "PlantPot"));
            foreach (Transform t in model.transform) if (t.name.Contains("leaves")) t.gameObject.AddComponent<GentleSway>();

            RealismEffects.Dust(root, new Vector3(-0.8f, 1.15f, -0.1f), new Vector3(1.3f, 0.8f, 1f));
            DBGeo.SetLayerRecursive(root.gameObject, env.Find("Room").gameObject.layer);
        }

        static void Poster(Transform root, string art, Vector3 pos)
        {
            var p = DBGeo.Empty(art, root, pos).transform;
            var frame = DBGeo.Part("Frame", p, DBGeo.RoundedSlab(0.32f, 0.018f, 0.445f, 0.002f), R.Get("PowderBlack"), Vector3.zero);
            frame.transform.localRotation = RealismMeshes.StandUp;
            DBGeo.NoShadows(DBGeo.Part("Print", p, DBGeo.Primitive(PrimitiveType.Quad), R.Get(art), new Vector3(0f, 0f, -0.0095f), Vector3.zero, new Vector3(0.3f, 0.424f, 1f)));
        }

        static void Lighting(Transform env)
        {
            RenderSettings.skybox = R.Get("GardenSky");
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.intensity = 3f;
                sun.transform.rotation = Quaternion.Euler(36f, sun.transform.eulerAngles.y, 0f);
                EditorUtility.SetDirty(sun);
            }
            // Daylight entering at the window (a "light portal") and its first bounce off the ceiling.
            var root = env.Find(RoomExtras);
            var sky = DBGeo.Empty("WindowDaylight", root, new Vector3(-1.36f, 1.55f, 0f)).AddComponent<Light>();
            sky.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -0.22f, 0f));
            sky.type = LightType.Spot;
            sky.spotAngle = 160f;
            sky.innerSpotAngle = 60f;
            sky.intensity = 1.9f;
            sky.range = 5f;
            sky.shadows = LightShadows.Soft;
            sky.shadowNearPlane = 0.1f;
            var bounce = DBGeo.Empty("CeilingBounce", root, new Vector3(0.1f, 2.3f, -0.7f)).AddComponent<Light>();
            bounce.type = LightType.Point;
            bounce.intensity = 0.45f;
            bounce.range = 6f;
            bounce.shadows = LightShadows.None;
            var presets = env.GetComponent<LightingPresets>();
            presets.daylight = new[] { sky, bounce };
            EditorUtility.SetDirty(presets);
            var vol = env.Find("Lighting/GlobalVolume").GetComponent<Volume>();
            var q = env.GetComponent<GraphicsQuality>();
            if (q == null) q = env.gameObject.AddComponent<GraphicsQuality>();
            // Cameras read volumes on the Default layer. This one sat on Environment, so none of its settings ever applied.
            vol.gameObject.layer = 0;
            EditorUtility.SetDirty(q);
            DynamicGI.UpdateEnvironment();
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
                Lightmapping.BakeReflectionProbe(probe, "Assets/DeskBuddy/Scenes/DeskBuddy/ReflectionProbe_Desk.exr");
        }

        // View 6: the whole desk and window from the side.
        static void RoomCamera()
        {
            var root = GameObject.Find("Cameras");
            var sw = root.GetComponent<CameraSwitcher>();
            var have = root.transform.Find("RoomView");
            if (have != null) Object.DestroyImmediate(have.gameObject);
            var person = root.transform.Find("PersonView").GetComponent<Camera>();
            // Temporal anti-aliasing averages out the tracer's last grain.
            foreach (var view in new[] { "PersonView", "FollowCam" })
            {
                var vd = root.transform.Find(view).GetComponent<Camera>().GetUniversalAdditionalCameraData();
                vd.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                vd.taaSettings.quality = TemporalAAQuality.High;
                EditorUtility.SetDirty(vd);
            }
            var go = DBGeo.Empty("RoomView", root.transform, new Vector3(0.95f, 1.5f, -1.35f));
            go.transform.LookAt(new Vector3(-0.08f, 0.98f, 0.2f));
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(person);
            go.transform.SetPositionAndRotation(new Vector3(0.95f, 1.5f, -1.35f), Quaternion.LookRotation(new Vector3(-0.08f, 0.98f, 0.2f) - new Vector3(0.95f, 1.5f, -1.35f)));
            cam.fieldOfView = 46f;
            cam.enabled = false;
            var d = cam.GetUniversalAdditionalCameraData();
            var pd = person.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = true;
            d.antialiasing = pd.antialiasing;
            d.taaSettings.quality = TemporalAAQuality.High;
            var views = new System.Collections.Generic.List<Camera>(sw.views);
            views.RemoveAll(c => c == null);
            var labels = new System.Collections.Generic.List<string>(sw.labels);
            while (labels.Count > views.Count) labels.RemoveAt(labels.Count - 1);
            while (labels.Count < views.Count) labels.Add(views[labels.Count].name);
            views.Add(cam);
            labels.Add("Room");
            sw.views = views.ToArray();
            sw.labels = labels.ToArray();
            EditorUtility.SetDirty(sw);
            var q = GameObject.Find("Environment").GetComponent<GraphicsQuality>();
            q.views = new[] { person, root.transform.Find("FollowCam").GetComponent<Camera>(), cam };
            EditorUtility.SetDirty(q);
        }
    }
}
