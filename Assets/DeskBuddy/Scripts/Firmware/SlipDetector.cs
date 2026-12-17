using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Firmware check for "wheels turning, robot not moving" that the current-based stall check
    /// misses: high-centred on something flat (wheels spin freely, so no overload) or pushing a
    /// light object along. The sonar is the independent witness: if the encoders say the robot
    /// rolled several centimetres but a steady, near echo hardly changed, it didn't really move.
    /// Runs at the firmware rate with a fixed-size ring buffer (no allocation, Arduino-friendly).
    /// Known blind spot: with no echo (open desk ahead) it can't tell, so it stays quiet.
    /// </summary>
    public class SlipDetector
    {
        readonly SafetyConfig _cfg;
        readonly float[] _encoder, _sonar;
        readonly bool[] _echo;
        int _head, _count;

        /// <summary>Create for a firmware loop running at <paramref name="tickHz"/>.</summary>
        public SlipDetector(SafetyConfig cfg, float tickHz)
        {
            _cfg = cfg;
            int n = Mathf.Max(2, Mathf.RoundToInt(cfg.slipWindow * tickHz) + 1);
            _encoder = new float[n];
            _sonar = new float[n];
            _echo = new bool[n];
        }

        /// <summary>
        /// Add this tick's readings. Returns true on the tick a slip is first detected (then the
        /// window restarts, so one slip gives one flag).
        /// </summary>
        public bool Update(float encoderDistance, float sonarDistance, bool echo)
        {
            _encoder[_head] = encoderDistance;
            _sonar[_head] = sonarDistance;
            _echo[_head] = echo && sonarDistance < _cfg.slipMaxRange;
            _head = (_head + 1) % _encoder.Length;
            if (_count < _encoder.Length) _count++;
            if (_count < _encoder.Length) return false;

            // The whole window needs a steady, near echo to judge by.
            for (int i = 0; i < _echo.Length; i++) if (!_echo[i]) return false;
            int newest = (_head - 1 + _encoder.Length) % _encoder.Length, oldest = _head;
            float rolled = Mathf.Abs(_encoder[newest] - _encoder[oldest]);
            float closed = Mathf.Abs(_sonar[newest] - _sonar[oldest]);
            if (rolled < _cfg.slipMinTravel || closed >= _cfg.slipSonarRatio * rolled) return false;
            Reset();
            return true;
        }

        /// <summary>Start a fresh window (after a stall, a teleport, or a slip).</summary>
        public void Reset()
        {
            _head = 0;
            _count = 0;
        }
    }
}
