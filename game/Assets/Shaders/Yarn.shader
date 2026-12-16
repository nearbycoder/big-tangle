// The solid ball: every layer is drawn as wound strands, worked out from the position alone, so any cut shows the inside.
Shader "Big Tangle/Yarn"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Yarn.hlsl"
            struct In { float3 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 p : TEXCOORD1; float3 n : TEXCOORD2; float4 col : COLOR; };
            Mid Vert(In v)
            {
                Mid o; float t = saturate(_BT_Tension - 0.55); float3 q = v.pos + v.n * (sin(dot(v.pos, float3(3.1, 4.7, 3.9)) + _Time.y * 46) * 0.022 * t * t);
                o.world = TransformObjectToWorld(q); o.pos = TransformWorldToHClip(o.world); o.p = v.pos; o.n = v.n; o.col = float4(v.col.rgb, v.uv.x); return o;
            }
            half4 Frag(Mid i) : SV_Target { float px = length(fwidth(i.p)) * 0.7; Look l = YarnLook(i.p, normalize(i.n), i.col.rgb, i.col.a, px); float lit = Wounded(i.world); l.ao *= lit; l.albedo *= lerp(0.3, 1, lit); return half4(Hazed(Lit(l, i.world), i.world), 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShVert
            #pragma fragment ShFrag
            #include "Shadow.hlsl"
            ENDHLSL
        }
    }
}
