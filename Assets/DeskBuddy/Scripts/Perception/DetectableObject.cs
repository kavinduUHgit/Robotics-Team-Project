using UnityEngine;

namespace DeskBuddy.Perception
{
    /// <summary>
    /// Marks a prop as something the simulated detector can recognise, with its COCO class label.
    /// Only the SimulatedDetector (a sensor model) reads this; the brain never does.
    /// </summary>
    public class DetectableObject : MonoBehaviour
    {
        [Tooltip("COCO class label: cup, cell phone, keyboard, mouse, laptop, book, potted plant, tv.")]
        public string label = "cup";

        /// <summary>Every detectable object in the scene (kept by OnEnable/OnDisable).</summary>
        public static readonly System.Collections.Generic.List<DetectableObject> All = new System.Collections.Generic.List<DetectableObject>();

        Renderer[] _renderers;
        Collider[] _colliders;

        /// <summary>World bounds of all its renderers.</summary>
        public Bounds Bounds
        {
            get
            {
                if (_renderers == null || _renderers.Length == 0) _renderers = SolidRenderers();
                if (_renderers.Length == 0) return new Bounds(transform.position, Vector3.zero);
                var b = _renderers[0].bounds;
                for (int i = 1; i < _renderers.Length; i++) b.Encapsulate(_renderers[i].bounds);
                // Mesh parts sunk into the surface the object rests on can't be seen by a camera:
                // clip the box at that surface. (Sim side: ground truth is allowed here.)
                float floor = SupportHeight(b);
                if (b.min.y < floor && b.max.y > floor)
                    b.SetMinMax(new Vector3(b.min.x, floor, b.min.z), b.max);
                return b;
            }
        }

        // Height of the surface under the object's centre (first hit that isn't the object itself).
        float SupportHeight(Bounds b)
        {
            var hits = Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.01f, b.center.z), Vector3.down,
                b.size.y + 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
                if (!Owns(h.collider) && h.point.y > best && h.point.y < b.max.y) best = h.point.y;
            return best;
        }

        /// <summary>Its renderers without particles: steam over the mug is not part of the mug.</summary>
        public Renderer[] SolidRenderers() =>
            System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => !(r is ParticleSystemRenderer));

        /// <summary>True if the collider belongs to this object.</summary>
        public bool Owns(Collider c)
        {
            if (_colliders == null) _colliders = GetComponentsInChildren<Collider>();
            foreach (var own in _colliders) if (own == c) return true;
            return false;
        }

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        // Domain reload is disabled, so clear the static list on entering Play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();
    }
}
