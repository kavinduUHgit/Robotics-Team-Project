using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Microphone, speech-to-text and intent-parser values.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Voice", fileName = "VoiceConfig")]
    public class VoiceConfig : ScriptableObject
    {
        [Header("Microphone")]
        [Tooltip("Sample rate Whisper expects (Hz).")] public int sampleRate = 16000;
        [Tooltip("Longest push-to-talk recording (s).")] public float maxRecordSeconds = 6f;
        [Tooltip("Recordings quieter than this RMS are ignored as silence.")] public float silenceRms = 0.005f;
        [Tooltip("Microphone to use: part of its name (e.g. \"MacBook\"), or empty for the system default input.")]
        public string microphoneDevice = "";

        [Header("Intent parser")]
        [Tooltip("Below this confidence the robot says it didn't catch that.")] [Range(0f, 1f)]
        public float confidenceThreshold = 0.6f;

        [Header("Whisper (Unity Inference Engine)")]
        [Tooltip("Folder under Assets/DeskBuddy/Models/ML with the Whisper files.")] public string whisperFolder = "Whisper";
        [Tooltip("Longest transcript in tokens.")] public int maxTokens = 48;
        [Tooltip("Decoder steps run per frame (spreads the work so the sim does not freeze).")] public int decoderStepsPerFrame = 4;
    }
}
