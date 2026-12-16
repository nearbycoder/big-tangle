// Little balls of twine, wool and tarred rope, hundreds at a time. The mesh is only a rough hull: the ball in it is worked out per pixel, bands of a few strands that cross each other, with the same
// three plies as the straps (Rope.hlsl), so it is round from close by and cheap from afar. _Who: kind of twine, or 6 + the colour of the wool, or 14: tarred; which of them.
Shader "Big Tangle/Clew"
{
    Properties { _Who ("Kind, number", Vector) = (0, 0, 0, 0) _Squeeze ("Depth squeeze (tools in hand)", Range(0, 0.95)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Back AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Rope.hlsl"
            float _Squeeze;
            UNITY_INSTANCING_BUFFER_START(Each) UNITY_DEFINE_INSTANCED_PROP(float4, _Who) UNITY_INSTANCING_BUFFER_END(Each)
            struct In { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 p : TEXCOORD1; nointerpolation float3 eye : TEXCOORD2; nointerpolation float2 who : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Mid Vert(In v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); o.p = v.pos.xyz; o.world = TransformObjectToWorld(o.p); o.pos = TransformWorldToHClip(o.world); o.eye = TransformWorldToObject(_WorldSpaceCameraPos); o.who = UNITY_ACCESS_INSTANCED_PROP(Each, _Who).xy;
                #if UNITY_REVERSED_Z
                o.pos.z = lerp(o.pos.z, o.pos.w, _Squeeze);
                #else
                o.pos.z = lerp(o.pos.z, -o.pos.w, _Squeeze);
                #endif
                return o;
            }
            #define BANDS 7
            #define WIDE 0.44    // half the width of a band, in radians
            #define METRE 0.30   // so big would the ball be if its yarns were as thick as those of the straps
            static const float3 Axis[BANDS] = { float3(0.28, 0.93, 0.23), float3(0.92, -0.10, 0.38), float3(-0.35, 0.30, 0.89), float3(0.62, 0.45, -0.64), float3(-0.80, 0.58, 0.15), float3(0.10, -0.64, 0.76), float3(0.70, 0.71, 0.10) };
            struct Turn { float3 a, side; float x, along, k, high, shade, dx, ang; Rope o; };
            /// What lies on top in this direction from the middle: how far up it reaches, and which strand it is. thick = half a strand
            Turn Top(float3 dir, float start, float strands, float turns)
            {
                Turn t = (Turn)0; float lat = 0, thick = WIDE / strands; int i = 0; t.shade = 1; float3 axis = Axis[0];
                [loop] for (i = 0; i < BANDS; i++) { axis = Axis[(int)fmod(start + i * 3, BANDS)]; lat = asin(clamp(dot(dir, normalize(axis)), -1, 1)); float over = abs(lat) - WIDE; if (over < 0) break; t.shade *= lerp(0.42, 1, smoothstep(-0.02, 0.15, over)); } // beside the edge of what lies above it is dark
                axis = normalize(axis); t.a = normalize(cross(axis, dir)); t.side = cross(dir, t.a); float3 b = normalize(cross(axis, float3(0.31, 0.21, 0.93))), c = cross(axis, b); t.along = atan2(dot(dir, b), dot(dir, c)) * cos(lat) + start;
                float u = (lat / WIDE * 0.5 + 0.5) * strands + 0.10 * sin(t.along * 3 + start); t.k = clamp(floor(u), 0, strands - 1); t.x = (u - t.k) * 2 - 1; t.k += i * 8; t.o = (Rope)0;
                float h = Ply(t.x * 0.97, t.along, t.k * 2.4, turns, t.o, t.dx, t.ang); t.o.z = h > -8 ? h : 0; t.high = 1 - min(i, 4) * 0.045 - thick * (1 - t.o.z); return t;
            }
            half4 Frag(Mid i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); bool tar = i.who.x > 13.5, wool = i.who.x > 5.5; float start = fmod(i.who.y, BANDS), strands = wool ? 3 : 4, r = WIDE / strands; int q = (int)(wool ? 0 : i.who.x + 0.5);
                float4 A = _BT_TwineA[q], B = _BT_TwineB[q], C = _BT_TwineC[q]; if (wool) { A = float4(WoolColor(i.who.x - 6), 1); B = float4(A.rgb * 0.92, 1.4); C = float4(0, 0.02, 0, 0); } if (tar) { A = float4(0.045, 0.034, 0.040, 1); B = float4(0.028, 0.022, 0.030, 0.2); C = float4(0, 0.7, 0, 0); } A.w = (A.w < 0 ? -0.95 : 0.95) / r; // the same twine, only thinner
                float3 d = normalize(i.p - i.eye), mid = i.p - d * dot(i.p, d); float off = dot(mid, mid), px = max(length(fwidth(i.p)) * 0.6, 1e-5), high = 1; Turn t = (Turn)0; float3 dir = 0;
                // from outside inwards: where the ray meets the top of what lies there
                float limb = smoothstep(0.30, 0.85, 1 - off), smooth = 1 - WIDE / strands * 0.45; // at its outline it is simply round: twine seen along its surface would dissolve into crumbs
                int steps = _BT_Coarse > 0.5 || px > r * 0.5 ? 1 : 4; [loop] for (int n = 0; n < steps; n++) { dir = normalize(mid - d * sqrt(max(high * high - off, 0.0001))); t = Top(dir, start, strands, A.w); t.high = lerp(smooth, t.high, limb); high = lerp(high, t.high, n == 0 ? 1 : 0.7); }
                float open = smooth + 0.02 - sqrt(off), cover = saturate(open / max(fwidth(sqrt(off)), 1e-4) + 0.5); clip(cover - (_AlphaToMaskAvailable > 0.5 ? 0.02 : 0.5));
                Rope o = t.o; o.along = t.along; o.psi = asin(clamp(t.dx, -1, 1)) - t.ang; o.psi -= 6.2831853 * floor(o.psi / 6.2831853 + 0.5); float3 n1 = t.dx * t.side + sqrt(saturate(1 - t.dx * t.dx)) * dir, t2 = t.a + A.w * ROPE_D * r * (cos(t.ang) * t.side - sin(t.ang) * dir); o.n = normalize(n1 - t2 * (dot(n1, t2) / dot(t2, t2)));
                o.deep = saturate((sqrt(saturate(1 - t.x * t.x)) - o.z) * 1.9); float x = clamp(t.x, -0.99, 0.99);
                o.along *= METRE; A.w /= METRE; Look l = Twine(o, A, B, C, i.who.y, t.k, r * METRE, t.a, normalize(x * t.side + sqrt(1 - x * x) * dir), px * METRE);
                float seen = saturate(r * 2 / px - 1), low = lerp(0.86, Between(o.z), seen) * t.shade; l.ao *= low; l.albedo *= lerp(0.30, 1, low); l.normal = TransformObjectToWorldDir(normalize(l.normal)); l.emit += l.albedo * 0.06; if (wool && !tar) { l.fuzz = 1; l.wrap = 0.42; }
                return half4(Hazed(Lit(l, i.world), i.world), cover);
            }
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
