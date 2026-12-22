using DeskBuddy.Bridge;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Menu: DeskBuddy/Control Panel: turn the brain and its web panel on or off, in or out of Play mode.</summary>
    [InitializeOnLoad]
    public static class DeskBuddyBrainMenu
    {
        const string On = "DeskBuddy/Control Panel/Turn On And Open", Off = "DeskBuddy/Control Panel/Turn Off";

        static DeskBuddyBrainMenu() => EditorApplication.quitting += BrainLauncher.TurnOff;

        [MenuItem(On, false, 0)]
        static void TurnOn()
        {
            BrainLauncher.TurnOn();
            EditorApplication.update -= Wait;
            EditorApplication.update += Wait;
        }

        [MenuItem(Off, false, 1)]
        static void TurnOff() => BrainLauncher.TurnOff();

        [MenuItem(Off, true)]
        static bool CanTurnOff() => BrainLauncher.Owned;

        static void Wait()
        {
            var s = BrainLauncher.Poll();
            if (s == BrainLauncher.Status.Starting) return;
            EditorApplication.update -= Wait;
            if (s == BrainLauncher.Status.Failed) Debug.LogWarning("[Brain] " + BrainLauncher.Error);
        }
    }
}
