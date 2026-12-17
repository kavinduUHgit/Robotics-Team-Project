using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Voice;
using UnityEngine;

namespace DeskBuddy.Personality
{
    /// <summary>
    /// Non-verbal expression: the status LED (a proposed WS2812 on top of the robot) and chirps.
    /// LED, highest priority first: error/E-STOP red · privacy purple dot pattern · listening
    /// purple pulse · accepted-command white flash · warning/break amber · charging green ·
    /// sleeping slow blue breathing · focus dim blue · idle cyan.
    /// In the real system the companion app would send these colours over Bluetooth.
    /// </summary>
    public class ExpressionController : ConfiguredBehaviour
    {
        [Tooltip("The brain whose state is shown.")] public RobotBrain brain;
        [Tooltip("The LED's renderer (emissive material).")] public Renderer led;
        [Tooltip("D3: the RGB LED bar device (used instead of the renderer when set).")] public DeskBuddy.Hardware.LedBar ledBar;
        [Tooltip("Chirps on the robot.")] public ChirpSynth chirps;
        [Tooltip("Voice pipeline (for the listening state).")] public VoiceController voice;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock _block;
        float _flashUntil, _errorUntil, _amberUntil;

        /// <summary>Current LED colour (for the HUD).</summary>
        public Color Colour { get; private set; }

        void Awake() => _block = new MaterialPropertyBlock();

        void OnEnable() => EventBus.Published += OnEvent;

        void OnDisable() => EventBus.Published -= OnEvent;

        void OnEvent(RobotEvent e)
        {
            var p = Cfg.personality;
            float now = Time.unscaledTime;
            switch (e.Code)
            {
                case "ACCEPTED": _flashUntil = now + p.ledFlashTime; PlayChirp(Personality.Chirp.Ack, 0.5f); break;
                case "LISTENING": PlayChirp(Personality.Chirp.Listening); break;
                case "CLIFF_FRONT": case "CLIFF_BACK": case "STALLED":
                    _errorUntil = now + 1f; PlayChirp(Personality.Chirp.Alert, 0.7f); break;          // startle
                case "BATTERY_LOW": case "BATTERY_CRITICAL": _amberUntil = now + 3f; PlayChirp(Personality.Chirp.Sad); break;
                case "DOCKED": PlayChirp(Personality.Chirp.Happy); break;
                case "SLEEP": PlayChirp(Personality.Chirp.Sleepy); break;
                case "WAKE": PlayChirp(Personality.Chirp.Happy, 0.6f); break;
                case "CHIRP_HAPPY": case "ATTENTION": PlayChirp(Personality.Chirp.Happy); break;
                case "PHONE_QUIET": _amberUntil = now + p.phoneRingSeconds; break;   // focus: light only, no sound
                case "GREET": _flashUntil = now + 3f * p.ledFlashTime; break;          // its toast chirps
                case "BREAK_REMINDER": _amberUntil = now + 3f; break;              // its toast chirps
                case "MOOD":
                    if (e.Message.EndsWith("Lonely")) PlayChirp(Personality.Chirp.Sad, 0.4f);
                    break;
            }
        }

        void PlayChirp(Chirp c, float volume = 1f)
        {
            // Focus mode means quiet: only alerts the user asked for get through.
            if (brain != null && brain.Ready && brain.BlackBoard.Focusing && c != Personality.Chirp.Alert) return;
            if (chirps != null) chirps.Play(c, volume);
        }

        void Update()
        {
            if ((led == null && ledBar == null) || brain == null || !brain.Ready) return;
            var bb = brain.BlackBoard;
            var p = Cfg.personality;
            float now = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2f * Mathf.PI / p.ledPulsePeriod);
            float breathe = 0.15f + 0.85f * (0.5f + 0.5f * Mathf.Sin(now * 2f * Mathf.PI / p.ledBreathePeriod));
            Color c;
            float k = 1f;
            if (bb.Link != null && (bb.Telemetry.Has(SafetyFlags.EStop) || now < _errorUntil)) c = p.ledError;
            else if (bb.PrivacyMode)
            {
                // Dot pattern: two short blinks every two seconds.
                float t = now % 2f;
                c = p.ledPrivacy;
                k = (t < 0.12f || (t > 0.3f && t < 0.42f)) ? 1f : 0.08f;
            }
            else if (voice != null && voice.State == VoiceState.Listening) { c = p.ledListening; k = 0.3f + 0.7f * pulse; }
            else if (now < _flashUntil) c = Color.white;
            else if (now < _amberUntil || bb.Focus.State == FocusState.Break || bb.BatteryPercent < Cfg.battery.lowPercent)
            { c = p.ledWarning; k = 0.4f + 0.6f * pulse; }
            else if (bb.Telemetry.Charging) c = p.ledCharging;
            else if (bb.Sleeping) { c = p.ledSleeping; k = bb.Focusing ? p.ledFocusDim : breathe; }
            else if (bb.Focusing) { c = p.ledSleeping; k = p.ledFocusDim; }
            else c = p.ledIdle;
            Colour = c * k;
            if (ledBar != null) { ledBar.SetAll(c * k); return; }
            led.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, c * (k * p.ledIntensity));
            _block.SetColor(BaseColorId, Color.Lerp(Color.black, c, k));
            led.SetPropertyBlock(_block);
        }
    }
}
