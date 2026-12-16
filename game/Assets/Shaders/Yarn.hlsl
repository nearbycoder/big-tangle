// What the ball is made of. Wave and the layer radii are the same as in BallShape.cs, so the picture and the rules agree.
#ifndef BT_YARN_INCLUDED
#define BT_YARN_INCLUDED
#include "Town.hlsl"

float Wave(float3 p) { return (sin(p.x * 1.7 + sin(p.y * 1.3) * 1.2) + sin(p.y * 1.9 + sin(p.z * 1.1) * 1.3) + sin(p.z * 1.6 + sin(p.x * 1.5) * 1.1)) / 3.0; }

static const float3 Axis[8] = { float3(0.10, 0.98, 0.17), float3(0.86, 0.12, 0.50), float3(-0.46, 0.35, 0.82), float3(0.57, -0.62, 0.54), float3(-0.80, -0.52, 0.29), float3(0.30, 0.55, -0.78), float3(-0.71, 0.70, -0.08), float3(0.94, 0.33, -0.11) };

/// Where a point is in the winding: which band it belongs to and where in that band's strands.
struct Wound { float3 axis, side; float across, along, shell, band; };
Wound Wind(float3 p, float r, float3 dir, float thick)
{
    Wound w; float s = (r + Wave(p * 0.8) * 0.10) / thick; w.shell = floor(s); float start = fmod(w.shell * 3 + 1, 8); w.band = 0; w.axis = Axis[0]; float lat = 0;
    for (int i = 0; i < 6; i++) { int k = (int)fmod(start + i * 3, 8); float3 a = normalize(Axis[k]); lat = dot(dir, a); w.axis = a; w.band = i; if (abs(lat) < 0.20 + 0.07 * Hash1(w.shell * 7 + i)) break; }
    w.across = asin(clamp(lat, -0.999, 0.999)) * r; w.side = normalize(w.axis - dir * lat); float3 b = normalize(cross(w.axis, float3(0.31, 0.21, 0.93))), c = cross(w.axis, b); w.along = atan2(dot(dir, b), dot(dir, c)) * r; return w;
}

/// A bundle of parallel round strands of width s. d: position in the strand's own cross-section, id: which strand.
struct Strand { float2 d; float2 id; float round, seen; };
Strand Strands(Wound w, float r, float s, float flat, float px)
{
    Strand t; float row = r / (s * 0.87), j = floor(row); float u = w.across / s + 0.5 * fmod(abs(j), 2) + sin(w.along * 0.9 + w.shell) * 0.12; t.id = float2(floor(u) + w.band * 31, j); t.d = float2(frac(u) - 0.5, lerp(frac(row) - 0.5, 0.16, flat));
    t.round = saturate(1 - dot(t.d, t.d) * 3.4); t.seen = saturate(s / (px * 3.2) - 0.55); return t;
}
float3 Bend(float3 n, float3 dir, Wound w, Strand t, float how) { return normalize(n + (w.side * t.d.x + dir * t.d.y * 0.6) * (how * t.seen * 2.4)); }

float4 _BT_Touch, _BT_Silk; // the finale: where the silk was touched (from the centre) and how far the ring has come; colour of the light in the silk
float3 Touched(float3 p) { float d = distance(p, _BT_Touch.xyz), w = _BT_Touch.w; if (w <= 0) return _BT_Silk.rgb * 0.08; float k = exp(-pow((d - w) * 2.2, 2)) + 0.45 * exp(-pow((d - w + 0.9) * 3, 2)) + 0.2 * exp(-pow((d - w + 1.7) * 3, 2)); return _BT_Silk.rgb * (0.08 + k * 2.2 * saturate(1.6 - w * 0.2)); }

Look YarnLook(float3 p, float3 n, float3 pockets, float open, float px)
{
    float r = length(p); float3 dir = p / max(r, 0.001); float w = r + Wave(p) * 0.26 * saturate((r - 2.6) * 0.8); float flat = smoothstep(0.55, 0.93, abs(dot(n, dir)));
    Look l = Plain(1, n); float tight = _BT_Tension, gap;
    if (w > 7.0)
    {
        Wound k = Wind(p, r, dir, 0.62); 
        if (pockets.r > 0.5) // Christmas lights, still lit
        {
            Strand t = Strands(k, r, 0.125, flat, px); float b = k.along / 0.30 + Hash2(t.id) * 9, e = length(float2((frac(b) - 0.5) * 0.30, t.d.x * 0.125) / 0.062); float h = Hash2(t.id + floor(b) * 17); float3 c = h < 0.2 ? float3(1, 0.10, 0.05) : h < 0.4 ? float3(0.10, 0.9, 0.25) : h < 0.6 ? float3(0.12, 0.35, 1) : h < 0.8 ? float3(1, 0.62, 0.08) : float3(1, 0.22, 0.6);
            float blink = 0.6 + 0.4 * sin(_Time.y * (1.4 + h * 2.5) + h * 40), far = 1 - saturate(0.12 / (px * 2.2) - 0.4); l.albedo = float3(0.025, 0.10, 0.045) * (0.6 + 0.6 * t.round); l.gloss = 0.5; l.normal = Bend(n, dir, k, t, 1); float bulb = smoothstep(1.0, 0.72, e); l.emit = lerp(c * (bulb * 2.1 + exp(-e * 1.25) * 0.55), c * 0.45, far) * blink * lerp(0.85, 1.9, _BT_Night); gap = t.round;
        }
        else // wool, in fat stripes of colour
        {
            Strand t = Strands(k, r, 0.150, flat, px); float stripe = floor((k.across + Hash1(k.shell * 5 + k.band) * 4) / 0.92); float pick = floor(Hash2(float2(stripe, k.shell * 11 + k.band * 3)) * 8); float3 c = WoolColor(pick); float ply = abs(frac(k.along / 0.16 + t.d.x * 1.3 + Hash2(t.id)) - 0.5) * 2;
            float fibre = Noise2(float2(k.along * 46 + t.d.x * 18, (k.across + r) * 60)), fine = saturate(0.03 / px - 0.3); fibre *= lerp(1, 0.60 + 0.8 * Noise2(float2((k.along / 0.16 + t.d.x * 1.3) * 12, t.d.x * 17 - k.along * 10)), saturate(0.0075 / px - 0.8)); l.albedo = c * lerp(0.92, (0.62 + 0.44 * smoothstep(0.0, 0.45, ply)) * lerp(1, 0.72 + 0.5 * fibre, fine), t.seen) * (0.88 + 0.22 * Hash2(t.id + 3)); l.gloss = 0.03; l.fuzz = 0.85; l.wrap = 0.4; l.normal = Bend(n, dir, k, t, 0.95); gap = t.round;
        }
    }
    else if (w > 4.0 && pockets.g > 0.5) // gold braid
    {
        Wound k = Wind(p, r, dir, 0.4); Strand t = Strands(k, r, 0.135, flat, px); float z = abs(frac(k.along / 0.11) - 0.5) * 2, v = abs(frac(k.along / 0.11 + abs(t.d.x) * 1.6) - 0.5) * 2; l.albedo = ToLinear(float3(1.0, 0.76, 0.26)) * lerp(0.9, 0.55 + 0.6 * smoothstep(0.1, 0.6, v), t.seen); l.metal = 0.75; l.gloss = 0.8; l.normal = Bend(n, dir, k, t, 1.0); l.emit = float3(0.30, 0.15, 0.02) * (0.35 + pow(saturate(sin(k.along * 3 + r * 5 + _Time.y * 1.3)), 12)) * 0.9; gap = t.round;
    }
    else if (w > 4.0 && pockets.b > 0.5) // cassette tape: flat shiny ribbons
    {
        Wound k = Wind(p, r, dir, 0.33); Strand t = Strands(k, r, 0.085, flat, px); float curl = sin(k.along * 7 + Hash2(t.id) * 20) * 0.5; l.albedo = lerp(float3(0.055, 0.026, 0.035), float3(0.12, 0.05, 0.055), Hash2(t.id)); l.gloss = 0.95; l.normal = normalize(n + (k.side * (t.d.x * 1.2 + curl * 0.35) + dir * t.d.y) * t.seen); l.emit = float3(0.10, 0.02, 0.10) * pow(saturate(0.5 + 0.5 * sin(k.along * 4.2 + k.across * 3)), 8) * 0.5; gap = lerp(0.8, t.round, 0.7);
    }
    else if (w > 5.5) // garden hose
    {
        Wound k = Wind(p, r, dir, 0.66); Strand t = Strands(k, r, 0.205, flat, px); float h = Hash2(t.id * 1.7 + 5); float3 c = ToLinear(h < 0.62 ? float3(0.24, 0.62, 0.34) : h < 0.80 ? float3(0.10, 0.50, 0.42) : h < 0.93 ? float3(0.55, 0.74, 0.28) : float3(0.95, 0.50, 0.20)); float mark = smoothstep(0.10, 0.05, abs(abs(t.d.x) - 0.17)) * t.seen;
        l.albedo = lerp(c, ToLinear(float3(0.98, 0.90, 0.55)), mark * 0.7) * (0.85 + 0.3 * Hash2(t.id)); l.gloss = 0.66; l.normal = Bend(n, dir, k, t, 1.35); gap = t.round;
    }
    else if (w > 4.0) // steel cable
    {
        Wound k = Wind(p, r, dir, 0.5); Strand t = Strands(k, r, 0.165, flat, px); float ply = abs(frac(k.along / 0.10 + t.d.x * 2.2) - 0.5) * 2; float rust = smoothstep(0.52, 0.78, Noise3(p * 1.7) * 0.7 + Noise3(p * 6) * 0.3); l.albedo = lerp(float3(0.36, 0.42, 0.47), float3(0.36, 0.13, 0.05), rust) * lerp(0.85, 0.45 + 0.75 * smoothstep(0.05, 0.6, ply), t.seen); l.metal = lerp(0.9, 0.15, rust); l.gloss = lerp(0.8, 0.2, rust); l.normal = Bend(n + k.side * (ply - 0.5) * 0.25 * t.seen, dir, k, t, 1.25); gap = t.round;
    }
    else if (w > 3.0) // the Old Knot: tarred rope, and light behind it
    {
        Wound k = Wind(p, r, dir, 0.62); Strand t = Strands(k, r, 0.36, flat * 0.7, px); float ply = abs(frac(k.along / 0.30 + t.d.x * 1.1) - 0.5) * 2; l.albedo = lerp(float3(0.018, 0.014, 0.020), float3(0.055, 0.036, 0.040), Noise3(p * 5)) * (0.5 + 0.8 * smoothstep(0.05, 0.5, ply)); l.gloss = 0.85; l.normal = Bend(n + k.side * (ply - 0.5) * 0.3, dir, k, t, 1.5); gap = t.round; float hum = 0.55 + 0.45 * sin(_Time.y * 1.7 + r * 2); l.emit = float3(1.0, 0.58, 0.24) * pow(1 - gap, 3) * hum * smoothstep(4.1, 3.0, r) * 0.9;
    }
    else // silk
    {
        Wound k = Wind(p, r, dir, 0.4); Strand t = Strands(k, r, 0.075, flat, px); float hum = 0.5 + 0.5 * sin(_Time.y * 1.7 + r * 1.4 + Wave(p * 1.3) * 2); l.albedo = ToLinear(lerp(float3(1.0, 0.95, 0.84), float3(1.0, 0.84, 0.62), Hash2(t.id))) * 0.62; l.gloss = 0.55; l.fuzz = 1; l.wrap = 0.6; l.normal = Bend(n, dir, k, t, 0.45); gap = lerp(0.9, t.round, 0.32); l.emit = float3(1.0, 0.64, 0.34) * (0.05 + 0.15 * hum * hum) * (0.5 + 0.7 * gap); open = max(open, 0.6); l.emit += float3(1.0, 0.66, 0.36) * (pow(saturate(sin(k.along * 1.3 + Hash2(t.id) * 6.28 - _Time.y * 0.9)), 9) * 0.08 * t.seen * t.round); l.emit += Touched(p) * (0.4 + 0.6 * gap);
    }
    // deep places are dark, the gaps between strands darker still
    float hole = saturate(open); l.ao = (0.06 + 0.94 * hole * hole) * lerp(0.5, 1, gap); l.albedo *= lerp(0.34, 1, gap) * lerp(0.75, 1, hole);
    float red = smoothstep(0.62, 1.15, tight); l.emit += float3(1.0, 0.16, 0.05) * (red * pow(1 - gap, 2) * (0.5 + 0.5 * sin(_Time.y * (7 + tight * 8) + r * 3)) * 0.9);
    return l;
}
#endif
