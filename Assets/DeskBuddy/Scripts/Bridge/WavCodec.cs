using System;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>Minimal RIFF/WAVE (PCM 16-bit, mono or stereo) reader for TTS audio from the brain.</summary>
    public static class WavCodec
    {
        /// <summary>Decode PCM16 WAV bytes to mono float samples; false if the format is unsupported.</summary>
        public static bool TryDecode(byte[] wav, out float[] samples, out int sampleRate)
        {
            samples = null;
            sampleRate = 0;
            if (wav == null || wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' || wav[8] != 'W') return false;
            int channels = 1, bits = 16, pos = 12;
            while (pos + 8 <= wav.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(wav, pos, 4);
                int size = BitConverter.ToInt32(wav, pos + 4);
                int body = pos + 8;
                if (id == "fmt ")
                {
                    if (BitConverter.ToInt16(wav, body) != 1) return false;   // PCM only
                    channels = BitConverter.ToInt16(wav, body + 2);
                    sampleRate = BitConverter.ToInt32(wav, body + 4);
                    bits = BitConverter.ToInt16(wav, body + 14);
                }
                else if (id == "data")
                {
                    if (bits != 16 || channels < 1 || sampleRate <= 0) return false;
                    size = Mathf.Min(size, wav.Length - body);
                    int frames = size / (2 * channels);
                    samples = new float[frames];
                    for (int i = 0; i < frames; i++)
                    {
                        float acc = 0f;
                        for (int c = 0; c < channels; c++) acc += BitConverter.ToInt16(wav, body + (i * channels + c) * 2) / 32768f;
                        samples[i] = acc / channels;
                    }
                    return true;
                }
                pos = body + size + (size & 1);
            }
            return false;
        }

        /// <summary>Decode into an AudioClip, or null.</summary>
        public static AudioClip ToClip(byte[] wav, string name)
        {
            if (!TryDecode(wav, out var s, out int rate)) return null;
            var clip = AudioClip.Create(name, s.Length, 1, rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        /// <summary>Peak envelope at 20 Hz (for speak.state amp_env and lip sync).</summary>
        public static float[] Envelope(float[] s, int rate, int hz = 20)
        {
            int win = Mathf.Max(1, rate / hz), n = (s.Length + win - 1) / win;
            var env = new float[n];
            for (int i = 0; i < s.Length; i++) env[i / win] = Mathf.Max(env[i / win], Mathf.Abs(s[i]));
            return env;
        }
    }
}
