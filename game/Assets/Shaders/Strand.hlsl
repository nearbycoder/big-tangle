// The shape of the real strands (StrandJob in Strands.cs) for the strands themselves and for the chalk around them.
#ifndef BT_STRAND_INCLUDED
#define BT_STRAND_INCLUDED
struct In { float3 pos : POSITION; float4 along : NORMAL; float4 up : TANGENT; float4 code : COLOR; float2 way : TEXCOORD0; };
// along.w = radius, up.w = light, code = strand, corner, ply (1..3 in a frayed end), how far along it; way = metres along the strap, how free (0 glued .. 1 the tip)

/// Where the middle of the strand is after everything that moves without the processor: rising, shaking, waving.
float3 Middle(In v, float number, float4 form, float4 shove, float turnsPerHalf, float tension)
{
    float3 p = v.pos, up = v.up.xyz, side = cross(v.along.xyz, up); float k = v.code.x * 255, free = v.way.y, far = abs(v.way.x * turnsPerHalf), t = _Time.y;
    p += up * (form.x * (1 - smoothstep(0.45, 0.95, far))); float3 d = p - shove.xyz; p += normalize(p) * (shove.w * exp(-dot(d, d) * 0.8) * (1 + 0.55 * sin(k * 2.4 + shove.w * 60)));
    float s = free * free * form.z; p += (up * sin(t * 3.1 + number + k * 0.45 - free * 1.6) + side * (0.8 * sin(t * 2.3 + number * 2 + k * 0.8 - free * 1.2))) * s;
    float q = saturate(tension - 0.45); p += up * (sin(t * 52 + number * 7 + v.way.x * 5 + k) * 0.026 * q * q); return p;
}
float3 Corner(In v) { float a = v.code.y * 6.2831853; return v.up.xyz * cos(a) + cross(v.along.xyz, v.up.xyz) * sin(a); }
#endif
