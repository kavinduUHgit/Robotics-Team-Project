// Rubber track belt without UVs: the tread pattern is computed from the object-space position as an
// arc length around the belt loop (bottom run, front sprocket, top run, rear sprocket), shifted by
// _TreadTravel (metres of belt moved, set per renderer by TrackVisuals). Lambert + ambient lighting.
Shader "DeskBuddy/TrackTread"
{
    Properties
    {
        _BaseColor ("Rubber", Color) = (0.063, 0.063, 0.071, 1)
        _GrooveColor ("Groove", Color) = (0.02, 0.02, 0.024, 1)
        _Pitch ("Tread pitch (m)", Float) = 0.006
        _Groove ("Groove fraction", Range(0,1)) = 0.35
        _AxleY ("Axle height (m)", Float) = 0.016
        _AxleHalf ("Axle half spacing (m)", Float) = 0.036
        _Radius ("Belt radius (m)", Float) = 0.016
        _TreadTravel ("Belt travel (m)", Float) = 0
        _Smoothness ("Sheen", Range(0,1)) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _GrooveColor;
                float _Pitch;
                float _Groove;
                float _AxleY;
                float _AxleHalf;
                float _Radius;
                float _TreadTravel;
                float _Smoothness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = i.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            // Arc length along the belt loop for a point on it (object space, robot frame).
            float BeltS(float3 p)
            {
                float a = _AxleHalf, r = _Radius, y = p.y - _AxleY, z = p.z;
                if (z > a) return 2.0 * a + r * (atan2(y, z - a) + HALF_PI);
                if (z < -a) return 4.0 * a + PI * r + r * (HALF_PI - atan2(y, -(z + a)));
                return y < 0 ? z + a : 2.0 * a + PI * r + (a - z);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float s = BeltS(i.positionOS) + _TreadTravel;
                float groove = step(frac(s / _Pitch), _Groove);
                float3 albedo = lerp(_BaseColor.rgb, _GrooveColor.rgb, groove);
                float3 n = normalize(i.normalWS);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(n, l.direction));
                float3 col = albedo * (l.color * ndl * l.shadowAttenuation + SampleSH(n));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float spec = pow(saturate(dot(n, normalize(l.direction + v))), 16) * _Smoothness * (1 - groove);
                return half4(col + spec * l.color * l.shadowAttenuation, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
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
                float4 _BaseColor;
                float4 _GrooveColor;
                float _Pitch;
                float _Groove;
                float _AxleY;
                float _AxleHalf;
                float _Radius;
                float _TreadTravel;
                float _Smoothness;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            float4 vert (A i) : SV_POSITION { return UnityMetaVertexPosition(i.p.xyz, i.uv1, i.uv2); }
            half4 frag () : SV_Target
            {
                MetaInput m = (MetaInput)0;
                m.Albedo = _BaseColor.rgb;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
