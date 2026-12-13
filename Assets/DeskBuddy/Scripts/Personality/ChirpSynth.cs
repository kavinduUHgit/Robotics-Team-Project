using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Personality
{
    /// <summary>The robot's sounds.</summary>
    public enum Chirp
    {
        /// <summary>Two rising notes.</summary>
        Happy,
        /// <summary>Down-up ("hm?").</summary>
        Confused,
        /// <summary>Falling.</summary>
        Sad,
        /// <summary>Three beeps.</summary>
        Alert,
        /// <summary>Short blip when the microphone opens.</summary>
        Listening,
        /// <summary>Slow falling hum.</summary>
        Sleepy,
        /// <summary>Quick high tick (command accepted).</summary>
        Ack
    }

    /// <summary>
    /// Procedural chirps (sine/square sweeps made with AudioClip.Create; no audio assets), played
    /// from a 3D AudioSource on the robot, like a piezo buzzer. Toasts get a matching chirp.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ChirpSynth : ConfiguredBehaviour
    {
        const int Rate = 22050;

        // One tone segment: start/end frequency (Hz), duration (s), square wave or sine, gap after (s).
        struct Tone { public float F0, F1, Dur, Gap; public bool Square; }

        readonly Dictionary<Chirp, AudioClip> _clips = new Dictionary<Chirp, AudioClip>();
        AudioSource _source;

        void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;          // 3D: it comes from the robot
            _source.minDistance = 0.3f;
            _source.maxDistance = 5f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            Make(Chirp.Happy, T(880, 880, 0.09f, 0.03f), T(1320, 1320, 0.12f));
            Make(Chirp.Confused, T(900, 600, 0.12f, 0.02f), T(600, 950, 0.14f));
            Make(Chirp.Sad, T(700, 350, 0.45f));
            Make(Chirp.Alert, T(1500, 1500, 0.07f, 0.06f, true), T(1500, 1500, 0.07f, 0.06f, true), T(1500, 1500, 0.07f, 0f, true));
            Make(Chirp.Listening, T(1200, 1600, 0.06f));
            Make(Chirp.Sleepy, T(420, 180, 0.9f));
            Make(Chirp.Ack, T(2000, 2000, 0.04f));
        }

        void OnEnable() => Toasts.Shown += OnToast;

        void OnDisable() => Toasts.Shown -= OnToast;

        void OnToast(string message, ToastKind kind)
        {
            switch (kind)
            {
                case ToastKind.Refused: Play(Chirp.Confused, 0.6f); break;   // soft: a polite "no"
                case ToastKind.Success: Play(Chirp.Happy); break;
                case ToastKind.Alert: Play(Chirp.Alert); break;
            }
        }

        /// <summary>Play a chirp (volume scale 0..1 on top of the configured volume).</summary>
        public void Play(Chirp chirp, float volume = 1f)
        {
            if (_source != null && _clips.TryGetValue(chirp, out var clip))
                _source.PlayOneShot(clip, Cfg.personality.chirpVolume * volume);
        }

        static Tone T(float f0, float f1, float dur, float gap = 0f, bool square = false) =>
            new Tone { F0 = f0, F1 = f1, Dur = dur, Gap = gap, Square = square };

        void Make(Chirp chirp, params Tone[] tones)
        {
            float total = 0f;
            foreach (var t in tones) total += t.Dur + t.Gap;
            var data = new float[Mathf.CeilToInt(total * Rate) + 1];
            int i = 0;
            foreach (var t in tones)
            {
                int n = Mathf.RoundToInt(t.Dur * Rate);
                double phase = 0;
                for (int k = 0; k < n && i < data.Length; k++, i++)
                {
                    float u = k / (float)n;
                    float f = Mathf.Lerp(t.F0, t.F1, u);
                    phase += 2 * Mathf.PI * f / Rate;
                    float s = Mathf.Sin((float)phase);
                    if (t.Square) s = Mathf.Sign(s) * 0.5f;
                    // 5 ms attack/release so notes don't click.
                    float env = Mathf.Min(1f, k / (0.005f * Rate)) * Mathf.Min(1f, (n - k) / (0.005f * Rate));
                    data[i] = s * env * 0.8f;
                }
                i += Mathf.RoundToInt(t.Gap * Rate);
            }
            var clip = AudioClip.Create("Chirp_" + chirp, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            _clips[chirp] = clip;
        }

        void OnDestroy()
        {
            foreach (var c in _clips.Values) Destroy(c);
        }
    }
}
