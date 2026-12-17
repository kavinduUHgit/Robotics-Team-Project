using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// The RP2040's neck controller (spec 7.2), as maths only: clamps every request to the soft limits,
    /// rate-limits it, refuses poses listed in the <see cref="PoseGuard"/> table and reports a stall.
    /// Nothing else may command the servos, so these limits cannot be bypassed by the brain or the UI.
    /// </summary>
    public class ServoController
    {
        readonly HardwareConfigD3.NeckSection _cfg;

        /// <summary>Create a controller from the neck config.</summary>
        public ServoController(HardwareConfigD3.NeckSection cfg) => _cfg = cfg;

        /// <summary>Last accepted pan command (deg).</summary>
        public float Pan { get; private set; }

        /// <summary>Last accepted tilt command (deg).</summary>
        public float Tilt { get; private set; }

        /// <summary>
        /// Forbidden (pan, tilt) boxes (deg). CAD shows the screen clears the body everywhere, so it is empty;
        /// it exists so a future head or accessory can add one without touching the controller.
        /// </summary>
        public readonly System.Collections.Generic.List<Rect> PoseGuard = new System.Collections.Generic.List<Rect>();

        /// <summary>Clamp a pan request to the soft limits (deg).</summary>
        public float ClampPan(float deg) => Mathf.Clamp(deg, _cfg.panSoftDeg.x, _cfg.panSoftDeg.y);

        /// <summary>Clamp a tilt request to the soft limits (deg).</summary>
        public float ClampTilt(float deg) => Mathf.Clamp(deg, _cfg.tiltSoftDeg.x, _cfg.tiltSoftDeg.y);

        /// <summary>
        /// Move the commands toward a requested pose for one tick: soft-limit clamp, rate limit, pose guard.
        /// </summary>
        /// <param name="panDeg">Requested pan.</param>
        /// <param name="tiltDeg">Requested tilt.</param>
        /// <param name="maxSpeedDps">Rate limit for this request (≤ the configured maximum).</param>
        /// <param name="dt">Tick (s).</param>
        /// <returns>True if the pose was allowed (false = held because of the pose guard).</returns>
        public bool Update(float panDeg, float tiltDeg, float maxSpeedDps, float dt)
        {
            float step = Mathf.Min(maxSpeedDps, _cfg.maxSpeedDps) * dt;
            float pan = Mathf.MoveTowards(Pan, ClampPan(panDeg), step);
            float tilt = Mathf.MoveTowards(Tilt, ClampTilt(tiltDeg), step);
            foreach (var box in PoseGuard)
                if (box.Contains(new Vector2(pan, tilt))) return false;
            Pan = pan;
            Tilt = tilt;
            return true;
        }

        /// <summary>Jump the commands (after a reset), still clamped.</summary>
        public void Reset(float panDeg = 0f, float tiltDeg = 0f)
        {
            Pan = ClampPan(panDeg);
            Tilt = ClampTilt(tiltDeg);
        }
    }
}
