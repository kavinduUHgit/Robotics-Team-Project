using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Import settings for the scanned Poly Haven assets and the generated artwork, from their file names.</summary>
    public class RealismImporter : AssetPostprocessor
    {
        const string PolyHaven = "Assets/DeskBuddy/ThirdParty/PolyHaven/", Art = "Assets/DeskBuddy/Materials/Textures/Realism/";

        void OnPreprocessTexture()
        {
            bool scan = assetPath.StartsWith(PolyHaven);
            if (!scan && !assetPath.StartsWith(Art)) return;
            var ti = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileName(assetPath);
            ti.anisoLevel = 8;
            ti.maxTextureSize = 4096;
            ti.mipmapEnabled = true;
            if (n.EndsWith(".hdr"))
            {
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = false;
                return;
            }
            if (n.Contains("_nor_")) ti.textureType = TextureImporterType.NormalMap;
            else if (n.Contains("_rough") || n.Contains("_ao") || n.Contains("_alpha") || n.Contains("KeyLegends") || n.Contains("SoftSprite")) ti.sRGBTexture = false;
            if (!scan) { ti.npotScale = TextureImporterNPOTScale.None; ti.wrapMode = TextureWrapMode.Clamp; }
            // Source maps that are only read to pack mask maps, and the plants' cut-out diffuse.
            if (n.Contains("_rough") || n.Contains("_ao") || n.Contains("_alpha") || n.Contains("leaves_diff")) ti.isReadable = true;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(PolyHaven)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
        }
    }
}
