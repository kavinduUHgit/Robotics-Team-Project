using System.Linq;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Rendering half of the realistic environment: a second, "cinematic" renderer with ray-traced global illumination (URP
    /// Surface Cache GI, traced in compute so it needs no ray-tracing hardware) and screen-space reflections. Only the D3
    /// view cameras use it. The original renderer stays the default and is not changed: the robot's camera (whose pictures
    /// feed the object detector), the training captures and the D2 scene look and cost the same as before.
    /// Both features are opt-in previews in URP 17.6, compiled by the defines SURFACE_CACHE and URP_SCREEN_SPACE_REFLECTION.
    /// </summary>
    public static class RealismRendering
    {
        const string Dir = "Assets/DeskBuddy/Settings";
        const string UrpPath = Dir + "/DeskBuddy_URP.asset";
        const string MainPath = Dir + "/DeskBuddy_Renderer.asset";
        const string CinematicPath = Dir + "/DeskBuddy_Renderer_Cinematic.asset";
        const string ProfilePath = Dir + "/DeskBuddy_VolumeProfile.asset";

        /// <summary>Install the cinematic renderer and the post-processing settings.</summary>
        public static void Apply()
        {
            var main = EnsureCinematicRenderer();
#if SURFACE_CACHE
            EnsureFeature<SurfaceCacheGIRendererFeature>(main, "SurfaceCacheGI");
#else
            Debug.LogWarning("[Realism] SURFACE_CACHE is not defined: no ray-traced GI (Player Settings > Scripting Defines).");
#endif
#if URP_SCREEN_SPACE_REFLECTION
            EnsureFeature<ScreenSpaceReflectionRendererFeature>(main, "ScreenSpaceReflection");
#else
            Debug.LogWarning("[Realism] URP_SCREEN_SPACE_REFLECTION is not defined: no screen-space reflections.");
#endif
            EditorUtility.SetDirty(main);
            ApplyVolume();
            AssignRobotCamera();
            AssetDatabase.SaveAssets();
        }

        static UniversalRendererData EnsureCinematicRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(CinematicPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset(MainPath, CinematicPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(CinematicPath);
            }
            var urp = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath));
            var list = urp.FindProperty("m_RendererDataList");
            if (list.arraySize <= GraphicsQuality.CinematicRenderer) list.arraySize = GraphicsQuality.CinematicRenderer + 1;
            list.GetArrayElementAtIndex(GraphicsQuality.CinematicRenderer).objectReferenceValue = data;
            urp.ApplyModifiedPropertiesWithoutUndo();
            return data;
        }

        static T EnsureFeature<T>(ScriptableRendererData data, string name) where T : ScriptableRendererFeature
        {
            var have = data.rendererFeatures.OfType<T>().FirstOrDefault();
            if (have != null) return have;
            var f = ScriptableObject.CreateInstance<T>();
            f.name = name;
            f.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(f, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = f;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            return f;
        }

        static T Override<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet(out T c)) return c;
            c = p.Add<T>(false);
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        static void ApplyVolume()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            var tone = Override<ColorAdjustments>(p);
            tone.postExposure.Override(0.12f);
            tone.contrast.Override(4f);
            Override<WhiteBalance>(p).temperature.Override(2f);
#if SURFACE_CACHE
            var gi = Override<SurfaceCacheGIVolumeOverride>(p);
            gi.enabled.Override(true);
            gi.multiBounce.Override(true);
            gi.sampleCount.Override(2);
            gi.volumeSize.Override(128f);        // small volumes left the room's walls dark, with bright halos round objects
            gi.volumeResolution.Override(64);
            gi.volumeCascadeCount.Override(4);
            gi.spatialRadius.Override(0.6f);
            gi.temporalSmoothing.Override(0.95f);
            gi.cascadeMovement.Override(true);
            gi.lookupSampleCount.Override(8);
            gi.upsamplingSampleCount.Override(12);
            gi.upsamplingKernelSize.Override(6f);
            gi.spatialSampleCount.Override(6);
            gi.renderingLayerMask.Override((RenderingLayerMask)(uint)~RealismProps.GlowLayer);
#endif
#if URP_SCREEN_SPACE_REFLECTION
            var ssr = Override<ScreenSpaceReflectionVolumeSettings>(p);
            ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            ssr.minimumSmoothness.Override(0.35f);
            ssr.smoothnessFadeStart.Override(0.5f);
            ssr.maxRayLength.Override(2f);
            ssr.objectThickness.Override(0.03f);
#endif
            EditorUtility.SetDirty(p);
        }

        // The robot camera's pictures feed the detector: keep the volume's film look (exposure, contrast, bloom) off them.
        static void AssignRobotCamera()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam.name != "RobotCam") continue;
                cam.GetUniversalAdditionalCameraData().volumeLayerMask = 0;
                EditorUtility.SetDirty(cam);
            }
        }
    }
}
