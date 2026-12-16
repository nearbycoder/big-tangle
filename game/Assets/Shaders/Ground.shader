// Desert, worn paths, the concrete dish and the old highway, all from the position. _BT_Yard is painted when the town is built: r = paths, g = earth under buildings and things, b = lamp light at night, a = hay, chips and dirt.
Shader "Big Tangle/Ground"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+5" }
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
            #include "Town.hlsl"
            TEXTURE2D(_BT_Yard); SAMPLER(sampler_BT_Yard); float _BT_YardSize; // metres from edge to edge, the middle is the ball
            struct In { float4 pos : POSITION; float3 n : NORMAL; }; struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; };
            Mid Vert(In v) { Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.n = v.n; return o; }

            /// Wind ripples: a wave with crooked crests. xy = slope, z = height 0..1.
            float3 Ripple(float2 p, float2 dir, float size, float warp) { float w = dot(p, dir) / size * 6.2832 + warp; float c = cos(w); return float3(dir * c, 0.5 + 0.5 * sin(w)); }
            /// Small round stones, one in some of the cells. xy = slope, z = how much stone, w = its shade.
            float4 Stones(float2 p, float cell, float often, float size, float seed)
            {
                float2 g = p / cell, i = floor(g), f = g - i - 0.5; float h = Hash2(i + seed); if (h > often) return 0; float r = size * (0.45 + 0.55 * Hash2(i + seed + 3.1)); float2 o = (float2(Hash2(i + seed + 7.7), Hash2(i + seed + 11.3)) - 0.5) * (1 - 2 * r), d = f - o; d.x *= 0.7 + 0.6 * Hash2(i + seed + 17);
                float w = atan2(d.y, d.x), m = length(d) / r * (1 + 0.16 * sin(w * 3 + h * 900) + 0.08 * sin(w * 5 + h * 300)); return float4(d / max(r, 0.01), smoothstep(1, 0.84, m), Hash2(i + seed + 23));
            }
            /// Dry mud: distance to the nearest crack.
            float Cracks(float2 p) { float2 i = floor(p), f = p - i; float a = 9, b = 9; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 g = float2(x, y), o = float2(Hash2(i + g), Hash2(i + g + 31)) * 0.8 + 0.1, d = g + o - f; float m = dot(d, d); if (m < a) { b = a; a = m; } else if (m < b) b = m; } return sqrt(b) - sqrt(a); }
            /// Two lines a car's wheels apart, with the tread pressed in. d = distance from the middle, s = metres along.
            float Tyres(float d, float s, float px) { float w = abs(abs(d) - 0.78); float tread = lerp(0.75, 0.45 + 0.55 * step(0.45, frac(s * 3.4 + abs(abs(d) - 0.78) * 2.2)), saturate(0.1 / px - 0.5)); return smoothstep(0.17, 0.11, w) * tread; }

            half4 Frag(Mid i) : SV_Target
            {
                float2 p = i.world.xz; float px = max(length(fwidth(p)) * 0.7, 1e-4), r = length(p), a = atan2(p.x, p.y);
                float n0 = Noise2(p * 0.023 + 5), n1 = Noise2(p * 0.11), n2 = lerp(0.5, Noise2(p * 0.5 + 9), saturate(2 / px - 0.5)), n3 = lerp(0.5, Noise2(p * 2.1), saturate(0.5 / px - 0.5)), fine = lerp(0.5, Noise2(p * 13), saturate(0.1 / px - 0.3)), grain = lerp(0.5, Hash2(floor(p * 90)), saturate(0.012 / px - 0.2));
                float2 uv = p / _BT_YardSize + 0.5 + (float2(n3, Noise2(p * 2.1 + 40)) - 0.5) * 0.0022; float inside = step(max(abs(p.x), abs(p.y)), _BT_YardSize * 0.495); float4 yard = SAMPLE_TEXTURE2D_LOD(_BT_Yard, sampler_BT_Yard, uv, 0) * inside;
                float wild = smoothstep(52, 75, r); float2 slope = 0; float ao = 1;

                // sand: warm, uneven, with ripples that catch a low sun
                float3 sand = lerp(float3(0.895, 0.705, 0.455), float3(0.95, 0.80, 0.575), n1); sand = lerp(sand, float3(0.86, 0.60, 0.375), smoothstep(0.52, 0.85, n2 * 0.6 + n0 * 0.5) * 0.5); sand = lerp(sand, float3(0.93, 0.735, 0.52), smoothstep(0.5, 0.8, n0) * 0.5);
                float path = smoothstep(0.42, 0.60, yard.r + (n2 - 0.5) * 0.30 + (n3 - 0.5) * 0.20 + (fine - 0.5) * 0.16), earth = saturate(yard.g * (0.85 + 0.5 * n3)); float calm = saturate(1 - path * 1.2 - earth);
                float warp = n2 * 5 + n1 * 9 + n3 * 0.9, drift = smoothstep(0.35, 0.65, Noise2(p * 0.07 + 20)) * calm, near = saturate(0.16 / px - 0.5), mid2 = saturate(0.6 / px - 0.5);
                float3 r1 = Ripple(p, float2(0.31, 0.95), 0.42, warp), r2 = Ripple(p, float2(0.22, 0.975), 2.6, n1 * 11 + n0 * 6); slope += r1.xy * (0.30 * drift * near) + r2.xy * (0.10 * calm * mid2); sand *= 1 + (r1.z - 0.5) * 0.10 * drift * near + (r2.z - 0.5) * 0.05 * calm * mid2;
                sand *= 0.95 + fine * 0.10; sand *= 0.955 + grain * 0.09; slope += (float2(Noise2(p * 3.1 + float2(0.3, 0)), Noise2(p * 3.1 + float2(0, 0.3))) - Noise2(p * 3.1)) * 0.5 * saturate(0.4 / px);

                // dry mud with cracks, in a few hollows
                float mud = smoothstep(0.66, 0.75, Noise2(p * 0.055 + 71)) * saturate(1 - earth * 2) * smoothstep(15, 22, r); if (mud > 0.01) { float3 clay = lerp(float3(0.80, 0.60, 0.43), float3(0.86, 0.68, 0.50), n3); float crack = 0; if (px < 0.12) { float c = Cracks(p * 1.5 + n3 * 0.3); crack = smoothstep(0.07, 0.02, c) * saturate(0.1 / px - 0.8); } sand = lerp(sand, clay * (1 - crack * 0.42), mud * 0.85); ao *= 1 - crack * 0.4 * mud; slope *= 1 - mud * 0.8; }

                // worn paths: trodden flat, paler in the middle, crumbs at the edges
                float3 dirt = lerp(float3(0.775, 0.555, 0.365), float3(0.70, 0.48, 0.315), n3 * 0.7 + fine * 0.3); dirt = lerp(dirt, float3(0.86, 0.665, 0.46), smoothstep(0.75, 1, yard.r) * 0.55); sand = lerp(sand, dirt * (0.94 + 0.10 * n2), path * 0.88); float rim = path * (1 - path) * 4; sand *= 1 - rim * 0.07 * near;
                sand = lerp(sand, float3(0.53, 0.35, 0.245) * (0.9 + 0.25 * n3), earth * 0.62); ao *= 1 - yard.g * 0.42;
                if (yard.a > 0.01) { float2 q = p * 7 + n3 * 2; float straw = smoothstep(0.72, 0.80, Noise2(q * float2(0.35, 2.4))) + smoothstep(0.72, 0.80, Noise2(q * float2(2.4, 0.35) + 9)); sand = lerp(sand, float3(0.95, 0.76, 0.36), saturate(straw) * yard.a * saturate(0.14 / px)); sand = lerp(sand, float3(0.86, 0.66, 0.36), yard.a * 0.30); }

                // stones, little and bigger
                if (px < 0.14) { float k = saturate(0.14 / px - 1.1); float4 s1 = Stones(p, 0.34, 0.07 + 0.22 * rim + 0.10 * n2, 0.16, 1), s2 = Stones(p + 0.7, 1.3, 0.14, 0.09, 5); float st = saturate(max(s1.z, s2.z)) * k * (1 - mud * 0.6); float3 sc = lerp(float3(0.60, 0.42, 0.32), float3(0.84, 0.67, 0.50), s1.z > s2.z ? s1.w : s2.w); sand = lerp(sand, sc, st * 0.85); slope = lerp(slope, -(s1.z > s2.z ? s1.xy : s2.xy) * 0.62, st); }
                // far bushes, only dots
                { float2 g = p / 5.5, c = floor(g), f = g - c - 0.5; float h = Hash2(c + 90); float2 o = (float2(Hash2(c + 91), Hash2(c + 92)) - 0.5) * 0.7; float dot2 = smoothstep(0.16 + h * 0.10, 0.06, length(f - o)) * step(0.45, h) * smoothstep(70, 130, r) * saturate(3.5 / px - 0.6); sand = lerp(sand, float3(0.52, 0.52, 0.34), dot2 * 0.75); }
                float gloss = 0.02;

                // where wheels have been: along the shoulder, to the pumps, round the turning place by the gate
                float road = abs(p.y + 49.5); if (r < 120) { float t = Tyres(p.y + 43.3 + sin(p.x * 0.045 + 1) * 0.9 + sin(p.x * 0.13) * 0.25, p.x, px) * smoothstep(0.25, 0.5, n1 + 0.15); float2 c1 = p - float2(13, -33.2), c2 = p - float2(-26, -35.2); float l1 = length(c1), l2 = length(c2); t = max(t, Tyres(l1 - 10.2, atan2(c1.y, c1.x) * 10.2, px) * smoothstep(0.6, -3, c1.x) * smoothstep(4, -1, c1.y)); t = max(t, Tyres(l2 - 8.4, atan2(c2.y, c2.x) * 8.4, px) * smoothstep(-0.5, 3, c2.x) * smoothstep(2, -2, c2.y)); t *= 1 - smoothstep(4.9, 4.4, road); t *= smoothstep(0.16, 0.42, Noise2(p * 0.23 + 50)); sand *= 1 - 0.24 * t * saturate(0.35 / px); ao *= 1 - 0.15 * t; }

                // the concrete dish
                float lip = r + (n3 - 0.5) * 0.06, dish = smoothstep(12.5, 12.42, lip); if (dish > 0)
                {
                    float seg = abs(frac(a / 6.28318 * 16) - 0.5) * r * 0.39, joint = smoothstep(0.02, 0.05, seg) * smoothstep(0.02, 0.05, abs(r - 8.6)); float3 c = lerp(float3(0.78, 0.72, 0.65), float3(0.69, 0.62, 0.57), n2) * (0.93 + 0.12 * fine); float stain = smoothstep(0.62, 0.8, Noise2(p * 0.9 + 33)); c *= 1 - stain * 0.12;
                    float ring = smoothstep(0.02, 0.0, abs(r - 11.75) - 0.22); c = lerp(c, lerp(float3(0.89, 0.30, 0.20), float3(1.0, 0.94, 0.82), step(0.5, frac(a / 6.28318 * 48))), ring * smoothstep(0.25, 0.5, n3 + 0.25)); float split = smoothstep(0.035, 0.0, abs(Noise2(p * 0.55 + 7) - 0.5)) * saturate(0.1 / px); c *= 1 - 0.22 * split; c *= lerp(0.6, 1, joint) * lerp(0.80, 1, smoothstep(3.2, 8, r));
                    c = lerp(c, sand, smoothstep(0.55, 0.75, Noise2(p * 0.8 + 3) + smoothstep(10.2, 12.5, r) * 0.22 - 0.1) * 0.45); sand = lerp(sand, c, dish); slope *= 1 - dish * 0.85; gloss = 0.14 * dish; ao = lerp(ao, 1, dish);
                }

                // the highway nobody takes any more
                float asp = smoothstep(4.6, 4.3, road + (n3 - 0.5) * 0.7 + (n2 - 0.5) * 0.5); if (asp > 0)
                {
                    float3 c = lerp(float3(0.37, 0.325, 0.37), float3(0.45, 0.395, 0.41), n2) * (0.9 + 0.2 * fine); float patchy = step(0.62, Noise2(floor(p / float2(6, 3.1)) + 60)) * step(abs(frac(p.x / 6) - 0.5), 0.42); c *= 1 - patchy * 0.13; float crack = smoothstep(0.03, 0.0, abs(Noise2(p * 0.7) - 0.5)) * saturate(0.1 / px); c *= 1 - 0.35 * crack; c *= 1 + 0.10 * smoothstep(0.5, 0.1, abs(road - 2.1));
                    float dash = smoothstep(0.13, 0.09, road) * step(frac(p.x / 5), 0.55), side = smoothstep(0.10, 0.06, abs(road - 3.8)); c = lerp(c, float3(0.96, 0.76, 0.30), dash * smoothstep(0.2, 0.5, n3)); c = lerp(c, float3(0.90, 0.86, 0.80), side * 0.8 * smoothstep(0.2, 0.5, n3));
                    float blown = smoothstep(0.50, 0.74, Noise2(p * float2(0.16, 0.5) + 12) + smoothstep(2.4, 4.6, road) * 0.26 - 0.06 + (r1.z - 0.5) * 0.06 * near); asp *= 1 - blown * 0.8; sand = lerp(sand, c, asp); slope *= 1 - asp * 0.8; gloss = max(gloss, 0.10 * asp);
                }

                float big = Noise2(p * 0.0105 + 3), bands = Noise2(p * float2(0.004, 0.016) + 8); sand = lerp(sand, lerp(float3(0.88, 0.575, 0.39), float3(0.93, 0.70, 0.47), bands), smoothstep(70, 210, r) * (0.45 + 0.5 * big));
                float3 n = normalize(i.n + float3(-slope.x, 0, -slope.y)); Look l = Plain(ToLinear(saturate(sand)), n); l.gloss = gloss; l.fuzz = 0.05; l.wrap = 0.1; l.ao = ao * lerp(0.45, 1, smoothstep(2.6, 8.5, r));
                l.emit = l.albedo * lerp(float3(1.0, 0.56, 0.22), float3(1.0, 0.70, 0.40), yard.b) * (yard.b * yard.b * 1.5 + yard.b * 0.35) * smoothstep(0.15, 0.9, _BT_Night) * ao * Power(i.world);
                return half4(Hazed(Lit(l, i.world), i.world), 1);
            }
            ENDHLSL
        }
    }
}
