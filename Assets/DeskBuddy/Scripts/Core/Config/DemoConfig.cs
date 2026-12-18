using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Timing and places for the F1 demo (DemoDirector) and the test scenarios.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Demo and tests", fileName = "DemoConfig")]
    public class DemoConfig : ScriptableObject
    {
        [Header("Demo pacing (s)")]
        [Tooltip("Caption shown this long before the step starts.")] public float captionLead = 2.5f;
        [Tooltip("Short pause between actions.")] public float shortPause = 1.5f;
        [Tooltip("Time to read a result caption.")] public float readPause = 3f;
        [Tooltip("A step gives up after this long.")] public float stepTimeout = 60f;
        [Header("Demo steps")]
        [Tooltip("Explore step length (s).")] public float exploreSeconds = 20f;
        [Tooltip("A clear spot near an empty stretch of desk edge (x, z): right side, between the mouse pad and the dock lane.")] public Vector2 edgeSpot = new Vector2(0.52f, -0.03f);
        [Tooltip("Heading from the edge spot towards the edge (deg; 90 = +X, the right edge).")] public float edgeHeadingDeg = 90f;
        [Tooltip("Drive this far at the edge (cm): further than the edge is.")] public float edgeDriveCm = 40f;
        [Tooltip("Hold W for this long in the override step (s).")] public float holdSeconds = 3f;
        [Tooltip("Turns smaller than this are skipped (deg).")] public float turnTolerance = 5f;
        [Tooltip("Battery is forced to this % for the docking step.")] public float forcedBatteryPercent = 22f;

        [Header("D3: Demo Director v2")]
        [Tooltip("A v2 step is marked skipped after this long (s).")] public float v2StepTimeout = 45f;
        [Tooltip("Docking step timeout (s): low battery → home → charging.")] public float v2DockTimeout = 120f;
        [Tooltip("How long the brain stays unplugged in the watchdog step (s).")] public float brainDownSeconds = 4f;
        [Tooltip("How long to wait for the brain to reconnect (s).")] public float brainReconnectTimeout = 20f;
        [Tooltip("Pause after a spoken line before checking the result (s).")] public float speechPause = 4f;
    }
}
