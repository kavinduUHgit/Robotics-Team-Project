using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The SSD1309 128×64 monochrome OLED (spec 6.12). Owns a CPU frame buffer (one byte per pixel,
    /// 0 = off, 255 = full) that the face engine draws into; <see cref="Present"/> uploads it and blits it
    /// into <c>FaceRT</c> (R8, point filtered), which the <c>FaceDisplay</c> quad shows through the
    /// smoked glass. Until a face engine draws, it shows a test pattern.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class OledDisplay : MonoBehaviour, IFaultable
    {
        [Tooltip("D3 hardware numbers.")] public HardwareConfigD3 hardware;
        [Tooltip("FaceRT render texture (128×64 R8, point filter).")] public RenderTexture faceRT;
        [Tooltip("Renderer of the FaceDisplay quad (for brightness).")] public Renderer quad;
        [Tooltip("Show the test pattern until something else draws.")] public bool testPatternUntilDrawn = true;

        static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        static readonly int TintId = Shader.PropertyToID("_Tint");

        Texture2D _tex;
        byte[] _pixels;
        MaterialPropertyBlock _mpb;
        bool _drawnByEngine;

        /// <inheritdoc/>
        public string Id => "oled";

        /// <inheritdoc/>
        public DeviceHealth Health { get; set; } = DeviceHealth.Ok;

        /// <summary>Width in pixels.</summary>
        public int Width { get; private set; } = 128;

        /// <summary>Height in pixels.</summary>
        public int Height { get; private set; } = 64;

        /// <summary>Frame buffer, row 0 = top. Write then call <see cref="Present"/>.</summary>
        public byte[] Pixels => _pixels;

        /// <summary>Panel brightness 0..1 (auto-brightness, whisper mode).</summary>
        public float Brightness { get; private set; } = 1f;

        /// <summary>Frames presented since Play (T12 measures the first changed frame).</summary>
        public long FrameCount { get; private set; }

        /// <summary>Raised after a frame reached FaceRT.</summary>
        public event System.Action<long> FramePresented;

        void Awake()
        {
            if (hardware != null) { Width = hardware.display.mono.x; Height = hardware.display.mono.y; }
            _pixels = new byte[Width * Height];
            _tex = new Texture2D(Width, Height, TextureFormat.R8, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "OLED buffer" };
            _mpb = new MaterialPropertyBlock();
            if (testPatternUntilDrawn) { DrawTestPattern(); UploadAndBlit(); }
        }

        /// <inheritdoc/>
        public string[] FaultModes => new[] { "dead", "clear" };

        /// <inheritdoc/>
        public bool InjectFault(string mode)
        {
            if (mode == "dead") Health = DeviceHealth.Failed;
            else if (mode == "clear") Health = DeviceHealth.Ok;
            else return false;
            SetBrightness(Brightness);
            UploadAndBlit();
            return true;
        }

        void OnEnable() => DeviceRegistry.Register(this);
        void OnDisable() => DeviceRegistry.Unregister(this);

        void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }

        /// <summary>Clear the frame buffer to a level.</summary>
        public void Clear(byte level = 0) => System.Array.Fill(_pixels, level);

        /// <summary>Upload the frame buffer to FaceRT (call once per drawn frame).</summary>
        public void Present()
        {
            _drawnByEngine = true;
            UploadAndBlit();
        }

        /// <summary>Set the panel brightness (0..1) and colour.</summary>
        public void SetBrightness(float brightness, Color? tint = null)
        {
            Brightness = Mathf.Clamp01(brightness);
            if (quad == null) return;
            quad.GetPropertyBlock(_mpb);
            _mpb.SetFloat(BrightnessId, Health == DeviceHealth.Failed ? 0f : Brightness);
            if (tint.HasValue) _mpb.SetColor(TintId, tint.Value);
            quad.SetPropertyBlock(_mpb);
        }

        void UploadAndBlit()
        {
            if (Health == DeviceHealth.Failed) System.Array.Clear(_pixels, 0, _pixels.Length);
            // Texture rows go bottom-up; the buffer is top-down, so flip while uploading.
            var raw = _tex.GetPixelData<byte>(0);
            for (int y = 0; y < Height; y++)
                Unity.Collections.NativeArray<byte>.Copy(_pixels, y * Width, raw, (Height - 1 - y) * Width, Width);
            _tex.Apply(false, false);
            if (faceRT != null) Graphics.Blit(_tex, faceRT);
            FrameCount++;
            FramePresented?.Invoke(FrameCount);
        }

        /// <summary>A border, a pixel ruler, two rounded eyes and "D3": proves orientation and pixel mapping.</summary>
        public void DrawTestPattern()
        {
            Clear();
            for (int x = 0; x < Width; x++) { Set(x, 0, 255); Set(x, Height - 1, 255); }
            for (int y = 0; y < Height; y++) { Set(0, y, 255); Set(Width - 1, y, 255); }
            for (int x = 4; x < Width - 4; x += 4) Set(x, 2, (byte)(x % 16 == 0 ? 255 : 120));
            FillRoundRect(28, 18, 24, 28, 6, 255);
            FillRoundRect(76, 18, 24, 28, 6, 255);
            // "D3" in 3×5 blocks of 2 px, bottom-left = orientation marker.
            string[] d3 = { "110 111", "101 001", "101 011", "101 001", "110 111" };
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < d3[r].Length; c++)
                    if (d3[r][c] == '1') FillRect(4 + c * 2, 52 + r * 2, 2, 2, 255);
        }

        /// <summary>Set one pixel (ignored outside the panel).</summary>
        public void Set(int x, int y, byte v)
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height) _pixels[y * Width + x] = v;
        }

        /// <summary>Fill a rectangle.</summary>
        public void FillRect(int x0, int y0, int w, int h, byte v)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) Set(x, y, v);
        }

        /// <summary>Fill a rounded rectangle.</summary>
        public void FillRoundRect(int x0, int y0, int w, int h, int r, byte v)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Max(r - x, x - (w - 1 - r), 0), dy = Mathf.Max(r - y, y - (h - 1 - r), 0);
                    if (dx * dx + dy * dy <= r * r) Set(x0 + x, y0 + y, v);
                }
        }

        void LateUpdate()
        {
            // Keep re-presenting the test pattern if nobody draws (e.g. after a fault clears).
            if (!_drawnByEngine && testPatternUntilDrawn && Time.frameCount % 30 == 0) UploadAndBlit();
        }
    }
}
