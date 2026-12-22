using System;
using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.Personality;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// The robot's face (spec 9.7): runs a <see cref="FaceEngine"/> every frame into the OLED, drives the LED bar
    /// patterns, plays chirps, feeds clip neck keys to the look-at controller and body keys to the action server.
    /// API: SetEmotion, PlayClip, SetMode, ShowOverlay, SetGaze, Caption — reachable from PBP (P6) and the console.
    /// </summary>
    public partial class FaceController : MonoBehaviour
    {
        public OledDisplay oled;
        public LedBar ledBar;
        public ChirpSynth chirps;
        public SpeakerDevice speaker;
        public LookAtController lookAt;
        public ActionServer actions;
        public RobotBrain brain;
        [Tooltip("Emotion assets (Data/Emotions); missing ones use the built-in defaults.")] public EmotionDef[] emotions;
        [Tooltip("Allow chirps from emotions and clips.")] public bool sound = true;
        [Tooltip("Speaker amplitude that counts as full talking.")] public float talkFullScale = 0.25f;

        /// <summary>Room temperature source for the clock (P6 RoomEnvironment).</summary>
        public Func<float> RoomTemperature;

        /// <summary>A clip marker was reached (clip, marker): sent to the brain.</summary>
        public event Action<string, string> MarkerReached;

        FaceEngine _engine;
        Color _ledColour = new Color(0.2f, 0.7f, 1f);
        LedPattern _ledPattern = LedPattern.Breathe;
        System.Random _rng;
        bool _neckThisFrame;
        float _commandTime = -1f;
        byte[] _beforeCommand;

        /// <summary>The engine (Studio, tests).</summary>
        public FaceEngine Engine => _engine ?? (_engine = MakeEngine());

        /// <summary>Command → first changed pixel latency of the last measured command (ms; T12).</summary>
        public float LastLatencyMs { get; private set; } = -1f;

        FaceEngine MakeEngine()
        {
            _rng = SimRandom.CreateStream("face");
            var e = new FaceEngine(emotions, _rng);
            e.LedRequested = (c, p) =>
            {
                // A timed brain override wins until it expires; an open-ended one lasts until the next emotion.
                if (Time.time < _ledOverrideUntil && !float.IsPositiveInfinity(_ledOverrideUntil)) return;
                _ledOverrideUntil = float.NegativeInfinity;
                _ledColour = c; _ledPattern = p;
            };
            e.SoundRequested = (ch, v) => { if (sound && chirps != null) chirps.Play(ch, v); };
            e.PrimitiveRequested = name => actions?.Submit(RobotAction.Make("play_clip", ActionPriority.Brain).With("name", name), out _);
            e.NeckRequested = OnClipNeck;
            e.MarkerReached = (clip, marker) => MarkerReached?.Invoke(clip, marker);
            e.TintRequested = tint => { if (oled != null) oled.SetBrightness(oled.Brightness, tint); };
            return e;
        }

        void Start()
        {
            if (actions != null) actions.PlayFaceClip = PlayClip;
            // The clock shows the robot's own room sensor (SHT45) reading.
            if (RoomTemperature == null) RoomTemperature = () => DeskBuddy.World.RoomEnvironment.Active != null ? DeskBuddy.World.RoomEnvironment.Active.Read().TempC : float.NaN;
        }

        // ------------------------------------------------------------------ API
        /// <summary>Show an emotion (intensity 0..1) for a duration (≤ 0 = until changed).</summary>
        public bool SetEmotion(string name, float intensity = 1f, float duration = 0f) { MarkCommand(); return Engine.SetEmotion(name, intensity, duration); }
        /// <summary>Play an expression clip.</summary>
        public bool PlayClip(string name) { MarkCommand(); return Engine.PlayClip(name); }
        /// <summary>Switch the display mode (args: see <see cref="FaceMode"/> renderers).</summary>
        public void SetMode(FaceMode mode, string args = "") { MarkCommand(); Engine.SetMode(mode, args); }
        /// <summary>Switch the display mode by name (eyes, clock, timer, icon_caption, text, photo_countdown, qr, game, disconnected, sleeping, error, alert).</summary>
        public bool SetMode(string mode, string args = "")
        {
            if (!TryParseMode(mode, out var m)) return false;
            SetMode(m, args);
            return true;
        }
        /// <summary>Show an overlay icon.</summary>
        public bool ShowOverlay(string icon, float seconds) { MarkCommand(); return Engine.ShowOverlay(icon, seconds); }
        /// <summary>Gaze override (−1..1 each axis), or null to follow attention.</summary>
        public void SetGaze(Vector2? gaze) { MarkCommand(); Engine.SetGaze(gaze); }
        /// <summary>Caption at the bottom of the face.</summary>
        public void Caption(string text, float seconds) { MarkCommand(); Engine.Caption(text, seconds); }

        /// <summary>Brain LED override (PBP led) for some seconds (≤ 0 = until the next emotion sets its own colour).</summary>
        public void OverrideLeds(Color c, LedPattern p, float seconds)
        {
            _ledColour = c;
            _ledPattern = p;
            _ledOverrideUntil = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
        }

        float _ledOverrideUntil = float.NegativeInfinity;

        /// <summary>Mode name → enum (accepts snake_case).</summary>
        public static bool TryParseMode(string s, out FaceMode m) =>
            Enum.TryParse((s ?? "").Replace("_", ""), true, out m);

        void MarkCommand()
        {
            if (oled == null) return;
            _commandTime = Time.realtimeSinceStartup;
            if (_beforeCommand == null || _beforeCommand.Length != oled.Pixels.Length) _beforeCommand = new byte[oled.Pixels.Length];
            Array.Copy(oled.Pixels, _beforeCommand, _beforeCommand.Length);
        }

        // ------------------------------------------------------------------ frame
        void LateUpdate()
        {
            var e = Engine;
            e.TalkAmplitude = speaker != null ? Mathf.Clamp01(speaker.Amplitude / Mathf.Max(1e-3f, talkFullScale)) : 0f;
            e.GazeDeg = lookAt != null ? lookAt.EyeOffset : Vector2.zero;
            e.ClockTime = DateTime.Now;
            e.RoomTempC = RoomTemperature != null ? RoomTemperature() : float.NaN;
            UpdateBaseline(e);
            _neckThisFrame = false;
            e.Tick(Time.time);
            if (!_neckThisFrame && lookAt != null) lookAt.Additive = Vector2.zero;
            Present(e);
            UpdateLeds();
        }

        void UpdateBaseline(FaceEngine e)
        {
            var mood = brain != null && brain.Ready ? brain.BlackBoard.Mood : null;
            if (mood == null) return;
            e.Wander = Mathf.Clamp01(mood.Curiosity);
            switch (mood.Mood)
            {
                case Mood.Happy: e.BaselineEmotion = "happy"; e.BaselineIntensity = 0.35f; break;
                case Mood.Curious: e.BaselineEmotion = "curious"; e.BaselineIntensity = 0.5f; break;
                case Mood.Sleepy: e.BaselineEmotion = "sleepy"; e.BaselineIntensity = 0.5f + 0.5f * (1f - mood.Energy); break;
                case Mood.Lonely: e.BaselineEmotion = "sad"; e.BaselineIntensity = 0.4f; break;
                case Mood.Focused: e.BaselineEmotion = "focused"; e.BaselineIntensity = 0.6f; break;
                case Mood.Charging: e.BaselineEmotion = "happy"; e.BaselineIntensity = 0.25f; break;
            }
        }

        void Present(FaceEngine e)
        {
            if (oled == null) return;
            Array.Copy(e.Canvas.Pixels, oled.Pixels, Mathf.Min(e.Canvas.Pixels.Length, oled.Pixels.Length));
            oled.Present();
            if (_commandTime < 0f || _beforeCommand == null) return;
            for (int i = 0; i < _beforeCommand.Length; i++)
                if (_beforeCommand[i] != oled.Pixels[i])
                {
                    LastLatencyMs = (Time.realtimeSinceStartup - _commandTime) * 1000f;
                    _commandTime = -1f;
                    return;
                }
        }

        void OnClipNeck(float pan, float tilt, bool relative)
        {
            if (lookAt == null) return;
            _neckThisFrame = true;
            if (relative) lookAt.Additive = new Vector2(pan, tilt);
            else { lookAt.Additive = Vector2.zero; lookAt.Override(pan, tilt); }
        }

        void UpdateLeds()
        {
            if (ledBar == null || ledBar.Count == 0) return;
            float t = Time.time;
            switch (_ledPattern)
            {
                case LedPattern.Off: ledBar.SetAll(Color.black); break;
                case LedPattern.Solid: ledBar.SetAll(_ledColour); break;
                case LedPattern.Breathe: ledBar.SetAll(_ledColour * (0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 1.6f)))); break;
                case LedPattern.Pulse: ledBar.SetAll(_ledColour * (0.3f + 0.7f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 6f), 3f))); break;
                case LedPattern.Chase:
                    for (int i = 0; i < ledBar.Count; i++)
                        ledBar.SetPixel(i, _ledColour * (Mathf.Repeat(t * 6f - i, ledBar.Count) < 1.5f ? 1f : 0.15f));
                    break;
                case LedPattern.Sparkle:
                    for (int i = 0; i < ledBar.Count; i++)
                        ledBar.SetPixel(i, _ledColour * (_rng.NextDouble() < 0.15 ? 1f : 0.3f));
                    break;
            }
        }
    }
}
