using System;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Running median over the last N samples. A median throws away single spikes
    /// (e.g. one sonar dropout reading max range) that an average would smear in.
    /// </summary>
    public class MedianFilter
    {
        readonly float[] _window;
        readonly float[] _sorted;
        int _count;
        int _next;

        /// <summary>Create a filter. The window size is forced to be odd and at least 1.</summary>
        public MedianFilter(int windowSize)
        {
            if (windowSize < 1) windowSize = 1;
            if (windowSize % 2 == 0) windowSize++;
            _window = new float[windowSize];
            _sorted = new float[windowSize];
        }

        /// <summary>Window size.</summary>
        public int Size => _window.Length;

        /// <summary>Current median (0 before any sample).</summary>
        public float Value { get; private set; }

        /// <summary>Add a sample and return the new median of the samples so far (up to the window size).</summary>
        public float Add(float sample)
        {
            _window[_next] = sample;
            _next = (_next + 1) % _window.Length;
            if (_count < _window.Length) _count++;

            Array.Copy(_window, _sorted, _window.Length);
            // Only the first _count entries are real while the window fills up.
            Array.Sort(_sorted, 0, _count);
            Value = _sorted[_count / 2];
            return Value;
        }

        /// <summary>Forget all samples.</summary>
        public void Reset()
        {
            _count = 0;
            _next = 0;
            Value = 0f;
        }
    }
}
