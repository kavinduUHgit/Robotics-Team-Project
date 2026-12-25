using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// Curtain moving in the draught: billows the pleated mesh sideways, nothing at the rail and most at the hem. Works on
    /// a copy of the mesh at a low rate (<see cref="hz"/> updates per second), so it costs next to nothing.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class CurtainSway : MonoBehaviour
    {
        [Tooltip("Hem movement in still air / with the window open (m).")] public float calm = 0.004f, breeze = 0.09f;
        [Tooltip("Mesh updates per second.")] public float hz = 24f;

        Mesh _mesh;
        Vector3[] _rest, _now;
        float _amp, _next, _drop;

        void Start()
        {
            _mesh = GetComponent<MeshFilter>().mesh;   // instance: the asset stays as built
            _mesh.MarkDynamic();
            _rest = _mesh.vertices;
            _now = new Vector3[_rest.Length];
            _drop = Mathf.Max(0.01f, -_mesh.bounds.min.y);
            _amp = calm;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        void Update()
        {
            var room = RoomEnvironment.Active;
            _amp = Mathf.MoveTowards(_amp, room != null && room.WindowOpen ? breeze : calm, Time.deltaTime * 0.05f);
            if (Time.time < _next) return;
            _next = Time.time + 1f / Mathf.Max(1f, hz);
            float t = Time.time;
            for (int i = 0; i < _rest.Length; i++)
            {
                var p = _rest[i];
                float k = -p.y / _drop;
                k *= k;
                p.x += _amp * k * (0.6f + Mathf.Sin(t * 1.3f + p.z * 5f) * 0.6f + 0.25f * Mathf.Sin(t * 2.9f + p.z * 11f + p.y * 4f));
                _now[i] = p;
            }
            _mesh.SetVertices(_now);
            _mesh.RecalculateNormals();
        }
    }
}
