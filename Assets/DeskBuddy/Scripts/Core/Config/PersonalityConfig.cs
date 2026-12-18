using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Mood, presence, focus timer and expression values.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Personality", fileName = "PersonalityConfig")]
    public class PersonalityConfig : ScriptableObject
    {
        [Tooltip("The robot's name.")] public string robotName = "Percy";

        [Header("Mood dynamics (per second, 0..1 scale)")]
        public float curiosityGainIdle = 0.01f;
        public float curiositySpendExploring = 0.02f;
        public float socialDecay = 0.002f;
        public float socialGainPerInteraction = 0.25f;
        public float energyRestGain = 0.004f;
        public float energyActivityCost = 0.002f;

        [Tooltip("Share of energy that comes from the battery (the rest from rest/activity).")] public float energyBatteryWeight = 0.6f;
        [Tooltip("Energy this far above the nap threshold already counts as sleepy.")] public float sleepyMargin = 0.1f;
        [Tooltip("Show the Charging mood while charging below this battery %.")] public float chargingMoodBelow = 95f;
        [Tooltip("Speed scale when sleepy.")] public float sleepySpeedScale = 0.75f;
        [Tooltip("Speed scale when curious or happy.")] public float livelySpeedScale = 1.1f;
        [Tooltip("Gesture size scale when sleepy or lonely.")] public float subduedGestureScale = 0.6f;
        [Tooltip("Seconds between mood history samples.")] public float moodSampleInterval = 5f;
        [Tooltip("Mood history samples kept (sparkline).")] public int moodHistoryLength = 120;
        [Header("Autonomous choices (utility thresholds)")]
        public float exploreCuriosity = 0.6f;
        public float seekAttentionSocial = 0.25f;
        public float napEnergy = 0.25f;
        [Tooltip("Seek attention at most once per this many seconds.")] public float seekAttentionCooldown = 180f;
        [Tooltip("Autonomous explore runs for this long (s).")] public float autonomousExploreDuration = 40f;
        [Tooltip("Seconds between autonomous decisions.")] public float autonomousDecisionInterval = 5f;
        [Tooltip("Only explore on its own with the battery this far above 'low' (%).")] public float exploreBatteryMargin = 10f;

        [Header("Presence")]
        [Tooltip("User counts as away after this long without input (s).")] public float autoAwayAfter = 120f;
        [Tooltip("Nap on the dock after the user has been away this long (s).")] public float napWhenAwayAfter = 300f;

        [Header("Focus timer (minutes; SimClock demo mode makes them seconds)")]
        public float focusMinutes = 25f;
        public float breakMinutes = 5f;

        [Header("Status LED colours")]
        public Color ledIdle = new Color(0.0f, 0.8f, 0.9f);
        public Color ledListening = new Color(0.6f, 0.2f, 1.0f);
        public Color ledSleeping = new Color(0.1f, 0.2f, 0.9f);
        public Color ledCharging = new Color(0.1f, 0.9f, 0.2f);
        public Color ledWarning = new Color(1.0f, 0.6f, 0.0f);
        public Color ledError = new Color(1.0f, 0.05f, 0.05f);
        public Color ledPrivacy = new Color(0.45f, 0.1f, 0.6f);
        [Tooltip("Emission intensity of the LED.")] public float ledIntensity = 4f;

        [Tooltip("LED flash on an accepted command (s).")] public float ledFlashTime = 0.15f;
        [Tooltip("Breathing period while asleep (s).")] public float ledBreathePeriod = 4f;
        [Tooltip("Pulse period while listening / alerting (s).")] public float ledPulsePeriod = 0.6f;
        [Tooltip("Brightness while in focus mode (dimmed).")] public float ledFocusDim = 0.25f;
        [Header("Phone notifications")]
        [Tooltip("How long the phone vibrates and glows (s).")] public float phoneRingSeconds = 3f;
        [Tooltip("Phone shake amplitude (m).")] public float phoneShake = 0.002f;
        [Tooltip("Phone screen glow colour.")] public Color phoneGlow = new Color(0.6f, 0.8f, 1f);
        [Tooltip("Phone screen glow intensity.")] public float phoneGlowIntensity = 2f;
        [Tooltip("A call (panel/brain 'ring my phone', or Shift+N): how long it rings out loud (s).")] public float phoneCallSeconds = 15f;
        [Tooltip("Ringtone volume (0-1, 3D sound at the phone).")] public float phoneRingVolume = 0.5f;
        [Tooltip("Ringtone: the two tones of its trill (Hz).")] public Vector2 phoneRingToneHz = new Vector2(1320f, 1760f);
        [Tooltip("Ringtone level at 1 m (dB SPL), for the robot's mics.")] public float phoneRingDbAt1m = 72f;
        [Tooltip("Hearing a ring: the sound classifier's score needed (0-1).")] public float phoneHearMinConfidence = 0.35f;
        [Tooltip("Hearing a ring: this many detections in a row before reacting.")] public int phoneHearHits = 3;
        [Tooltip("Hearing a ring: detections further apart than this start the count again (s).")] public float phoneHearGapS = 1.5f;
        [Tooltip("After reacting to a ring, ignore more ringing for this long (s).")] public float phoneReactCooldownS = 30f;
        [Header("Gestures")]
        [Tooltip("Nod distance (m).")] public float nodDistance = 0.01f;
        [Tooltip("Nods.")] public int nodCount = 2;
        [Tooltip("Startle back-off (m).")] public float startleDistance = 0.02f;
        [Header("Remember panel")]
        [Tooltip("How long the remember panel stays up (s, real time).")] public float rememberPanelSeconds = 12f;
        [Header("Sound")]
        [Tooltip("Chirp volume 0..1.")] public float chirpVolume = 0.35f;
    }
}
