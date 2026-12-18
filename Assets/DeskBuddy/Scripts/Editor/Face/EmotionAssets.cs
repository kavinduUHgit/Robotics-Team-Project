using System.Collections.Generic;
using DeskBuddy.Face;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>The emotion ScriptableObjects in Assets/DeskBuddy/Data/Emotions (built from <see cref="EmotionLibrary"/>).</summary>
    public static class EmotionAssets
    {
        /// <summary>Folder of the emotion assets.</summary>
        public const string Dir = "Assets/DeskBuddy/Data/Emotions";

        /// <summary>Menu: create any missing emotion asset (existing ones keep their tuning).</summary>
        [MenuItem("DeskBuddy/D3/Build Emotion Assets", priority = 45)]
        public static void BuildMissing()
        {
            if (!AssetDatabase.IsValidFolder("Assets/DeskBuddy/Data")) AssetDatabase.CreateFolder("Assets/DeskBuddy", "Data");
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/DeskBuddy/Data", "Emotions");
            foreach (var n in EmotionLibrary.Names)
            {
                string path = $"{Dir}/{n}.asset";
                if (AssetDatabase.LoadAssetAtPath<EmotionDef>(path) != null) continue;
                AssetDatabase.CreateAsset(EmotionLibrary.Make(n), path);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>All emotion assets.</summary>
        public static EmotionDef[] LoadAll()
        {
            var list = new List<EmotionDef>();
            if (!AssetDatabase.IsValidFolder(Dir)) return list.ToArray();
            foreach (var guid in AssetDatabase.FindAssets("t:EmotionDef", new[] { Dir }))
            {
                var e = AssetDatabase.LoadAssetAtPath<EmotionDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (e != null) list.Add(e);
            }
            return list.ToArray();
        }

        /// <summary>One emotion asset by name, or null.</summary>
        public static EmotionDef Find(string name) => AssetDatabase.LoadAssetAtPath<EmotionDef>($"{Dir}/{name}.asset");
    }
}
