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
        [Tooltip("Lights standing in for daylight from the window; they follow the preset (optional).")] public Light[] daylight = new Light[0];
        [Tooltip("Preset on start.")] public LightingPreset preset = LightingPreset.Day;

        /// <summary>Current preset.</summary>
        public LightingPreset Current { get; private set; }
        /// <summary>0..1 daylight factor (for the lux model).</summary>
        public float SunFactor { get; private set; } = 1f;
        /// <summary>The lamp is on in this preset.</summary>
        public bool LampOn { get; private set; }

        float _sunBase = 1f, _lampBase = 1f, _skyBase = 1f;
        float[] _dayBase = new float[0];
        Material _sky, _skyAsset;
        static readonly int SkyExposure = Shader.PropertyToID("_Exposure"), SkyTint = Shader.PropertyToID("_Tint");

        void Start()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sun != null) _sunBase = Mathf.Max(0.1f, sun.intensity);
            if (lamp != null) _lampBase = Mathf.Max(0.1f, lamp.intensity);
            _dayBase = System.Array.ConvertAll(daylight, l => l != null ? l.intensity : 0f);
            // The view outside darkens with the preset too: on a copy, so the asset keeps its daytime look.
            _skyAsset = RenderSettings.skybox;
            if (_skyAsset != null && _skyAsset.HasProperty(SkyExposure))
            {
                _sky = new Material(_skyAsset);
                _skyBase = _sky.GetFloat(SkyExposure);
                RenderSettings.skybox = _sky;
            }
            Apply(preset);
        }

        void OnDestroy()
        {
            if (_sky == null) return;
            RenderSettings.skybox = _skyAsset;
            Destroy(_sky);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || DeskBuddy.Commands.InputGate.TextInputActive || kb.shiftKey.isPressed || !kb.f7Key.wasPressedThisFrame) return;
            Apply((LightingPreset)(((int)Current + 1) % 4));
            Toasts.Show("Lighting: " + Current);
        }

        /// <summary>Apply a preset.</summary>
        public void Apply(LightingPreset p)
        {
            Current = p;
            Color c, sky = Color.grey; float k, pitch, amb, day;
            switch (p)
            {
                case LightingPreset.Morning: c = new Color(1f, 0.85f, 0.7f); k = 0.7f; pitch = 18f; amb = 0.7f; day = 0.7f; sky = new Color(0.56f, 0.50f, 0.45f); LampOn = false; SunFactor = 0.6f; break;
                case LightingPreset.EveningLamp: c = new Color(1f, 0.6f, 0.4f); k = 0.18f; pitch = 6f; amb = 0.35f; day = 0.16f; sky = new Color(0.62f, 0.42f, 0.34f); LampOn = true; SunFactor = 0.12f; break;
                case LightingPreset.Night: c = new Color(0.55f, 0.65f, 1f); k = 0.04f; pitch = 40f; amb = 0.12f; day = 0.02f; sky = new Color(0.35f, 0.42f, 0.62f); LampOn = false; SunFactor = 0f; break;
                default: c = Color.white; k = 1f; pitch = 36f; amb = 1f; day = 1f; LampOn = false; SunFactor = 1f; break;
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
            for (int i = 0; i < _dayBase.Length; i++)
            {
                if (daylight[i] == null) continue;
                daylight[i].intensity = _dayBase[i] * day;
                daylight[i].color = Color.Lerp(Color.white, sky * 2f, 0.7f);
            }
            if (_sky != null)
            {
                _sky.SetFloat(SkyExposure, _skyBase * day);
                if (_sky.HasProperty(SkyTint)) _sky.SetColor(SkyTint, sky);
            }
        }
    }
}
