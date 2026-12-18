using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Downward-facing TCRT5000 IR reflectance sensor used as a cliff detector.
    /// Its +Z axis must point down. If no surface is within SensorConfig.cliffThreshold, the
    /// sensor reads "cliff". Random false positives are added, and the firmware only believes a
    /// cliff after several readings in a row (debounce).
    /// </summary>
    /// <remarks>Ground truth (a raycast) is allowed here: this is the sensor's physics.</remarks>
    public class CliffSensor : ConfiguredBehaviour, ISensor, DeskBuddy.Hardware.IFaultable
    {
        [Tooltip("Name used in logs, e.g. 'front-left'.")]
        public string label = "cliff";

        /// <summary>This sample saw no surface (before debouncing, including noise).</summary>
        public bool RawCliff { get; private set; }

        /// <summary>
        /// The last two raw readings both said "no desk". Glitches are single samples, so this is the fastest signal
        /// that a glitch can't fake (one sample later than <see cref="RawCliff"/>).
        /// </summary>
        public bool RawCliffTwice { get; private set; }

        /// <summary>Debounced result the firmware uses.</summary>
        public bool Cliff { get; private set; }

        /// <summary>Distance to the surface below in the last sample (m); infinity if none.</summary>
        public float SurfaceDistance { get; private set; }

        /// <inheritdoc/>
        public string SensorName => "Cliff " + label;

        [Tooltip("Device id for the console, e.g. cliff_fl.")] public string deviceId;

        System.Random _rng;
        int _mask;
        int _history;          // last N raw readings as bits (1 = cliff)
        int _historyCount;
        int _sinceGlitch = 99;
        float _accum;
        string _fault = "clear";

        /// <summary>Measured range to the surface below (m), or +∞ (no return within range). VL6180X-style.</summary>
        public float Range { get; private set; } = float.PositiveInfinity;

        /// <inheritdoc/>
        public string Id => string.IsNullOrEmpty(deviceId) ? "cliff_" + label : deviceId;

        /// <inheritdoc/>
        public DeskBuddy.Hardware.DeviceHealth Health =>
            _fault == "dead" ? DeskBuddy.Hardware.DeviceHealth.Failed :
            _fault == "stuck" ? DeskBuddy.Hardware.DeviceHealth.Degraded : DeskBuddy.Hardware.DeviceHealth.Ok;

        /// <inheritdoc/>
        public string[] FaultModes => new[] { "dead", "stuck", "clear" };

        /// <inheritdoc/>
        public bool InjectFault(string mode)
        {
            if (mode != "dead" && mode != "stuck" && mode != "clear") return false;
            _fault = mode;
            return true;
        }

        void OnEnable() => DeskBuddy.Hardware.DeviceRegistry.Register(this);
        void OnDisable() => DeskBuddy.Hardware.DeviceRegistry.Unregister(this);

        void Awake()
        {
            _rng = SimRandom.CreateStream("cliff-" + label);
            _mask = PhysicsLayers.SensorMask;
        }

        /// <summary>Clear the debounce state and re-seed the noise (tests).</summary>
        public void ResetSensor()
        {
            _rng = SimRandom.CreateStream("cliff-" + label);
            _history = _historyCount = 0;
            Cliff = RawCliff = RawCliffTwice = false;
        }

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            var c = Cfg.sensors;
            if (c.cliffHz > 0f)
            {
                _accum += dt;
                if (_accum + 1e-5f < 1f / c.cliffHz) return;   // the part runs at its own rate
                _accum = 0f;
            }
            if (_fault == "stuck") return;                  // stuck: keeps its last reading (a dangerous fault: tests check it)
            if (_fault == "dead")
            {
                // A dead sensor returns nothing: no echo reads as "no desk", so the firmware fails safe.
                Range = float.PositiveInfinity;
                RawCliffTwice = RawCliff;
                RawCliff = true;
                Push(true, c);
                return;
            }
            bool ranging = c.cliffMaxRange > 0f;
            float reach = ranging ? c.cliffMaxRange : c.cliffThreshold;
            Vector3 dir = transform.forward;
            // Ground truth: this IS the sensor's measurement physics.
            bool surface = Physics.Raycast(transform.position, dir, out var hit, reach, _mask, QueryTriggerInteraction.Ignore);
            SurfaceDistance = surface ? hit.distance : float.PositiveInfinity;
            Range = surface ? Mathf.Max(0f, hit.distance + (ranging ? _rng.NextGaussian(0f, c.cliffRangeNoise) : 0f)) : float.PositiveInfinity;

            // A shiny or dark patch can fool the sensor: a small chance of reading "cliff" over a good desk.
            // Glitches are single samples (they never repeat inside the debounce window), which is what the
            // N-of-M debounce is there to reject.
            int window = Mathf.Max(c.cliffDebounceWindow, c.cliffDebounceSamples);
            bool glitch = _sinceGlitch >= window && _rng.Chance(c.cliffFalsePositive);
            _sinceGlitch = glitch ? 0 : _sinceGlitch + 1;
            bool raw = Range > c.cliffThreshold || glitch;
            RawCliffTwice = raw && RawCliff;
            RawCliff = raw;
            Push(RawCliff, c);
        }

        /// <summary>
        /// Debounce: cliff when at least cliffDebounceSamples of the last cliffDebounceWindow readings say so
        /// (D2: 3 of 3 = three in a row; D3: 2 of 3). At 50 Hz a 3-sample window is 60 ms = 9 mm at 0.15 m/s.
        /// </summary>
        void Push(bool raw, SensorConfig c)
        {
            int window = Mathf.Clamp(Mathf.Max(c.cliffDebounceWindow, c.cliffDebounceSamples), 1, 30);
            _history = ((_history << 1) | (raw ? 1 : 0)) & ((1 << window) - 1);
            _historyCount = Mathf.Min(_historyCount + 1, window);
            int ones = 0;
            for (int h = _history; h != 0; h &= h - 1) ones++;
            Cliff = ones >= Mathf.Max(1, c.cliffDebounceSamples);
        }

        void OnDrawGizmos()
        {
            float len = Cfg != null ? (Cfg.sensors.cliffMaxRange > 0f ? Cfg.sensors.cliffMaxRange : Cfg.sensors.cliffThreshold) : 0.03f;
            Gizmos.color = Cliff ? Color.red : RawCliff ? new Color(1f, 0.6f, 0f) : Color.cyan;
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * len);
            Gizmos.DrawWireSphere(transform.position, 0.003f);
        }
    }
}
