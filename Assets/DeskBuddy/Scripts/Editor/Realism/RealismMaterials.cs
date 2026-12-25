using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeskBuddy.EditorTools
{
    /// <summary>Materials of the realistic environment (Materials/Realism): scanned PBR surfaces and RGB glow.</summary>
    public static class RealismMaterials
    {
        /// <summary>Folder of the generated artwork and packed maps.</summary>
        public const string Art = "Assets/DeskBuddy/Materials/Textures/Realism/";
        const string Scans = "Assets/DeskBuddy/ThirdParty/PolyHaven/";
        const string Sub = "Realism/";

        /// <summary>Texture size (m) of the walnut scan.</summary>
        public const float WalnutTile = 1.8f;

        static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("[Realism] Missing " + path);
            return a;
        }

        /// <summary>A material made by <see cref="CreateAll"/>.</summary>
        public static Material Get(string name) => Load<Material>($"{DeskBuddyMaterials.MatDir}/{Sub}{name}.mat");

        /// <summary>Generated artwork texture.</summary>
        public static Texture2D ArtTexture(string name) => Load<Texture2D>(Art + name + ".png");

        /// <summary>Create or update every material in place.</summary>
        public static void CreateAll()
        {
            Directory.CreateDirectory($"{DeskBuddyMaterials.MatDir}/{Sub}");
            // Mesh UVs are metres (the walnut mesh is already divided by its tile).
            Scan("Walnut", "walnut_veneer", "4k", Vector2.one, 0.9f, 0.55f);
            Scan("Floor", "laminate_floor_02", "2k", Vector2.one / 1.7f, 0.8f, 1f);
            Scan("Wall", "beige_wall_001", "2k", Vector2.one / 3f, 0.7f, 0.22f);
            Get("Wall").SetColor("_BaseColor", new Color(1.32f, 1.36f, 1.42f));   // the scan is a darker beige; this is painted off-white
            Plain("Ceiling", "#EFEDE8", 0f, 0.1f);
            Plain("AluDark", "#2A2C31", 0.9f, 0.55f);
            Plain("AluSilver", "#C4C6CA", 1f, 0.62f);
            Plain("PowderBlack", "#17181A", 0.1f, 0.38f);
            Plain("Keycap", "#16171A", 0f, 0.42f);
            Plain("MouseShell", "#1B1C1F", 0f, 0.52f);
            Plain("RubberDark", "#0E0E0F", 0f, 0.25f);
            Plain("Bezel", "#08080A", 0f, 0.45f);
            Plain("GlazeBlue", "#24617F", 0f, 0.9f);
            Plain("GlazeWhite", "#F1EFE9", 0f, 0.88f);
            Plain("Coffee", "#2A170B", 0f, 0.93f);
            Plain("ShadeWhite", "#F4F1EA", 0f, 0.35f);
            Glowing("LightBar", "#FFF1DC", 3f);
            Glowing("BiasStrip", "#9C90FF", 1.2f);
            var screen = Plain("Screen", "#020203", 0f, 0.86f);
            Emission(screen, Color.white * 1.1f, ProceduralTextureGenerator.ScreenTexture);
            Printed("PaperNotes", "T_PaperNotes", 0.12f);
            Printed("BookSpines", "T_BookSpines", 0.35f);
            Printed("Poster1", "T_Poster1", 0.3f);
            Printed("Poster2", "T_Poster2", 0.3f);
            var linen = Plain("Linen", "#E9E3D6", 0f, 0.08f);
            linen.SetFloat("_Cull", (float)CullMode.Off);
            linen.doubleSidedGI = true;
            Plant();
            Glow("GlowLegends", "T_KeyLegends", 1.9f, 0.8f, RealismMeshes.KeysWide / RealismMeshes.KeysDeep, 1.2f);
            Glow("GlowPlate", null, 0.22f, 0.8f, RealismMeshes.KeysWide / RealismMeshes.KeysDeep, 1.5f);
            Glow("GlowMouse", null, 1.1f, 1f, 1f, 0f);
            Sprite("Steam", new Color(1f, 1f, 1f, 0.05f));
            Sprite("Dust", new Color(1f, 0.93f, 0.8f, 0.5f));
            Sky();
            AssetDatabase.SaveAssets();
        }

        static Material Plain(string name, string hex, float metallic, float smooth) => DeskBuddyMaterials.Lit(Sub + name, hex, metallic, smooth);

        static void Emission(Material m, Color c, Texture map = null)
        {
            m.SetColor("_EmissionColor", c);
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void Glowing(string name, string hex, float strength) => Emission(Plain(name, hex, 0f, 0.4f), DeskBuddyMaterials.HexC(hex) * strength);

        static void Printed(string name, string art, float smooth) => Base(Plain(name, "#FFFFFF", 0f, smooth), ArtTexture(art), Vector2.one);

        static void Base(Material m, Texture t, Vector2 tiling)
        {
            m.SetTexture("_BaseMap", t);
            m.SetTexture("_MainTex", t);
            m.SetTextureScale("_BaseMap", tiling);
        }

        static void Normal(Material m, Texture t, float scale)
        {
            m.SetTexture("_BumpMap", t);
            m.SetFloat("_BumpScale", scale);
            m.EnableKeyword("_NORMALMAP");
        }

        static void Mask(Material m, Texture packed, float smooth)
        {
            m.SetTexture("_MetallicGlossMap", packed);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smooth);
        }

        static void Scan(string name, string id, string res, Vector2 tiling, float smooth, float bump)
        {
            string p = $"{Scans}{id}/{id}_";
            var m = Plain(name, "#FFFFFF", 0f, 1f);
            Base(m, Load<Texture2D>($"{p}diff_{res}.jpg"), tiling);
            Normal(m, Load<Texture2D>($"{p}nor_gl_{res}.jpg"), bump);
            Mask(m, PackSmoothness(Load<Texture2D>($"{p}rough_{res}.jpg"), "T_Mask_" + name), smooth);
            m.SetTexture("_OcclusionMap", Load<Texture2D>($"{p}ao_{res}.jpg"));
            m.EnableKeyword("_OCCLUSIONMAP");
        }

        // The succulent on the desk (one material) and the floor plant (pot + cut-out leaves).
        static void Plant()
        {
            string p = Scans + "potted_plant_04/potted_plant_04_";
            var m = Plain("Succulent", "#FFFFFF", 0f, 1f);
            Base(m, Load<Texture2D>(p + "diff_2k.jpg"), Vector2.one);
            Normal(m, Load<Texture2D>(p + "nor_gl_2k.png"), 1f);
            Mask(m, PackSmoothness(Load<Texture2D>(p + "rough_2k.png"), "T_Mask_Succulent"), 1f);

            p = Scans + "potted_plant_02/potted_plant_02_";
            var pot = Plain("PlantPot", "#FFFFFF", 0f, 1f);
            Base(pot, Load<Texture2D>(p + "pot_diff_1k.png"), Vector2.one);
            Normal(pot, Load<Texture2D>(p + "pot_nor_gl_1k.png"), 1f);
            Mask(pot, PackSmoothness(Load<Texture2D>(p + "pot_rough_1k.png"), "T_Mask_PlantPot"), 1f);

            var leaf = Plain("PlantLeaves", "#FFFFFF", 0f, 1f);
            Base(leaf, PackAlpha(Load<Texture2D>(p + "leaves_diff_1k.png"), Load<Texture2D>(p + "leaves_alpha_1k.png"), "T_PlantLeaves"), Vector2.one);
            Normal(leaf, Load<Texture2D>(p + "leaves_nor_gl_1k.png"), 1f);
            Mask(leaf, PackSmoothness(Load<Texture2D>(p + "leaves_rough_1k.png"), "T_Mask_PlantLeaves"), 1f);
            leaf.SetFloat("_AlphaClip", 1f);
            leaf.SetFloat("_Cutoff", 0.4f);
            leaf.SetFloat("_Cull", (float)CullMode.Off);
            leaf.EnableKeyword("_ALPHATEST_ON");
            leaf.SetOverrideTag("RenderType", "TransparentCutout");
            leaf.renderQueue = (int)RenderQueue.AlphaTest;
            leaf.doubleSidedGI = true;
        }

        static Material Custom(string name, Shader shader)
        {
            string path = $"{DeskBuddyMaterials.MatDir}/{Sub}{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Glow(string name, string mask, float intensity, float waves, float aspect, float ripple)
        {
            var m = Custom(name, Shader.Find("DeskBuddy/RgbGlow"));
            m.SetTexture("_Mask", mask != null ? ArtTexture(mask) : null);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Waves", waves);
            m.SetFloat("_Aspect", aspect);
            m.SetFloat("_Ripple", ripple);
        }

        // Soft additive particle.
        static void Sprite(string name, Color c)
        {
            var m = Custom(name, Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", ArtTexture("T_SoftSprite"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void Sky()
        {
            var m = Custom("GardenSky", Shader.Find("Skybox/Panoramic"));
            m.SetTexture("_MainTex", Load<Texture>(Scans + "suburban_garden/suburban_garden_2k.hdr"));
            m.SetFloat("_Exposure", 2.2f);
            m.SetFloat("_Rotation", 180f);   // the scan's own sun stays behind the house; the window looks at the lit garden
        }

        // ---------------------------------------------------------------- packing
        static Texture2D PackSmoothness(Texture2D rough, string name) =>
            Pack(name, rough, null, true);

        static Texture2D PackAlpha(Texture2D colour, Texture2D alpha, string name) =>
            Pack(name, colour, alpha, false);

        // URP wants smoothness in the metallic map's alpha; the scans come with separate roughness maps.
        static Texture2D Pack(string name, Texture2D a, Texture2D alpha, bool smoothness)
        {
            string path = Art + name + ".png";
            if (!File.Exists(path))
            {
                var px = a.GetPixels32();
                var al = alpha != null ? alpha.GetPixels32() : null;
                for (int i = 0; i < px.Length; i++)
                    px[i] = smoothness ? new Color32(0, 0, 0, (byte)(255 - px[i].r)) : new Color32(px[i].r, px[i].g, px[i].b, al[i].r);
                var t = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.sRGBTexture = !smoothness;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.maxTextureSize = 2048;
                ti.mipMapsPreserveCoverage = !smoothness;
                ti.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }
    }
}
