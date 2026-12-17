using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Import settings for the PerceptBot D3 model (spec section 5.1). Any model in
    /// <see cref="ModelFolder"/> gets: Convert Units on, scale 1, Read/Write on (the synthetic-data
    /// ID pass reads the meshes), no generated colliders, no rig, no animation. After the first import,
    /// its embedded materials are extracted to <see cref="MaterialFolder"/>, where they can be
    /// upgraded to URP/Lit.
    /// </summary>
    public class PerceptBotD3Importer : AssetPostprocessor
    {
        /// <summary>Folder whose models get the D3 import settings.</summary>
        public const string ModelFolder = "Assets/DeskBuddy/Models/PerceptBotD3/";

        /// <summary>Where the extracted D3 materials go.</summary>
        public const string MaterialFolder = "Assets/DeskBuddy/Materials/D3";

        /// <summary>The D3 model asset.</summary>
        public const string ModelPath = ModelFolder + "PerceptBot_D3.fbx";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var importer = (ModelImporter)assetImporter;

            // Settings are applied only on the first import, so later hand-tweaks in the Inspector stick.
            if (!importer.importSettingsMissing) return;

            importer.globalScale = 1f;
            importer.useFileUnits = true;          // "Convert Units" on
            importer.isReadable = true;            // needed by the synthetic-data ID pass
            importer.addCollider = false;          // the prefab gets hand-made colliders
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            // The CAD export has no UVs. Give every mesh a box projection in metres (UV = the two
            // world axes across the face's dominant normal), so tiling textures such as the PETG
            // surface normal map have a real-world scale.
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || mesh.uv.Length == mesh.vertexCount && mesh.vertexCount > 0) continue;
                var v = mesh.vertices;
                var n = mesh.normals;
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var a = n.Length == v.Length ? new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z)) : Vector3.up;
                    uv[i] = a.x >= a.y && a.x >= a.z ? new Vector2(v[i].z, v[i].y)
                          : a.y >= a.z ? new Vector2(v[i].x, v[i].z)
                          : new Vector2(v[i].x, v[i].y);
                }
                mesh.uv = uv;
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (path == ModelPath && !Directory.Exists(MaterialFolder))
                {
                    // Extracting re-imports the model, so it can't run inside this callback.
                    EditorApplication.delayCall += ExtractMaterials;
                    return;
                }
            }
        }

        /// <summary>Extract the D3 model's embedded materials to <see cref="MaterialFolder"/>.</summary>
        [MenuItem("DeskBuddy/D3/Extract D3 Materials")]
        public static void ExtractMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(MaterialFolder), Path.GetFileName(MaterialFolder));

            var extracted = new HashSet<string>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is not Material material || !extracted.Add(material.name)) continue;
                var target = $"{MaterialFolder}/{material.name}.mat";
                if (File.Exists(target)) continue;   // never overwrite an edited material
                var error = AssetDatabase.ExtractAsset(material, target);
                if (!string.IsNullOrEmpty(error)) Debug.LogError($"[D3 import] {material.name}: {error}");
            }

            AssetDatabase.WriteImportSettingsIfDirty(ModelPath);
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[D3 import] Extracted {extracted.Count} materials to {MaterialFolder}");
        }
    }
}
