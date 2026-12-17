using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The 28 mm speaker at Mount_Speaker (spec 6.14): a 3D AudioSource band-limited like a small driver
    /// (high-pass 300 Hz, low-pass 8 kHz), and an amplitude envelope the face uses for talking eyes. ChirpSynth plays
    /// through the same AudioSource.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SpeakerDevice : DeviceBehaviour
    {
        [Tooltip("Envelope release (s): how fast the level falls back.")] public float release = 0.08f;

        AudioSource _src;
        volatile float _rms;
        float _env;

        /// <inheritdoc/>
        protected override string DefaultId => "speaker";

        /// <summary>The AudioSource (also used by ChirpSynth).</summary>
        public AudioSource Source => _src;

        /// <summary>Smoothed output level 0..1 (for talking eyes).</summary>
        public float Amplitude => _env;

        /// <summary>Something is playing.</summary>
        public bool Playing => _src != null && _src.isPlaying;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _src = GetComponent<AudioSource>();
            Configure();
        }

        /// <summary>Apply the speaker settings to the AudioSource and filters.</summary>
        public void Configure()
        {
            if (_src == null) _src = GetComponent<AudioSource>();
            var s = Hw.speaker;
            _src.spatialBlend = 1f;
            _src.minDistance = s.minDistance;
            _src.rolloffMode = AudioRolloffMode.Logarithmic;
            _src.playOnAwake = false;
            var hp = GetComponent<AudioHighPassFilter>();
            if (hp == null) hp = gameObject.AddComponent<AudioHighPassFilter>();
            hp.cutoffFrequency = s.highPassHz;
            var lp = GetComponent<AudioLowPassFilter>();
            if (lp == null) lp = gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = s.lowPassHz;
        }

        /// <summary>Play a clip (TTS reply, alarm, sound effect).</summary>
        public void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null || Health == DeviceHealth.Failed) return;
            _src.PlayOneShot(clip, volume);
        }

        /// <summary>Stop everything.</summary>
        public void Stop() => _src.Stop();

        void Update()
        {
            float target = Mathf.Clamp01(_rms * 3f);
            float k = target > _env ? 1f : 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(1e-3f, release));
            _env = Mathf.Lerp(_env, target, k);
        }

        // Audio thread: RMS of the block after the filters.
        void OnAudioFilterRead(float[] data, int channels)
        {
            double sum = 0;
            for (int i = 0; i < data.Length; i++) sum += data[i] * data[i];
            _rms = data.Length > 0 ? (float)System.Math.Sqrt(sum / data.Length) : 0f;
            if (Health == DeviceHealth.Failed) System.Array.Clear(data, 0, data.Length);
        }
    }
}
