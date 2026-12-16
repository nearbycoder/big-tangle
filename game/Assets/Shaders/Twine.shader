// The straps on the outside of the ball from some metres away: thin ribbons on which the rope of Rope.hlsl is worked out, strand by strand, as if they were round.
// uv = strands across, metres along. uv1 = number + 512 * kind, where the cut is. Colour: damage, cut, which strand goes first (see Order in Lay.cs), just hurt. Normal.w = light, tangent = along, radius.
Shader "Big Tangle/Twine"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct In { float3 pos : POSITION; float4 n : NORMAL; float4 along : TANGENT; float4 state : COLOR; float2 uv : TEXCOORD0; float2 info : TEXCOORD1; };
        float3 Waved(In v, float id, float tension)
        {
            float t = _Time.y, q = saturate(tension - 0.45), free = v.state.g * saturate(1 - abs(v.uv.y - v.info.y) / 0.9); float3 p = v.pos + v.n.xyz * (sin(t * 52 + id * 7 + v.uv.y * 5) * 0.026 * q * q + v.state.a * sin(t * 80 + v.uv.y * 6) * 0.03);
            return p + v.n.xyz * (sin(t * 3.1 + id - free * 1.6) * 0.018 * free * free);
        }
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
            #include "Rope.hlsl"
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float4 n : TEXCOORD1; float4 along : TEXCOORD2; float4 state : COLOR; float2 uv : TEXCOORD3; float cut : TEXCOORD4; nointerpolation float2 who : TEXCOORD5; };
            Mid Vert(In v)
            {
                Mid o; float kind = floor(v.info.x / 512 + 0.001), id = v.info.x - kind * 512; o.world = TransformObjectToWorld(Waved(v, id, _BT_Tension)); o.pos = TransformWorldToHClip(o.world);
                o.n = v.n; o.along = v.along; o.state = v.state; o.uv = v.uv; o.cut = v.info.y; o.who = float2(id, kind); return o;
            }
            half4 Frag(Mid i) : SV_Target
            {
                float id = i.who.x, kind = i.who.y; int q = (int)(kind + 0.5); float n = _BT_TwineC[q].x, free = i.state.g * saturate(1.25 - abs(i.uv.y - i.cut) / 0.9), r = max(i.along.w, 0.01), w = r / 0.585;  float3 to = _WorldSpaceCameraPos - i.world; float m = length(to);
                float3 a = normalize(i.along.xyz), v = to / m, up = normalize(i.n.xyz - a * dot(a, i.n.xyz)), u = cross(up, a); bool under = dot(v, up) < 0; if (under) up = -up;
                float va = dot(v, a); float3 face = v - a * va; float vf = max(length(face), 0.05); face = normalize(face + up * 1e-4); float cu = dot(face, u), cn = max(dot(face, up), 0.12), s = cu < 0 ? -1 : 1;
                // the ray comes in from the side of the eye: which strand does it hit first?
                float x0 = clamp(i.uv.x, 0.001, n - 0.001), k = floor(x0), du = (x0 - k - 0.5) * w, j = clamp(floor((r * 0.90 / cn + du * s) / w), 0, 4); float k2 = clamp(k + j * s, 0, n - 1); du -= (k2 - k) * w; k = k2;
                // cut strands open up where the cut is
                float through = i.state.r < 0.004 ? 0 : clamp(floor(i.state.r * n + 0.5), 1, n - 1), low1 = floor(i.state.b * 255 + 0.5), flip = step(15.5, low1), many = floor(n / 3 + 0.5); low1 -= 16 * flip;
                float off1 = k - low1 - floor((many - 1) * 0.5), above = n - low1 - many, nth = k < low1 ? many + low1 - 1 - k + flip * above : k >= low1 + many ? k - low1 + (1 - flip) * low1 : off1 > 0 ? off1 * 2 - 1 : -off1 * 2; float torn = 0.10 * Hash2(float2(floor(x0 * 4), id * 3 + step(i.cut, i.uv.y))); if (i.state.g < 0.5 && nth < through) clip(abs(i.uv.y - i.cut) - 0.07 - 0.16 * Hash2(float2(k, id + step(i.cut, i.uv.y))) - torn); // ragged
                if (i.state.g > 0.5) clip(abs(i.uv.y - i.cut) - 0.22 * Hash2(float2(k, id + step(i.cut, i.uv.y))) - torn);
                float3 e1 = cross(a, face); float x = du * dot(u, e1) / r, slant = clamp(va / vf, -6, 6) * r, along = i.uv.y - du * cu / r * slant, px = max(length(fwidth(i.world)) * 0.6, 1e-5);
                Rope o = Twist(x, a, face, e1, up, along, slant, r, RopePhase(id, k), _BT_TwineA[q].w); if (free > 0.2) clip(o.open + 0.02); float strands = saturate(r * 1.7 / px - 0.7), xx = clamp(x, -0.99, 0.99);
                Look l = Twine(o, kind, id, k, r, a, normalize(lerp(up, normalize(xx * e1 + sqrt(1 - xx * xx) * face), strands)), px); float gap = saturate(-o.open * 9) * saturate(r * 1.1 / px - 0.9); l.ao *= 1 - 0.8 * gap; l.albedo *= 1 - 0.75 * gap;
                float side = abs(i.uv.x / n * 2 - 1), low = lerp(0.80, Between(dot(x * e1 + o.z * face, up)), strands) * lerp(1, 0.6, smoothstep(0.86, 1, side) * (1 - i.state.g)), light = i.n.w * Wounded(i.world);
                l.ao *= low * light; l.albedo *= lerp(0.16, 1, low) * lerp(0.50, 1, light); if (under) { l.albedo *= 0.6; l.ao *= 0.6; }
                float red = smoothstep(0.62, 1.15, _BT_Tension); l.emit += float3(1, 0.2, 0.06) * (red * (1 - low) * (0.5 + 0.5 * sin(_Time.y * 11 + id)) * 0.35);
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
            ShMid SVert(In v) { ShMid o; o.pos = ShadowPos(TransformObjectToWorld(v.pos + v.n.xyz * (v.along.w * 0.5)), v.n.xyz); return o; }
            ENDHLSL
        }
    }
}
