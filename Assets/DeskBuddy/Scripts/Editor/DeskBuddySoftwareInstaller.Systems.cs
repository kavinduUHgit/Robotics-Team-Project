using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        /// <summary>Scene-side software: bootstrap, companion app, world helpers, HUD, tests.</summary>
        static void InstallSystems(DeskBuddyConfig cfg)
        {
            var systems = EnsureRoot("Systems");
            Ensure<DeskBuddyBootstrap>(systems).config = cfg;
        }
    }
}
