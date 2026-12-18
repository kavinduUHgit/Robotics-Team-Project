using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>Scene look-ups for the D3 scenarios (test harness: called once per scenario, not per frame).</summary>
    public static class D3Find
    {
        /// <summary>First component of type T in the scene, including inactive ones.</summary>
        public static T One<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

        /// <summary>Project root (folder above Assets).</summary>
        public static string Root => System.IO.Path.GetDirectoryName(Application.dataPath);

        /// <summary>Move the robot to the desk centre area facing +Z (set-up, ground truth).</summary>
        public static void PlaceCentre(ScenarioContext ctx, float heading = 0f)
        {
            var d = ctx.Cfg.nav;
            ctx.Place(new Vector2((d.deskMin.x + d.deskMax.x) * 0.5f, (d.deskMin.y + d.deskMax.y) * 0.5f), heading);
        }
    }
}
