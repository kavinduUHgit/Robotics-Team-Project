using DeskBuddy.Hardware;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Menu entry for the hardware self-test (spec 6, Done-when).</summary>
    public static class D3HardwareMenu
    {
        /// <summary>Run the self-test against the live devices (Play mode).</summary>
        [MenuItem("DeskBuddy/D3/Hardware Self-Test")]
        public static void SelfTest()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hardware self-test", "Enter Play mode first: the test reads the live devices.", "OK");
                return;
            }
            Debug.Log(HardwareSelfTest.Report());
        }
    }
}
