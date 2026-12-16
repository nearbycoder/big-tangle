// Particles with a body: puffs, bits of string, confetti. Solid and lit, they shrink instead of fading.
// Bits of a strap carry a number instead of a colour (_Twine): red = the kind of twine / 16, blue = how much of the odd ply, green = shade, alpha of the mesh = which ply.
Shader "Big Tangle/Fluff"
{
    Properties { _Twine ("Bits of a strap", Float) = 0 }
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
            CBUFFER_START(UnityPerMaterial) float _Twine; CBUFFER_END
            float4 _BT_TwineA[6], _BT_TwineB[6]; // see Twines in Lay.cs
            struct In { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; };
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float3 col : TEXCOORD2; };
            Mid Vert(In v)
            {
                Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n);
                int kind = clamp((int)(v.col.r * 16 + 0.5), 0, 5); float shade = v.col.g * v.col.g * 1.5; // the same ply is bright outside and dark in the groove
                o.col = _Twine > 0.5 ? lerp(_BT_TwineA[kind].rgb, _BT_TwineB[kind].rgb, v.col.a * v.col.b) * shade : ToLinear(v.col.rgb);
                return o;
            }
            half4 Frag(Mid i, bool front : SV_IsFrontFace) : SV_Target { Look l = Plain(i.col, normalize(i.n) * (front ? 1 : -1)); l.wrap = 0.6; l.gloss = 0; l.fuzz = 0.7; l.emit = l.albedo * 0.10; return half4(Hazed(Lit(l, i.world), i.world), 1); }
            ENDHLSL
        }
    }
}
