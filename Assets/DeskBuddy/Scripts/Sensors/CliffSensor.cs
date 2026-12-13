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
    public class CliffSensor : ConfiguredBehaviour, ISensor
    {
        [Tooltip("Name used in logs, e.g. 'front-left'.")]
        public string label = "cliff";

        /// <summary>This sample saw no surface (before debouncing, including noise).</summary>
        public bool RawCliff { get; private set; }

        /// <summary>Debounced result the firmware uses.</summary>
        public bool Cliff { get; private set; }

        /// <summary>Distance to the surface below in the last sample (m); infinity if none.</summary>
        public float SurfaceDistance { get; private set; }

        /// <inheritdoc/>
        public string SensorName => "Cliff " + label;

        System.Random _rng;
        int _consecutive;
        int _mask;

        void Awake()
        {
            _rng = SimRandom.CreateStream("cliff-" + label);
            _mask = PhysicsLayers.SensorMask;
        }

        /// <summary>Clear the debounce state and re-seed the noise (tests).</summary>
        public void ResetSensor()
        {
            _rng = SimRandom.CreateStream("cliff-" + label);
            _consecutive = 0;
            Cliff = RawCliff = false;
        }

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            var c = Cfg.sensors;
            Vector3 dir = transform.forward;
            bool surface = Physics.Raycast(transform.position, dir, out var hit, c.cliffThreshold, _mask,
                QueryTriggerInteraction.Ignore);
            SurfaceDistance = surface ? hit.distance : float.PositiveInfinity;

            // A shiny or dark patch can fool a reflectance sensor: model that as a small chance of
            // reading "cliff" over a perfectly good desk.
            RawCliff = !surface || _rng.Chance(c.cliffFalsePositive);

            // Debounce: need N cliff readings in a row. At 50 Hz, 3 samples is 60 ms, which is
            // 9 mm of travel at 0.15 m/s, well inside the 4 cm between sensor and wheel axle.
            _consecutive = RawCliff ? _consecutive + 1 : 0;
            Cliff = _consecutive >= Mathf.Max(1, c.cliffDebounceSamples);
        }

        void OnDrawGizmos()
        {
            float len = Cfg != null ? Cfg.sensors.cliffThreshold : 0.03f;
            Gizmos.color = Cliff ? Color.red : RawCliff ? new Color(1f, 0.6f, 0f) : Color.cyan;
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * len);
            Gizmos.DrawWireSphere(transform.position, 0.003f);
        }
    }
}
