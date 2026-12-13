// Builds every texture the DeskBuddy materials need, in Assets/DeskBuddy/Materials/Textures.
//
//  * If the CC0 ambientCG downloads exist in ThirdParty/Textures (see CREDITS.md), they are processed:
//      - Albedo  -> per-channel normalised detail map (mean = albedoLevel), so the material tint
//                   (the hex colour from the spec) sets the final average colour.
//      - Rough   -> MaskSmooth map: R = metallic, A = smoothness (= 1 - roughness, re-centred
//                   on the spec smoothness). URP Lit reads smoothness from the metallic map alpha.
//      - NormalGL is used directly (imported as a normal map).
//  * If a download is missing, a Perlin-noise version is generated instead (wood grain with rings,
//    plaster speckle, laminate planks, fabric weave, paper fibres, brushed metal streaks), with a
//    normal map computed from the height.
//  * Always generated: T_Screen_Code (code-editor screen, 1024x640) and T_PLA_LayerLines_Normal.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DeskBuddy.EditorTools
{
    public static class ProceduralTextureGenerator
    {
        public const string OutDir = "Assets/DeskBuddy/Materials/Textures";
        public const string ThirdPartyDir = "Assets/DeskBuddy/ThirdParty/Textures";

        public enum Kind { Wood, Plaster, Laminate, Fabric, Paper, BrushedMetal }

        public class TexSet
        {
            public Texture2D albedo, normal, maskSmooth;
            public float albedoLevel;
            public string source;
        }

        class Spec
        {
            public string name; public Kind kind; public string ambientId;
            public float level, albedoContrast, smooth, smoothContrast, metallic;
        }

        static readonly Spec[] Specs =
        {
            new Spec { name = "Oak",      kind = Kind.Wood,         ambientId = "Wood049",      level = 0.80f, albedoContrast = 0.7f, smooth = 0.45f, smoothContrast = 0.8f, metallic = 0f },
            new Spec { name = "Plaster",  kind = Kind.Plaster,      ambientId = "Plaster003",   level = 0.91f, albedoContrast = 0.5f, smooth = 0.10f, smoothContrast = 0.5f, metallic = 0f },
            new Spec { name = "Laminate", kind = Kind.Laminate,     ambientId = "WoodFloor051", level = 0.80f, albedoContrast = 1.0f, smooth = 0.50f, smoothContrast = 0.8f, metallic = 0f },
            new Spec { name = "Fabric",   kind = Kind.Fabric,       ambientId = "Fabric061",    level = 0.80f, albedoContrast = 1.0f, smooth = 0.10f, smoothContrast = 0.5f, metallic = 0f },
            new Spec { name = "Paper",    kind = Kind.Paper,        ambientId = "Paper001",     level = 0.97f, albedoContrast = 0.35f, smooth = 0.05f, smoothContrast = 0.3f, metallic = 0f },
            new Spec { name = "Brushed",  kind = Kind.BrushedMetal, ambientId = "Metal009",     level = 0.80f, albedoContrast = 0.5f, smooth = 0.55f, smoothContrast = 0.8f, metallic = 1f },
        };

        static readonly Dictionary<string, TexSet> Sets = new Dictionary<string, TexSet>();

        [MenuItem("DeskBuddy/Textures/Regenerate All Textures")]
        public static void RegenerateMenu() { EnsureAll(true); Debug.Log("[DeskBuddy] Textures regenerated."); }

        public static TexSet Get(string name)
        {
            if (!Sets.ContainsKey(name)) EnsureAll(false);
            return Sets[name];
        }

        public static Texture2D ScreenTexture => AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutDir}/T_Screen_Code.png");
        public static Texture2D LayerLinesNormal => AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutDir}/T_PLA_LayerLines_Normal.png");

        /// <summary>Create the textures that are missing (or all of them if force).</summary>
        public static void EnsureAll(bool force)
        {
            Directory.CreateDirectory(Full(OutDir));
            var pending = new List<Action>();

            foreach (var s in Specs)
            {
                string a = $"{OutDir}/T_{s.name}_Albedo.png";
                string m = $"{OutDir}/T_{s.name}_MaskSmooth.png";
                string dl = $"{ThirdPartyDir}/{s.ambientId}/{s.ambientId}";
                bool downloaded = File.Exists(Full(dl + "_Color.jpg")) && File.Exists(Full(dl + "_NormalGL.jpg")) &&
                                  File.Exists(Full(dl + "_Roughness.jpg"));
                string n = downloaded ? dl + "_NormalGL.jpg" : $"{OutDir}/T_{s.name}_Normal.png";

                bool missing = !File.Exists(Full(a)) || !File.Exists(Full(m)) || !File.Exists(Full(n));
                if (force || missing)
                {
                    if (downloaded) ProcessDownloaded(s, dl, a, m);
                    else GenerateProcedural(s, a, m, n);
                }
                var spec = s; var albedoPath = a; var maskPath = m; var normalPath = n; var dlFlag = downloaded;
                pending.Add(() =>
                {
                    ConfigureImporter(albedoPath, true, false);
                    ConfigureImporter(maskPath, false, false);
                    ConfigureImporter(normalPath, false, true);
                    Sets[spec.name] = new TexSet
                    {
                        albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
                        maskSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath),
                        normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath),
                        albedoLevel = spec.level,
                        source = dlFlag ? "ambientCG " + spec.ambientId : "procedural"
                    };
                });
            }

            string screen = $"{OutDir}/T_Screen_Code.png";
            if (force || !File.Exists(Full(screen))) WritePng(screen, MakeScreenTexture(1024, 640));
            string layer = $"{OutDir}/T_PLA_LayerLines_Normal.png";
            if (force || !File.Exists(Full(layer))) WritePng(layer, MakeLayerLineNormal(256));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var p in pending) p();
            ConfigureImporter(screen, true, false);
            ConfigureImporter(layer, false, true);
        }

        // ---------------------------------------------------------------- downloaded sets
        static void ProcessDownloaded(Spec s, string dl, string albedoOut, string maskOut)
        {
            var col = LoadImage(dl + "_Color.jpg");
            var rough = LoadImage(dl + "_Roughness.jpg");
            int w = col.width, h = col.height;
            var c = col.GetPixels();
            Color mean = Color.black;
            foreach (var p in c) mean += p;
            mean /= c.Length;
            var outA = new Color[c.Length];
            for (int i = 0; i < c.Length; i++)
            {
                float r = Detail(c[i].r, mean.r, s), g = Detail(c[i].g, mean.g, s), b = Detail(c[i].b, mean.b, s);
                outA[i] = new Color(r, g, b, 1f);
            }
            var ta = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ta.SetPixels(outA); ta.Apply();
            WritePng(albedoOut, ta);

            var rp = rough.GetPixels();
            float meanS = 0f;
            foreach (var p in rp) meanS += 1f - p.r;
            meanS /= rp.Length;
            var outM = new Color[rp.Length];
            for (int i = 0; i < rp.Length; i++)
            {
                float sm = Mathf.Clamp01(s.smooth + ((1f - rp[i].r) - meanS) * s.smoothContrast);
                outM[i] = new Color(s.metallic, 0f, 0f, sm);
            }
            var tm = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
            tm.SetPixels(outM); tm.Apply();
            WritePng(maskOut, tm);
            UnityEngine.Object.DestroyImmediate(col); UnityEngine.Object.DestroyImmediate(rough);
            UnityEngine.Object.DestroyImmediate(ta); UnityEngine.Object.DestroyImmediate(tm);
        }

        static float Detail(float v, float mean, Spec s) =>
            Mathf.Clamp01(s.level * (1f + (v / Mathf.Max(mean, 1e-3f) - 1f) * s.albedoContrast));

        static Texture2D LoadImage(string assetPath)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(Full(assetPath)));
            return t;
        }

        // ---------------------------------------------------------------- procedural fallback
        static void GenerateProcedural(Spec s, string albedoOut, string maskOut, string normalOut)
        {
            const int N = 512;
            var hgt = new float[N * N];
            var rnd = new Random(s.name.GetHashCode());
            float ox = (float)rnd.NextDouble() * 100f, oy = (float)rnd.NextDouble() * 100f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (float)x / N, v = (float)y / N;
                hgt[y * N + x] = Height(s.kind, u, v, ox, oy);
            }
            var alb = new Color[N * N];
            var msk = new Color[N * N];
            for (int i = 0; i < hgt.Length; i++)
            {
                float d = s.level * (1f + (hgt[i] - 0.5f) * 0.6f * s.albedoContrast);
                alb[i] = new Color(Mathf.Clamp01(d), Mathf.Clamp01(d), Mathf.Clamp01(d), 1f);
                msk[i] = new Color(s.metallic, 0, 0, Mathf.Clamp01(s.smooth + (hgt[i] - 0.5f) * 0.1f * s.smoothContrast));
            }
            float strength = s.kind == Kind.BrushedMetal ? 2f : s.kind == Kind.Fabric ? 6f : 4f;
            WritePng(albedoOut, Tex(N, alb, false));
            WritePng(maskOut, Tex(N, msk, true));
            WritePng(normalOut, Tex(N, NormalFromHeight(hgt, N, strength), true));
        }

        static float Fbm(float x, float y, int oct)
        {
            float sum = 0f, amp = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++) { sum += amp * Mathf.PerlinNoise(x * f, y * f); f *= 2f; amp *= 0.5f; }
            return sum / (1f - Mathf.Pow(0.5f, oct));
        }

        // Tileable-enough height fields in 0..1 (u, v in 0..1).
        static float Height(Kind k, float u, float v, float ox, float oy)
        {
            switch (k)
            {
                case Kind.Wood:
                {   // grain stretched along X, growth rings warped by noise
                    float warp = Fbm(u * 2f + ox, v * 6f + oy, 4) * 3f;
                    float rings = Mathf.Repeat(v * 14f + warp, 1f);
                    rings = Mathf.SmoothStep(0f, 1f, Mathf.Abs(rings - 0.5f) * 2f);
                    float grain = Fbm(u * 3f + ox, v * 120f + oy, 3);
                    return Mathf.Clamp01(0.55f * rings + 0.45f * grain);
                }
                case Kind.Plaster:
                {
                    float n = Fbm(u * 24f + ox, v * 24f + oy, 5);
                    float speck = Mathf.PerlinNoise(u * 300f + ox, v * 300f + oy) > 0.78f ? 0.15f : 0f;
                    return Mathf.Clamp01(n * 0.85f + speck);
                }
                case Kind.Laminate:
                {   // 6 planks across V, staggered joints along U
                    float pv = v * 6f; int plank = Mathf.FloorToInt(pv); float fv = pv - plank;
                    float pu = u * 1.5f + plank * 0.37f; float fu = pu - Mathf.Floor(pu);
                    float groove = (fv < 0.012f || fu < 0.004f) ? 0f : 1f;
                    float grain = Fbm(u * 4f + plank * 7.1f + ox, v * 90f + oy, 4);
                    float tone = Mathf.PerlinNoise(plank * 3.3f + ox, Mathf.Floor(pu) * 1.7f) * 0.3f;
                    return Mathf.Clamp01((0.4f + grain * 0.5f + tone) * (0.3f + 0.7f * groove));
                }
                case Kind.Fabric:
                {   // plain weave, 96 threads per tile
                    float t = 96f;
                    float a = Mathf.Sin(u * t * Mathf.PI * 2f), b = Mathf.Sin(v * t * Mathf.PI * 2f);
                    float checker = (Mathf.FloorToInt(u * t) + Mathf.FloorToInt(v * t)) % 2 == 0 ? a : b;
                    float fuzz = Fbm(u * 200f + ox, v * 200f + oy, 2);
                    return Mathf.Clamp01(0.5f + checker * 0.3f + (fuzz - 0.5f) * 0.3f);
                }
                case Kind.Paper:
                {   // soft fibres: elongated noise in a few directions
                    float f1 = Fbm(u * 60f + ox, v * 8f + oy, 3);
                    float f2 = Fbm(u * 8f + oy, v * 60f + ox, 3);
                    float f3 = Fbm((u + v) * 40f + ox, (u - v) * 6f + oy, 3);
                    return Mathf.Clamp01((f1 + f2 + f3) / 3f);
                }
                default:
                {   // brushed metal: fine streaks along U
                    float streak = Fbm(u * 2f + ox, v * 400f + oy, 3);
                    float fine = Mathf.PerlinNoise(u * 8f + ox, v * 1200f + oy);
                    return Mathf.Clamp01(streak * 0.7f + fine * 0.3f);
                }
            }
        }

        static Color[] NormalFromHeight(float[] h, int n, float strength)
        {
            var o = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float l = h[y * n + (x - 1 + n) % n], r = h[y * n + (x + 1) % n];
                float d = h[((y - 1 + n) % n) * n + x], u = h[((y + 1) % n) * n + x];
                var nv = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                o[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
            return o;
        }

        // ---------------------------------------------------------------- screen + layer lines
        static Texture2D MakeScreenTexture(int w, int h)
        {
            var px = new Color32[w * h];
            Color32 bg = Hex("1E1E1E"), side = Hex("252526"), tabBar = Hex("2D2D2D"), tabActive = Hex("1E1E1E"),
                status = Hex("007ACC"), gutter = Hex("858585"), act = Hex("333333");
            Fill(px, w, 0, 0, w, h, bg);
            Fill(px, w, 0, 0, 44, h, act);                      // activity bar
            Fill(px, w, 44, 0, 220, h, side);                   // explorer
            Fill(px, w, 264, h - 36, w - 264, 36, tabBar);      // tabs (top; y=0 is bottom)
            Fill(px, w, 264, h - 36, 150, 36, tabActive);
            Fill(px, w, 420, h - 36, 1, 36, Hex("252526"));
            Fill(px, w, 0, 0, w, 22, status);                   // status bar
            var rnd = new Random(1234);
            // activity icons
            for (int i = 0; i < 5; i++) Fill(px, w, 12, h - 50 - i * 48, 20, 20, Hex("858585"));
            // explorer tree
            for (int i = 0; i < 26; i++)
            {
                int y = h - 60 - i * 20; if (y < 30) break;
                int indent = 56 + (rnd.Next(3)) * 12;
                Fill(px, w, indent, y, 6, 6, Hex(i % 4 == 0 ? "C5C5C5" : "8A8A8A"));
                Fill(px, w, indent + 12, y, 40 + rnd.Next(90), 6, Hex("C5C5C5"), 160);
            }
            // tab titles
            Fill(px, w, 280, h - 22, 90, 6, Hex("FFFFFF"), 200);
            Fill(px, w, 436, h - 22, 80, 6, Hex("9D9D9D"));
            // code
            string[] palette = { "569CD6", "CE9178", "DCDCAA", "4EC9B0", "9CDCFE", "D4D4D4", "C586C0", "B5CEA8" };
            int lineH = 19, top = h - 52, charW = 8, indentLvl = 0;
            for (int line = 0; ; line++)
            {
                int y = top - line * lineH; if (y < 30) break;
                // line numbers
                int digits = line + 1 >= 10 ? 2 : 1;
                Fill(px, w, 300 - digits * 9, y, digits * 7, 7, gutter, 200);
                if (rnd.NextDouble() < 0.12) { indentLvl = Math.Max(0, indentLvl - 1); continue; } // blank line
                if (rnd.NextDouble() < 0.10)
                {   // comment line
                    int len = 120 + rnd.Next(260);
                    Fill(px, w, 320 + indentLvl * 4 * charW, y, len, 7, Hex("6A9955"));
                    continue;
                }
                int x = 320 + indentLvl * 4 * charW;
                int tokens = 2 + rnd.Next(6);
                for (int t = 0; t < tokens && x < w - 40; t++)
                {
                    int len = (2 + rnd.Next(10)) * charW;
                    Fill(px, w, x, y, len, 7, Hex(palette[rnd.Next(palette.Length)]));
                    x += len + charW;
                }
                double r = rnd.NextDouble();
                if (r < 0.25 && indentLvl < 4) indentLvl++;
                else if (r < 0.45 && indentLvl > 0) indentLvl--;
            }
            // cursor line highlight + caret
            Fill(px, w, 264, top - 7 * lineH - 6, w - 264, lineH, Hex("2A2D2E"), 120);
            Fill(px, w, 470, top - 7 * lineH - 4, 2, 15, Hex("AEAFAD"));
            // status bar text
            Fill(px, w, 10, 8, 70, 6, Hex("FFFFFF"), 220);
            Fill(px, w, w - 200, 8, 160, 6, Hex("FFFFFF"), 220);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        static Texture2D MakeLayerLineNormal(int n)
        {
            // horizontal ridges: 16 layers per tile, gentle sine profile
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float dv = Mathf.Cos((float)y / n * 16f * Mathf.PI * 2f) * 0.25f;
                var nv = new Vector3(0f, dv, 1f).normalized;
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
            return Tex(n, px, true);
        }

        // ---------------------------------------------------------------- helpers
        static Color32 Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        static void Fill(Color32[] px, int w, int x0, int y0, int ww, int hh, Color32 c, byte alpha = 255)
        {
            int h = px.Length / w;
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y0 + hh); y++)
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x0 + ww); x++)
            {
                if (alpha == 255) { px[y * w + x] = c; continue; }
                var b = px[y * w + x]; float a = alpha / 255f;
                px[y * w + x] = new Color32((byte)(b.r + (c.r - b.r) * a), (byte)(b.g + (c.g - b.g) * a), (byte)(b.b + (c.b - b.b) * a), 255);
            }
        }

        static Texture2D Tex(int n, Color[] px, bool linear)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, linear);
            t.SetPixels(px); t.Apply();
            return t;
        }

        static void WritePng(string assetPath, Texture2D t)
        {
            File.WriteAllBytes(Full(assetPath), t.EncodeToPNG());
        }

        static string Full(string assetPath) =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);

        static void ConfigureImporter(string path, bool srgb, bool normal)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[DeskBuddy] No texture importer for " + path); return; }
            bool changed = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type) { imp.textureType = type; changed = true; }
            if (!normal && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; changed = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (imp.anisoLevel != 4) { imp.anisoLevel = 4; changed = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
            if (!srgb && !normal && imp.alphaSource != TextureImporterAlphaSource.FromInput)
            { imp.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
            if (changed) imp.SaveAndReimport();
        }
    }
}
