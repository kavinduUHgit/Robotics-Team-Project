using System;
using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// VCNL4040 IR proximity sensor (spec 6.5) at Mount_IR_L / _R: counts = 4000·albedo·(0.02/d)², 16-bit, 20 Hz,
    /// relative noise. It sees dark things badly: a black keyboard at 2 cm gives about as much as paper at 6 cm.
    /// </summary>
    /// <remarks>Ground truth (raycasts, SurfaceAlbedo) is allowed here: this is the sensor's physics.</remarks>
    public class IrProximity : DeviceBehaviour, ISensorDevice<float>
    {
        static readonly Vector2[] Cone = { Vector2.zero, new Vector2(0.5f, 0f), new Vector2(-0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(0f, -0.5f) };

        float _accum;

        /// <inheritdoc/>
        protected override string DefaultId => "prox";

        /// <inheritdoc/>
        public float Latest { get; private set; }

        /// <inheritdoc/>
        public float Timestamp { get; private set; }

        /// <inheritdoc/>
        public event Action<float> OnReading;

        /// <summary>Latest reading above the firmware's "something close" threshold.</summary>
        public bool Near => Latest > Hw.proximity.obstacleCounts;

        void FixedUpdate()
        {
            _accum += Time.fixedDeltaTime;
            float period = 1f / Hw.proximity.hz;
            if (_accum < period) return;
            _accum -= period;
            Sample(SimClock.Now);
        }

        /// <summary>Take one reading now.</summary>
        public void Sample(float time)
        {
            if (Health == DeviceHealth.Failed) return;
            var p = Hw.proximity;
            float best = 0f;
            // A few rays across the emitter cone; the strongest return wins (the photodiode sums, the nearest dominates).
            foreach (var o in Cone)
            {
                var dir = transform.rotation * (Quaternion.Euler(-o.y * p.coneHalfDeg, o.x * p.coneHalfDeg, 0f) * Vector3.forward);
                // Ground truth: this IS the sensor's measurement physics.
                if (!Physics.Raycast(transform.position, dir, out var hit, p.maxRange, PhysicsLayers.SensorMask, QueryTriggerInteraction.Ignore)) continue;
                float c = ProximityMath.Counts(SurfaceAlbedo.Of(hit.collider, p.defaultAlbedo), hit.distance, p);
                if (c > best) best = c;
            }
            float noisy = best * (1f + Rng.NextGaussian(0f, p.noise)) + Mathf.Abs(Rng.NextGaussian(0f, 2f));   // + dark counts
            Latest = Mathf.Round(Mathf.Clamp(noisy, 0f, ProximityMath.MaxCounts));
            Timestamp = time;
            OnReading?.Invoke(Latest);
        }

        void OnDrawGizmosSelected()
        {
            var p = Hw.proximity;
            Gizmos.color = Near ? new Color(1f, 0.3f, 0.2f, 0.8f) : new Color(1f, 0.85f, 0.2f, 0.6f);
            var o = transform.position;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var dir = transform.rotation * (Quaternion.Euler(-Mathf.Sin(a) * p.coneHalfDeg, Mathf.Cos(a) * p.coneHalfDeg, 0f) * Vector3.forward);
                Gizmos.DrawLine(o, o + dir * p.maxRange);
            }
        }
    }
}
