using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>Leaves move a little in the room's air, more when the window is open. Turns this transform about its own origin.</summary>
    public class GentleSway : MonoBehaviour
    {
        [Tooltip("Largest lean in still air (deg).")] public float calmDeg = 0.35f;
        [Tooltip("Largest lean with the window open (deg).")] public float breezeDeg = 1.6f;
        [Tooltip("Sway speed (Hz).")] public float hz = 0.22f;

        Quaternion _rest;
        float _amp, _phase;

        void Awake()
        {
            _rest = transform.localRotation;
            _phase = transform.position.x * 7f + transform.position.z * 13f;
            _amp = calmDeg;
        }

        void OnDisable() => transform.localRotation = _rest;

        void Update()
        {
            var room = RoomEnvironment.Active;
            _amp = Mathf.MoveTowards(_amp, room != null && room.WindowOpen ? breezeDeg : calmDeg, Time.deltaTime * 0.8f);
            float t = Time.time * hz * 2f * Mathf.PI + _phase;
            float x = Mathf.Sin(t) + 0.4f * Mathf.Sin(t * 2.3f + 1f), z = Mathf.Sin(t * 0.8f + 2f) + 0.4f * Mathf.Sin(t * 1.9f);
            transform.localRotation = Quaternion.Euler(x * _amp, 0f, z * _amp) * _rest;
        }
    }
}
