using System;
using System.Collections.Generic;
using DeskBuddy.Choreography;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>Display modes (spec 9.3).</summary>
    public enum FaceMode { Eyes, Clock, Timer, IconCaption, Text, PhotoCountdown, Qr, Game, Disconnected, Sleeping, Error, Alert }

    /// <summary>
    /// The face, without Unity objects: emotion blending, blinks, gaze, talking squash, idle animation, overlays,
    /// captions, display modes and clip playback, rendered into a <see cref="FaceCanvas"/>. The FaceController feeds it
    /// from the robot (OLED, LEDs, speaker, neck); Expression Studio drives it in Edit mode.
    /// </summary>
    public partial class FaceEngine : IClipSink
    {
        /// <summary>Pose blend time when the emotion changes (s).</summary>
        public const float BlendS = 0.25f;

        readonly Dictionary<string, EmotionDef> _emotions;
        readonly Dictionary<string, ExpressionClip> _clips;
        readonly BlinkModel _blink;
        readonly System.Random _rng;
        readonly ClipPlayer _player;

        EyePose _from, _to, _shown;
        float _blendStart = float.NegativeInfinity;
        EmotionDef _emotion;
        float _intensity = 1f, _emotionUntil = float.PositiveInfinity;
        string _overlay;
        float _overlayUntil, _overlayStart;
        string _caption;
        float _captionUntil;
        Vector2? _gazeOverride;
        float _now;

        /// <summary>Canvas the engine draws into.</summary>
        public FaceCanvas Canvas { get; } = new FaceCanvas();
        /// <summary>Current display mode.</summary>
        public FaceMode Mode { get; private set; } = FaceMode.Eyes;
        /// <summary>Mode argument (time, text, QR payload...).</summary>
        public string ModeArgs { get; private set; } = "";
        /// <summary>Current emotion name.</summary>
        public string EmotionName => _emotion != null ? _emotion.emotionName : "neutral";
        /// <summary>Clip player.</summary>
        public ClipPlayer Clips => _player;
        /// <summary>All emotions.</summary>
        public IReadOnlyDictionary<string, EmotionDef> Emotions => _emotions;
        /// <summary>All clips.</summary>
        public IReadOnlyDictionary<string, ExpressionClip> ClipLibraryMap => _clips;

        // ---- inputs set every frame by the owner ----
        /// <summary>Speech envelope 0..1 (talking squash and bounce).</summary>
        public float TalkAmplitude;
        /// <summary>Gaze from the look-at controller (deg).</summary>
        public Vector2 GazeDeg;
        /// <summary>Baseline emotion when nothing else is set (from the mood model).</summary>
        public string BaselineEmotion = "neutral";
        /// <summary>Baseline intensity.</summary>
        public float BaselineIntensity = 0.5f;
        /// <summary>Gaze wander amount 0..1 (curiosity).</summary>
        public float Wander = 0.3f;
        /// <summary>Room temperature for the clock (°C, NaN = unknown).</summary>
        public float RoomTempC = float.NaN;
        /// <summary>Wall-clock time for the clock mode.</summary>
        public DateTime ClockTime = DateTime.Now;

        // ---- outputs for the owner ----
        /// <summary>LED colour/pattern requests (emotion or clip).</summary>
        public Action<Color, LedPattern> LedRequested;
        /// <summary>Chirp requests.</summary>
        public Action<Chirp, float> SoundRequested;
        /// <summary>Primitive triggers from clips.</summary>
        public Action<string> PrimitiveRequested;
        /// <summary>Clip neck poses (pan, tilt, relative).</summary>
        public Action<float, float, bool> NeckRequested;
        /// <summary>Clip markers (clip, marker).</summary>
        public Action<string, string> MarkerReached;
        /// <summary>The OLED tint changed.</summary>
        public Action<Color> TintRequested;

        /// <summary>Create an engine with emotions (null = library defaults) and its own random stream.</summary>
        public FaceEngine(IEnumerable<EmotionDef> emotions, System.Random rng)
        {
            _rng = rng ?? new System.Random(1);
            _emotions = EmotionLibrary.Defaults();
            if (emotions != null)
                foreach (var e in emotions)
                    if (e != null && !string.IsNullOrEmpty(e.emotionName)) _emotions[e.emotionName] = e;
            _clips = ClipLibrary.Build();
            _blink = new BlinkModel(_rng);
            _player = new ClipPlayer(this);
            _emotion = _emotions["neutral"];
            _from = _to = _shown = _emotion.pose;
        }

        /// <summary>Show an emotion at an intensity (0..1) for a duration (≤ 0 = until changed).</summary>
        public bool SetEmotion(string name, float intensity = 1f, float duration = 0f)
        {
            if (name == null || !_emotions.TryGetValue(name.ToLowerInvariant(), out var e)) return false;
            bool changed = e != _emotion || !Mathf.Approximately(intensity, _intensity);
            _fromBaseline = false;
            _emotion = e;
            _intensity = Mathf.Clamp01(intensity);
            _emotionUntil = duration > 0f ? _now + duration : float.PositiveInfinity;
            if (changed) StartBlend(TargetPose(e, _intensity));
            LedRequested?.Invoke(e.ledColour, e.ledPattern);
            TintRequested?.Invoke(e.tint);
            if (e.playChirp) SoundRequested?.Invoke(e.chirp, 0.7f);
            if (!string.IsNullOrEmpty(e.overlay) && e.overlay != "thinking") ShowOverlay(e.overlay, 1.5f);
            return true;
        }

        /// <summary>Play a clip by name.</summary>
        public bool PlayClip(string name)
        {
            if (name == null || !_clips.TryGetValue(name, out var c)) return false;
            _player.Play(c, _now);
            return true;
        }

        /// <summary>Switch the display mode.</summary>
        public void SetMode(FaceMode mode, string args = "")
        {
            if (mode == FaceMode.Alert)
            {
                _alertSeen = _now;
                if (Mode == mode && ModeArgs == args) return;   // a refresh keeps the animation running
            }
            Mode = mode;
            ModeArgs = args ?? "";
            _modeStart = _now;
        }

        /// <summary>Show an overlay icon for a while.</summary>
        public bool ShowOverlay(string icon, float seconds)
        {
            if (!FaceIcons.Has(icon)) return false;
            _overlay = icon;
            _overlayStart = _now;
            _overlayUntil = _now + Mathf.Max(0.1f, seconds);
            return true;
        }

        /// <summary>Override the gaze (normalised −1..1 per axis), or null to follow the look-at controller.</summary>
        public void SetGaze(Vector2? gaze) => _gazeOverride = gaze;

        /// <summary>Show a caption line at the bottom.</summary>
        public void Caption(string text, float seconds)
        {
            _caption = text;
            _captionUntil = _now + Mathf.Max(0.2f, seconds);
        }

        EyePose TargetPose(EmotionDef e, float intensity) => EyePose.Lerp(_emotions["neutral"].pose, e.pose, intensity);

        void StartBlend(EyePose to)
        {
            _from = _shown;
            _to = to;
            _blendStart = _now;
        }

        /// <summary>Advance to <paramref name="now"/> and draw the frame.</summary>
        public void Tick(float now)
        {
            _now = now;
            _player.Update(now);
            // Back to the mood's baseline when a timed emotion ends, and follow the baseline while showing it.
            if (now > _emotionUntil || _fromBaseline && (_emotion.emotionName != BaselineEmotion || !Mathf.Approximately(_intensity, BaselineIntensity)))
            {
                SetEmotion(BaselineEmotion, BaselineIntensity);
                _fromBaseline = true;
            }
            _blink.Sleepiness = _emotion.emotionName == "sleepy" ? 1f : 0f;
            _blink.Update(now);
            _shown = EyePose.Lerp(_from, _to, Ease.InOut((now - _blendStart) / BlendS));
            Render();
        }

        bool _fromBaseline = true;

        // ---- IClipSink ----
        void IClipSink.ClipEmotion(string emotion, float intensity) => SetEmotion(emotion, intensity, ExpressionClip.MaxDuration);
        void IClipSink.ClipOverlay(string icon, float seconds) => ShowOverlay(icon, seconds);
        void IClipSink.ClipCaption(string text, float seconds) => Caption(text, seconds);
        void IClipSink.ClipNeck(float pan, float tilt, bool relative) => NeckRequested?.Invoke(pan, tilt, relative);
        void IClipSink.ClipBody(string primitive) => PrimitiveRequested?.Invoke(primitive);
        void IClipSink.ClipLed(Color colour, LedPattern pattern) => LedRequested?.Invoke(colour, pattern);
        void IClipSink.ClipSound(Chirp chirp, float volume) => SoundRequested?.Invoke(chirp, volume);
        void IClipSink.ClipMarker(string clip, string marker) => MarkerReached?.Invoke(clip, marker);
    }
}
