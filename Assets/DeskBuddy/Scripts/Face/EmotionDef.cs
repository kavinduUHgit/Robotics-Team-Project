using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>Small idle motions an emotion adds to the eyes.</summary>
    public enum IdleAnim { None, Bob, Wander, Pulse, Droop, Jitter, Sway, Bounce }

    /// <summary>LED bar patterns.</summary>
    public enum LedPattern { Solid, Breathe, Pulse, Sparkle, Chase, Off }

    /// <summary>
    /// One emotion (spec 9.4): eye pose, idle animation, LED colour/pattern, default chirp and an optional overlay.
    /// Assets live in Data/Emotions (built from <see cref="EmotionLibrary"/>, then editable in the inspector or the
    /// Expression Studio).
    /// </summary>
    [CreateAssetMenu(menuName = "DeskBuddy/D3/Emotion", fileName = "Emotion")]
    public class EmotionDef : ScriptableObject
    {
        [Tooltip("Name used by the API (happy, curious, ...).")] public string emotionName = "neutral";
        public EyePose pose = EyePose.Neutral;
        public IdleAnim idle = IdleAnim.None;
        [Tooltip("LED bar colour.")] public Color ledColour = new Color(0.2f, 0.6f, 1f);
        public LedPattern ledPattern = LedPattern.Breathe;
        [Tooltip("Chirp played when the emotion is set (if sound is allowed).")] public Chirp chirp = Chirp.Ack;
        [Tooltip("Play the chirp when set.")] public bool playChirp;
        [Tooltip("Overlay icon shown with the emotion (\"\" = none).")] public string overlay = "";
        [Tooltip("Eye colour on the OLED tint (the panel is mono; the shader tints it).")] public Color tint = Color.white;
    }
}
