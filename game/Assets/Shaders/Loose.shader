// The same as Prop, drawn hundreds at a time with a colour each.
Shader "Big Tangle/Loose"
{
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) }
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Prop.hlsl"
            UNITY_INSTANCING_BUFFER_START(Each) UNITY_DEFINE_INSTANCED_PROP(float4, _Tint) UNITY_INSTANCING_BUFFER_END(Each)
            float4 _BT_TwineA[6], _BT_TwineB[6]; // see Twines in Lay.cs
            struct Mid2 { Mid m; float4 tint : TEXCOORD4; };
            Mid2 Vert(In v) { Mid2 o; UNITY_SETUP_INSTANCE_ID(v); o.m = Place(v); o.tint = UNITY_ACCESS_INSTANCED_PROP(Each, _Tint); o.tint.rgb = ToLinear(o.tint.rgb);
                if (o.tint.a < -0.5) // what a strap has become: two strands of its common colour and one of the odd one. The model has three sorts, the palest is the odd one
                {
                    int kind = clamp((int)(0.5 - o.tint.a) - 1, 0, 5); float odd = smoothstep(0.54, 0.58, v.col.b / max(v.col.r, 0.01)), shade = v.col.r / lerp(0.80, 0.90, odd);
                    o.tint.rgb = lerp(_BT_TwineA[kind].rgb, _BT_TwineB[kind].rgb, odd) * clamp(shade, 0.55, 1.05); o.m.col.rgb = 1;
                }
                return o; }
            half4 Frag(Mid2 i) : SV_Target { Look l = Dress(i.m, i.tint); l.emit += l.albedo * 0.06; return half4(Hazed(Lit(l, i.m.world), i.m.world), 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShVert
            #pragma fragment ShFrag
            #pragma multi_compile_instancing
            #include "Shadow.hlsl"
            ENDHLSL
        }
    }
}
