using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Sensor simulator for a front multizone time-of-flight sensor (ST VL53L5CX, 8×8 zones over
    /// 45° × 45°), mounted low on the front face and tilted down so most zones look at the desk a
    /// few centimetres ahead. Each zone is one raycast (the real zone averages its patch; one ray
    /// per zone is the simplification), with range noise. The raw ranges go into a
    /// <see cref="TofFrame"/>; the firmware's <see cref="DeskBuddy.Firmware.TofInterpreter"/> turns
    /// them into low objects and drop-offs. Ground truth (the physics scene) is used only to
    /// simulate the measurement.
    /// </summary>
    public class TofVL53L5CX : ConfiguredBehaviour, ISensor
    {
        /// <inheritdoc/>
        public string SensorName => "VL53L5CX ToF";

        /// <summary>The last frame (null before the first).</summary>
        public TofFrame Latest { get; private set; }

        System.Random _rng;
        float _next;
        int _sequence;
        Renderer[] _visuals;

        void Awake()
        {
            _rng = SimRandom.CreateStream("tof");
            _visuals = GetComponentsInChildren<Renderer>();
        }

        /// <summary>Forget timing (after a teleport).</summary>
        public void ResetSensor() => _next = 0f;

        /// <summary>
        /// Unit direction of zone (row, col) in the sensor's own frame: row 0 at the top, col 0 on
        /// the left; +x right, +y up, +z out of the lens.
        /// </summary>
        public static Vector3 ZoneDirection(int row, int col, int zones, float fovDeg)
        {
            float half = fovDeg * 0.5f * Mathf.Deg2Rad;
            float u = ((col + 0.5f) / zones * 2f - 1f) * Mathf.Tan(half);
            float v = (1f - (row + 0.5f) / zones * 2f) * Mathf.Tan(half);
            return new Vector3(u, v, 1f).normalized;
        }

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            bool on = Cfg.robot.hasTof;
            foreach (var r in _visuals) if (r != null) r.enabled = on;
            if (!on || time < _next) return;
            var c = Cfg.sensors;
            _next = time + 1f / c.tofHz;
            int n = c.tofZones;
            var frame = new TofFrame { Ranges = new float[n * n], Time = time, Sequence = ++_sequence };
            // Ground truth (sensor simulation): the sensor's real pose and the physics scene.
            Vector3 origin = transform.position;
            int mask = PhysicsLayers.SensorMask;
            for (int row = 0; row < n; row++)
            for (int col = 0; col < n; col++)
            {
                var dir = transform.rotation * ZoneDirection(row, col, n, c.tofFov);
                if (!Physics.Raycast(origin, dir, out var hit, c.tofMaxRange, mask, QueryTriggerInteraction.Ignore)) continue;
                float sigma = c.tofNoise.x + c.tofNoise.y * hit.distance;
                frame.Ranges[row * n + col] = Mathf.Max(0.005f, hit.distance + Gaussian() * sigma);
            }
            Latest = frame;
        }

        float Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }
    }
}
