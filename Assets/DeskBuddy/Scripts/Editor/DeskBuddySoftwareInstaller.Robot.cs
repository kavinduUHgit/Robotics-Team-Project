using DeskBuddy.Core;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>On-board software on the PerceptBot prefab instance, then applied to the prefab asset.</summary>
        static void InstallRobot(DeskBuddyConfig cfg)
        {
            var robot = FindRoot("PerceptBot");
            if (robot == null)
            {
                Debug.LogWarning("[DeskBuddy] No PerceptBot in the scene: run DeskBuddy/Build Robot first.");
                return;
            }
            ApplyRobotPrefab(robot);
        }

        /// <summary>Save the instance's changes into Prefabs/PerceptBot.prefab so both stay identical.</summary>
        static void ApplyRobotPrefab(GameObject robot)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(robot) && PrefabUtility.HasPrefabInstanceAnyOverrides(robot, false))
                PrefabUtility.ApplyPrefabInstance(robot, InteractionMode.AutomatedAction);
        }
    }
}
