// Sensor noise for the robot camera (spec 6.11): per-pixel luminance noise that grows in the dark, plus a
// slight vignette. Used by RobotCamera with Graphics.Blit.
Shader "Hidden/DeskBuddy/CameraNoise"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _Amount ("Noise amount", Float) = 0.025
        _Seed ("Frame seed", Float) = 0
        _Vignette ("Vignette", Float) = 0.15
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Amount, _Seed, _Vignette;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233)) + _Seed) * 43758.5453); }
            float4 frag (v2f i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                float luma = dot(c.rgb, float3(0.299, 0.587, 0.114));
                // Shot noise: stronger where the image is dark.
                float n = (hash(i.uv * 1024.0) - 0.5) * _Amount * (1.5 - luma);
                float2 d = i.uv - 0.5;
                float v = 1.0 - _Vignette * dot(d, d) * 2.0;
                return float4(saturate((c.rgb + n) * v), 1);
            }
            ENDCG
        }
    }
}
