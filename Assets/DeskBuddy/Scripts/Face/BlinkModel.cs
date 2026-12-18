using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// Poisson blinks (spec 9.1): exponential gaps with a mean of 4 s, 10 % double blinks, slower and longer when
    /// sleepy. <see cref="Value"/> is the lid closure 0..1 (close 60 ms, open 90 ms).
    /// </summary>
    public class BlinkModel
    {
        readonly System.Random _rng;
        float _next, _start = float.NegativeInfinity, _closeS = 0.06f, _openS = 0.09f;
        bool _double;

        /// <summary>Mean gap between blinks (s).</summary>
        public float MeanInterval = 4f;
        /// <summary>Share of blinks that come as a double.</summary>
        public float DoubleChance = 0.1f;
        /// <summary>Sleepiness 0..1: longer gaps, slower lids.</summary>
        public float Sleepiness;

        /// <summary>Lid closure 0 (open) .. 1 (closed).</summary>
        public float Value { get; private set; }

        /// <summary>Create with its own random stream.</summary>
        public BlinkModel(System.Random rng) => _rng = rng;

        /// <summary>Blink now.</summary>
        public void Trigger(float now)
        {
            _start = now;
            float slow = 1f + 1.5f * Sleepiness;
            _closeS = 0.06f * slow;
            _openS = 0.09f * slow;
        }

        /// <summary>Advance to <paramref name="now"/>.</summary>
        public void Update(float now)
        {
            if (now >= _next)
            {
                Trigger(now);
                float mean = MeanInterval * (1f + Sleepiness);
                _next = now + Mathf.Max(0.3f, -mean * Mathf.Log(1f - (float)_rng.NextDouble() * 0.999f));
                _double = _rng.NextDouble() < DoubleChance;
            }
            float t = now - _start, len = _closeS + _openS;
            if (t < 0f || t > len)
            {
                if (_double && t > len && t < len + 0.08f) { _double = false; Trigger(now); t = 0f; }
                else { Value = 0f; return; }
            }
            Value = t < _closeS ? t / _closeS : 1f - (t - _closeS) / _openS;
        }
    }
}
