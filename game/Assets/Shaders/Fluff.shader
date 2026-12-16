// Particles with a body: puffs, bits of string, confetti. Solid and lit, they shrink instead of fading.
Shader "Big Tangle/Fluff"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Town.hlsl"
            struct In { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; };
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float4 col : COLOR; };
            Mid Vert(In v) { Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.col = v.col; return o; }
            half4 Frag(Mid i, bool front : SV_IsFrontFace) : SV_Target { Look l = Plain(ToLinear(i.col.rgb), normalize(i.n) * (front ? 1 : -1)); l.wrap = 0.6; l.gloss = 0; l.fuzz = 0.7; l.emit = l.albedo * 0.10; return half4(Hazed(Lit(l, i.world), i.world), 1); }
            ENDHLSL
        }
    }
}
