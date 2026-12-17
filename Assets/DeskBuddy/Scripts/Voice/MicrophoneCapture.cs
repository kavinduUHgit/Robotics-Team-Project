using System;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Voice
{
    /// <summary>
    /// Push-to-talk microphone: records 16 kHz mono while asked to (at most maxRecordSeconds),
    /// keeps a live RMS level for the HUD meter, and hands the clip over in memory when released.
    /// Never opens the microphone in privacy mode, and never writes audio to disk.
    /// </summary>
    public class MicrophoneCapture : ConfiguredBehaviour
    {
        // Samples used for the live level meter.
        const int MeterWindow = 512;

        AudioClip _clip;
        string _device;
        int _rate;
        float _startedAt;
        readonly float[] _meter = new float[MeterWindow];

        /// <summary>True while recording.</summary>
        public bool Recording { get; private set; }

        /// <summary>Live RMS level 0..1 (0 when not recording).</summary>
        public float Level { get; private set; }

        /// <summary>True if the machine has a microphone.</summary>
        public bool HasMicrophone => Microphone.devices.Length > 0;

        /// <summary>The device in use ("system default" when none is configured).</summary>
        public string DeviceName => string.IsNullOrEmpty(_device) ? "system default" : _device;

        /// <summary>
        /// True if the last recording was exactly zero: no real microphone is that quiet (there is
        /// always some hiss), so the operating system is withholding the audio. On macOS that means
        /// Unity hasn't been allowed the microphone in Privacy &amp; Security.
        /// </summary>
        public bool LastWasDigitalSilence { get; private set; }

        /// <summary>Raised when a recording ends: 16 kHz mono samples and their RMS.</summary>
        public event Action<float[], float> Captured;

        /// <summary>Start recording. Returns false if there is no microphone.</summary>
        public bool Begin()
        {
            if (Recording) return true;
            if (!HasMicrophone) return false;
            // The configured device if it is plugged in, else the system default (null): the first in
            // the list can be a phone or a meeting app's virtual device.
            _device = null;
            string wanted = Cfg.voice.microphoneDevice;
            if (!string.IsNullOrEmpty(wanted))
                foreach (var d in Microphone.devices)
                    if (d.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0) { _device = d; break; }
            int want = Cfg.voice.sampleRate;
            Microphone.GetDeviceCaps(_device ?? Microphone.devices[0], out int minFreq, out int maxFreq);
            // 0/0 means "any rate"; otherwise record at the nearest supported rate and resample.
            _rate = minFreq == 0 && maxFreq == 0 ? want : Mathf.Clamp(want, minFreq, maxFreq);
            _clip = Microphone.Start(_device, false, Mathf.CeilToInt(Cfg.voice.maxRecordSeconds), _rate);
            _startedAt = Time.unscaledTime;
            Recording = _clip != null;
            return Recording;
        }

        /// <summary>Stop recording and raise <see cref="Captured"/> (unless <paramref name="discard"/>).</summary>
        public void End(bool discard = false)
        {
            if (!Recording) return;
            int length = Microphone.GetPosition(_device);
            Microphone.End(_device);
            Recording = false;
            Level = 0f;
            if (length <= 0) length = Mathf.Min(_clip.samples, Mathf.RoundToInt((Time.unscaledTime - _startedAt) * _rate));
            float[] samples = null;
            if (!discard && length > 0)
            {
                var raw = new float[length * _clip.channels];
                _clip.GetData(raw, 0);
                samples = ToMono16k(raw, _clip.channels, _rate, Cfg.voice.sampleRate);
            }
            Destroy(_clip);
            _clip = null;
            if (samples == null) return;
            LastWasDigitalSilence = true;
            foreach (var v in samples) if (v != 0f) { LastWasDigitalSilence = false; break; }
            Captured?.Invoke(samples, Rms(samples, 0, samples.Length));
        }

        void Update()
        {
            if (!Recording) return;
            if (Time.unscaledTime - _startedAt >= Cfg.voice.maxRecordSeconds) { End(); return; }
            int pos = Microphone.GetPosition(_device);
            if (pos < MeterWindow * _clip.channels) return;
            _clip.GetData(_meter, pos / _clip.channels - MeterWindow / _clip.channels);
            Level = Mathf.Clamp01(Rms(_meter, 0, _meter.Length) * 4f);
        }

        void OnDisable() => End(true);

        static float Rms(float[] s, int start, int count)
        {
            double sum = 0;
            for (int i = start; i < start + count; i++) sum += s[i] * s[i];
            return count > 0 ? (float)Math.Sqrt(sum / count) : 0f;
        }

        static float[] ToMono16k(float[] raw, int channels, int rate, int target)
        {
            int frames = raw.Length / channels;
            var mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float s = 0f;
                for (int c = 0; c < channels; c++) s += raw[i * channels + c];
                mono[i] = s / channels;
            }
            if (rate == target) return mono;
            int outLen = (int)((long)frames * target / rate);
            var output = new float[outLen];
            for (int i = 0; i < outLen; i++)
            {
                float src = i * (float)rate / target;
                int a = Mathf.Min((int)src, frames - 1);
                int b = Mathf.Min(a + 1, frames - 1);
                output[i] = Mathf.Lerp(mono[a], mono[b], src - a);
            }
            return output;
        }
    }
}
