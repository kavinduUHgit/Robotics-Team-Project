using System.Collections.Generic;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Test set-up: shuffles the movable props (mug, phone, books + laptop, paper ball, eraser,
    /// pen cup, plant) to random valid places on the desk from a seeded stream, and puts them back.
    /// This is the experimenter moving things, so it uses real transforms (allowed: test harness,
    /// never read by the robot). "Valid" = on the desk with a margin, clear of the fixed props
    /// (monitor, keyboard, mouse pad, lamp, notebook), the dock and its approach lane, each other,
    /// and any reserved spots (e.g. the robot's start).
    /// </summary>
    public class RandomDesk
    {
        /// <summary>Movable props, by scene name. The laptop rides on the books.</summary>
        public static readonly string[] Movable = { "BookStack", "Plant", "Phone", "CoffeeMug", "PenCup", "Eraser", "PaperBall" };

        const string Rider = "Laptop", RiderBase = "BookStack";
        static readonly string[] Ignored = { "PaperSheet_A4", "Cable_USB-C" };   // flat or decorative: driven over

        /// <summary>Gap kept between props, and between props and fixed things (m).</summary>
        public float Clearance = 0.03f;
        /// <summary>Gap kept from the desk edges (m).</summary>
        public float EdgeMargin = 0.03f;
        /// <summary>Length of the dock approach lane kept clear (m).</summary>
        public float DockLane = 0.28f;
        /// <summary>Random placements tried per prop before keeping its old place.</summary>
        public int Attempts = 400;

        struct Prop
        {
            public Transform T;
            public Rigidbody Body;
            public Vector3 Pos;
            public Quaternion Rot;
            public float Radius;
        }

        readonly Dictionary<string, Prop> _props = new Dictionary<string, Prop>();
        readonly List<Rect> _fixed = new List<Rect>();
        readonly Vector2 _deskMin, _deskMax;
        readonly List<Vector3> _dockDiscs = new List<Vector3>();
        Prop _rider;
        bool _hasRider;

        /// <summary>Remember the current (default) layout.</summary>
        public RandomDesk(Transform propsRoot, Vector2 deskMin, Vector2 deskMax)
        {
            _deskMin = deskMin;
            _deskMax = deskMax;
            foreach (Transform t in propsRoot)
            {
                var b = XZBounds(t);
                if (System.Array.IndexOf(Movable, t.name) >= 0)
                {
                    // Books keep roughly their orientation, so their half-size is enough; small
                    // things spin freely, so they need their circumscribed circle.
                    float r = t.name == RiderBase ? Mathf.Max(b.width, b.height) * 0.5f : b.size.magnitude * 0.5f;
                    _props[t.name] = Snapshot(t, r);
                }
                else if (t.name == Rider)
                {
                    _rider = Snapshot(t, 0f);
                    _hasRider = true;
                }
                else if (System.Array.IndexOf(Ignored, t.name) < 0 && b.size != Vector2.zero) _fixed.Add(b);
            }
            foreach (var d in DockStation.All)
            {
                // The dock and the lane in front of it, where the robot lines up.
                var p = d.transform.position;
                var f = d.transform.forward;
                for (float s = 0f; s <= DockLane; s += 0.07f)
                    _dockDiscs.Add(new Vector3(p.x + f.x * s, p.z + f.z * s, 0.09f));
            }
        }

        /// <summary>Where a prop is now (x, z).</summary>
        public Vector2 PositionOf(string name) =>
            _props.TryGetValue(name, out var p) ? new Vector2(p.T.position.x, p.T.position.z) : Vector2.zero;

        /// <summary>
        /// Shuffle every movable prop. <paramref name="reserved"/> holds discs (x, z, radius) to
        /// keep clear, e.g. where the robot will start.
        /// </summary>
        public void Shuffle(System.Random rng, IList<Vector3> reserved = null)
        {
            var placed = new List<Vector3>();
            if (reserved != null) placed.AddRange(reserved);
            placed.AddRange(_dockDiscs);
            foreach (var name in Movable)
            {
                if (!_props.TryGetValue(name, out var prop)) continue;
                bool ok = false;
                Vector2 pos = Vector2.zero;
                for (int i = 0; i < Attempts && !ok; i++)
                {
                    pos = new Vector2(Lerp(rng, _deskMin.x, _deskMax.x), Lerp(rng, _deskMin.y, _deskMax.y));
                    ok = Fits(pos, prop.Radius, placed);
                }
                if (!ok) pos = new Vector2(prop.Pos.x, prop.Pos.z);   // keep the default place
                float yaw = name == RiderBase ? Lerp(rng, -10f, 10f) : Lerp(rng, 0f, 360f);
                Move(prop, pos, yaw);
                if (name == RiderBase && _hasRider) MoveRider(prop, pos, yaw);
                placed.Add(new Vector3(pos.x, pos.y, prop.Radius));
            }
            Physics.SyncTransforms();
        }

        /// <summary>Put every prop back where it started.</summary>
        public void Restore()
        {
            foreach (var p in _props.Values) Place(p, p.Pos, p.Rot);
            if (_hasRider) Place(_rider, _rider.Pos, _rider.Rot);
            Physics.SyncTransforms();
        }

        /// <summary>Show or hide every prop (the sonar bench needs an empty desk).</summary>
        public static void SetAllActive(Transform propsRoot, bool active)
        {
            foreach (Transform t in propsRoot) t.gameObject.SetActive(active);
        }

        bool Fits(Vector2 p, float r, List<Vector3> placed)
        {
            if (p.x - r < _deskMin.x + EdgeMargin || p.x + r > _deskMax.x - EdgeMargin ||
                p.y - r < _deskMin.y + EdgeMargin || p.y + r > _deskMax.y - EdgeMargin) return false;
            foreach (var f in _fixed)
            {
                float dx = Mathf.Max(f.xMin - p.x, 0f, p.x - f.xMax);
                float dz = Mathf.Max(f.yMin - p.y, 0f, p.y - f.yMax);
                if (dx * dx + dz * dz < (r + Clearance) * (r + Clearance)) return false;
            }
            foreach (var d in placed)
                if (Vector2.Distance(p, new Vector2(d.x, d.y)) < r + d.z + Clearance) return false;
            return true;
        }

        void Move(Prop p, Vector2 pos, float yaw) =>
            Place(p, new Vector3(pos.x, p.Pos.y, pos.y), Quaternion.Euler(0f, yaw, 0f) * p.Rot);

        void MoveRider(Prop baseProp, Vector2 pos, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            var offset = q * (_rider.Pos - baseProp.Pos);
            Place(_rider, new Vector3(pos.x, baseProp.Pos.y, pos.y) + offset, q * _rider.Rot);
        }

        static void Place(Prop p, Vector3 pos, Quaternion rot)
        {
            p.T.SetPositionAndRotation(pos, rot);
            if (p.Body == null) return;
            p.Body.position = pos;
            p.Body.rotation = rot;
            if (!p.Body.isKinematic)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
            }
        }

        static Prop Snapshot(Transform t, float radius) => new Prop
        {
            T = t, Body = t.GetComponent<Rigidbody>(), Pos = t.position, Rot = t.rotation, Radius = radius
        };

        static Rect XZBounds(Transform t)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z) : new Rect();
        }

        static float Lerp(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
