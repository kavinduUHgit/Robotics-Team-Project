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
        [Header("Status and sensor panels")]
        [Tooltip("Status/sensor refresh interval (s, real time).")] public float statusRefresh = 0.1f;
        [Tooltip("Status panel size (px).")] public Vector2 statusSize = new Vector2(520f, 170f);
        [Tooltip("Longest behaviour reason shown (chars).")] public int statusReasonChars = 48;
        [Tooltip("LED swatch size (px).")] public float ledSwatchSize = 22f;
        [Tooltip("Swatch brightness floor so a dark LED still shows.")] public float ledSwatchMin = 0.15f;
        [Tooltip("Sensor panel size (px).")] public Vector2 sensorSize = new Vector2(380f, 330f);
        [Tooltip("Sonar bar range (m).")] public float sensorSonarMax = 0.5f;
        [Tooltip("Sensor bar height (px).")] public float sensorBarHeight = 14f;
        [Tooltip("Indicator size (px).")] public float sensorDotSize = 14f;
        [Tooltip("First indicator x (px).")] public float sensorDotStart = 90f;
        [Tooltip("Indicator spacing (px).")] public float sensorDotSpacing = 70f;
        [Tooltip("Indicator/bar off colour.")] public Color sensorOffColour = new Color(1f, 1f, 1f, 0.12f);
        [Header("Demo captions")]
        [Tooltip("Caption size (px).")] public Vector2 captionSize = new Vector2(1100f, 70f);
        [Tooltip("Caption font size.")] public int captionFontSize = 28;
        [Tooltip("Events shown in the log.")] public int logLines = 8;
        [Tooltip("Width of the log panel (px).")] public float logWidth = 900f;
        [Tooltip("Safety veto events.")] public Color vetoColour = new Color(1f, 0.38f, 0.35f, 1f);
        [Tooltip("Command events.")] public Color commandColour = Color.white;
        [Tooltip("Behaviour switches.")] public Color behaviourColour = new Color(0.35f, 0.9f, 1f, 1f);
        [Tooltip("Battery/dock events.")] public Color batteryColour = new Color(0.5f, 1f, 0.55f, 1f);
        [Tooltip("Everything else.")] public Color otherColour = new Color(0.75f, 0.78f, 0.82f, 1f);

        [Header("Robot camera panel")]
        [Tooltip("On-screen size of the robot camera view (px, 4:3).")] public Vector2 robotCamSize = new Vector2(440f, 330f);

        [Header("Minimap")]
        [Tooltip("On-screen size of the minimap (px).")] public Vector2 minimapSize = new Vector2(440f, 308f);
        [Tooltip("Texture pixels per map cell.")] public int minimapPixelsPerCell = 3;
        [Tooltip("Redraw interval (s, real time).")] public float minimapRefresh = 0.2f;
        public Color mapUnknown = new Color(0.10f, 0.11f, 0.13f, 0.85f);
        public Color mapFree = new Color(0.30f, 0.33f, 0.36f, 0.9f);
        public Color mapVisited = new Color(0.45f, 0.50f, 0.55f, 0.95f);
        public Color mapOccupied = new Color(0.85f, 0.85f, 0.85f, 1f);
        public Color mapEdge = new Color(1f, 0.30f, 0.25f, 1f);
        public Color mapPath = new Color(0.30f, 0.85f, 1f, 1f);
        [Tooltip("The robot's own pose estimate.")] public Color mapPose = new Color(1f, 0.6f, 0.1f, 1f);
        [Tooltip("Ground truth from the SimulationOracle (debug ghost).")] public Color mapGhost = new Color(1f, 1f, 1f, 0.45f);
        public Color mapDock = new Color(0.4f, 1f, 0.5f, 1f);
        public Color mapObject = new Color(1f, 0.9f, 0.2f, 1f);

        [Header("Console and voice")]
        [Tooltip("Lines of console history shown.")] public int consoleLines = 5;
        [Tooltip("Console width (px).")] public float consoleWidth = 900f;
        [Tooltip("Voice panel size (px).")] public Vector2 voicePanelSize = new Vector2(440f, 150f);
        [Tooltip("Microphone level bar.")] public Color levelColour = new Color(0.6f, 0.3f, 1f, 1f);
        [Tooltip("Accent for good news.")] public Color successColour = new Color(0.4f, 1f, 0.55f, 1f);
        [Tooltip("Accent for attention.")] public Color alertColour = new Color(1f, 0.7f, 0.2f, 1f);
        [Tooltip("Toasts shown at once.")] public int maxToasts = 3;

        [Header("Toasts")]
        [Tooltip("How long a toast stays (s, real time).")] public float toastSeconds = 3.5f;
        [Tooltip("Toast background.")] public Color toastColour = new Color(0.12f, 0.14f, 0.2f, 0.9f);

        [Header("Theme")]
        [Tooltip("Accent: the robot's orange, for the selected tab, switched-on buttons and titles.")] public Color accentColour = new Color(1f, 0.478f, 0.102f, 1f);
        [Tooltip("Panel corner radius (px).")] public float cornerRadius = 10f;
        [Tooltip("Section titles (small caps above a panel's content).")] public int sectionTitleSize = 13;

        [Header("Control panel")]
        [Tooltip("Control panel size (px), bottom-left.")] public Vector2 controlSize = new Vector2(560f, 300f);
        [Tooltip("Command buttons per row.")] public int buttonColumns = 3;
        [Tooltip("Button height (px).")] public float buttonHeight = 40f;
        [Tooltip("Gap between buttons (px).")] public float buttonSpacing = 8f;
        [Tooltip("Tab strip height (px).")] public float tabHeight = 32f;
        [Tooltip("Header height (px): title, mic, E-STOP.")] public float controlHeaderHeight = 52f;
        [Tooltip("Button face.")] public Color buttonColour = new Color(1f, 1f, 1f, 0.07f);
        [Tooltip("Button face under the pointer.")] public Color buttonHoverColour = new Color(1f, 1f, 1f, 0.14f);
        [Tooltip("Button face while pressed.")] public Color buttonPressedColour = new Color(1f, 1f, 1f, 0.24f);
        [Tooltip("Key hint chip.")] public Color keyChipColour = new Color(1f, 1f, 1f, 0.10f);
        [Tooltip("E-STOP button.")] public Color estopColour = new Color(0.84f, 0.15f, 0.24f, 1f);
        [Tooltip("Width of the E-STOP and talk buttons (px).")] public float headerButtonWidth = 112f;
    }
}
