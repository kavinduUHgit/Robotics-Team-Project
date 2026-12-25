// Addressable RGB lighting for the keyboard and mouse: an additive, unlit rainbow wave along u, multiplied by a mask
// (the key legends), with ripples where keys were just pressed. HDR, so bloom picks it up. World prop only.
Shader "DeskBuddy/RgbGlow"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Mask (white = lit)", 2D) = "white" {}
        _Intensity ("Intensity", Float) = 2
        _Waves ("Rainbows across u", Float) = 0.8
        _Speed ("Waves per second", Float) = 0.12
        _Aspect ("u : v size ratio (ripples stay round)", Float) = 3.6
        _Ripple ("Ripple strength", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
            float _Intensity, _Waves, _Speed, _Aspect, _Ripple;
            CBUFFER_END
            #define HITS 8
            float4 _RgbHits[HITS];   // xy = uv, z = start time
            float _RgbTime;
            float _RgbMaster;        // 1 = on; set by RgbLighting

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }

            float3 Hue(float h) { return saturate(abs(frac(h + float3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1); }

            float4 frag (V i) : SV_Target
            {
                float mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).r;
                float3 c = Hue(i.uv.x * _Waves + i.uv.y * 0.12 - _RgbTime * _Speed);
                float boost = 0;
                for (int k = 0; k < HITS; k++)
                {
                    float age = _RgbTime - _RgbHits[k].z;
                    float2 d = (i.uv - _RgbHits[k].xy) * float2(_Aspect, 1);
                    float ring = exp(-pow((length(d) - age * 1.4) / 0.09, 2));
                    boost += (age >= 0 && age < 0.7) ? ring * (1 - age / 0.7) : 0;
                }
                c = lerp(c, 1, saturate(boost * 0.35)) * (1 + boost * _Ripple);
                return float4(c * mask * _Intensity * _RgbMaster, 1);
            }
            ENDHLSL
        }
        // Colour seen by the light tracer (Surface Cache GI) and the lightmapper.
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Intensity, _Waves, _Speed, _Aspect, _Ripple;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            float4 vert (A i) : SV_POSITION { return UnityMetaVertexPosition(i.p.xyz, i.uv1, i.uv2); }
            half4 frag () : SV_Target
            {
                MetaInput m = (MetaInput)0;
                m.Albedo = 0;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
