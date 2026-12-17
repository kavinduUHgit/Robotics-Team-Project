using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The 8-pixel WS2812 bar and the two white headlights (spec 6.13). <c>SetPixel</c>/<c>SetAll</c> take sRGB colours
    /// like the real LED driver; the bar's glow light follows the mean colour.
    /// </summary>
    public class LedBar : DeviceBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("LED pixel quads, left to right.")] public Renderer[] pixels;
        [Tooltip("Point light in front of the bar (optional).")] public Light glow;
        [Tooltip("Headlight spots.")] public Light[] headlights;

        Color[] _colours;
        MaterialPropertyBlock _mpb;
        bool _dirty = true;

        /// <inheritdoc/>
        protected override string DefaultId => "leds";

        /// <summary>Global brightness (0..1).</summary>
        public float Brightness { get; private set; } = 1f;

        /// <summary>Headlight level (0..1).</summary>
        public float HeadlightLevel { get; private set; }

        /// <summary>Number of pixels.</summary>
        public int Count => _colours != null ? _colours.Length : 0;

        /// <summary>Current colour of a pixel (sRGB, before brightness).</summary>
        public Color Pixel(int i) => _colours[i];

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _colours = new Color[pixels != null && pixels.Length > 0 ? pixels.Length : Hw.lights.ledCount];
            _mpb = new MaterialPropertyBlock();
            if (headlights != null)
                foreach (var h in headlights)
                    if (h != null) { h.useColorTemperature = true; h.colorTemperature = Hw.lights.headlightKelvin; h.color = Color.white; }
        }

        /// <summary>Set one pixel (sRGB 0..1).</summary>
        public void SetPixel(int i, Color c)
        {
            if (i < 0 || i >= Count) return;
            _colours[i] = c;
            _dirty = true;
        }

        /// <summary>Set every pixel.</summary>
        public void SetAll(Color c)
        {
            for (int i = 0; i < Count; i++) _colours[i] = c;
            _dirty = true;
        }

        /// <summary>Global brightness (0..1).</summary>
        public void SetBrightness(float b)
        {
            Brightness = Mathf.Clamp01(b);
            _dirty = true;
        }

        /// <summary>Headlights 0 (off) … 1 (full).</summary>
        public void SetHeadlights(float level)
        {
            HeadlightLevel = Mathf.Clamp01(level);
            if (headlights == null) return;
            foreach (var h in headlights)
            {
                if (h == null) continue;
                h.enabled = HeadlightLevel > 0f && Health != DeviceHealth.Failed;
                h.intensity = Hw.lights.headlightIntensity * HeadlightLevel;
                h.range = Hw.lights.headlightRange;
                h.spotAngle = Hw.lights.headlightAngle;
            }
        }

        /// <summary>Linear HDR colour a pixel quad shows for an sRGB LED value (gamma, brightness, emission).</summary>
        public static Color Emitted(Color srgb, float brightness, HardwareConfigD3.LightSection l)
        {
            float k = brightness * l.ledEmission;
            return new Color(Mathf.Pow(srgb.r, l.gamma) * k, Mathf.Pow(srgb.g, l.gamma) * k, Mathf.Pow(srgb.b, l.gamma) * k, 1f);
        }

        void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            var l = Hw.lights;
            float b = Health == DeviceHealth.Failed ? 0f : Brightness;
            Color sum = Color.black;
            for (int i = 0; i < Count; i++)
            {
                sum += _colours[i];
                if (pixels == null || i >= pixels.Length || pixels[i] == null) continue;
                pixels[i].GetPropertyBlock(_mpb);
                // The quad's material is unlit and in linear space: HDR values above 1 drive the bloom.
                _mpb.SetColor(BaseColorId, Emitted(_colours[i], b, l));
                pixels[i].SetPropertyBlock(_mpb);
            }
            if (glow == null || Count == 0) return;
            var mean = sum / Count;
            float level = Mathf.Max(mean.r, Mathf.Max(mean.g, mean.b)) * b;
            glow.enabled = level > 0.01f;
            glow.color = level > 0f ? mean / Mathf.Max(1e-3f, Mathf.Max(mean.r, Mathf.Max(mean.g, mean.b))) : Color.black;
            glow.intensity = l.glowIntensity * level;
            glow.range = l.glowRange;
        }
    }
}
