using System.IO;
using DeskBuddy.Brain;
using DeskBuddy.Memory;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Editor menu for the robot's long-term memory file.</summary>
    public static class DeskBuddyMemoryMenu
    {
        /// <summary>Forget everything: in Play mode through the brain (also clears the live map), otherwise delete the file.</summary>
        [MenuItem("DeskBuddy/Forget Everything", priority = 40)]
        public static void ForgetEverything()
        {
            if (Application.isPlaying)
            {
                var brain = Object.FindFirstObjectByType<RobotBrain>();
                if (brain != null) { brain.ForgetEverything(); return; }
            }
            string path = RobotMemory.DefaultPath;
            if (File.Exists(path)) File.Delete(path);
            Debug.Log("[DeskBuddy] Memory forgotten: " + path);
        }

        /// <summary>Show the memory file in Finder/Explorer.</summary>
        [MenuItem("DeskBuddy/Reveal Memory File", priority = 41)]
        public static void Reveal() => EditorUtility.RevealInFinder(File.Exists(RobotMemory.DefaultPath)
            ? RobotMemory.DefaultPath : Application.persistentDataPath);
    }
}
