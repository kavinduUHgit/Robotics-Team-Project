using System;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// VL53L5CX 8×8 multizone ToF (spec 6.4) at Mount_ToF: 3×3 sub-rays per zone, nearest valid hit, range noise
    /// σ = 3 mm + 1.5 %, per-zone status, 15 Hz at 8×8 or 60 Hz at 4×4, shorter range in bright light.
    /// The flat-desk floor model (<see cref="Floor"/>) is shared with the firmware.
    /// </summary>
    /// <remarks>Ground truth (raycasts) is allowed here: this is the sensor's physics.</remarks>
    public class Tof8x8 : DeviceBehaviour, ISensorDevice<TofFrame8x8>
    {
        [Tooltip("4×4 at 60 Hz instead of 8×8 at 15 Hz.")] public bool mode4x4;
        [Tooltip("Ambient light (lux); the room model sets it (P6).")] public float ambientLux = 300f;
        [Tooltip("Height of the mount above the desk when the robot stands level (m).")] public float mountHeight = 0.032f;

        TofFrame8x8 _frame;
        float _accum;
        int _seq;
        bool _stuck;

        /// <inheritdoc/>
        protected override string DefaultId => "tof";

        /// <inheritdoc/>
        public TofFrame8x8 Latest => _frame;

        /// <inheritdoc/>
        public float Timestamp { get; private set; }

        /// <inheritdoc/>
        public event Action<TofFrame8x8> OnReading;

        /// <summary>Floor model of the current mode.</summary>
        public TofFloorModel Floor { get; private set; }

        /// <summary>Frame rate of the current mode (Hz).</summary>
        public float Hz => mode4x4 ? Hw.tof.hz4x4 : Hw.tof.hz8x8;

        /// <inheritdoc/>
        public override string[] FaultModes => new[] { "dead", "stuck", "noisy", "clear" };

        /// <inheritdoc/>
        public override bool InjectFault(string mode)
        {
            _stuck = mode == "stuck";
            if (mode == "noisy") { Health = DeviceHealth.Degraded; return true; }
            if (mode == "stuck") { Health = DeviceHealth.Degraded; return true; }
            return base.InjectFault(mode);
        }

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            SetMode(mode4x4);
        }

        /// <summary>Switch between 8×8 @ 15 Hz and 4×4 @ 60 Hz.</summary>
        public void SetMode(bool fourByFour)
        {
            mode4x4 = fourByFour;
            var t = Hw.tof;
            int zones = fourByFour ? 4 : t.zones;
            int sub = fourByFour ? t.subRays * 2 : t.subRays;   // same angular sampling density
            Floor = new TofFloorModel(zones, sub, t.fovDeg, mountHeight, t.pitchDeg, t.maxRange);
            _frame = new TofFrame8x8(zones);
        }

        void FixedUpdate()
        {
            _accum += Time.fixedDeltaTime;
            float period = 1f / Hz;
            if (_accum < period) return;
            _accum -= period;
            Sample(SimClock.Now);
        }

        /// <summary>Take one frame now.</summary>
        public void Sample(float time)
        {
            if (Health == DeviceHealth.Failed) return;              // a dead sensor stops reporting: the firmware sees stale data
            if (_stuck && _frame.Sequence > 0) { Publish(time); return; }   // stuck: repeats the old frame
            var t = Hw.tof;
            float maxRange = TofFloorModel.MaxRangeForLux(ambientLux, t);
            int per = Floor.SubRays * Floor.SubRays;
            int mask = PhysicsLayers.SensorMask;
            var origin = transform.position;
            var rot = transform.rotation;
            float noiseScale = Health == DeviceHealth.Degraded ? 4f : 1f;
            for (int z = 0; z < Floor.Zones * Floor.Zones; z++)
            {
                float best = float.PositiveInfinity;
                for (int k = 0; k < per; k++)
                {
                    // Ground truth: this IS the sensor's measurement physics.
                    if (Physics.Raycast(origin, rot * Floor.Directions[z * per + k], out var hit, maxRange, mask, QueryTriggerInteraction.Ignore)
                        && hit.distance >= t.minRange && hit.distance < best)
                        best = hit.distance;
                }
                if (float.IsInfinity(best)) { _frame.Status[z] = TofZoneStatus.NoTarget; _frame.RangeMm[z] = 0f; continue; }
                float sigma = TofFloorModel.NoiseSigma(best, t.noise) * noiseScale;
                // Far, weak returns fail the sigma check more often.
                if (Rng.Chance(Mathf.Clamp01((best - 0.5f * maxRange) / maxRange) * 0.3f))
                { _frame.Status[z] = TofZoneStatus.SigmaFail; _frame.RangeMm[z] = 0f; continue; }
                _frame.Status[z] = TofZoneStatus.Valid;
                _frame.RangeMm[z] = Mathf.Max(0f, best + Rng.NextGaussian(0f, sigma)) * 1000f;
            }
            Publish(time);
        }

        void Publish(float time)
        {
            _frame.Time = time;
            _frame.Sequence = ++_seq;
            Timestamp = time;
            OnReading?.Invoke(_frame);
        }

        void OnDrawGizmosSelected()
        {
            if (Floor == null) SetMode(mode4x4);
            var t = Hw.tof;
            float half = t.fovDeg * 0.5f, len = 0.25f;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            var o = transform.position;
            foreach (var e in new[] { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) })
                Gizmos.DrawLine(o, o + transform.rotation * (Quaternion.Euler(-e.y, e.x, 0f) * Vector3.forward) * len);
            if (_frame == null || _frame.Sequence == 0) return;
            int per = Floor.SubRays * Floor.SubRays;
            for (int z = 0; z < Floor.Zones * Floor.Zones; z++)
            {
                if (_frame.Status[z] != TofZoneStatus.Valid) continue;
                float m = _frame.RangeMm[z] * 0.001f;
                var centre = transform.rotation * Floor.Directions[z * per + per / 2];
                bool obstacle = Floor.IsObstacle(z, m, _frame.Status[z], t.obstacleDeltaMm * 0.001f);
                bool drop = Floor.IsDropOff(z, m, _frame.Status[z], t.dropoffDeltaMm * 0.001f);
                Gizmos.color = drop ? Color.blue : obstacle ? Color.red : Color.green;
                Gizmos.DrawSphere(o + centre * m, 0.003f);
            }
        }
    }
}
