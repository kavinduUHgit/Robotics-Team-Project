using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// HC-SR04 ultrasonic range finder simulator. Put it on Sensors/SonarOrigin (+Z = beam axis).
    /// The beam is modelled as a centre ray plus a ring of rays on a ±7.5° cone; the nearest
    /// VALID echo wins. Noise, resolution, dropouts and a 60 ms cycle come from SensorConfig.
    /// </summary>
    /// <remarks>
    /// Ground truth (raycasts) is allowed here: this class IS the sensor's physics. The brain
    /// only sees RawDistance / FilteredDistance through the firmware telemetry.
    /// </remarks>
    public class SonarHCSR04 : ConfiguredBehaviour, ISensor
    {
        /// <summary>How each debug ray ended.</summary>
        public enum RayResult : byte { NoHit, Rejected, Valid, Chosen }

        /// <summary>One ray of the last measurement (for gizmos and tests).</summary>
        public struct RayDebug
        {
            /// <summary>Ray start.</summary>
            public Vector3 From;
            /// <summary>Ray end (hit point or max range).</summary>
            public Vector3 To;
            /// <summary>Outcome.</summary>
            public RayResult Result;
        }

        /// <summary>Latest unfiltered reading (m). Max range when there was no echo.</summary>
        public float RawDistance { get; private set; }

        /// <summary>Median-of-3 filtered reading (m).</summary>
        public float FilteredDistance { get; private set; }

        /// <summary>True if the filtered reading is a real echo.</summary>
        public bool HasEcho { get; private set; }

        /// <summary>Number of measurements taken (one per 60 ms cycle).</summary>
        public int MeasurementCount { get; private set; }

        /// <summary>The rays of the last measurement.</summary>
        public RayDebug[] LastRays => _rays;

        /// <inheritdoc/>
        public string SensorName => "HC-SR04 sonar";

        MedianFilter _filter;
        System.Random _rng;
        RayDebug[] _rays;
        Vector3[] _localDirs;
        float _nextMeasureTime;
        int _mask;

        void Awake() => Init();

        void Init()
        {
            var c = Cfg.sensors;
            _filter = new MedianFilter(c.sonarMedianWindow);
            _rng = SimRandom.CreateStream("sonar");
            _mask = PhysicsLayers.SensorMask;
            BuildBeamDirections(c);
            RawDistance = FilteredDistance = c.sonarMaxRange;
        }

        /// <summary>Re-seed the noise stream and clear the filter (used by tests).</summary>
        public void ResetSensor()
        {
            Init();
            _nextMeasureTime = 0f;
            MeasurementCount = 0;
        }

        /// <summary>Centre ray + a ring of rays on the beam cone, in local space.</summary>
        void BuildBeamDirections(SensorConfig c)
        {
            int ring = Mathf.Max(0, c.sonarRingRays);
            _localDirs = new Vector3[1 + ring];
            _rays = new RayDebug[1 + ring];
            _localDirs[0] = Vector3.forward;
            for (int i = 0; i < ring; i++)
            {
                // Tilt forward by the half-angle, then spin around the axis to space the rays evenly.
                float spin = 360f * i / ring;
                _localDirs[i + 1] = Quaternion.AngleAxis(spin, Vector3.forward) *
                                    Quaternion.AngleAxis(c.sonarBeamHalfAngle, Vector3.right) * Vector3.forward;
            }
        }

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            // The HC-SR04 can only start a new ping every cycle (60 ms): between pings the last value stays.
            if (time < _nextMeasureTime) return;
            _nextMeasureTime = time + Cfg.sensors.sonarCycle;
            Measure();
        }

        /// <summary>Take one measurement now (ignores the cycle timer). Public for sensor tests.</summary>
        public void Measure()
        {
            var c = Cfg.sensors;
            float nearest = float.PositiveInfinity;
            int chosen = -1;
            Vector3 origin = transform.position;

            for (int i = 0; i < _localDirs.Length; i++)
            {
                Vector3 dir = transform.TransformDirection(_localDirs[i]);
                var ray = new RayDebug { From = origin, To = origin + dir * c.sonarMaxRange, Result = RayResult.NoHit };
                if (Physics.Raycast(origin, dir, out var hit, c.sonarMaxRange, _mask, QueryTriggerInteraction.Ignore))
                {
                    ray.To = hit.point;
                    // SPECULAR RULE: ultrasound reflects like light off a mirror. An echo only comes
                    // back to the receiver if the beam meets the surface nearly head-on (incidence
                    // below about 35°). The lower rays of the cone hit the desk at a grazing angle
                    // (about 80°), so the sound bounces away and the desk itself never causes a
                    // false echo. The same physics is a real HC-SR04 weakness: obstacles at a steep
                    // angle are missed, and this simulator reproduces that on purpose.
                    float incidence = Vector3.Angle(-dir, hit.normal);
                    if (incidence < c.sonarSpecularMaxIncidence && hit.distance >= c.sonarMinRange * 0.5f)
                    {
                        ray.Result = RayResult.Valid;
                        if (hit.distance < nearest) { nearest = hit.distance; chosen = i; }
                    }
                    else ray.Result = RayResult.Rejected;
                }
                _rays[i] = ray;
            }
            if (chosen >= 0) _rays[chosen].Result = RayResult.Chosen;

            RawDistance = ApplyNoise(c, chosen >= 0 ? nearest : float.PositiveInfinity);
            FilteredDistance = _filter.Add(RawDistance);
            HasEcho = FilteredDistance < c.sonarMaxRange - 1e-3f;
            MeasurementCount++;
        }

        /// <summary>Turn a true distance into what the HC-SR04 would report.</summary>
        float ApplyNoise(SensorConfig c, float trueDistance)
        {
            // Random dropout: the echo is lost and the module times out at max range.
            if (float.IsInfinity(trueDistance) || _rng.Chance(c.sonarDropout)) return c.sonarMaxRange;

            float sigma = c.sonarNoiseBase + c.sonarNoisePerMetre * trueDistance;
            float d = trueDistance + _rng.NextGaussian(0f, sigma);
            // Timer resolution: readings come in 3 mm steps.
            d = Mathf.Round(d / c.sonarResolution) * c.sonarResolution;
            return Mathf.Clamp(d, c.sonarMinRange, c.sonarMaxRange);
        }

        void OnDrawGizmos()
        {
            if (_rays == null) return;
            foreach (var r in _rays)
            {
                switch (r.Result)
                {
                    case RayResult.Chosen: Gizmos.color = Color.red; break;
                    case RayResult.Valid: Gizmos.color = Color.green; break;
                    case RayResult.Rejected: Gizmos.color = Color.grey; break;
                    default: Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.15f); break;
                }
                // Only draw the first 0.6 m of missed rays so the scene stays readable.
                Vector3 to = r.Result == RayResult.NoHit ? r.From + (r.To - r.From).normalized * 0.6f : r.To;
                Gizmos.DrawLine(r.From, to);
                if (r.Result == RayResult.Chosen) Gizmos.DrawWireSphere(r.To, 0.006f);
            }
        }
    }
}
