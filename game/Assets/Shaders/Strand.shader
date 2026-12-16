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
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 mid : TEXCOORD1; float4 along : TEXCOORD2; float4 up : TEXCOORD3; float2 way : TEXCOORD4; nointerpolation float k : TEXCOORD5; };
            Mid Vert(In v)
            {
                Mid o; float3 c = Middle(v, _Number, _Form, _Shove, _Line.z, _BT_Tension); float r = v.along.w * (1 + _Form.y) * length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)); // the ball a pulled strap winds into grows and turns
                o.mid = TransformObjectToWorld(c); o.world = o.mid + TransformObjectToWorldDir(Corner(v)) * (r * (_BT_Coarse > 0.5 ? 1.19 : 1.12)); o.pos = TransformWorldToHClip(o.world);
                o.along = float4(TransformObjectToWorldDir(v.along.xyz), r); o.up = float4(TransformObjectToWorldDir(v.up.xyz), v.up.w); o.way = v.way; o.k = floor(v.code.x * 255 + 0.5); return o;
            }
            #if defined(_DEEP)
            half4 Frag(Mid i, out float depth : SV_Depth) : SV_Target   // strands that press into each other meet where their plies do, not where the tubes do
            #else
            half4 Frag(Mid i) : SV_Target
            #endif
            {
                float3 to = _WorldSpaceCameraPos - i.world; float m = length(to), r = max(i.along.w, 1e-4), k = i.k; float3 a = normalize(i.along.xyz), v = to / m, up = normalize(i.up.xyz - a * dot(a, i.up.xyz));
                float va = dot(v, a); float3 face = v - a * va; float vf = max(length(face), 0.05); face = normalize(face + up * 1e-4); float3 off = i.world - i.mid;
                float free = i.way.y, bent = step(0.001, free), front = smoothstep(lerp(0.40, 0.72, bent), lerp(0.20, 0.46, bent), vf), past = abs(dot(off, cross(a, face))) / r; face = normalize(lerp(face, normalize(off - a * dot(off, a) + face * 1e-5), front)); float3 e1 = cross(a, face); // an end that points at the eye: there is no side to look at, so take the skin of the tube as it is
                float x = dot(off, e1) / r, slant = clamp(va / vf, -3, 3) * r * (1 - front), along = i.way.x - dot(off, face) / r * slant, px = max(length(fwidth(i.world)) * 0.6, 1e-5), turns = _BT_TwineA[(int)(_Kind + 0.5)].w;
                along -= front * (length(off) / r - 1) * clamp(va / vf, -4, 4) * r; // the skin has corners, the rope has not
                Rope o = Twist(x, a, face, e1, up, along, slant, r, RopePhase(_Number, k), turns); float open = min(o.open, lerp(1, (1.03 - past) * 3, front)), stout = saturate(0.0016 / px - 0.35);
                // stray hairs beside the rope; they fade before they get thinner than a pixel
                float hair = Noise2(float2(o.along * 95 + x * 9 * (k + 1.5), x * 2 + k * 5)), stray = (hair - 0.80 + open * 1.1) * 3 * stout - 1.5 * (1 - stout);
                Look l = Twine(o, _Kind, _Number, k, r, a, normalize(x * e1 + sqrt(saturate(1 - x * x)) * face), px);
                float3 hit = i.mid + (x * e1 + o.z * face) * r + a * (o.along - i.way.x); float high = dot(x * e1 + o.z * face, up);
                // no looking through between two strands that lie on the ball
                float aside = dot(off, cross(up, a)), last = _BT_TwineC[(int)(_Kind + 0.5)].x - 1, hole = step(open, 0) * step(free, 0) * step(abs(x), 1) * (aside < 0 ? step(0.5, k) : step(k, last - 0.5));
                if (hole > 0.5) { open = 1; high = -0.5; hit -= up * (r * 0.5); } else if (open < 0) { l.normal = normalize(face + e1 * x * 0.5); l.albedo = _BT_TwineA[(int)(_Kind + 0.5)].rgb; l.ao = 1; open = stray > 0 ? stray : open; }
                float w = clamp(m * 0.014, 0.013, 0.06), across = k + 0.5 + aside / r * 0.585, edge = smoothstep(0.10, 0.26, min(across, last + 1 - across)) * smoothstep(0.42, 0.72, i.up.w); // the line ends where the outline runs, and not on a scrap that peeps out
                Chalk(l, o.along - _Line.x, w, _Line.y * step(free, 0) * edge, Noise2(float2(o.along * 160, o.psi * 14 + k * 3)), px);
                // the end of a cut strand: every yarn of it stops somewhere else, in a point. Down in it, it is dark fluff
                if (free > 0)
                {
                    float yarn = (o.psi * ROPE_R + turns * ROPE_R * o.along) * r / 0.0048, at = abs(frac(yarn) - 0.5) * 2, tip = abs(o.along - _Line.w);
                    if (i.up.w < 0.405) { float2 c = float2(dot(off, up), dot(off, cross(a, up))) / r; high = 1; float fluff = Noise2(c * 11 + k * 7) * 0.6 + Noise2(c * 27 + k) * 0.4; l.albedo = lerp(_BT_TwineA[(int)(_Kind + 0.5)].rgb, _BT_TwineB[(int)(_Kind + 0.5)].rgb, 0.33) * (0.42 + 0.60 * fluff) * lerp(0.72, 1, dot(c, c)); l.ao = 1; l.normal = normalize(v + e1 * (fluff - 0.5)); l.gloss = 0; open = 1; }
                    else if (i.up.w > 0.6) open = min(open, (tip - (0.052 * Hash2(float2(floor(yarn), k + 7 * o.ply)) + 0.020 * at * at) * step(0, _Line.w + 90)) * 60);
                }
                float cover = saturate(open / max(fwidth(open), 1e-4) + 0.5), gone = saturate((m - 0.10) / 0.14); cover *= gone >= 1 ? 1 : step(Hash2(floor(i.pos.xy)), gone);
                clip(cover - (_AlphaToMaskAvailable > 0.5 ? 0.02 : 0.5));
                // between the strands, and under whatever lies across
                float low = lerp(Between(high), 1, saturate(free * 4) * 0.42) * (1 - 0.8 * hole), light = i.up.w;
                if (abs(_Number - _BT_WoundAcross.w) > 0.5) light *= Wounded(i.world); l.ao *= low * light; l.albedo *= lerp(0.16, 1, low) * lerp(0.50, 1, light);
                l.emit += l.albedo * lerp(_BT_AmbGround.rgb, _BT_AmbSide.rgb, 0.4) * ((0.22 + 0.85 * _BT_Night) * saturate(free * 4)); // light that comes back from the ball: what hangs is not grey, and at night not black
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
            ShMid SVert(In v) { ShMid o; float3 n = Corner(v), c = Middle(v, _Number, _Form, _Shove, _Line.z, 0); o.pos = ShadowPos(TransformObjectToWorld(c + n * (v.along.w * 0.98)), TransformObjectToWorldDir(n)); return o; }
            ENDHLSL
        }
    }
}
