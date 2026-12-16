// One strand of twine: three plies wound around each other, worked out for every pixel from where the ray passes the middle of the strand.
// The ribbons (Twine.shader) and the real strands (Strand.shader) both use this, so that nobody sees the one turn into the other.
#ifndef BT_ROPE_INCLUDED
#define BT_ROPE_INCLUDED
#include "Town.hlsl"
float4 _BT_TwineA[6], _BT_TwineB[6], _BT_TwineC[6]; // see Twines in Lay.cs. A: colour of two plies, turns; B: of the third, fuzz; C: strands, gloss
float _BT_Coarse;       // 1 on phones: nobody sees single fibres there
#define ROPE_D 0.52     // from the middle of the strand to the middle of a ply, in radii
#define ROPE_R 0.50     // how thick a ply is

struct Rope { float open, z, along, ply, psi, deep; float3 n; };    // open: above 0 the ray hits it, below 0 it misses by so much. z: towards the eye, in radii. deep: 0 on top .. 1 in a valley

float RopePhase(float id, float k) { return frac((k + 1) * 0.381966 + id * 0.618034) * 6.2831853; }

/// x: how far the ray passes the middle, in radii, towards e1. face: towards the eye, across the strand. e1 = cross(a, face). slant: metres along per radius towards the eye.
Rope Twist(float x, float3 a, float3 face, float3 e1, float3 up, float along, float slant, float r, float phase, float turns)
{
    Rope o; float3 b = cross(a, up); float t0 = atan2(dot(face, b), dot(face, up)), z = 0.8, dx = 0, ang = 0; o.ply = 0; o.open = -1;
    for (int again = _BT_Coarse > 0.5 ? 1 : 0; again < 2; again++)
    {
        float best = -9, at = along + z * slant; o.open = -1;
        for (int j = 0; j < 3; j++)
        {
            float t = phase + turns * at + j * 2.0943951 - t0, d = (x - ROPE_D * sin(t)) / ROPE_R, in1 = 1 - abs(d); o.open = max(o.open, in1);
            if (in1 > 0) { float h = ROPE_D * cos(t) + ROPE_R * sqrt(1 - d * d); if (h > best) { best = h; dx = d; ang = t; o.ply = j; } }
        }
        z = best > -8 ? best : 0;
    }
    o.z = z; o.along = along + z * slant; o.psi = asin(clamp(dx, -1, 1)) - ang; o.psi = o.psi - 6.2831853 * floor(o.psi / 6.2831853 + 0.5);
    float3 n = dx * e1 + sqrt(saturate(1 - dx * dx)) * face, t2 = a + turns * ROPE_D * r * (cos(ang) * e1 - sin(ang) * face); o.n = normalize(n - t2 * (dot(n, t2) / dot(t2, t2)));
    o.deep = saturate((sqrt(saturate(1 - x * x)) - z) * 1.9); return o;
}

/// The surface: colour, yarns, fibres and how much light gets between the plies. px = metres per pixel. out3 = away from the ball.
Look Twine(Rope o, float kind, float id, float k, float r, float3 a, float3 plain, float px)
{
    int q = (int)(kind + 0.5); float4 A = _BT_TwineA[q], B = _BT_TwineB[q], C = _BT_TwineC[q]; float h = Hash2(float2(k, id)), h2 = Hash2(float2(o.ply + 3, k + id * 3));
    float plies = saturate(r * 1.1 / px - 0.9), yarns = saturate(0.0105 / px * 0.5 - 0.9), hairs = saturate(0.0019 / px - 0.75) * (1 - _BT_Coarse);
    float odd = step(1.5, o.ply); float3 c = lerp(lerp(A.rgb, B.rgb, 0.333), lerp(A.rgb, B.rgb, odd), plies);
    c *= 0.86 + 0.26 * h; c *= lerp(1, 0.92 + 0.16 * h2, plies); c *= lerp(float3(1.03, 1, 0.95), float3(0.97, 1, 1.07), Hash2(float2(id, 7)));       // no two straps, strands or plies alike
    // a ply is made of yarns, a yarn of fibres: both run nearly along the strand where they lie on top
    float skew = -A.w * ROPE_D * r, f = o.psi * ROPE_R * r + skew * 0.95 * o.along; float3 n = lerp(plain, o.n, plies), across = normalize(cross(a, o.n) + 1e-5);
    float wob = Noise2(float2(o.along * 7 + k * 3, f * 60 + o.ply + id)) - 0.5, y = f / 0.0125 + wob * 2.2 + k * 7 + o.ply * 3, at = frac(y) - 0.5, one = Hash2(float2(floor(y), k + id)), thin = saturate(1.25 - fwidth(f) / 0.0125 * 1.9); yarns *= thin;
    c *= lerp(1, (0.80 + 0.24 * smoothstep(0.5, 0.12, abs(at))) * (0.91 + 0.16 * one), yarns); n += across * (at * 0.62 * yarns * (0.5 + one));
    c *= 0.84 + 0.30 * Noise2(float2(o.along * 3.1 + k * 5.3, id * 1.7 + o.ply)); hairs *= thin;
    if (hairs > 0.01)
    {
        float fine = Noise2(float2(y * 6.5 + o.along * 35, o.along * 75 + one * 9)), hair = Noise2(float2(f * 700 - o.along * 300, f * 90 + o.along * 45 + k * 11));
        c *= lerp(1, (0.72 + 0.56 * fine) * (0.90 + 0.20 * Noise2(float2(f * 110 + k, o.along * 48))), hairs); c += c * (smoothstep(0.72, 0.92, hair) * 0.8 * hairs * B.w); n += across * ((fine - 0.5) * 0.6 * hairs);
    }
    Look l = Plain(c, normalize(n)); l.gloss = C.y; l.wrap = 0.26; l.fuzz = 0.30 + 0.55 * B.w;
    float valley = lerp(0.70, 1 - 0.86 * smoothstep(0.0, 1.0, o.deep), plies); l.ao = valley; l.albedo *= lerp(float3(0.55, 0.42, 0.36), 1, sqrt(valley)); return l;
}

/// How much light gets down between the strands of a strap: high = how far above the middle of the strand, in radii.
float Between(float high) { return lerp(0.20, 1, smoothstep(0.10, 0.98, high)); }

/// Chalk on the twine: rubbed off the crests of the fibres, with a thin dark edge. d = metres from the middle of the line, w = half as wide.
void Chalk(inout Look l, float d, float w, float amount, float grain, float px)
{
    float soft = max(px, w * 0.10), wob = (grain - 0.5) * w * 0.35, in1 = 1 - smoothstep(w - soft, w + soft, abs(d) + wob), ink = (1 - smoothstep(w * 1.45 - soft, w * 1.45 + soft * 2, abs(d) + wob)) * (1 - in1);
    l.albedo = lerp(l.albedo, l.albedo * 0.16, ink * amount); float k = in1 * amount * (0.86 + 0.14 * grain); l.albedo = lerp(l.albedo, float3(0.93, 0.89, 0.78), k); l.ao = lerp(l.ao, 1, k * 0.6); l.emit += float3(0.93, 0.89, 0.78) * k * 0.16; l.gloss *= 1 - k;
}
#endif
