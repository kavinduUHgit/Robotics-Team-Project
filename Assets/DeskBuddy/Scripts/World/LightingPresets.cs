using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.World
{
    /// <summary>Lighting preset names (spec 10.5).</summary>
    public enum LightingPreset { Morning, Day, EveningLamp, Night }

    /// <summary>
    /// Room lighting presets cycled with <c>F7</c>: sun colour, intensity and angle, ambient light and the desk lamp.
    /// Robot perception only sees the result through its camera and lux sensor.
    /// </summary>
    public class LightingPresets : MonoBehaviour
    {
        [Tooltip("The sun (main directional light).")] public Light sun;
        [Tooltip("Desk lamp (spot or point light, optional).")] public Light lamp;
        [Tooltip("Preset on start.")] public LightingPreset preset = LightingPreset.Day;

        /// <summary>Current preset.</summary>
        public LightingPreset Current { get; private set; }
        /// <summary>0..1 daylight factor (for the lux model).</summary>
        public float SunFactor { get; private set; } = 1f;
        /// <summary>The lamp is on in this preset.</summary>
        public bool LampOn { get; private set; }

        float _sunBase = 1f, _lampBase = 1f;

        void Start()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sun != null) _sunBase = Mathf.Max(0.1f, sun.intensity);
            if (lamp != null) _lampBase = Mathf.Max(0.1f, lamp.intensity);
            Apply(preset);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || DeskBuddy.Commands.InputGate.TextInputActive || !kb.f7Key.wasPressedThisFrame) return;
            Apply((LightingPreset)(((int)Current + 1) % 4));
            Toasts.Show("Lighting: " + Current);
        }

        /// <summary>Apply a preset.</summary>
        public void Apply(LightingPreset p)
        {
            Current = p;
            Color c; float k, pitch, amb;
            switch (p)
            {
                case LightingPreset.Morning: c = new Color(1f, 0.85f, 0.7f); k = 0.7f; pitch = 18f; amb = 0.7f; LampOn = false; SunFactor = 0.6f; break;
                case LightingPreset.EveningLamp: c = new Color(1f, 0.6f, 0.4f); k = 0.18f; pitch = 6f; amb = 0.35f; LampOn = true; SunFactor = 0.12f; break;
                case LightingPreset.Night: c = new Color(0.55f, 0.65f, 1f); k = 0.04f; pitch = 40f; amb = 0.12f; LampOn = false; SunFactor = 0f; break;
                default: c = Color.white; k = 1f; pitch = 50f; amb = 1f; LampOn = false; SunFactor = 1f; break;
            }
            if (sun != null)
            {
                sun.color = c;
                sun.intensity = _sunBase * k;
                var e = sun.transform.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(pitch, e.y, 0f);
            }
            if (lamp != null) { lamp.enabled = LampOn; lamp.intensity = _lampBase; }
            RenderSettings.ambientIntensity = amb;
        }
    }
}
