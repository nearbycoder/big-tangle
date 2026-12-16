Shader "Big Tangle/Prop"
{
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) _Squeeze ("Depth squeeze (tools in hand)", Range(0, 0.95)) = 0 _Lift ("Glow", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Prop.hlsl"
        CBUFFER_START(UnityPerMaterial) float4 _Tint; float _Squeeze, _Lift; CBUFFER_END
        ENDHLSL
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
            Mid Vert(In v)
            {
                Mid o = Place(v);
                #if UNITY_REVERSED_Z
                o.pos.z = lerp(o.pos.z, o.pos.w, _Squeeze);
                #else
                o.pos.z = lerp(o.pos.z, -o.pos.w, _Squeeze);
                #endif
                return o;
            }
            half4 Frag(Mid i) : SV_Target { Look l = Dress(i, _Tint); l.emit += l.albedo * _Lift; return half4(Hazed(Lit(l, i.world), i.world), 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SVert
            #pragma fragment ShFrag
            #include "Shadow.hlsl"
            ShMid SVert(ShIn v) { return ShVert(v); }
            ENDHLSL
        }
    }
}
