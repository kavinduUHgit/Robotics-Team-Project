using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// First-order low-pass (exponential moving average) with a time constant, so it behaves the
    /// same at any sample rate. Used to smooth the battery voltage reading.
    /// </summary>
    public class LowPassFilter
    {
        readonly float _timeConstant;
        bool _hasValue;

        /// <summary>Create a filter with a time constant in seconds.</summary>
        public LowPassFilter(float timeConstant) => _timeConstant = Mathf.Max(1e-4f, timeConstant);

        /// <summary>Current filtered value.</summary>
        public float Value { get; private set; }

        /// <summary>Add a sample taken dt seconds after the previous one.</summary>
        public float Add(float sample, float dt)
        {
            if (!_hasValue)
            {
                Value = sample;
                _hasValue = true;
                return Value;
            }
            float alpha = 1f - Mathf.Exp(-dt / _timeConstant);
            Value += alpha * (sample - Value);
            return Value;
        }

        /// <summary>Jump straight to a value.</summary>
        public void Reset(float value)
        {
            Value = value;
            _hasValue = true;
        }
    }
}
