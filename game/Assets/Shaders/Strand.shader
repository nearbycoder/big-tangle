// Twine close to the player: real round strands. The tube is only a box for the rope in it, which is worked out per pixel (Rope.hlsl), silhouette and all.
Shader "Big Tangle/Strand"
{
    Properties { _Kind ("Kind of twine", Float) = 0 _Number ("Number of the strap", Float) = 0 _Line ("Chalk line: metres, how much, 2 / length", Vector) = (0, 0, 0.5, 0) _Shove ("Shove: where, how much", Vector) = (0, 0, 0, 0) _Form ("Rise, swell, wave, chosen", Vector) = (0, 0, 0, 0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #pragma target 3.5
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Back AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_local_fragment _ _DEEP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Rope.hlsl"
            #include "Strand.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Kind, _Number; float4 _Line, _Shove, _Form; CBUFFER_END
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 mid : TEXCOORD1; float4 along : TEXCOORD2; float4 up : TEXCOORD3; float4 way : TEXCOORD4; nointerpolation float2 code : TEXCOORD5; };
            Mid Vert(In v)
            {
                Mid o; float3 c = Middle(v, _Number, _Form, _Shove, _Line.z, _BT_Tension); float r = v.along.w * (1 + _Form.y), ply = floor(v.code.z * 255 + 0.5);
                o.mid = TransformObjectToWorld(c); o.world = o.mid + Corner(v) * (r * (ply > 0.5 ? v.code.w > 0.99 ? 0.05 : 1.2 + v.code.w * 0.5 : 1.24)); o.pos = TransformWorldToHClip(o.world);
                o.along = float4(v.along.xyz, r); o.up = v.up; o.way = float4(v.way, v.code.w, 0); o.code = float2(floor(v.code.x * 255 + 0.5), ply); return o;
            }
            #if defined(_DEEP)
            half4 Frag(Mid i, out float depth : SV_Depth) : SV_Target   // strands that press into each other meet where their plies do, not where the tubes do
            #else
            half4 Frag(Mid i) : SV_Target
            #endif
            {
                float3 to = _WorldSpaceCameraPos - i.world; float m = length(to), r = max(i.along.w, 1e-4), k = i.code.x; float3 a = normalize(i.along.xyz), v = to / m, up = normalize(i.up.xyz - a * dot(a, i.up.xyz));
                float va = dot(v, a); float3 face = v - a * va; float vf = max(length(face), 0.05); face = normalize(face + up * 1e-4); float3 off = i.world - i.mid;
                float front = smoothstep(0.40, 0.20, vf); face = normalize(lerp(face, normalize(off - a * dot(off, a) + face * 1e-5), front)); float3 e1 = cross(a, face); // an end that points at the eye: there is no side to look at, so take the skin of the tube as it is
                float x = dot(off, e1) / r, slant = clamp(va / vf, -3, 3) * r * (1 - front), along = i.way.x - dot(off, face) / r * slant, px = max(length(fwidth(i.world)) * 0.6, 1e-5), turns = _BT_TwineA[(int)(_Kind + 0.5)].w, free = i.way.y;
                Look l; float open, high = 1, hole = 0; float3 hit = i.world;
                if (i.code.y < 0.5)
                {
                    Rope o = Twist(x, a, face, e1, up, along, slant, r, RopePhase(_Number, k), turns); open = o.open; float near = saturate(0.0016 / px);
                    // stray hairs beside the rope
                    float hair = Noise2(float2(o.along * 95 + x * 9 * (k + 1.5), x * 2 + k * 5)); float stray = (hair - 0.80 + open * 1.1) * 3 * near * step(0.02, near);
                    float edge = max(open, fwidth(open) + stray - 0.25);
                    l = Twine(o, _Kind, _Number, k, r, a, normalize(x * e1 + sqrt(saturate(1 - x * x)) * face), px);
                    hit = i.mid + (x * e1 + o.z * face) * r + a * (o.along - i.way.x); high = dot(x * e1 + o.z * face, up);
                    // no looking through between two strands that lie on the ball
                    float aside = dot(off, cross(up, a)), last = _BT_TwineC[(int)(_Kind + 0.5)].x - 1; hole = step(open, 0) * step(free, 0) * step(abs(x), 1) * (aside < 0 ? step(0.5, k) : step(k, last - 0.5));
                    if (hole > 0.5) { open = 1; high = -0.5; hit -= up * (r * 0.5); } else if (open < 0) { l.normal = normalize(face + e1 * x * 0.5); l.albedo = _BT_TwineA[(int)(_Kind + 0.5)].rgb * 1.1; l.ao = 1; open = stray > 0 ? stray : open; }
                    float w = clamp(m * 0.014, 0.013, 0.06); Chalk(l, o.along - _Line.x, w, _Line.y * step(free, 0), Noise2(float2(o.along * 160, o.psi * 14 + k * 3)), px);
                }
                else
                {
                    // a ply of a frayed end: ragged yarns of different lengths, and darker ones behind them
                    float t = i.way.z, wide = 1 + t * 0.45, d = clamp(x / wide, -1.2, 1.2), psi = asin(clamp(d, -1, 1)); float3 n = normalize(d * e1 + sqrt(saturate(1 - d * d)) * face), b = cross(a, up); float2 flat2 = float2(dot(off, up), dot(off, b)) / r;
                    float seed = k * 7 + i.code.y * 3.7, round1 = psi + atan2(dot(face, b), dot(face, up)), end = smoothstep(0.88, 0.97, abs(va)), bend = (Noise2(float2(round1 * 1.3 + seed, t * 2.2)) - 0.5) * 2.6 * t; // end: seen from the front, only the tips
                    float s1 = round1 * 2.5 + seed + bend, s2 = round1 * 3.4 + seed * 1.7 - bend * 0.8, one = Hash2(float2(floor(s1), seed)), two = Hash2(float2(floor(s2), seed + 5)), at1 = abs(frac(s1) - 0.5) * 2, at2 = abs(frac(s2) - 0.5) * 2;
                    float q1 = t / (0.62 + 0.50 * one), q2 = t / (0.50 + 0.45 * two), thin1 = sqrt(saturate(1 - q1 * q1 * q1)) * 1.02, thin2 = sqrt(saturate(1 - q2 * q2)), in1 = thin1 - at1, in2 = thin2 - at2; bool fore = in1 > 0;
                    float fine = Noise2(float2(round1 * 24 + seed, along * 30)), tips = Noise2(flat2 * 13 + seed) * 0.6 + Noise2(flat2 * 5 + seed) * 0.4, edge = saturate(fore ? at1 / max(thin1, 0.1) : at2 / max(thin2, 0.1)); float4 A = _BT_TwineA[(int)(_Kind + 0.5)], B = _BT_TwineB[(int)(_Kind + 0.5)];
                    float3 c = (i.code.y > 2.5 ? B.rgb : A.rgb) * lerp((fore ? 0.74 + 0.22 * one : 0.34 + 0.16 * two) * (0.78 + 0.44 * fine) * (1 - 0.45 * edge * edge), (0.52 + 0.50 * smoothstep(0.25, 0.75, tips)) * lerp(0.75, 1, saturate(length(flat2))), end); l = Plain(c, normalize(lerp(n + e1 * ((fore ? frac(s1) : frac(s2)) - 0.5) * 1.1, v * 0.8 + off / r * 0.7, end))); l.wrap = 0.4; l.fuzz = 0.6; l.gloss = 0.03; l.ao = lerp(0.6, 1, t);
                    open = lerp(min(1 - abs(d), t < 0.15 ? 1 : max(in1, in2)), 0.66 - length(flat2) + tips * 0.55, step(0.5, end));
                }
                float cover = saturate(open / max(fwidth(open), 1e-4) + 0.5), gone = saturate((m - 0.10) / 0.14); cover *= gone >= 1 ? 1 : step(Hash2(floor(i.pos.xy)), gone);
                clip(cover - (_AlphaToMaskAvailable > 0.5 ? 0.02 : 0.5));
                // between the strands, and under whatever lies across
                float low = lerp(Between(high), 1, saturate(free * 4) * (i.code.y < 0.5 ? 0.50 : 0.8)) * (1 - 0.8 * hole), light = i.up.w;
                l.ao *= low * light; l.albedo *= lerp(0.16, 1, low) * lerp(0.50, 1, light);
                l.albedo *= 1 + 0.10 * _Form.w; l.emit += l.albedo * 0.05 * _Form.w; float red = smoothstep(0.62, 1.15, _BT_Tension); l.emit += float3(1, 0.2, 0.06) * (red * (1 - low) * (0.5 + 0.5 * sin(_Time.y * 11 + _Number)) * 0.35);
                #if defined(_DEEP)
                float4 cp = TransformWorldToHClip(hit); depth = cp.z / cp.w;
                #if !UNITY_REVERSED_Z
                depth = depth * 0.5 + 0.5;
                #endif
                #endif
                return half4(Hazed(Lit(l, i.world), i.world), cover);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex SVert
            #pragma fragment ShFrag
            #include "Shadow.hlsl"
            #include "Strand.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Kind, _Number; float4 _Line, _Shove, _Form; CBUFFER_END
            ShMid SVert(In v) { ShMid o; float3 n = Corner(v), c = Middle(v, _Number, _Form, _Shove, _Line.z, 0); o.pos = ShadowPos(TransformObjectToWorld(c + n * (v.along.w * 0.98)), n); return o; }
            ENDHLSL
        }
    }
}
