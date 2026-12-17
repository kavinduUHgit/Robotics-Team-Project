using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Magnetic quadrature encoder on an N20 motor: 360 counts per wheel revolution.
    /// It counts real wheel rotation, plus a little random "slip" so odometry drifts the way real
    /// odometry does (tyre squash, uneven grip) even when PhysX says the tyre rolled perfectly.
    /// Speed is measured over a short window because one count is only 0.56 mm.
    /// </summary>
    public class WheelEncoder
    {
        /// <summary>Length of the speed window (s): 5 × 20 ms at 50 Hz, 20 × 5 ms at 200 Hz.</summary>
        public const float SpeedWindowSeconds = 0.1f;

        readonly RobotConfig _cfg;
        readonly System.Random _rng;
        readonly long[] _tickHistory;
        readonly float[] _dtHistory;
        int _historyIndex;
        bool _hasAngle;
        float _lastAngle;
        double _measuredAngle;

        /// <summary>Create an encoder with its own noise stream.</summary>
        /// <param name="cfg">Wheel numbers.</param>
        /// <param name="rng">Noise stream.</param>
        /// <param name="updateHz">How often <see cref="Update"/> is called (sets the speed window's length in samples).</param>
        public WheelEncoder(RobotConfig cfg, System.Random rng, float updateHz = 50f)
        {
            _cfg = cfg;
            _rng = rng;
            int window = Mathf.Max(2, Mathf.RoundToInt(SpeedWindowSeconds * updateHz));
            _tickHistory = new long[window + 1];
            _dtHistory = new float[window + 1];
        }

        /// <summary>Accumulated count (can go negative when reversing).</summary>
        public long Ticks { get; private set; }

        /// <summary>Wheel surface speed from the counts (m/s).</summary>
        public float Speed { get; private set; }

        /// <summary>Distance per count (m).</summary>
        public float MetresPerTick => 2f * Mathf.PI * _cfg.OdometryRadius / _cfg.encoderCPR;

        /// <summary>Update from the wheel's true joint angle (rad).</summary>
        public void Update(float wheelAngle, float dt)
        {
            if (!_hasAngle)
            {
                _lastAngle = wheelAngle;
                _hasAngle = true;
            }
            // PhysX may wrap the joint angle; the change per 20 ms tick is always far below π.
            float delta = Mathf.DeltaAngle(_lastAngle * Mathf.Rad2Deg, wheelAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            _lastAngle = wheelAngle;

            // Slip noise grows with distance rolled (none when standing still).
            float noisy = delta * (1f + _rng.NextGaussian(0f, _cfg.encoderSlipNoise));
            _measuredAngle += noisy;

            // Quantise to whole counts, like the real counter.
            Ticks = (long)System.Math.Floor(_measuredAngle / (2.0 * System.Math.PI) * _cfg.encoderCPR);

            _historyIndex = (_historyIndex + 1) % _tickHistory.Length;
            _tickHistory[_historyIndex] = Ticks;
            _dtHistory[_historyIndex] = dt;
            int oldest = (_historyIndex + 1) % _tickHistory.Length;
            float window = 0f;
            for (int i = 0; i < _dtHistory.Length; i++) if (i != oldest) window += _dtHistory[i];
            Speed = window > 0f ? (Ticks - _tickHistory[oldest]) * MetresPerTick / window : 0f;
        }
    }
}
