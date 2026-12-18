using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Ground-truth contact and clearance measurements for scoring tests (allowed: test harness;
    /// the robot never reads it). Add it with <see cref="Attach"/>: it puts a small listener on
    /// every link of the robot, so wheel and body contacts are both seen.
    /// </summary>
    public class TruthProbe : MonoBehaviour
    {
        /// <summary>A new contact episode starts after this long with no contact (s).</summary>
        public float EpisodeGap = 0.5f;

        /// <summary>Contact episodes with props since <see cref="ResetCounts"/>.</summary>
        public int Collisions { get; private set; }
        /// <summary>Of those, episodes that started on a prop taller than <see cref="LowHeight"/> (one the sonar can see).</summary>
        public int TallCollisions { get; private set; }
        /// <summary>Props below this height (m) are under the sonar beam (keyboard, phone, mouse pad).</summary>
        public float LowHeight = 0.03f;
        /// <summary>Sim time of the first contact since the reset, or NaN.</summary>
        public float FirstContactTime { get; private set; } = float.NaN;
        /// <summary>Sim time of the latest contact with a prop.</summary>
        public float LastContactTime { get; private set; } = float.NegativeInfinity;
        /// <summary>Name of the prop last touched.</summary>
        public string LastContactName { get; private set; }

        Transform _root;
        Bounds _local;      // the robot's footprint box in its own frame
        readonly Collider[] _near = new Collider[32];

        /// <summary>Add the probe to the robot (idempotent).</summary>
        public static TruthProbe Attach(GameObject robotRoot)
        {
            var probe = robotRoot.GetComponent<TruthProbe>();
            if (probe == null) probe = robotRoot.AddComponent<TruthProbe>();
            probe._root = robotRoot.transform;
            foreach (var link in robotRoot.GetComponentsInChildren<ArticulationBody>())
            {
                var relay = link.GetComponent<ContactRelay>();
                if (relay == null) relay = link.gameObject.AddComponent<ContactRelay>();
                relay.Probe = probe;
            }
            // Footprint box in the robot's frame, from the corners of its colliders.
            bool any = false;
            probe._floorY = float.PositiveInfinity;
            foreach (var c in robotRoot.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                var w = c.bounds;
                probe._floorY = Mathf.Min(probe._floorY, w.min.y);   // the robot rests on the desk when attached
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? w.min.x : w.max.x, (k & 2) == 0 ? w.min.y : w.max.y, (k & 4) == 0 ? w.min.z : w.max.z);
                    var local = probe._root.InverseTransformPoint(corner);
                    if (!any) { probe._local = new Bounds(local, Vector3.zero); any = true; }
                    else probe._local.Encapsulate(local);
                }
            }
            return probe;
        }

        /// <summary>One contact episode, for diagnosis (ground truth, test reports only).</summary>
        public struct Episode
        {
            /// <summary>Sim time (s).</summary>
            public float Time;
            /// <summary>Prop name.</summary>
            public string Prop;
            /// <summary>The prop's collider that was touched (e.g. a monitor's panel or its stand).</summary>
            public string Part;
            /// <summary>Taller than <see cref="LowHeight"/>.</summary>
            public bool Tall;
            /// <summary>First contact point in the robot frame (m; x right, z forward).</summary>
            public Vector3 Local;
            /// <summary>Forward speed (m/s) and yaw rate (deg/s) at contact.</summary>
            public float Speed, YawRate;
        }

        /// <summary>Contact episodes since <see cref="ResetCounts"/>.</summary>
        public readonly System.Collections.Generic.List<Episode> Episodes = new System.Collections.Generic.List<Episode>();

        /// <summary>Zero the counters.</summary>
        public void ResetCounts()
        {
            Episodes.Clear();
            Collisions = 0;
            TallCollisions = 0;
            FirstContactTime = float.NaN;
            LastContactTime = float.NegativeInfinity;
            LastContactName = null;
        }

        /// <summary>Props lower than this above the desk are driven over (paper, mouse pad) (m).</summary>
        public float FlatHeight = 0.004f;
        float _floorY;

        /// <summary>
        /// Is this collider a prop the robot should not touch? Flat things (paper, the mouse pad)
        /// are driven over, so they don't count.
        /// </summary>
        public bool IsProp(Collider c) =>
            c != null && c.CompareTag("Obstacle") && c.bounds.max.y > _floorY + FlatHeight &&
            c.GetComponentInParent<ArticulationBody>() == null;

        internal void Contact(Collision c)
        {
            if (!IsProp(c.collider)) return;
            float now = Time.time;
            if (now - LastContactTime > EpisodeGap)
            {
                Collisions++;
                bool tall = c.collider.bounds.max.y - _floorY > LowHeight;
                if (tall) TallCollisions++;
                var ab = GetComponent<ArticulationBody>();
                Episodes.Add(new Episode
                {
                    Time = now,
                    Prop = PropName(c.collider.transform),
                    Part = c.collider.name,
                    Tall = tall,
                    Local = c.contactCount > 0 ? transform.InverseTransformPoint(c.GetContact(0).point) : Vector3.zero,
                    Speed = ab != null ? Vector3.Dot(ab.linearVelocity, transform.forward) : 0f,
                    YawRate = ab != null ? ab.angularVelocity.y * Mathf.Rad2Deg : 0f,
                });
            }
            if (float.IsNaN(FirstContactTime)) FirstContactTime = now;
            LastContactTime = now;
            LastContactName = c.collider.transform.parent != null ? c.collider.transform.parent.name : c.collider.name;
        }

        /// <summary>The prop's own name: the child of "Props" (or of the environment root) the collider belongs to.</summary>
        static string PropName(Transform t)
        {
            while (t.parent != null && t.parent.name != "Props" && t.parent.parent != null) t = t.parent;
            return t.name;
        }

        /// <summary>
        /// Smallest gap (m) between the robot's colliders and any prop within <paramref name="searchRadius"/>
        /// (0 when touching). Measured from points round the robot's footprint at two heights,
        /// so flat props like the phone count too.
        /// </summary>
        public float Clearance(float searchRadius)
        {
            if (_root == null) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            int n = Physics.OverlapSphereNonAlloc(_root.position, searchRadius, _near, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return best;
            var b = _local;
            float[] heights = { b.min.y + 0.004f, b.center.y };
            for (int i = 0; i < n; i++)
            {
                if (!IsProp(_near[i])) continue;
                foreach (float y in heights)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    var p = _root.TransformPoint(new Vector3(b.center.x + Mathf.Sin(a) * b.extents.x, y, b.center.z + Mathf.Cos(a) * b.extents.z));
                    var q = _near[i].ClosestPoint(p);
                    best = Mathf.Min(best, Vector3.Distance(p, q));
                }
            }
            return best;
        }
    }
}
