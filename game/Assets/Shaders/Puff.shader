// Lint, dust and smoke: soft lumps that face the camera, lit like a little ball of wool, torn at the edges by noise.
Shader "Big Tangle/Puff"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #define BT_NOSHADOW
            #include "Town.hlsl"
            struct In { float4 pos : POSITION; float4 col : COLOR; float4 uv : TEXCOORD0; }; // uv.z = a random number per particle, uv.w = age 0..1
            struct Mid { float4 pos : SV_POSITION; float4 col : COLOR; float4 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            Mid Vert(In v) { Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.col = v.col; o.uv = v.uv; return o; }
            half4 Frag(Mid i) : SV_Target
            {
                float2 p = i.uv.xy * 2 - 1; float r = length(p), seed = i.uv.z * 91; float lump = Noise2(p * 1.7 + seed) * 0.6 + Noise2(p * 4.3 - seed * 1.7) * 0.4; float body = 1 - r - (lump - 0.2) * (0.5 + i.uv.w * 0.45);
                float a = smoothstep(0.02, 0.42, body) * i.col.a; clip(a - 0.004); float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, back = UNITY_MATRIX_V[2].xyz; p *= 0.85; float3 n = normalize(right * p.x + up * (p.y + 0.25) + back * sqrt(saturate(1 - dot(p, p))) + (lump - 0.5) * 0.5);
                float near = saturate((distance(i.world, _WorldSpaceCameraPos) - 0.35) * 1.6); Look l = Plain(ToLinear(i.col.rgb), n); l.wrap = 0.8; l.gloss = 0; l.fuzz = 0.25; l.emit = l.albedo * 0.06; return half4(Hazed(Lit(l, i.world), i.world), a * near);
            }
            ENDHLSL
        }
    }
}
