// The same look as Prop for things the wind plays with: grass, wires, bunting. TEXCOORD2 = how far it swings (metres), and the radius of a wire that must never get thinner than a pixel.
Shader "Big Tangle/Wind"
{
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Prop.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _Tint; CBUFFER_END
        float4 _BT_Gust; // xz = towards where, w = strength
        struct Loose { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 fx : TEXCOORD1; float2 bend : TEXCOORD2; };
        float3 Blown(float3 w, float much)
        {
            float t = _Time.y, gust = 0.45 + 0.55 * sin(dot(w.xz, float2(0.13, 0.09)) - t * 0.9) * sin(t * 0.31 + w.x * 0.02); float a = sin(t * 2.3 + dot(w.xz, float2(0.7, 1.1))) * 0.5 + sin(t * 4.7 + dot(w.xz, float2(1.9, 0.6))) * 0.22;
            return w + (float3(_BT_Gust.x, 0, _BT_Gust.z) * (gust + a) + float3(0, a * 0.22, 0)) * (much * _BT_Gust.w);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            Mid Vert(Loose v)
            {
                Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.n = TransformObjectToWorldNormal(v.n); if (v.bend.y > 0) o.world += o.n * max(0, length(o.world - _WorldSpaceCameraPos) * 1.2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) - v.bend.y);
                o.world = Blown(o.world, v.bend.x); o.pos = TransformWorldToHClip(o.world); o.col = v.col; o.uv = v.uv; o.fx = v.fx; return o;
            }
            half4 Frag(Mid i) : SV_Target { Look l = Dress(i, _Tint); return half4(Hazed(Lit(l, i.world), i.world), 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SVert
            #pragma fragment SFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 SVert(Loose v) : SV_POSITION { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(Blown(TransformObjectToWorld(v.pos.xyz), v.bend.x), TransformObjectToWorldNormal(v.n), _LightDirection))); }
            half4 SFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
