// The glass of the arcade cabinet: the picture of the game with scanlines, dark rims and its own light.
Shader "Big Tangle/Arcade Screen"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} _Power ("Brightness", Float) = 1.2 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; float _Power; CBUFFER_END
            struct In { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Mid { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Mid Vert(In v) { Mid o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; return o; }
            half4 Frag(Mid i) : SV_Target
            {
                float2 c = i.uv * 2 - 1; float2 uv = i.uv + c * dot(c, c) * 0.018; float3 p = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb; float2 rim = smoothstep(1.02, 0.90, abs(uv * 2 - 1));
                float fine = saturate(1 - fwidth(uv.y) * 144 * 1.2); p *= 1 - 0.28 * fine * step(0.62, frac(uv.y * 144)); p *= 1 - 0.35 * dot(c, c) * 0.5; float gloss = saturate(1 - abs(c.x * 0.8 + c.y * 0.5 + 0.35) * 2.2);
                return half4(p * (rim.x * rim.y * _Power) + gloss * gloss * 0.012, 1);
            }
            ENDHLSL
        }
        Pass { Tags { "LightMode" = "DepthOnly" } ColorMask 0 Cull Off HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL }
    }
}
