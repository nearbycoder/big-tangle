// All modelled things: buildings, tools, animals, loose yarn. The vertices carry colour (Col, alpha = baked shade), metric UVs (Map) and glow + material code (Fx).
#ifndef BT_PROP_INCLUDED
#define BT_PROP_INCLUDED
#include "Town.hlsl"

struct In { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 fx : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float4 col : COLOR; float2 uv : TEXCOORD2; nointerpolation float2 fx : TEXCOORD3; };

/// Knitted stitches: little V shapes in columns. Returns height 0..1.
float Stitch(float2 uv, float size) { float2 q = uv / float2(size, size * 0.86); float x = frac(q.x) - 0.5; float y = frac(q.y + abs(x) * 1.15); float leg = 1 - smoothstep(0.12, 0.30, abs(abs(x) - 0.24)); return leg * (1 - smoothstep(0.30, 0.52, abs(y - 0.5))); }

Look Dress(Mid i, float4 tint)
{
    float3 n = normalize(i.n), col = ToLinear(i.col.rgb) * tint.rgb; Look l = Plain(col, n); l.ao = i.col.a; float glow = i.fx.x, code = floor(i.fx.y * 8 + 0.01); float2 uv = i.uv; float px = max(length(fwidth(uv)), 1e-5);
    float big = Noise3(i.world * 1.3); l.albedo *= 0.94 + 0.12 * big;
    if (code < 0.5) { l.gloss = 0.34; l.albedo *= 0.97 + 0.06 * Noise2(uv * float2(60, 9)); }                                                                                                                   // paint
    else if (code < 1.5) { l.gloss = 0.72; l.metal = 0.85; l.albedo *= 0.92 + 0.16 * Noise2(uv * float2(5, 70)); }                                                                                              // metal
    else if (code < 2.5) // knit. Far away the stitches get bigger instead of vanishing
    {
        float s = 0.085, fade = saturate(s / (px * 5) - 0.6), far = saturate(s * 5 / (px * 5) - 0.6); float h = lerp(0.62, Stitch(uv, s), fade); h *= lerp(1, lerp(0.8, 1.1, Stitch(uv, s * 5)), far * (1 - fade)); l.albedo *= 0.42 + 0.78 * h; l.gloss = 0.05; l.fuzz = 0.8; l.wrap = 0.35;
    }
    else if (code < 3.5) { float f = saturate(0.02 / px - 0.4); l.albedo *= lerp(1, 0.80 + 0.40 * Noise3(i.world * float3(38, 60, 38)), f); l.gloss = 0.04; l.fuzz = 1; l.wrap = 0.45; }                          // wool
    else if (code < 4.5) { l.gloss = 1; l.albedo *= 0.55; l.emit += col * glow * lerp(0.35, 2.6, _BT_Night) * Power(i.world); }                                                                                                  // glass
    else if (code < 5.5) { l.gloss = 0.3; l.emit += col * (0.25 + glow * lerp(1.1, 3.6, _BT_Night)) * Power(i.world); l.albedo *= 0.5; l.ao = 1; }                                                                                  // neon
    else if (code < 6.5) // wood
    {
        float2 w = uv * float2(26, 2.2); float g = Noise2(w + Noise2(uv * 3) * 3), f = saturate(0.05 / px - 0.5); l.albedo *= lerp(0.95, 0.74 + 0.42 * g, f); l.gloss = 0.14;
    }
    else { float t = uv.y * 13 + uv.x * 26, f = saturate(0.07 / px - 0.6), k = abs(frac(t) - 0.5) * 2; l.albedo *= lerp(0.86, 0.50 + 0.66 * smoothstep(0.02, 0.6, 1 - k * k), f); l.gloss = 0.06; l.fuzz = 0.5; l.wrap = 0.25; } // rope
    if (code < 3.5 || code > 5.5) l.emit += col * glow * lerp(0.4, 2.2, _BT_Night) * Power(i.world);
    l.albedo *= lerp(0.55, 1, l.ao); return l;
}
Mid Place(In v)
{
    Mid o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.n = TransformObjectToWorldNormal(v.n); o.col = v.col; o.uv = v.uv; o.fx = v.fx; return o;
}
#endif
