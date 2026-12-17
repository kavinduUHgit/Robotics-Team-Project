using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Sensor simulator for a small 360° LiDAR (LDROBOT LD06) on top of the robot: one horizontal
    /// plane of beams, 1° apart, a full revolution 10 times a second. Each beam is a raycast in the
    /// robot's own (tilting) frame, with range noise, random dropouts (dark or shiny surfaces) and
    /// no return on glancing hits. The scan plane is 7.6 cm up, so it sees mugs, books, the laptop
    /// and the monitor, but not flat things (the phone, the mouse pad) or the desk edge: the ToF and the
    /// cliff sensors cover those. Ground truth (the physics scene) is used only to simulate the
    /// measurement, as in every sensor simulator. Simplification: the whole revolution is taken at
    /// one instant (the real one sweeps over 0.1 s).
    /// </summary>
    public class LidarLD06 : ConfiguredBehaviour, ISensor
    {
        /// <inheritdoc/>
        public string SensorName => "LD06 LiDAR";

        /// <summary>The last complete scan (null before the first).</summary>
        public LidarScan Latest { get; private set; }

        System.Random _rng;
        float _next;
        int _sequence;
        Renderer[] _visuals;
        Collider[] _colliders;

        void Awake()
        {
            _rng = SimRandom.CreateStream("lidar");
            _visuals = GetComponentsInChildren<Renderer>();
            _colliders = GetComponentsInChildren<Collider>();
        }

        /// <summary>Forget timing (after a teleport).</summary>
        public void ResetSensor() => _next = 0f;

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            bool on = Cfg.robot.hasLidar;
            foreach (var r in _visuals) if (r != null) r.enabled = on;   // the add-on can be taken off
            foreach (var c in _colliders) if (c != null) c.enabled = on;
            if (!on || time < _next) return;
            _next = time + 1f / Cfg.sensors.lidarHz;
            Latest = Scan(time);
        }

        LidarScan Scan(float time)
        {
            var c = Cfg.sensors;
            int n = Mathf.Max(8, c.lidarBeams);
            var scan = new LidarScan
            {
                Ranges = new float[n], Step = 2f * Mathf.PI / n, Time = time, Sequence = ++_sequence,
                MountForward = Cfg.robot.lidarForward
            };
            // Ground truth (sensor simulation): the scanner's real pose and the physics scene.
            Vector3 origin = transform.position;
            int mask = PhysicsLayers.SensorMask;
            for (int i = 0; i < n; i++)
            {
                float a = i * scan.Step;
                var dir = transform.rotation * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (!Physics.Raycast(origin, dir, out var hit, c.lidarMaxRange, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < c.lidarMinRange) continue;
                if (Vector3.Angle(-dir, hit.normal) > c.lidarMaxIncidence) continue;   // glancing: the light bounces away
                if (_rng.NextDouble() < c.lidarDropout) continue;
                float sigma = c.lidarNoise.x + c.lidarNoise.y * hit.distance;
                scan.Ranges[i] = Mathf.Max(c.lidarMinRange, hit.distance + Gaussian() * sigma);
            }
            return scan;
        }

        float Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }
    }
}
