// The D3 face: a 128x64 monochrome OLED. Samples the R channel of the face render texture (point
// filtered) and shows lit pixels in the panel's colour, with a faint pixel grid and the dark gaps an
// OLED has between pixels. Unlit and emissive: an OLED makes its own light.
Shader "DeskBuddy/OledFace"
{
    Properties
    {
        _BaseMap ("Face (R channel)", 2D) = "black" {}
        [HDR] _Tint ("Pixel colour", Color) = (0.75, 0.95, 1, 1)
        _Emission ("Emission", Float) = 2.2
        _Brightness ("Brightness 0-1", Range(0,1)) = 1
        _GridDim ("Pixel gap darkness", Range(0,1)) = 0.35
        _OffLevel ("Unlit pixel level", Range(0,0.1)) = 0.012
        _Resolution ("Pixels (x,y)", Vector) = (128, 64, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_point_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Tint;
                float _Emission;
                float _Brightness;
                float _GridDim;
                float _OffLevel;
                float4 _Resolution;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float lit = SAMPLE_TEXTURE2D(_BaseMap, sampler_point_clamp, i.uv).r;
                // Pixel gaps: distance from the centre of the current pixel cell.
                float2 cell = frac(i.uv * _Resolution.xy) - 0.5;
                float gap = smoothstep(0.38, 0.5, max(abs(cell.x), abs(cell.y)));
                float level = max(lit * _Brightness, _OffLevel) * (1.0 - gap * _GridDim);
                return half4(_Tint.rgb * level * _Emission, 1);
            }
            ENDHLSL
        }
    }
}
