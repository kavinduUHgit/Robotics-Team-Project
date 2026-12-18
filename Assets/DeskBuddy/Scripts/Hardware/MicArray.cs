using System;
using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Two INMP441 mics on the head (spec 6.10). While the voice source speaks, reports the direction of arrival relative
    /// to the head as θ and 180° − θ with confidences (σ 8°), plus the sound level. 10 Hz.
    /// </summary>
    /// <remarks>Ground truth (the talker's position) is allowed here: this is the sensor's physics.</remarks>
    public class MicArray : DeviceBehaviour, ISensorDevice<DoaReading>
    {
        [Tooltip("Readings per second.")] public float hz = 10f;
        [Tooltip("Voice source (defaults to VoiceSourceSim.Active).")] public VoiceSourceSim source;

        float _accum;
        bool _vadOverride;

        /// <inheritdoc/>
        protected override string DefaultId => "mics";

        /// <inheritdoc/>
        public DoaReading Latest { get; private set; }

        /// <inheritdoc/>
        public float Timestamp { get; private set; }

        /// <inheritdoc/>
        public event Action<DoaReading> OnReading;

        /// <summary>Latest sound-event classification (non-speech sounds, e.g. a ringing phone).</summary>
        public SoundReading LatestSound { get; private set; }

        /// <summary>Raised when the sound classifier hears something.</summary>
        public event Action<SoundReading> OnSound;

        /// <summary>Muted (privacy): reports silence.</summary>
        public bool Muted { get; set; }

        /// <summary>The brain's VAD says someone is talking (overrides the T key).</summary>
        public void SetVoiceActive(bool active) => _vadOverride = active;

        void FixedUpdate()
        {
            _accum += Time.fixedDeltaTime;
            if (_accum < 1f / hz) return;
            _accum = 0f;
            Sample();
        }

        /// <summary>Take one reading now.</summary>
        public void Sample()
        {
            if (Health == DeviceHealth.Failed) return;
            var src = source != null ? source : VoiceSourceSim.Active;
            bool speaking = src != null && (src.Speaking || _vadOverride) && !Muted;
            DoaReading r;
            if (!speaking) r = DoaEstimator.Quiet(Hw.mics);
            else
            {
                // Ground truth: the talker's position relative to the head is the acoustic physics.
                var local = transform.InverseTransformPoint(src.transform.position);
                float az = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                r = DoaEstimator.Estimate(az, local.magnitude, Rng.NextGaussian(), Hw.mics);
            }
            Latest = r;
            Timestamp = Time.time;
            OnReading?.Invoke(r);
            SampleSounds();
        }

        /// <summary>
        /// Sound-event classifier (simulated): a ringing phone in earshot is labelled "ringtone" with its direction.
        /// Sensor simulator: the phone's true position and ringing state are the acoustic physics; the robot only gets
        /// the noisy direction and a score, and misses some readings, like a small on-device audio model.
        /// </summary>
        void SampleSounds()
        {
            var phone = DeskBuddy.World.PhoneNotifier.Active;
            SoundReading s = default;
            if (phone != null && phone.AudibleNow && !Muted)
            {
                var local = transform.InverseTransformPoint(phone.transform.position);   // ground truth: sensor simulator
                float az = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                var d = DoaEstimator.Estimate(az, local.magnitude, Rng.NextGaussian(), Hw.mics, phone.RingDbAt1m);
                float score = Mathf.Clamp01(Hw.mics.soundScoreMean + Hw.mics.soundScoreSigma * Rng.NextGaussian());
                s = new SoundReading
                {
                    Active = true, Label = SoundReading.Ringtone, Theta = d.Theta, Mirror = d.Mirror,
                    Confidence = score * d.Confidence / Mathf.Max(1e-3f, d.Confidence + d.MirrorConfidence),
                    MirrorConfidence = score * d.MirrorConfidence / Mathf.Max(1e-3f, d.Confidence + d.MirrorConfidence),
                    LevelDb = d.LevelDb,
                };
            }
            LatestSound = s;
            if (s.Active) OnSound?.Invoke(s);
        }

        void OnDrawGizmos()
        {
            if (!Latest.Active) return;
            var o = transform.position;
            Gizmos.color = new Color(1f, 0.3f, 1f, Mathf.Max(0.3f, Latest.Confidence));
            Gizmos.DrawLine(o, o + transform.rotation * (Quaternion.Euler(0f, Latest.Theta, 0f) * Vector3.forward) * 0.25f);
            Gizmos.color = new Color(1f, 0.3f, 1f, Mathf.Max(0.15f, Latest.MirrorConfidence));
            Gizmos.DrawLine(o, o + transform.rotation * (Quaternion.Euler(0f, Latest.Mirror, 0f) * Vector3.forward) * 0.15f);
        }
    }
}
