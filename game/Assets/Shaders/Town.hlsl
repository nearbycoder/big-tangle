// Light, haze and noise for everything in Big Tangle. No textures anywhere.
#ifndef BT_TOWN_INCLUDED
#define BT_TOWN_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _BT_SkyTop, _BT_SkyMid, _BT_SkyLow, _BT_SunDir, _BT_SunColor, _BT_AmbSky, _BT_AmbSide, _BT_AmbGround, _BT_Haze; // rgb linear. _BT_Haze.a = density
float _BT_Night, _BT_Tension, _BT_Stars, _BT_Snow;
#define BT_LIGHT 0.36   // URP divides by pi, this look does not

// ---- noise ----------------------------------------------------------------------------------------------------------------
float Hash1(float p) { p = frac(p * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
float Hash2(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Hash3(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float Noise2(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + 1), f.x), f.y); }
float Noise3(float3 p)
{
    float3 i = floor(p), f = p - i; f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + 1), f.x), f.y), f.z);
}
float4 _BT_Out; // the power cut in the film "Sold": x = 1 and everything further than y metres from the ball is dark. All zero: every lamp burns
float Power(float3 w) { float r = length(w.xz); return 1 - _BT_Out.x * smoothstep(-1.2, 1.2, r - _BT_Out.y) * step(r, 150); }
float4 _BT_Wound, _BT_WoundAlong, _BT_WoundAcross; // the bitten strap: where the hole is and how dark it is; along and across it, divided by half its size, and the number of the strap
/// How much light gets down through that hole to whatever lies under the strap.
float Wounded(float3 w)
{
    if (_BT_Wound.w <= 0) return 1; float3 d = w - _BT_Wound.xyz, c = float3(0, 8.4, 0); float deep = distance(_BT_Wound.xyz, c) - distance(w, c);
    return 1 - _BT_Wound.w * smoothstep(-0.03, 0.05, deep) * smoothstep(1.35, 0.75, abs(dot(d, _BT_WoundAlong.xyz))) * smoothstep(1.35, 0.75, abs(dot(d, _BT_WoundAcross.xyz)));
}
float3 ToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
/// The eight colours of wool, the same as in Loose.cs.
float3 WoolColor(float i)
{
    i = floor(fmod(abs(i), 8.0));
    float3 c = i < 1 ? float3(0.886, 0.282, 0.180) : i < 2 ? float3(0.949, 0.694, 0.204) : i < 3 ? float3(0.122, 0.561, 0.557) : i < 4 ? float3(0.949, 0.608, 0.706)
             : i < 5 ? float3(1.000, 0.941, 0.824) : i < 6 ? float3(0.545, 0.298, 0.525) : i < 7 ? float3(0.957, 0.498, 0.361) : float3(0.604, 0.847, 0.737);
    return ToLinear(c);
}

// ---- sky and haze ------------------------------------------------------------------------------------------------------------
float3 SkyColor(float3 d)
{
    float h = d.y; float3 c = lerp(_BT_SkyLow.rgb, _BT_SkyMid.rgb, smoothstep(-0.02, 0.16, h)); c = lerp(c, _BT_SkyTop.rgb, smoothstep(0.06, 0.62, h)); c = lerp(c, _BT_AmbGround.rgb * 1.1, smoothstep(0.0, -0.35, h));
    float s = saturate(dot(d, _BT_SunDir.xyz)); return c + _BT_SunColor.rgb * (pow(s, 6) * 0.10 + pow(s, 40) * 0.16) * (1 - _BT_Night * 0.7);
}
float3 Hazed(float3 c, float3 world)
{
    float3 to = world - _WorldSpaceCameraPos; float m = length(to); float k = 1 - exp(-max(m - 10, 0) * _BT_Haze.a * lerp(1.25, 0.55, saturate(world.y / 40)));
    float s = saturate(dot(to / max(m, 0.01), _BT_SunDir.xyz)); return lerp(c, _BT_Haze.rgb + _BT_SunColor.rgb * pow(s, 8) * 0.10, k);
}

// ---- light ---------------------------------------------------------------------------------------------------------------------
struct Look { float3 albedo, normal, emit; float ao, wrap, gloss, metal, fuzz; };
Look Plain(float3 albedo, float3 normal) { Look l; l.albedo = albedo; l.normal = normal; l.emit = 0; l.ao = 1; l.wrap = 0.12; l.gloss = 0.2; l.metal = 0; l.fuzz = 0.1; return l; }
float3 Ambient(float3 n) { float3 c = lerp(_BT_AmbSide.rgb, _BT_AmbSky.rgb, saturate(n.y)); return lerp(c, _BT_AmbGround.rgb, saturate(-n.y)); }

float3 Lit(Look l, float3 world)
{
    float3 n = l.normal, v = normalize(_WorldSpaceCameraPos - world); float nv = saturate(dot(n, v));
    if (_BT_Snow > 0.001) { float s = saturate((n.y - 0.75 + _BT_Snow * 0.55 + (Noise3(world * 2.3) - 0.5) * 0.5) * 3) * saturate(_BT_Snow * 1.5); l.albedo = lerp(l.albedo, float3(0.80, 0.86, 0.95), s); l.emit *= 1 - s * 0.7; l.metal *= 1 - s; } // the finale: snow in the desert
#if defined(BT_NOSHADOW)
    Light sun = GetMainLight(); sun.shadowAttenuation = 1;
#else
    Light sun = GetMainLight(TransformWorldToShadowCoord(world, false), world, half4(1, 1, 1, 1), true, false);
#endif
    float nl = dot(n, sun.direction), d = saturate((nl + l.wrap) / (1 + l.wrap)), shade = lerp(1, sun.shadowAttenuation, saturate(1 - l.wrap * 0.25)); float3 sunc = sun.color * BT_LIGHT;
    float3 diffuse = sunc * (d * shade) + Ambient(n) * l.ao; float power = exp2(2 + l.gloss * 8); float3 h = normalize(sun.direction + v); float3 spec = sunc * (pow(saturate(dot(n, h)), power) * l.gloss * (0.35 + l.gloss) * shade * step(0, nl));
    uint count = GetAdditionalLightsCount(); float3 lamps = 0;
    for (uint i = 0u; i < count; i++)
    {
        Light a = GetAdditionalLight(i, world); float k = a.distanceAttenuation; if (k < 0.0004) continue; float3 c = a.color * (k * BT_LIGHT); float al = dot(n, a.direction);
        lamps += c * (saturate((al + l.wrap) / (1 + l.wrap)) * lerp(0.35, 1, l.ao)); spec += c * (pow(saturate(dot(n, normalize(a.direction + v))), power) * l.gloss * (0.35 + l.gloss) * step(0, al));
    }
    float most = dot(lamps, float3(0.3, 0.5, 0.2)) / 1.8; diffuse += lamps * rsqrt(1 + most * most); // right under a lamp nothing burns out
    float3 r = reflect(-v, n); float f = pow(1 - nv, 4); float3 mirror = SkyColor(r) * l.ao * lerp(0.15, 1, l.ao) + Ambient(r) * 0.12;
    float3 c = l.albedo * diffuse * (1 - l.metal * 0.72) + spec * lerp(1, l.albedo * 2.2, l.metal);
    c += mirror * l.albedo * l.metal * (0.55 + 0.5 * f); c += mirror * l.gloss * l.gloss * (1 - l.metal) * (0.05 + 0.55 * f) * l.ao;
    c += (l.albedo * 0.7 + 0.3 * Ambient(float3(0, 1, 0))) * l.fuzz * pow(1 - nv, 2.5) * (Ambient(n) * l.ao * 0.9 + sunc * shade * 0.45 * saturate(nl + 0.6));
    return c + l.emit;
}
#endif
