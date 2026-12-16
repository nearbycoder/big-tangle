// The chalk line around a strap, see Outline.cs. 1: what can be seen of the strap, as a flat mask (red: how much it is to be cut or walked to, green: to be pulled, blue: it is there, alpha: grain that sticks to the twine).
// 2: blurs it. 4: closes the wound of a strap that is only half through, so that the line runs around the strap and not around the cut. 3: the line runs where the blur has a certain height, so it is smooth, keeps its width and closes small gaps.
Shader "Big Tangle/Chalk"
{
    Properties
    {
        _Number ("Number of the strap", Float) = 0 _Line ("Chalk line", Vector) = (0, 0, 0.5, 0) _Shove ("Shove", Vector) = (0, 0, 0, 0) _Form ("Rise, swell, wave, chosen", Vector) = (0, 0, 0, 0) _What ("Which line", Vector) = (1, 0, 0, 0)
        _At ("Middle of the strap, how far out", Vector) = (0, 1, 0, 9) _Along ("Along it, half its length", Vector) = (1, 0, 0, 2) _Across ("Across it, half its width", Vector) = (0, 0, 1, 0.5) _Cut ("Where it is cut, half as long as the wound", Vector) = (0, 0.3, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #pragma target 3.5
        #define BT_NOSHADOW
        #include "Town.hlsl"
        TEXTURE2D(_Picture); TEXTURE2D(_Soft); float4 _Step, _Picture_TexelSize, _Soft_TexelSize;
        struct Flat { float4 pos : SV_POSITION; };
        Flat Whole(uint i : SV_VertexID) { Flat o; o.pos = float4(i == 1 ? 3 : -1, i == 2 ? 3 : -1, UNITY_NEAR_CLIP_VALUE, 1); return o; }
        ENDHLSL
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual BlendOp Max Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Strand.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _At, _Along, _Across, _Cut; CBUFFER_END
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 p : TEXCOORD1; };
            Mid Vert(In v)
            {
                Mid o; float3 c = Middle(v, _Number, _Form, _Shove, _Line.z, _BT_Tension), out1 = Corner(v); float ply = step(0.002, v.code.z);
                o.world = TransformObjectToWorld(c) + out1 * (v.along.w * (1 + _Form.y) * lerp(1.06, v.code.w > 0.99 ? 0.05 : 1.2, ply)); o.p = c; o.pos = TransformWorldToHClip(o.world);
                float3 to = _WorldSpaceCameraPos - o.world; float d = length(to); float4 near = TransformWorldToHClip(o.world + to / max(d, 0.01) * min(0.012 + d * 0.004, d * 0.3)); o.pos.z = near.z / near.w * o.pos.w; return o; // a little nearer than the strap itself
            }
            half4 Frag(Mid i) : SV_Target { float near = smoothstep(0.15, 0.45, distance(i.world, _WorldSpaceCameraPos)); return half4(_What.xy * near, 1, Noise3(i.p * 22) * 0.6 + Noise3(i.p * 55) * 0.4); }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Whole
            #pragma fragment Frag
            half4 Get(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Picture, sampler_LinearClamp, uv, 0); }
            half4 Frag(Flat i) : SV_Target
            {
                float2 uv = i.pos.xy * _Step.zw, d = _Step.xy;
                return Get(uv) * 0.1610 + (Get(uv + d * 1.440) + Get(uv - d * 1.440)) * 0.2655 + (Get(uv + d * 3.363) + Get(uv - d * 3.363)) * 0.1232 + (Get(uv + d * 5.293) + Get(uv - d * 5.293)) * 0.0308;
            }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Whole
            #pragma fragment Frag
            float Over(float f, float at) { float w = max(fwidth(f) * 0.7, 0.002); return smoothstep(at - w, at + w, f); }
            float At(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Soft, sampler_LinearClamp, uv, 0).b; }
            float Wide(float2 uv, float far) // how much of a ring around here is strap
            {
                float2 r = _Soft_TexelSize.xy * far, q = r * 0.7071;
                return (At(uv + r * float2(1, 0)) + At(uv - r * float2(1, 0)) + At(uv + r * float2(0, 1)) + At(uv - r * float2(0, 1)) + At(uv + q) + At(uv - q) + At(uv + q * float2(1, -1)) + At(uv - q * float2(1, -1))) / 8;
            }
            half4 Frag(Flat i) : SV_Target
            {
                float2 uv = i.pos.xy * _Picture_TexelSize.xy; float4 f = SAMPLE_TEXTURE2D_LOD(_Soft, sampler_LinearClamp, uv, 0); clip(f.b - 0.008);
                float in1 = SAMPLE_TEXTURE2D_LOD(_Picture, sampler_LinearClamp, uv, 0).b, show = saturate(max(f.r, f.g) / f.b), grain = saturate(f.a / f.b) - 0.5;
                float edge = lerp(0.30, 0.055, show) * (1 + grain * 1.2), body = Over(f.b, edge), rim = Over(f.b, edge * 0.36), out1 = (1 - in1) * (1 - smoothstep(0.46, 0.56, f.b)); // the last: no lines in the cracks between two strands
                // and none around crumbs and holes: there the wider neighbourhood is nearly empty or nearly full
                float wide = (Wide(uv, 13) * 8 + f.b) / 9, all = Wide(uv, 26); out1 *= smoothstep(0.07, 0.17, wide) * smoothstep(0.66, 0.54, wide) * smoothstep(0.74, 0.64, all);
                float3 day = _BT_SunColor.rgb * 0.10 + _BT_AmbSky.rgb * 0.55 + _BT_AmbSide.rgb * 0.35; float bright = clamp(dot(day, float3(0.3, 0.5, 0.2)), 0.62, 1.0) * (1 + grain * 0.3);
                float3 c = lerp(float3(1, 0.93, 0.78), float3(1, 0.43, 0.02), step(f.r, f.g)) * bright * 1.55; c = lerp(float3(0.028, 0.012, 0.024), c, body);
                return half4(c, out1 * show * lerp(rim * 0.78, 1, body));
            }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual BlendOp Max Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _At, _Along, _Across, _Cut; CBUFFER_END
            Flat Vert(float3 p : POSITION) // x across the strap, y along the wound, both -1..1
            {
                Flat o; float m = _Cut.x * _Along.w + p.y * _Cut.y * lerp(1, 0.8, abs(p.x)), v = m / _Along.w, a = m / 9, b = p.x * 0.97 * _Across.w * (1 - 0.55 * v * v * v * v) / 9;
                float3 d = (_At.xyz * cos(a) + _Along.xyz * sin(a)) * cos(b) + _Across.xyz * sin(b); float3 w = TransformObjectToWorld(d * (_At.w + 0.06 * (1 - p.x * p.x) - 0.05 * p.x * p.x * p.x * p.x - 0.03 + _Form.x)), to = _WorldSpaceCameraPos - w; o.pos = TransformWorldToHClip(w);
                float4 near = TransformWorldToHClip(w + to * min(0.02, 0.04 / max(length(to), 0.01))); o.pos.z = near.z / near.w * o.pos.w; return o; // over the loose ends that stand out of the wound
            }
            half4 Frag(Flat i) : SV_Target { return half4(_What.xy, 1, 0.5); }
            ENDHLSL
        }
    }
}
