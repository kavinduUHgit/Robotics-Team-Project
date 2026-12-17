using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// How much IR light a prop reflects (0..1), read by the VCNL4040 proximity simulation (spec 6.5).
    /// Props without one use <c>HardwareConfigD3.proximity.defaultAlbedo</c>. Applies to this object's colliders and children.
    /// </summary>
    public class SurfaceAlbedo : MonoBehaviour
    {
        [Tooltip("IR reflectance: mug 0.6, keyboard 0.08, paper 0.9, monitor 0.1, plant 0.3.")]
        [Range(0f, 1f)] public float albedo = 0.5f;

        /// <summary>Albedo of what a ray hit (sensor physics only).</summary>
        public static float Of(Collider c, float fallback)
        {
            if (c == null) return fallback;
            var a = c.GetComponentInParent<SurfaceAlbedo>();
            return a != null ? a.albedo : fallback;
        }
    }
}
