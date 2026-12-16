// The chalk lines around straps, see Outline.cs. The passes: 0 the hanging halves of a loose strap as a flat mask (red: the one that matters now, green: others, blue: grain that sticks to the twine).
// 3 the same for the part of a strap that lies on the ball, as one smooth sheet up to its border. 4 what flies before the line and hides it, in the alpha channel. 5 takes away what lies under the straps above: no line around twine that nobody can see.
// 1 blurs the mask. 2 the line: it runs where the blur is at half its height, so it is smooth, keeps its width and closes small gaps.
Shader "Big Tangle/Chalk"
{
    Properties { _Number ("Number of the strap", Float) = 0 _Line ("Chalk line", Vector) = (0, 0, 0.5, 0) _Shove ("Shove", Vector) = (0, 0, 0, 0) _Form ("Rise, swell, wave, chosen", Vector) = (0, 0, 0, 0) _What ("Which line", Vector) = (1, 0, 0, 0) _Loud ("The loud line: how much, gold; the others: how much; the loud one jumps", Vector) = (0, 0, 0, 0) }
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
        /// Where a point of a mask is tested against the picture. A player who stands before a strap sees its line over everything that flies between: nothing as small as a crumb may break it. From farther away things do stand before it.
        float4 Before(float3 w, float3 to, float free) { float d = max(length(to), 0.01); float4 o = TransformWorldToHClip(w), near = TransformWorldToHClip(w + to / d * lerp(0.05, lerp(max(d - 0.25, 0), min(0.3, d * 0.3), smoothstep(2.4, 3.4, d)), free)); o.z = near.z / near.w * o.w; return o; }
        ENDHLSL
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual BlendOp Max Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Strand.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _Loud; CBUFFER_END
            struct Mid { float4 pos : SV_POSITION; float4 p : TEXCOORD0; };
            Mid Vert(In v)
            {
                Mid o; float3 c = Middle(v, _Number, _Form, _Shove, _Line.z, _BT_Tension); if (v.up.w < 0.41) c += v.along.xyz * (sign(v.way.x - _Line.x) * 0.10); // past the frayed ends, so that the line does not follow every one of them
                float3 w = TransformObjectToWorld(c) + Corner(v) * (v.along.w * 1.25), to = _WorldSpaceCameraPos - w; o.p = float4(c, v.way.y); o.pos = Before(w, to, smoothstep(0.3, 0.75, v.way.y)); return o; // thicker than they are: no cracks between them
            }
            half4 Frag(Mid i) : SV_Target { clip(i.p.w - 0.002); return half4(_What.xy, Noise3(i.p.xyz * 22) * 0.6 + Noise3(i.p.xyz * 55) * 0.4, 0); } // what still lies on the ball is in the sheet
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
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _Loud; CBUFFER_END
            float Band(float f, float from, float to) { float w = max(fwidth(f) * 0.8, 0.004); return smoothstep(from - w, from + w, f) * (1 - smoothstep(to - w, to + w, f)); }
            float2 At(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Soft, sampler_LinearClamp, uv, 0).rg; }
            float4 Ring(float2 uv, float far) // the least and the most of eight places around it
            {
                float2 d = _Soft_TexelSize.xy * far, side = d * 0.7071;
                float4 a = float4(At(uv + d * float2(1, 0)), At(uv - d * float2(1, 0))), b = float4(At(uv + d * float2(0, 1)), At(uv - d * float2(0, 1))), c = float4(At(uv + side), At(uv - side)), e = float4(At(uv + side * float2(1, -1)), At(uv - side * float2(1, -1)));
                float4 least = min(min(a, b), min(c, e)), most = max(max(a, b), max(c, e)); return float4(min(least.xy, least.zw), max(most.xy, most.zw));
            }
            half4 Frag(Flat i) : SV_Target
            {
                float2 uv = i.pos.xy * _Picture_TexelSize.xy; float4 f = SAMPLE_TEXTURE2D_LOD(_Soft, sampler_LinearClamp, uv, 0); clip(max(f.r, f.g) - 0.01); float grain = f.b / max(max(f.r, f.g), 0.02) - 0.5;
                float4 wide1 = Ring(uv, 20), wide2 = Ring(uv, 11); f.rg = lerp(f.rg, 1, smoothstep(0.5, 0.8, max(wide1.xy, wide2.xy))) * smoothstep(0.15, 0.45, min(wide1.zw, wide2.zw)); // no line around a small hole, or around a scrap
                float2 d = _Soft_TexelSize.xy * 1.5, slope = sqrt(pow(At(uv + float2(d.x, 0)) - At(uv - float2(d.x, 0)), 2) + pow(At(uv + float2(0, d.y)) - At(uv - float2(0, d.y)), 2)) / 3; f.rg = saturate(0.5 + (f.rg - 0.5) * clamp(0.155 / max(slope, 0.01), 1, 4)); // as wide where two edges run into each other as along one: no blots
                float rub = 1 + grain * 0.5, seen = 1 - smoothstep(0.25, 0.6, f.a);
                float wide = 0.30 * lerp(0.75, 1, _Loud.x) + 0.15 * _Loud.w, loud = Band(f.r, 0.5 - wide * rub, 0.5 + wide * rub) * step(0.001, _Loud.x), rim = Band(f.r, 0.05, 0.93) * step(0.001, _Loud.x), thin = Band(f.g, 0.42, 0.60) * (1 - smoothstep(0.05, 0.2, f.r)) * _Loud.z;
                float3 gold = float3(1, 0.50, 0.035), c = lerp(float3(1, 0.93, 0.78), gold, _Loud.y) * (1.18 + grain * 0.25 + 0.5 * _Loud.w); // the same at noon and at night: it is a sign, not a thing
                c = lerp(float3(0.028, 0.012, 0.024), c, loud); float a = max(loud, rim * 0.72) * _Loud.x; c = lerp(gold * 0.62, c, step(thin * 0.5, a)); return half4(c, max(a, thin * 0.5) * seen);
            }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual BlendOp Max Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _Loud; CBUFFER_END
            struct Mid { float4 pos : SV_POSITION; float3 p : TEXCOORD0; float2 room : TEXCOORD1; };
            Mid Vert(float3 p : POSITION, float3 info : TEXCOORD0, float3 off : TEXCOORD1)
            {
                Mid o; o.p = p; float3 w = TransformObjectToWorld(p + normalize(p) * (_Form.x * (1 - smoothstep(0.45, 0.95, abs(info.y))))), to = _WorldSpaceCameraPos - w; w += normalize(p) * (0.115 * length(off) * saturate(dot(off, to) / max(length(off) * length(to), 0.0001) * -3.5)); to = _WorldSpaceCameraPos - w; // the edge that is turned away from the eye ends at the crest of the last strand, the other one at its side
                o.pos = Before(w, to, 1); o.room = float2(info.x, min(dot(normalize(p), to) / max(length(to), 0.01), w.y)); return o;
            }
            half4 Frag(Mid i) : SV_Target { float w = max(fwidth(i.room.x), 1e-5); clip(min(i.room.x + w * 0.5, i.room.y - 0.03)); return half4(_What.xy * saturate(i.room.x / w + 0.5), Noise3(i.p * 22) * 0.6 + Noise3(i.p * 55) * 0.4, 0); }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual BlendOp Max Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Strand.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Number; float4 _Line, _Shove, _Form, _What, _Loud; CBUFFER_END
            struct Mid { float4 pos : SV_POSITION; float free : TEXCOORD0; };
            Mid Vert(In v) { Mid o; float3 w = TransformObjectToWorld(v.pos + Corner(v) * (v.along.w * 1.4)), to = _WorldSpaceCameraPos - w; o.free = v.way.y; o.pos = TransformWorldToHClip(w); float4 near = TransformWorldToHClip(w + to * 0.05); o.pos.z = near.z / near.w * o.pos.w; return o; }
            half4 Frag(Mid i) : SV_Target { clip(i.free - 0.002); return half4(0, 0, 0, 1); }
            ENDHLSL
        }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual ColorMask RGB Blend Zero OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Mid { float4 pos : SV_POSITION; float roof : TEXCOORD0; };
            Mid Vert(float3 p : POSITION, float4 info : TEXCOORD0) { Mid o; o.pos = TransformWorldToHClip(TransformObjectToWorld(p + normalize(p) * (info.w + 0.07))); o.roof = info.z; return o; }
            half4 Frag(Mid i) : SV_Target { float a = saturate(i.roof / max(fwidth(i.roof), 1e-5) + 0.5); clip(a - 0.01); return half4(0, 0, 0, a); }
            ENDHLSL
        }
    }
}
