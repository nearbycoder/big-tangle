// Soft light: sparks, flashes, halos, rings. Added to the picture.
Shader "Big Tangle/Glow"
{
    Properties { _Power ("Strength", Float) = 1 _Core ("Hot middle", Float) = 1 [Enum(LEqual, 4, Always, 8)] _Test ("Depth test", Float) = 4 _Ring ("Ring", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Blend One One ZWrite Off Cull Off ZTest [_Test]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Power, _Core, _Test, _Ring; CBUFFER_END
            struct In { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct Mid { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            Mid Vert(In v) { Mid o; o.pos = TransformObjectToHClip(v.pos.xyz); o.col = v.col; o.uv = v.uv; return o; }
            half4 Frag(Mid i) : SV_Target
            {
                float d = length(i.uv - 0.5) * 2, soft = saturate(1 - d); soft = soft * soft; float ring = saturate(1 - abs(d - 0.8) * 7); float k = lerp(soft + pow(soft, 5) * _Core, ring * ring, _Ring); float3 c = i.col.rgb * i.col.rgb;
                return half4(c * (k * _Power * i.col.a), 1);
            }
            ENDHLSL
        }
    }
}
