using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeskBuddy.World
{
    /// <summary>
    /// Picture quality, switched with <c>Shift+F7</c>: "Cinematic" (ray-traced bounce light, reflections, temporal upscaling)
    /// or "Fast" (the plain renderer) for long scenario runs and slow machines. Only the view cameras change; the robot's
    /// camera always renders at full scale with the plain renderer, so what the robot sees doesn't depend on this.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        /// <summary>Renderer index in the URP asset with traced light and reflections (0 = the plain default).</summary>
        public const int CinematicRenderer = 1;

        [Tooltip("Cameras that use the chosen quality.")] public Camera[] views = new Camera[0];
        [Tooltip("Start in Cinematic quality.")] public bool cinematic = true;
        [Tooltip("Share of the screen resolution that is rendered in Cinematic quality; temporal upscaling fills in the rest.")]
        [Range(0.5f, 1f)] public float renderScale = 0.6f;

        /// <summary>Ray-traced light and reflections are on.</summary>
        public bool Cinematic { get; private set; }

        UniversalRenderPipelineAsset _urp;
        float _scale0;
        bool _wanted;
        UpscalingFilterSelection _filter0;

        void OnEnable()
        {
            _urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_urp == null) return;
            _scale0 = _urp.renderScale;
            _filter0 = _urp.upscalingFilter;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            Apply(cinematic);
        }

        void OnDisable()
        {
            if (_urp == null) return;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            _urp.renderScale = _scale0;   // the asset is shared: leave it as found
            _urp.upscalingFilter = _filter0;
        }

        // The render scale belongs to the pipeline, not to a camera, so set it for each camera just before it renders.
        void BeforeCamera(ScriptableRenderContext context, Camera cam)
        {
            bool scaled = Cinematic && cam.targetTexture == null && System.Array.IndexOf(views, cam) >= 0;
            _urp.renderScale = scaled ? renderScale : _scale0;
            _urp.upscalingFilter = scaled ? UpscalingFilterSelection.STP : _filter0;
        }

        void Update()
        {
            // Sped-up scenario runs need the frame rate more than the picture.
            bool want = _wanted && Time.timeScale <= 1.01f;
            if (want != Cinematic) Use(want);
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive || !kb.shiftKey.isPressed || !kb.f7Key.wasPressedThisFrame) return;
            Apply(!_wanted);
            Toasts.Show(_wanted ? "Graphics: Cinematic (ray-traced light)" : "Graphics: Fast");
        }

        /// <summary>Choose the quality (sped-up runs still use Fast until time is back to normal).</summary>
        public void Apply(bool on)
        {
            _wanted = on && _urp != null && _urp.rendererDataList.Length > CinematicRenderer;
            Use(_wanted && Time.timeScale <= 1.01f);
        }

        void Use(bool on)
        {
            Cinematic = on;
            foreach (var cam in views)
            {
                if (cam == null) continue;
                var data = cam.GetUniversalAdditionalCameraData();
                data.SetRenderer(Cinematic ? CinematicRenderer : 0);
                data.antialiasing = Cinematic ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
        }
    }
}
