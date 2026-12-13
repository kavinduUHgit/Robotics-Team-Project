using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>HUD layout, sizes and colours (dark translucent style).</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/HUD", fileName = "HudConfig")]
    public class HudConfig : ScriptableObject
    {
        [Header("Canvas")]
        [Tooltip("Reference resolution for the CanvasScaler.")] public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Tooltip("Panel background.")] public Color panelColour = new Color(0.05f, 0.06f, 0.08f, 0.72f);
        [Tooltip("Normal text.")] public Color textColour = new Color(0.92f, 0.94f, 0.96f, 1f);
        [Tooltip("Dim text (labels).")] public Color dimTextColour = new Color(0.6f, 0.65f, 0.7f, 1f);
        [Tooltip("Body font size (px at the reference resolution).")] public int fontSize = 17;
        [Tooltip("Title font size.")] public int titleFontSize = 22;
        [Tooltip("Padding inside panels (px).")] public float padding = 12f;

        [Header("Event log")]
        [Tooltip("Events shown in the log.")] public int logLines = 8;
        [Tooltip("Width of the log panel (px).")] public float logWidth = 900f;
        [Tooltip("Safety veto events.")] public Color vetoColour = new Color(1f, 0.38f, 0.35f, 1f);
        [Tooltip("Command events.")] public Color commandColour = Color.white;
        [Tooltip("Behaviour switches.")] public Color behaviourColour = new Color(0.35f, 0.9f, 1f, 1f);
        [Tooltip("Battery/dock events.")] public Color batteryColour = new Color(0.5f, 1f, 0.55f, 1f);
        [Tooltip("Everything else.")] public Color otherColour = new Color(0.75f, 0.78f, 0.82f, 1f);

        [Header("Toasts")]
        [Tooltip("How long a toast stays (s, real time).")] public float toastSeconds = 3.5f;
        [Tooltip("Toast background.")] public Color toastColour = new Color(0.12f, 0.14f, 0.2f, 0.9f);
    }
}
