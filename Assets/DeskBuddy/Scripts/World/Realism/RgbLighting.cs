using UnityEngine;

namespace DeskBuddy.World
{
    /// <summary>
    /// Drives the desk's RGB lighting: the clock and key ripples of the <c>DeskBuddy/RgbGlow</c> shader, and a few small
    /// lights that throw the same colours onto the desk. World prop; the robot only ever sees it through its camera.
    /// </summary>
    public class RgbLighting : MonoBehaviour
    {
        const int Hits = 8;
        static readonly int HitsId = Shader.PropertyToID("_RgbHits"), TimeId = Shader.PropertyToID("_RgbTime"), MasterId = Shader.PropertyToID("_RgbMaster");

        [Tooltip("Lights under the keyboard, left to right.")] public Light[] spill = new Light[0];
        [Tooltip("Position of each light along the keyboard (0..1).")] public float[] spillU = new float[0];
        [Tooltip("Rainbows across the keyboard (same as the material).")] public float waves = 0.8f;
        [Tooltip("Waves per second (same as the material).")] public float speed = 0.12f;
        [Tooltip("Brightness, 0 = off.")] [Range(0f, 1f)] public float master = 1f;

        readonly Vector4[] _hits = new Vector4[Hits];
        int _next;

        void OnEnable()
        {
            for (int i = 0; i < Hits; i++) _hits[i] = new Vector4(0f, 0f, -100f, 0f);
            Push();
        }

        void OnDisable() => Shader.SetGlobalFloat(MasterId, 0f);

        /// <summary>Light a ripple at a board position (u, v in 0..1), as if that key was pressed.</summary>
        public void Hit(Vector2 uv)
        {
            _hits[_next] = new Vector4(uv.x, uv.y, Time.time, 0f);
            _next = (_next + 1) % Hits;
        }

        void Update() => Push();

        void Push()
        {
            Shader.SetGlobalFloat(TimeId, Time.time);
            Shader.SetGlobalFloat(MasterId, master);
            Shader.SetGlobalVectorArray(HitsId, _hits);
            for (int i = 0; i < spill.Length && i < spillU.Length; i++)
            {
                if (spill[i] == null) continue;
                spill[i].enabled = master > 0.01f;
                spill[i].color = Color.HSVToRGB(Mathf.Repeat(spillU[i] * waves - Time.time * speed, 1f), 0.9f, 1f);
            }
        }
    }
}
