using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// The phone prop. Two ways it gets attention, both *world* only:
    /// <list type="bullet">
    /// <item>a notification (N key → PHONE_RING event): it vibrates and its screen lights up for a few seconds; the robot
    /// learns only *that* one arrived, as a real companion app would over Bluetooth;</item>
    /// <item>a call (<see cref="Ring"/>: Shift+N, the brain's "ring my phone", PBP <c>sim.world</c>): it rings out loud,
    /// buzzes and glows. Nobody tells the robot: it has to hear the ringtone (head mics' sound classifier) and see the phone.</item>
    /// </list>
    /// It lies face-down, so a small light under it also spills onto the desk around its edges.
    /// </summary>
    public class PhoneNotifier : ConfiguredBehaviour
    {
        [Tooltip("Screen renderer (emission while ringing).")] public Renderer screen;

        const int ToneRate = 22050;          // ringtone clip sample rate (Hz)
        const float TrillS = 0.05f;          // each tone of the trill (s)
        const float BurstS = 0.4f, GapS = 0.2f, PauseS = 1.0f;   // ring pattern: burst, gap, burst, pause

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>The phone on the desk (null if the scene has none).</summary>
        public static PhoneNotifier Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = null;

        Vector3 _rest;
        float _ringUntil, _callUntil;
        Light _glow;
        AudioSource _audio;
        MaterialPropertyBlock _block;
        System.Random _rng;

        /// <summary>True while it buzzes and glows (notification or call).</summary>
        public bool Ringing => Time.time < Mathf.Max(_ringUntil, _callUntil);

        /// <summary>True while a call rings out loud.</summary>
        public bool CallRinging => Time.time < _callUntil;

        /// <summary>True when the ringtone is sounding right now (a call, inside a burst of the ring pattern).</summary>
        public bool AudibleNow => CallRinging && InBurst(Time.time);

        /// <summary>Ringtone level at 1 m (dB SPL), for the mic simulation.</summary>
        public float RingDbAt1m => Cfg.personality.phoneRingDbAt1m;

        void Awake()
        {
            _rest = transform.localPosition;
            _block = new MaterialPropertyBlock();
            _rng = SimRandom.CreateStream("phone");
            var go = new GameObject("RingGlow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.004f;
            _glow = go.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.range = 0.18f;
            _glow.color = Cfg.personality.phoneGlow;
            _glow.shadows = LightShadows.None;
            _glow.enabled = false;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.loop = true;
            _audio.spatialBlend = 1f;
            _audio.minDistance = 0.3f;
            _audio.clip = MakeRingtone(Cfg.personality.phoneRingToneHz);
        }

        void OnEnable()
        {
            Active = this;
            EventBus.Published += OnEvent;
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            EventBus.Published -= OnEvent;
        }

        void OnEvent(RobotEvent e)
        {
            if (e.Code == "PHONE_RING") Ring();
        }

        /// <summary>A notification: vibrate and light up for a few seconds (silent).</summary>
        public void Ring() => _ringUntil = Time.time + Cfg.personality.phoneRingSeconds;

        /// <summary>A call: ring out loud, buzz and glow for <paramref name="seconds"/> (≤ 0: the configured length).</summary>
        public void Ring(float seconds)
        {
            _callUntil = Time.time + (seconds > 0f ? seconds : Cfg.personality.phoneCallSeconds);
            EventBus.Publish(RobotEventType.System, "SIM_PHONE_CALL", $"(sim) the phone is ringing for {_callUntil - Time.time:0} s");
        }

        /// <summary>Stop a call ringing.</summary>
        public void Silence() => _callUntil = 0f;

        static bool InBurst(float t)
        {
            float k = t % (2f * BurstS + GapS + PauseS);
            return k < BurstS || (k >= BurstS + GapS && k < 2f * BurstS + GapS);
        }

        void Update()
        {
            var p = Cfg.personality;
            bool ringing = Ringing;
            // Vibration comes in bursts, like a real phone: 0.4 s on, 0.2 s off.
            bool buzz = ringing && (Time.time % 0.6f) < 0.4f;
            transform.localPosition = buzz
                ? _rest + new Vector3((float)(_rng.NextDouble() - 0.5), 0f, (float)(_rng.NextDouble() - 0.5)) * (2f * p.phoneShake)
                : _rest;
            _glow.enabled = ringing;
            _glow.intensity = ringing ? p.phoneGlowIntensity * (0.7f + 0.3f * Mathf.Sin(Time.time * 12f)) : 0f;
            if (screen != null)
            {
                screen.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, ringing ? p.phoneGlow * p.phoneGlowIntensity : Color.black);
                screen.SetPropertyBlock(_block);
            }
            bool call = CallRinging;
            _audio.volume = p.phoneRingVolume;
            if (call && !_audio.isPlaying) { _audio.timeSamples = 0; _audio.Play(); }
            else if (!call && _audio.isPlaying) _audio.Stop();
        }

        /// <summary>A trilling two-tone ringtone in the same burst pattern as <see cref="InBurst"/> (one loop).</summary>
        static AudioClip MakeRingtone(Vector2 hz)
        {
            float loop = 2f * BurstS + GapS + PauseS;
            int n = Mathf.RoundToInt(loop * ToneRate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / ToneRate;
                if (!InBurst(t)) continue;
                float f = ((int)(t / TrillS) % 2 == 0) ? hz.x : hz.y;
                data[i] = 0.4f * Mathf.Sin(2f * Mathf.PI * f * t);
            }
            var clip = AudioClip.Create("Ringtone", n, 1, ToneRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
