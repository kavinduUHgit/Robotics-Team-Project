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

        [Header("Autonomous choices (utility thresholds)")]
        public float exploreCuriosity = 0.6f;
        public float seekAttentionSocial = 0.25f;
        public float napEnergy = 0.25f;
        [Tooltip("Seek attention at most once per this many seconds.")] public float seekAttentionCooldown = 180f;
        [Tooltip("Autonomous explore runs for this long (s).")] public float autonomousExploreDuration = 40f;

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

        [Header("Sound")]
        [Tooltip("Chirp volume 0..1.")] public float chirpVolume = 0.35f;
    }
}
