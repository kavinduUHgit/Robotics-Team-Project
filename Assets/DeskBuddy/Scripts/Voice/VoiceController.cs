using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Voice
{
    /// <summary>What the voice pipeline is doing (HUD and status LED).</summary>
    public enum VoiceState
    {
        /// <summary>Waiting for push-to-talk.</summary>
        Idle,
        /// <summary>Recording (V held).</summary>
        Listening,
        /// <summary>Transcribing.</summary>
        Thinking,
        /// <summary>Privacy mode: the microphone is off.</summary>
        Privacy,
        /// <summary>No microphone or no speech engine (use the console).</summary>
        Unavailable
    }

    /// <summary>
    /// Companion-app voice front end: hold V to talk → MicrophoneCapture → ISpeechToText
    /// (Whisper, or the stub) → the shared TextCommandInterpreter (same path as the console).
    /// M toggles privacy mode (microphone fully off). Tracks transcript, intent, confidence and
    /// latency for the HUD voice panel.
    /// </summary>
    public class VoiceController : ConfiguredBehaviour
    {
        [Tooltip("Where commands go.")] public RobotBrain brain;
        [Tooltip("Push-to-talk microphone.")] public MicrophoneCapture microphone;
        [Tooltip("Whisper engine (left empty or failing to load → stub, console only).")] public WhisperSpeechToText whisper;
        [Tooltip("Hotkeys, to register M and V in the help list.")] public KeyboardCommandSource keyboard;

        ISpeechToText _stt;
        float _releasedAt;

        /// <summary>Shared text → command path (the console uses it too).</summary>
        public TextCommandInterpreter Interpreter { get; private set; }

        /// <summary>The speech engine in use.</summary>
        public ISpeechToText SpeechToText => _stt;

        /// <summary>Current state.</summary>
        public VoiceState State
        {
            get
            {
                if (brain != null && brain.Ready && brain.BlackBoard.PrivacyMode) return VoiceState.Privacy;
                if (microphone != null && microphone.Recording) return VoiceState.Listening;
                if (_stt != null && _stt.Busy) return VoiceState.Thinking;
                if (_stt == null || !_stt.Available || microphone == null || !microphone.HasMicrophone) return VoiceState.Unavailable;
                return VoiceState.Idle;
            }
        }

        /// <summary>Last transcript (or "" if none yet).</summary>
        public string Transcript { get; private set; } = "";

        /// <summary>Release-of-V to intent latency of the last utterance (ms).</summary>
        public float LatencyMs { get; private set; }

        /// <summary>Live microphone level 0..1.</summary>
        public float Level => microphone != null ? microphone.Level : 0f;

        void Start()
        {
            Interpreter = new TextCommandInterpreter(brain, Cfg.voice.confidenceThreshold);
            _stt = whisper != null && whisper.Load() ? whisper : (ISpeechToText)new StubSpeechToText(
                whisper == null ? "no Whisper component" : whisper.Status);
            EventBus.Publish(RobotEventType.System, "VOICE", $"Speech-to-text: {(_stt.Available ? _stt.EngineName : _stt.Status)}");
            if (microphone != null) microphone.Captured += OnCaptured;
            if (keyboard != null)
            {
                keyboard.Bind(Key.M, "microphone mute (privacy mode)", TogglePrivacy);
                keyboard.Bind(Key.V, "hold to talk", () => { });   // listed for the help panel; handled in Update
            }
        }

        void OnDestroy()
        {
            if (microphone != null) microphone.Captured -= OnCaptured;
        }

        /// <summary>Microphone on/off (privacy mode), as the M key and the panel's mute button do.</summary>
        public void TogglePrivacy()
        {
            if (brain == null || !brain.Ready) return;
            brain.Submit(new Command(brain.BlackBoard.PrivacyMode ? CommandType.Unmute : CommandType.Privacy, CommandSource.Keyboard));
        }

        /// <summary>
        /// When this returns true (the PBP bridge sets it while the brain is online with speech-to-text), push-to-talk
        /// goes to the brain instead of the in-Unity Whisper; the local path stays as the Offline fallback.
        /// </summary>
        public static System.Func<bool> DeferToBrain;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDefer() => DeferToBrain = null;

        void Update()
        {
            if (microphone == null || brain == null || !brain.Ready) return;
            if (DeferToBrain != null && DeferToBrain()) { if (microphone.Recording) microphone.End(true); return; }
            if (brain.BlackBoard.PrivacyMode)
            {
                if (microphone.Recording) microphone.End(true);   // privacy wins immediately; nothing kept
                return;
            }
            var kb = Keyboard.current;
            if (kb == null || InputGate.Blocked) return;
            if (kb.vKey.wasPressedThisFrame) BeginTalk();
            if (kb.vKey.wasReleasedThisFrame) EndTalk();
        }

        /// <summary>Start recording (V pressed, or the panel's talk button held down).</summary>
        public void BeginTalk()
        {
            if (microphone == null || brain == null || !brain.Ready || microphone.Recording) return;
            if (brain.BlackBoard.PrivacyMode)
                Toasts.Show("The microphone is off (privacy mode): unmute first", ToastKind.Refused);
            else if (_stt == null || !_stt.Available)
                Toasts.Show("Voice unavailable: type commands in the console (` key)", ToastKind.Refused);
            else if (!microphone.Begin())
                Toasts.Show("No microphone found: use the console (` key)", ToastKind.Refused);
            else
                EventBus.Publish(RobotEventType.Command, "LISTENING", "Listening...");
        }

        /// <summary>Stop recording and transcribe (V released, or the talk button let go).</summary>
        public void EndTalk()
        {
            if (microphone == null || !microphone.Recording) return;
            _releasedAt = Time.realtimeSinceStartup;
            microphone.End();
        }

        void OnCaptured(float[] samples, float rms)
        {
            if (_releasedAt <= 0f) _releasedAt = Time.realtimeSinceStartup;   // hit the time limit
            if (microphone.LastWasDigitalSilence)
            {
                // Exactly zero, not just quiet: the OS is blocking the microphone.
                Transcript = "(microphone blocked)";
                Toasts.Show("The microphone sends no sound at all. On a Mac: System Settings → Privacy & Security → " +
                            "Microphone → turn on Unity, then restart Unity.", ToastKind.Refused);
                EventBus.Publish(RobotEventType.System, "MIC_BLOCKED",
                    $"Microphone '{microphone.DeviceName}' returned pure digital silence: the OS is not giving Unity the audio " +
                    "(macOS: Privacy & Security → Microphone → Unity on, then restart Unity)");
                return;
            }
            if (rms < Cfg.voice.silenceRms)
            {
                Transcript = "(silence)";
                Toasts.Show("I didn't hear anything. Hold V (or the mic button) while you speak.", ToastKind.Refused);
                return;
            }
            _stt.Transcribe(samples, OnTranscribed);
        }

        /// <summary>Handle a transcript (also used by tests to inject text as if spoken).</summary>
        public void OnTranscribed(string text)
        {
            LatencyMs = (Time.realtimeSinceStartup - _releasedAt) * 1000f;
            _releasedAt = 0f;
            Transcript = string.IsNullOrWhiteSpace(text) ? "(nothing recognised)" : text;
            if (string.IsNullOrWhiteSpace(text))
            {
                Toasts.Show("Sorry, I didn't catch that.", ToastKind.Refused);
                return;
            }
            Interpreter.Handle(text, CommandSource.Voice);
        }
    }
}
