// The straps on the outside. uv = metres across and along, uv2 = number of the strap and how far along it (-1..1, or -2 once it is coming off).
// Colour: r damage, g cut, b tint, a just hurt.
Shader "Big Tangle/Twine"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #pragma target 3.5
        struct In { float3 pos : POSITION; float3 n : NORMAL; float4 state : COLOR; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Town.hlsl"
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float4 state : COLOR; float2 uv : TEXCOORD2; float2 info : TEXCOORD3; };
            Mid Vert(In v)
            {
                Mid o; float t = saturate(_BT_Tension - 0.45), id = v.info.x; float shake = sin(_Time.y * 52 + id * 7 + v.uv.y * 5) * 0.030 * t * t; shake += v.state.a * sin(_Time.y * 80 + v.uv.y * 6) * 0.05; shake += v.state.g * sin(_Time.y * 9 + id) * 0.028 * step(-1.5, v.info.y) * abs(v.info.y);
                o.world = TransformObjectToWorld(v.pos + v.n * shake); o.pos = TransformWorldToHClip(o.world); o.n = v.n; o.state = v.state; o.uv = v.uv; o.info = v.info; return o;
            }
            half4 Frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                const float s = 0.112; float id = round(i.info.x), v = i.info.y, px = max(length(fwidth(i.uv)) * 0.7, 1e-5); bool peel = v < -1.5; float u = i.uv.x / s + sin(i.uv.y * 2.3 + id) * 0.14 + 40.5, k = floor(u), d = frac(u) - 0.5, h = Hash2(float2(k, id)), seen = saturate(s / (px * 3.0) - 0.5);
                if (!peel) { clip(0.90 + 0.11 * h - abs(v)); float nick = i.state.r * 0.30 * (0.4 + h); clip(h > i.state.r * 1.15 || i.state.r < 0.02 ? 1 : abs(i.uv.y + (h - 0.5) * 0.3) - nick); } // strands snap one by one
                float ply = abs(frac(i.uv.y / 0.115 + d * 1.5 + h * 5) - 0.5) * 2, round = saturate(1 - d * d * 3.6); float3 n = normalize(i.n) * (front ? 1 : -1);
                float3 tw = lerp(float3(0.812, 0.643, 0.408), float3(0.910, 0.784, 0.556), i.state.b); tw = lerp(tw, float3(0.66, 0.46, 0.26), step(0.80, h) * 0.8); tw = lerp(tw, float3(0.96, 0.88, 0.70), step(h, 0.12) * 0.7); float fibre = lerp(1, 0.74 + 0.5 * Noise2(float2(i.uv.y * 55 + d * 22, u * 5 + id)), saturate(0.03 / px - 0.3));
                float hairs = saturate(0.0075 / px - 0.8), twist = i.uv.y / 0.115 + d * 1.5; fibre *= lerp(1, 0.62 + 0.76 * Noise2(float2(twist * 11 + id, d * 15 - i.uv.y * 9 + h * 40)), hairs); // the single hairs, once you are close
                Look l = Plain(ToLinear(tw) * lerp(0.88, (0.50 + 0.62 * smoothstep(0.0, 0.5, ply)) * fibre, seen) * (0.86 + 0.26 * h), n); l.gloss = 0.05; l.fuzz = 0.55; l.wrap = 0.28;
                // which way is across the strap? ask the derivatives
                float3 px3 = ddx(i.world), py3 = ddy(i.world); float2 ux = ddx(i.uv), uy = ddy(i.uv); float det = ux.x * uy.y - uy.x * ux.y; float3 side = (px3 * uy.y - py3 * ux.y) * (det < 0 ? -1 : 1); side = dot(side, side) > 1e-12 ? normalize(side) : 0; l.normal = normalize(n + side * (d * 1.9 * seen));
                float edge = saturate(1 - abs(i.uv.x) / 0.60); float shade = lerp(0.42, 1, smoothstep(0.0, 0.20, edge)) * lerp(1, 0.5, peel ? 0 : smoothstep(0.75, 1.0, abs(v))); l.ao = shade * lerp(0.45, 1, round); l.albedo *= lerp(0.45, 1, round) * lerp(0.7, 1, shade); if (!front) l.albedo *= 0.55;
                float hover = step(abs(_BT_Hover - id), 0.5) * step(-1.5, v), pulse = 0.5 + 0.5 * sin(_Time.y * 5.5 + id * 0.7); float3 warm = float3(1.0, 0.72, 0.30);
                l.emit = l.albedo * (hover * 0.32 + i.state.g * (0.22 + 0.34 * pulse)) + warm * (i.state.g * pulse * 0.035 + i.state.a * 0.10); float red = smoothstep(0.62, 1.15, _BT_Tension); l.emit += float3(1, 0.2, 0.06) * red * (1 - round) * (0.5 + 0.5 * sin(_Time.y * 11 + id)) * 0.35;
                return half4(Hazed(Lit(l, i.world), i.world), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex SVert
            #pragma fragment ShFrag
            #include "Shadow.hlsl"
            ShMid SVert(In v) { ShMid o; o.pos = ShadowPos(TransformObjectToWorld(v.pos), v.n); return o; }
            ENDHLSL
        }
    }
}
