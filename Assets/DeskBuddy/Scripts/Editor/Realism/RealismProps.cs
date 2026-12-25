using DeskBuddy.World;
using UnityEditor;
using UnityEngine;
using R = DeskBuddy.EditorTools.RealismMaterials;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Realistic visuals for the desk props. Only renderers change: every collider, tag, label and transform the sensors and
    /// tests use stays exactly where the scene builder put it, so the robot drives, senses and docks as before.
    /// </summary>
    public static class RealismProps
    {
        const string Visual = "Visual";
        const string Scans = "Assets/DeskBuddy/ThirdParty/PolyHaven/";

        /// <summary>Rebuild the visuals of every prop under <paramref name="props"/>.</summary>
        public static void Apply(Transform props, RgbLighting rgb)
        {
            Monitor(props.Find("Monitor"), rgb);
            Keyboard(props.Find("Keyboard"), rgb);
            Mouse(props.Find("MouseAndPad"));
            Mug(props.Find("CoffeeMug"));
            Books(props.Find("BookStack"));
            Laptop(props.Find("Laptop"));
            Lamp(props.Find("DeskLamp"));
            Succulent(Fresh(props.Find("Plant"), "Plant"), 0.72f);
            Paper(props.Find("PaperSheet_A4"));
        }

        /// <summary>
        /// Remove a prop's old renderers (objects left with nothing else go too), then return a new empty child for the new
        /// ones. Colliders, lights and scripts stay. The prefab link is cut first: the D2 regression scene shares the prefabs.
        /// </summary>
        static Transform Fresh(Transform prop, string what)
        {
            if (prop == null) throw new System.InvalidOperationException("[Realism] prop missing: " + what);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(prop.gameObject))
                PrefabUtility.UnpackPrefabInstance(prop.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var old = prop.Find(Visual);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var all = prop.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                var t = all[i];
                if (t.TryGetComponent(out MeshRenderer r)) Object.DestroyImmediate(r);
                if (t.TryGetComponent(out MeshFilter f)) Object.DestroyImmediate(f);
                if (t != prop && t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
            }
            return DBGeo.Empty(Visual, prop, Vector3.zero).transform;
        }

        /// <summary>Give new visuals the layer and tag of the prop they belong to.</summary>
        public static void Adopt(Transform prop)
        {
            foreach (var t in prop.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = prop.gameObject.layer;
                if (t.CompareTag("Untagged")) t.gameObject.tag = prop.gameObject.tag;
            }
        }

        /// <summary>Rendering layer of the additive glow meshes: seen by cameras, skipped by the light tracer.</summary>
        public const uint GlowLayer = 2;

        static void GlowPart(string name, Transform v, Mesh mesh, string mat, Vector3 pos)
        {
            var go = DBGeo.Part(name, v, mesh, R.Get(mat), pos);
            DBGeo.NoShadows(go);
            go.GetComponent<MeshRenderer>().renderingLayerMask = GlowLayer;
        }

        static Light AddLight(Transform parent, string name, Vector3 pos, LightType type, Color c, float intensity, float range)
        {
            var l = DBGeo.Empty(name, parent, pos).AddComponent<Light>();
            l.type = type;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        static void Monitor(Transform prop, RgbLighting rgb)
        {
            var v = Fresh(prop, "Monitor");
            var up = RealismMeshes.StandUp;
            const float sy = 0.285f;
            GameObject Plate(string n, Vector3 size, float r, string mat, Vector3 pos)
            {
                var go = DBGeo.Part(n, v, DBGeo.RoundedSlab(size.x, size.y, size.z, r), R.Get(mat), pos);
                go.transform.localRotation = up;
                return go;
            }
            Plate("Front", new Vector3(0.57f, 0.005f, 0.35f), 0.006f, "Bezel", new Vector3(0f, sy, -0.0415f));
            Plate("Back", new Vector3(0.566f, 0.012f, 0.346f), 0.006f, "AluDark", new Vector3(0f, sy, -0.033f));
            Plate("Hub", new Vector3(0.2f, 0.014f, 0.13f), 0.02f, "AluDark", new Vector3(0f, sy - 0.01f, -0.021f));
            var scr = DBGeo.Part("Screen", v, DBGeo.Primitive(PrimitiveType.Quad), R.Get("Screen"), new Vector3(0f, sy + 0.003f, -0.0443f),
                Vector3.zero, new Vector3(0.556f, 0.3336f, 1f));
            DBGeo.NoShadows(scr);
            DBGeo.Part("Base", v, DBGeo.RoundedSlab(0.2f, 0.008f, 0.15f, 0.02f), R.Get("AluSilver"), new Vector3(0f, 0.004f, 0.01f));
            DBGeo.Part("Neck", v, DBGeo.RoundedSlab(0.046f, 0.25f, 0.014f, 0.0065f), R.Get("AluSilver"), new Vector3(0f, 0.128f, 0.05f), new Vector3(8f, 0f, 0f));

            // Light bar clipped on the top edge: the modern kind that lights the desk, not the screen.
            float top = sy + 0.175f;
            var bar = DBGeo.Part("LightBar", v, DBGeo.Cylinder(0.0085f, 0.42f, 32), R.Get("AluDark"), new Vector3(0f, top + 0.012f, -0.052f), new Vector3(0f, 0f, 90f));
            DBGeo.NoShadows(bar);
            DBGeo.Part("LightBar_Clip", v, DBGeo.BevelBox(new Vector3(0.05f, 0.022f, 0.035f), 0.003f), R.Get("AluDark"), new Vector3(0f, top + 0.004f, -0.032f));
            DBGeo.NoShadows(DBGeo.Part("LightBar_Strip", v, DBGeo.BevelBox(new Vector3(0.39f, 0.002f, 0.006f), 0f), R.Get("LightBar"),
                new Vector3(0f, top + 0.0045f, -0.056f), new Vector3(20f, 0f, 0f)));

            // Bias light on the back, washing the wall.
            DBGeo.NoShadows(DBGeo.Part("BiasStrip", v, DBGeo.BevelBox(new Vector3(0.44f, 0.006f, 0.002f), 0f), R.Get("BiasStrip"), new Vector3(0f, sy + 0.1f, -0.0265f)));
            AddLight(v, "BiasLight", new Vector3(0f, sy + 0.06f, 0.11f), LightType.Point, DeskBuddyMaterials.HexC("#A79CFF"), 0.05f, 0.9f);

            var glowT = prop.Find("ScreenGlow");
            var glow = glowT.GetComponent<Light>();
            glowT.localPosition = new Vector3(0f, top - 0.002f, -0.07f);
            glowT.localRotation = Quaternion.LookRotation(new Vector3(0f, -1f, -0.45f), Vector3.forward);
            glow.type = LightType.Spot;
            glow.color = DeskBuddyMaterials.HexC("#FFE9CF");
            glow.spotAngle = 125f;
            glow.innerSpotAngle = 30f;
            glow.intensity = 0.28f;
            glow.range = 1.3f;
            glow.shadows = LightShadows.Soft;
            glow.shadowNearPlane = 0.03f;

            var desk = prop.GetComponent<MonitorDesktop>();
            if (desk == null) desk = prop.gameObject.AddComponent<MonitorDesktop>();
            desk.screen = scr.GetComponent<Renderer>();
            desk.rgb = rgb;
            desk.glow = glow;
            desk.theme = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>("Assets/DeskBuddy/UI/DeskBuddyTheme.tss");
            desk.source = RealismBuilder.MonitorSource();
            Adopt(prop);
        }

        static void Keyboard(Transform prop, RgbLighting rgb)
        {
            Fresh(prop, "Keyboard");
            var old = prop.Find(Visual);
            var v = old;
            v.SetParent(prop.Find("Body"), false);   // the tilted, collider-carrying body
            var stale = prop.Find("Body").Find(Visual);
            if (stale != null && stale != v) Object.DestroyImmediate(stale.gameObject);
            v.localPosition = Vector3.zero;
            v.localRotation = Quaternion.identity;
            DBGeo.Part("Case", v, DBGeo.RoundedSlab(0.44f, 0.016f, 0.13f, 0.007f), R.Get("AluDark"), new Vector3(0f, -0.001f, 0f));
            DBGeo.Part("Deck", v, DBGeo.RoundedSlab(0.424f, 0.0006f, 0.119f, 0.003f), R.Get("RubberDark"), new Vector3(0f, 0.0071f, 0f));
            GlowPart("KeyLight", v, RealismMeshes.KeyPlate(), "GlowPlate", new Vector3(0f, 0.0076f, 0f));
            DBGeo.Part("Keycaps", v, RealismMeshes.Keycaps(false), R.Get("Keycap"), new Vector3(0f, 0.0078f, 0f));
            GlowPart("Legends", v, RealismMeshes.Keycaps(true), "GlowLegends", new Vector3(0f, 0.0078f, 0f));

            float[] u = { 0.08f, 0.36f, 0.64f, 0.92f };
            rgb.spill = new Light[u.Length];
            rgb.spillU = u;
            for (int i = 0; i < u.Length; i++)
                rgb.spill[i] = AddLight(v, "Spill_" + i, new Vector3((u[i] - 0.5f) * 0.42f, 0.004f, i % 2 == 0 ? 0.082f : -0.082f), LightType.Point, Color.white, 0.005f, 0.2f);
            Adopt(prop);
        }

        static void Mouse(Transform prop)
        {
            var v = Fresh(prop, "MouseAndPad");
            var pad = DeskBuddySceneUpgrades.MousePadSize;
            DBGeo.Part("PadCloth", v, DBGeo.RoundedSlab(pad.x, pad.y, pad.z, 0.012f), DeskBuddyMaterials.M("M_Mousepad_Fabric"), new Vector3(0f, pad.y / 2f, 0f));
            var mouse = prop.Find("Mouse");
            var m = mouse.Find(Visual);
            if (m != null) Object.DestroyImmediate(m.gameObject);
            m = DBGeo.Empty(Visual, mouse, Vector3.zero).transform;
            DBGeo.Part("Shell", m, RealismMeshes.MouseShell(), R.Get("MouseShell"), new Vector3(0f, 0.0006f, 0f));
            const float wheelZ = 0.030f;
            DBGeo.Part("Wheel", m, DBGeo.Cylinder(0.0105f, 0.0062f, 32), R.Get("RubberDark"),
                new Vector3(0f, RealismMeshes.MouseTop(wheelZ) - 0.0065f, wheelZ), new Vector3(0f, 0f, 90f));
            for (int i = 0; i < 2; i++)
                DBGeo.Part("SideButton_" + i, m, DBGeo.BevelBox(new Vector3(0.004f, 0.0052f, 0.0165f), 0.0012f), R.Get("AluDark"),
                    new Vector3(-0.0262f, 0.0185f - i * 0.0014f, -0.004f + i * 0.0185f), new Vector3(0f, i == 0 ? -3f : 0f, 24f));
            GlowPart("LightStrip", m, RealismMeshes.MouseStrip(), "GlowMouse", Vector3.zero);
            Adopt(prop);
        }

        static void Mug(Transform prop)
        {
            var v = Fresh(prop, "CoffeeMug");
            var body = LatheMesh.Build("Realism_MugOuter", RealismMeshes.Profile(0f, 1f, 34f, 0f, 38.5f, 1.6f, 40f, 6f, 40f, 92.5f, 39.4f, 94.4f, 38.2f, 95f), 96);
            var inner = LatheMesh.Build("Realism_MugInner", RealismMeshes.Profile(38.2f, 95f, 37f, 94.2f, 36.5f, 92f, 36.3f, 10f, 32f, 5.5f, 0f, 5f), 96);
            DBGeo.Part("Outside", v, body, R.Get("GlazeBlue"), Vector3.zero);
            DBGeo.Part("Inside", v, inner, R.Get("GlazeWhite"), Vector3.zero);
            DBGeo.Part("Coffee", v, DBGeo.Cylinder(0.0364f, 0.002f, 64), R.Get("Coffee"), new Vector3(0f, 0.081f, 0f));
            DBGeo.Part("Handle", v, RealismMeshes.MugHandle(0.04f), R.Get("GlazeBlue"), Vector3.zero);
            RealismEffects.Steam(v, new Vector3(0f, 0.086f, 0f));
            Adopt(prop);
        }

        // The books keep their shape; they get printed spines and matching covers.
        static void Books(Transform prop)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(prop.gameObject))
                PrefabUtility.UnpackPrefabInstance(prop.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            float[] w = { 0.24f, 0.23f, 0.22f }, h = { 0.030f, 0.028f, 0.026f }, d = { 0.17f, 0.16f, 0.155f };
            for (int i = 0; i < 3; i++)
            {
                var b = prop.Find("Book_" + (i + 1));
                var old = b.Find("SpinePrint");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var q = DBGeo.Part("SpinePrint", b, SpineQuad(i), R.Get("BookSpines"), new Vector3(0f, h[i] / 2f, -d[i] / 2f - 0.0002f), Vector3.zero,
                    new Vector3(w[i] - 0.004f, h[i] - 0.003f, 1f));
                DBGeo.NoShadows(q);
            }
            Adopt(prop);
        }

        // A unit quad showing row i (from the top) of the three-row spine atlas.
        static Mesh SpineQuad(int i)
        {
            string path = $"Assets/DeskBuddy/Models/Props/Realism/SpineQuad_{i}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            m = Object.Instantiate(DBGeo.Primitive(PrimitiveType.Quad));
            m.name = "SpineQuad_" + i;
            var uv = m.uv;
            for (int k = 0; k < uv.Length; k++) uv[k] = new Vector2(uv[k].x, (2 - i + uv[k].y) / 3f);
            m.uv = uv;
            System.IO.Directory.CreateDirectory("Assets/DeskBuddy/Models/Props/Realism");
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void Laptop(Transform prop)
        {
            var v = Fresh(prop, "Laptop");
            DBGeo.Part("Base", v, DBGeo.RoundedSlab(0.31f, 0.0095f, 0.22f, 0.012f), R.Get("AluSilver"), new Vector3(0f, 0.00475f, 0f));
            DBGeo.Part("Seam", v, DBGeo.RoundedSlab(0.306f, 0.0012f, 0.216f, 0.011f), R.Get("RubberDark"), new Vector3(0f, 0.0098f, 0f));
            DBGeo.Part("Lid", v, DBGeo.RoundedSlab(0.31f, 0.0075f, 0.22f, 0.012f), R.Get("AluSilver"), new Vector3(0f, 0.01425f, 0f));
            DBGeo.Part("Emblem", v, DBGeo.RoundedSlab(0.034f, 0.0004f, 0.024f, 0.006f), R.Get("Bezel"), new Vector3(0f, 0.0181f, 0f));
            Adopt(prop);
        }

        // Same lamp, better finish: black powder coat, white reflector; a little dimmer, it burnt out the paper.
        static void Lamp(Transform prop)
        {
            prop.GetComponentInChildren<Light>(true).intensity = 1.3f;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(prop.gameObject))
                PrefabUtility.UnpackPrefabInstance(prop.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Bulb") continue;
                if (r.name == "Shade")
                {
                    r.GetComponent<MeshFilter>().sharedMesh = DBGeo.Pipe(0.055f, 0.1f, 0.002f, 64, 1f, 0.4f, true);
                    r.sharedMaterials = new[] { R.Get("PowderBlack"), R.Get("ShadeWhite") };
                }
                else r.sharedMaterial = R.Get(r.name.StartsWith("Joint") || r.name == "Base_Top" ? "AluSilver" : "PowderBlack");
            }
        }

        /// <summary>The scanned succulent (pot 168 mm wide at scale 1), swaying a little.</summary>
        public static void Succulent(Transform parent, float scale)
        {
            var go = Model(parent, "potted_plant_04", scale, _ => R.Get("Succulent"));
            var plant = go.transform.Find("potted_plant_04_plant");
            if (plant == null) return;
            var sway = plant.gameObject.AddComponent<GentleSway>();
            sway.calmDeg = 0.2f;
            sway.breezeDeg = 0.7f;
        }

        /// <summary>Place a scanned model with our materials.</summary>
        public static GameObject Model(Transform parent, string id, float scale, System.Func<string, Material> material)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Scans}{id}/{id}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale *= scale;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = material(r.name);
            if (parent.parent != null) Adopt(parent.parent);
            return go;
        }

        static void Paper(Transform prop)
        {
            var v = Fresh(prop, "PaperSheet_A4");
            DBGeo.Part("Sheet", v, DBGeo.BevelBox(new Vector3(0.297f, 0.0006f, 0.21f), 0f), DeskBuddyMaterials.M("M_Paper"), new Vector3(0f, 0.0004f, 0f));
            DBGeo.NoShadows(DBGeo.Part("Print", v, DBGeo.Primitive(PrimitiveType.Quad), R.Get("PaperNotes"), new Vector3(0f, 0.00085f, 0f),
                new Vector3(90f, 0f, 0f), new Vector3(0.297f, 0.21f, 1f)));
            Adopt(prop);
        }
    }
}
