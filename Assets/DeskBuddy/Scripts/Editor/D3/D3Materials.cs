using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// URP materials of the D3 robot (spec 5.3): rewrites the materials extracted from the FBX in place
    /// (same assets, so the FBX remap and every prefab keep pointing at them), plus the robot's own
    /// materials: the scrolling track tread and the OLED face.
    /// </summary>
    public static class D3Materials
    {
        /// <summary>Folder of the D3 materials.</summary>
        public const string Dir = "Assets/DeskBuddy/Materials/D3";
        const string Sub = "D3/";
        const string PetgNormalPath = "Assets/DeskBuddy/Materials/Textures/T_D3_PETG_Normal.png";
        /// <summary>PETG texture repeats every this many metres.</summary>
        const float PetgTileMetres = 0.012f;

        /// <summary>Apply the spec's table to every D3 material.</summary>
        [MenuItem("DeskBuddy/D3/Upgrade D3 Materials", priority = 31)]
        public static void UpgradeAll()
        {
            var shell = DeskBuddyMaterials.Lit(Sub + "Shell_LunarWhite", "#ECEBE7", 0f, 0.45f);
            var petg = EnsurePetgNormal();
            shell.SetTexture("_BumpMap", petg);
            shell.SetFloat("_BumpScale", 0.35f);
            shell.SetTextureScale("_BaseMap", Vector2.one / PetgTileMetres);
            shell.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(shell);

            DeskBuddyMaterials.Lit(Sub + "Shell_Graphite", "#2E3035", 0f, 0.40f);
            DeskBuddyMaterials.Lit(Sub + "Accent_Orange", "#FF7A1A", 0f, 0.40f);
            DeskBuddyMaterials.Transparent(Sub + "Visor_Smoke", "#0B0C10", 0.55f, 0.95f);
            DeskBuddyMaterials.Lit(Sub + "Rubber_Black", "#101012", 0f, 0.15f);
            DeskBuddyMaterials.Lit(Sub + "Sprocket_Grey", "#5A5C61", 0f, 0.35f);
            DeskBuddyMaterials.Lit(Sub + "Steel", "#B4B6BA", 1f, 0.70f);
            DeskBuddyMaterials.Lit(Sub + "PCB_Green", "#1A6B38", 0f, 0.60f);
            DeskBuddyMaterials.Lit(Sub + "PCB_Black", "#121214", 0f, 0.60f);
            DeskBuddyMaterials.Lit(Sub + "PCB_Blue", "#1E4FA3", 0f, 0.60f);
            DeskBuddyMaterials.Lit(Sub + "Chip_Black", "#0D0D0D", 0f, 0.50f);
            DeskBuddyMaterials.Lit(Sub + "Aluminium", "#C8CACC", 1f, 0.55f);
            DeskBuddyMaterials.Lit(Sub + "Battery_Wrap", "#2C6FD1", 0f, 0.75f);
            DeskBuddyMaterials.Lit(Sub + "Copper", "#B87333", 1f, 0.70f);
            DeskBuddyMaterials.Lit(Sub + "Gold", "#D9AE40", 1f, 0.70f);
            DeskBuddyMaterials.Lit(Sub + "Speaker_Black", "#1A1A1C", 0f, 0.20f);
            DeskBuddyMaterials.Lit(Sub + "Servo_Blue", "#264DB3", 0f, 0.40f);
            DeskBuddyMaterials.Lit(Sub + "OLED_Glass", "#050507", 0f, 0.95f);
            DeskBuddyMaterials.Lit(Sub + "Lens_Glass", "#0D1420", 0f, 0.98f);
            Emissive(Sub + "LED_White", "#F2F2EE");
            Emissive(Sub + "LED_RGB", "#E6E6E6");
            TrackTread();
            FaceDisplay(null);
            AssetDatabase.SaveAssets();
            Debug.Log("[D3] Materials upgraded to URP/Lit (spec 5.3).");
        }

        /// <summary>An LED: emission on, black until the LED device drives it at runtime.</summary>
        static void Emissive(string name, string hex)
        {
            var m = DeskBuddyMaterials.Lit(name, hex, 0f, 0.8f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }

        /// <summary>The belts' procedural tread material.</summary>
        public static Material TrackTread()
        {
            var path = $"{Dir}/M_D3_TrackTread.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("DeskBuddy/TrackTread");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The OLED face material (unlit, emissive, samples FaceRT).</summary>
        public static Material FaceDisplay(RenderTexture faceRT)
        {
            var path = $"{Dir}/FaceDisplay_Mat.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("DeskBuddy/OledFace");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            if (faceRT != null) m.SetTexture("_BaseMap", faceRT);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// A tileable normal map of fine 3D-printed PETG: faint layer lines plus a speckle, from summed
        /// value noise (deterministic).
        /// </summary>
        static Texture2D EnsurePetgNormal()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PetgNormalPath);
            if (tex != null) return tex;
            const int n = 256;
            var h = new float[n * n];
            var rng = new System.Random(3);
            var grid = new float[32 * 32];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)rng.NextDouble();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x / (float)n * 32f, fy = y / (float)n * 32f;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    float G(int gx, int gy) => grid[(gy & 31) * 32 + (gx & 31)];
                    float v = Mathf.Lerp(Mathf.Lerp(G(x0, y0), G(x0 + 1, y0), tx), Mathf.Lerp(G(x0, y0 + 1), G(x0 + 1, y0 + 1), tx), ty);
                    float lines = 0.5f + 0.5f * Mathf.Sin(y / (float)n * Mathf.PI * 2f * 24f);
                    h[y * n + x] = 0.6f * v + 0.4f * lines + 0.15f * (float)rng.NextDouble();
                }
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y * n + ((x + 1) % n)] - h[y * n + ((x - 1 + n) % n)];
                    float dy = h[((y + 1) % n) * n + x] - h[((y - 1 + n) % n) * n + x];
                    var nm = new Vector3(-dx * 2f, -dy * 2f, 1f).normalized;
                    px[y * n + x] = new Color(nm.x * 0.5f + 0.5f, nm.y * 0.5f + 0.5f, nm.z * 0.5f + 0.5f, 1f);
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            t.SetPixels(px);
            t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(PetgNormalPath));
            File.WriteAllBytes(PetgNormalPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(PetgNormalPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PetgNormalPath);
            imp.textureType = TextureImporterType.NormalMap;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(PetgNormalPath);
        }
    }
}
