// Creates (or updates in place, keeping GUIDs) every DeskBuddy URP/Lit material and physics material.
// Colours are the spec's hex values; textured materials use a normalised detail map, so
// the tint gives the exact average colour.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeskBuddy.EditorTools
{
    public static class DeskBuddyMaterials
    {
        public const string MatDir = "Assets/DeskBuddy/Materials";
        public const string PmDir = "Assets/DeskBuddy/PhysicsMaterials";

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, PhysicsMaterial> Pms = new Dictionary<string, PhysicsMaterial>();

        public static Material M(string name)
        {
            if (Mats.TryGetValue(name, out var m) && m) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
            if (m == null) { CreateAll(); Mats.TryGetValue(name, out m); }
            if (m == null) Debug.LogError("[DeskBuddy] Missing material " + name);
            return m;
        }

        public static PhysicsMaterial PM(string name)
        {
            if (Pms.TryGetValue(name, out var p) && p) return p;
            p = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>($"{PmDir}/{name}.physicMaterial");
            if (p == null) { CreatePhysicsMaterials(); Pms.TryGetValue(name, out p); }
            return p;
        }

        [MenuItem("DeskBuddy/Materials/Rebuild Materials")]
        public static void CreateAll()
        {
            Directory.CreateDirectory(MatDir);
            ProceduralTextureGenerator.EnsureAll(false);
            var oak = ProceduralTextureGenerator.Get("Oak");
            var plaster = ProceduralTextureGenerator.Get("Plaster");
            var lam = ProceduralTextureGenerator.Get("Laminate");
            var fab = ProceduralTextureGenerator.Get("Fabric");
            var paper = ProceduralTextureGenerator.Get("Paper");
            var brushed = ProceduralTextureGenerator.Get("Brushed");
            var layer = ProceduralTextureGenerator.LayerLinesNormal;

            // UVs of the generated meshes are in metres, so tiling = 1 / (metres covered by one tile).
            // ---------------- Environment
            Textured("M_Oak_Desk", "#B08155", 0f, oak, new Vector2(2f, 2f), 0.6f); // one tile per 0.5 m: realistic grain scale on the 1.4 m top
            Lit("M_Desk_Legs", "#2B2B2D", 0.6f, 0.35f);
            Textured("M_Wall_Plaster", "#E8E4DC", 0f, plaster, new Vector2(1f, 1f), 0.3f);
            Textured("M_Floor_Laminate", "#B4AEA6", 0f, lam, new Vector2(0.5f, 0.5f), 0.5f);
            Lit("M_Skirting", "#F2F2F0", 0f, 0.4f);
            Transparent("M_Window_Glass", "#DDEEFF", 0.15f, 0.95f);
            Lit("M_Window_Frame", "#F5F5F5", 0f, 0.5f);

            // ---------------- Props
            Textured("M_Aluminium_Brushed", "#C9CBCE", 1f, brushed, new Vector2(4f, 4f), 0.5f);
            Lit("M_Plastic_Black_Matte", "#1C1C1E", 0f, 0.3f);
            Lit("M_Plastic_White_Gloss", "#F4F4F2", 0f, 0.75f);
            Lit("M_Keycap_Grey", "#3A3B3F", 0f, 0.35f);
            Lit("M_Ceramic_Mug", "#2F6E8E", 0f, 0.85f);
            Lit("M_Ceramic_Mug_Inside", "#F1EFE9", 0f, 0.85f);
            Lit("M_Coffee", "#3B2414", 0f, 0.95f);
            Textured("M_Paper", "#F7F5EF", 0f, paper, new Vector2(4f, 4f), 0.2f);
            Textured("M_Notebook_Cover", "#8C2F39", 0f, paper, new Vector2(3f, 3f), 0.5f, 0.25f);
            Textured("M_Book_1", "#1F3A5F", 0f, fab, new Vector2(8f, 8f), 0.35f, 0.2f);
            Textured("M_Book_2", "#6B8F71", 0f, fab, new Vector2(8f, 8f), 0.35f, 0.2f);
            Textured("M_Book_3", "#D9A441", 0f, fab, new Vector2(8f, 8f), 0.35f, 0.2f);
            Textured("M_Book_Pages", "#EDE6D6", 0f, paper, new Vector2(6f, 6f), 0.3f, 0.1f);
            Lit("M_Terracotta", "#B5654A", 0f, 0.2f);
            Lit("M_Soil", "#3A2A1E", 0f, 0.05f);
            var leaf = Lit("M_Leaf", "#3E7D3A", 0f, 0.5f);
            leaf.SetFloat("_Cull", (float)CullMode.Off);
            leaf.doubleSidedGI = true;
            Textured("M_Mousepad_Fabric", "#2A2D34", 0f, fab, new Vector2(10f, 10f), 1.0f, 0.1f);
            Lit("M_Screen_Off", "#0A0A0C", 0f, 0.95f);
            var screen = Lit("M_Screen_On", "#000000", 0f, 0.9f);
            Emissive(screen, Color.white, 1.2f, ProceduralTextureGenerator.ScreenTexture);
            Lit("M_Rubber_Feet", "#111111", 0f, 0.2f);
            Emissive(Lit("M_Lamp_Bulb", "#FFF4E0", 0f, 0.6f), HexC("#FFD8A8"), 2.0f);

            // ---------------- Dock
            Lit("M_Dock_Body", "#EDEDED", 0f, 0.3f);
            Lit("M_Dock_Accent", "#FF7A1A", 0f, 0.35f);
            Lit("M_Copper_Contacts", "#B87333", 1f, 0.7f);
            Emissive(Lit("M_IR_Window", "#200008", 0f, 0.9f), HexC("#FF1030"), 0.3f);
            Lit("M_Lidar_Visor", "#15181D", 0.1f, 0.93f);   // smoked IR-pass window of the LiDAR turret
            Emissive(Lit("M_LED_Green", "#29FF6A", 0f, 0.8f), HexC("#29FF6A"), 2.0f);

            // ---------------- Robot
            var pla = Lit("M_PLA_Body", "#F2F0EA", 0f, 0.3f);
            var plaA = Lit("M_PLA_Accent", "#FF7A1A", 0f, 0.3f);
            if (layer != null)
            {   // very subtle 3D-print layer lines (0.2 mm layers: 16 per tile -> tile = 3.2 mm).
                // The CAD meshes' UVs are in centimetres, so one tile = 0.32 UV units.
                foreach (var m in new[] { pla, plaA })
                {
                    m.SetTexture("_BumpMap", layer);
                    m.SetFloat("_BumpScale", 0.15f);
                    m.SetTextureScale("_BaseMap", new Vector2(1f / 0.32f, 1f / 0.32f));
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            Lit("M_Tyre_Rubber", "#151515", 0f, 0.15f);
            Lit("M_Steel_Axle", "#B0B3B8", 1f, 0.7f);
            Lit("M_PCB_Blue", "#1E4FA3", 0f, 0.6f);
            Lit("M_PCB_Red", "#B3202A", 0f, 0.6f);
            Lit("M_PCB_Teal", "#0F6E7A", 0f, 0.6f);
            Lit("M_Sonar_Can", "#D6D6D6", 0.9f, 0.5f);
            Lit("M_Sonar_Mesh", "#2A2A2A", 0.2f, 0.3f);
            Lit("M_Heatsink_Black", "#111111", 0.8f, 0.4f);
            Lit("M_LiPo_Wrap", "#2C6FD1", 0f, 0.8f);
            Lit("M_Motor_Can", "#C0C0C0", 1f, 0.6f);

            // ---------------- Sky
            var skyPath = $"{MatDir}/M_Skybox_Procedural.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            var skyShader = Shader.Find("Skybox/Procedural");
            if (sky == null) { sky = new Material(skyShader); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.shader = skyShader;
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.04f);
            sky.SetFloat("_SunSizeConvergence", 5f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", HexC("#8FB4E8"));
            sky.SetColor("_GroundColor", HexC("#5E5A55"));
            sky.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(sky);
            Mats["M_Skybox_Procedural"] = sky;

            CreatePhysicsMaterials();
            AssetDatabase.SaveAssets();
        }

        public static void CreatePhysicsMaterials()
        {
            Directory.CreateDirectory(PmDir);
            Phys("PM_Wood_Desk", 0.45f, 0.55f, PhysicsMaterialCombine.Average);
            // Rubber multiplies with the other surface: 0.9/1.0 on the wood desk (what the odometry
            // slip was calibrated with), ~0.7 on plastic, and it slides on the slick dock rails so they
            // funnel the robot in instead of jamming a tyre.
            Phys("PM_Rubber", 2.0f, 1.82f, PhysicsMaterialCombine.Multiply);
            Phys("PM_Skid", 0.02f, 0.02f, PhysicsMaterialCombine.Minimum);
            Phys("PM_Paper", 0.4f, 0.5f, PhysicsMaterialCombine.Average);
            Phys("PM_Plastic", 0.35f, 0.4f, PhysicsMaterialCombine.Average);
            Phys("PM_Ceramic", 0.5f, 0.6f, PhysicsMaterialCombine.Average);
            Phys("PM_SlickPlastic", 0.08f, 0.1f, PhysicsMaterialCombine.Average);   // glossy dock guide rails
            Phys("PM_TrackRubber", 0.95f, 1.05f, PhysicsMaterialCombine.Maximum);   // D3 rubber tracks (spec 5.4)
        }

        internal static void Phys(string name, float dyn, float stat, PhysicsMaterialCombine combine)
        {
            var path = $"{PmDir}/{name}.physicMaterial";
            var p = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (p == null) { p = new PhysicsMaterial(name); AssetDatabase.CreateAsset(p, path); }
            p.dynamicFriction = dyn;
            p.staticFriction = stat;
            p.bounciness = 0f;
            p.frictionCombine = combine;
            p.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(p);
            Pms[name] = p;
        }

        // ------------------------------------------------------------------ material helpers
        public static Color HexC(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        internal static Material Lit(string name, string hex, float metallic, float smoothness)
        {
            var path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            m.SetOverrideTag("RenderType", "Opaque");
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.SetFloat("_AlphaClip", 0f);
            m.SetShaderPassEnabled("ShadowCaster", true);
            m.SetShaderPassEnabled("DepthOnly", true);
            var c = HexC(hex);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_MainTex", null);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTexture("_BumpMap", null);
            m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_MetallicGlossMap", null);
            m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.doubleSidedGI = false;
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        static Material Textured(string name, string hex, float metallic, ProceduralTextureGenerator.TexSet t,
            Vector2 tiling, float normalScale, float smoothOverride = -1f)
        {
            var m = Lit(name, hex, metallic, 1f);
            // Albedo detail map has mean = albedoLevel, so divide the tint by it.
            var c = HexC(hex);
            float k = Mathf.Max(0.01f, t.albedoLevel);
            var tint = new Color(Mathf.Min(1f, c.r / k), Mathf.Min(1f, c.g / k), Mathf.Min(1f, c.b / k), 1f);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Color", tint);
            m.SetTexture("_BaseMap", t.albedo);
            m.SetTexture("_MainTex", t.albedo);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureScale("_MainTex", tiling);
            if (t.normal)
            {
                m.SetTexture("_BumpMap", t.normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (smoothOverride >= 0f)
            {   // re-using another surface's pattern: plain smoothness value, no smoothness map
                m.SetFloat("_Smoothness", smoothOverride);
            }
            else if (t.maskSmooth)
            {   // smoothness map is already centred on the spec value; slider = multiplier 1
                m.SetTexture("_MetallicGlossMap", t.maskSmooth);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material Transparent(string name, string hex, float alpha, float smoothness)
        {
            var m = Lit(name, hex, 0f, smoothness);
            var c = HexC(hex); c.a = alpha;
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Emissive(Material m, Color color, float intensity, Texture map = null)
        {
            m.SetColor("_EmissionColor", color * intensity);
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }
    }
}
