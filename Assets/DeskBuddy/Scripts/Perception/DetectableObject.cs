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
                if (_renderers == null || _renderers.Length == 0) _renderers = GetComponentsInChildren<Renderer>();
                if (_renderers.Length == 0) return new Bounds(transform.position, Vector3.zero);
                var b = _renderers[0].bounds;
                for (int i = 1; i < _renderers.Length; i++) b.Encapsulate(_renderers[i].bounds);
                return b;
            }
        }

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
