using System.Collections.Generic;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// Roomba-style IR homing beacon on the dock (in the real design: two 38 kHz IR LEDs driven
    /// by an ATtiny85 behind a divider). It sends two coded beams, LEFT and RIGHT, each a fan
    /// from the dock's forward axis out to ±60°, overlapping in a narrow ±3° centre band, plus a
    /// short-range omnidirectional "near-field" code.
    /// </summary>
    /// <remarks>
    /// Ground truth is allowed here: this is the emitter's physics, used only by the receiver simulator.
    /// "LEFT"/"RIGHT" are named from the robot's view when it faces the dock.
    /// </remarks>
    public class DockBeacon : ConfiguredBehaviour
    {
        static readonly List<DockBeacon> s_all = new List<DockBeacon>();

        /// <summary>All active beacons in the scene.</summary>
        public static IReadOnlyList<DockBeacon> All => s_all;

        [Tooltip("Transform whose +Z is the dock's forward axis (the dock root). Defaults to the parent DockStation.")]
        public Transform dockFrame;

        int _mask;

        void OnEnable()
        {
            if (!s_all.Contains(this)) s_all.Add(this);
            _mask = PhysicsLayers.SensorMask;
            if (dockFrame == null)
            {
                var station = GetComponentInParent<DockStation>();
                dockFrame = station != null ? station.transform : transform;
            }
        }

        void OnDisable() => s_all.Remove(this);

        /// <summary>Forward axis of the dock, flattened onto the desk.</summary>
        public Vector3 DockForward
        {
            get
            {
                var f = (dockFrame != null ? dockFrame : transform).forward;
                f.y = 0f;
                return f.normalized;
            }
        }

        /// <summary>
        /// The noise-free signal a receiver at this pose would get (the receiver adds noise).
        /// </summary>
        /// <param name="rxPos">Receiver position.</param>
        /// <param name="rxForward">Receiver look direction.</param>
        public IrReading ComputeSignal(Vector3 rxPos, Vector3 rxForward)
        {
            var c = Cfg.sensors;
            var reading = new IrReading();
            Vector3 beacon = transform.position;
            Vector3 toRx = rxPos - beacon;
            float dist = toRx.magnitude;
            if (dist < 1e-4f) dist = 1e-4f;

            // Line of sight: obstacles (mug, books...) block IR. The robot's own body is ignored.
            Vector3 start = beacon + DockForward * 0.004f;
            bool blocked = Physics.Linecast(start, rxPos, _mask, QueryTriggerInteraction.Ignore);

            // Near-field: so close that IR reaches the receiver even by reflection, so no angle test.
            reading.SeesNear = dist < c.irNearField;

            if (blocked) return reading;

            // Receiver acceptance (a TSOP sees a wide cone). Angles are measured on the desk plane.
            Vector3 toBeaconFlat = Flat(-toRx);
            Vector3 rxFlat = Flat(rxForward);
            float rxAngle = Vector3.Angle(rxFlat, toBeaconFlat);
            if (rxAngle > c.irReceiverFov || dist > c.irMaxRange) return reading;

            // Strength ∝ cos(angle at the receiver) / d², normalised to 1 at the reference distance.
            float strength = Mathf.Cos(rxAngle * Mathf.Deg2Rad) * Sq(c.irReferenceDistance / dist);
            if (strength < c.irMinStrength) return reading;
            reading.Strength = strength;

            // Which coded fans cover the receiver? phi > 0 = on the dock's right = robot's LEFT.
            float phi = Vector3.SignedAngle(DockForward, Flat(toRx), Vector3.up);
            reading.SeesLeft = phi >= -c.irCentreBand && phi <= c.irFanHalfAngle;
            reading.SeesRight = phi <= c.irCentreBand && phi >= -c.irFanHalfAngle;
            return reading;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-10f ? v.normalized : Vector3.forward;
        }

        static float Sq(float x) => x * x;

        void OnDrawGizmos()
        {
            var c = Cfg.sensors;
            Vector3 p = transform.position;
            Vector3 f = DockForward;
            float r = 0.35f;
            // LEFT fan (dock's right side) in yellow, RIGHT fan in magenta, centre band in white.
            DrawFan(p, f, -c.irCentreBand, c.irFanHalfAngle, r, new Color(1f, 0.9f, 0.1f, 0.6f));
            DrawFan(p, f, -c.irFanHalfAngle, c.irCentreBand, r * 0.95f, new Color(1f, 0.2f, 0.9f, 0.6f));
            Gizmos.color = Color.white;
            Gizmos.DrawLine(p, p + Quaternion.Euler(0, c.irCentreBand, 0) * f * r * 1.1f);
            Gizmos.DrawLine(p, p + Quaternion.Euler(0, -c.irCentreBand, 0) * f * r * 1.1f);
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(p, c.irNearField);
        }

        static void DrawFan(Vector3 p, Vector3 f, float from, float to, float r, Color col)
        {
            Gizmos.color = col;
            Vector3 prev = p + Quaternion.Euler(0, from, 0) * f * r;
            Gizmos.DrawLine(p, prev);
            for (float a = from + 5f; a <= to + 0.01f; a += 5f)
            {
                Vector3 next = p + Quaternion.Euler(0, Mathf.Min(a, to), 0) * f * r;
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.DrawLine(p, prev);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_all.Clear();
    }
}
