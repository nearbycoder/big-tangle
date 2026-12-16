// Silk and light. _Kind: 0 a ribbon of light, 1 the web in the hollow, 2 the grown Pearl, 3 a band of the cocoon while it unwinds, 4 a soft shell of light, 5 a glass dome, 6 paper that is easy to see at night.
Shader "Big Tangle/Silk"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1) _Kind ("Kind", Float) = 0 _Glow ("Glow", Float) = 1 _Show ("How much of it is there", Range(0, 1)) = 1 _Cut ("Where a band ends (metres)", Float) = 1000 _Flow ("Speed of the light", Float) = 1
        [Enum(Off, 0, On, 1)] _Write ("Write depth", Float) = 0 [Enum(Off, 0, Front, 1, Back, 2)] _Side ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Blend One OneMinusSrcAlpha ZWrite [_Write] Cull [_Side]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Prop.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Tint; float _Kind, _Glow, _Show, _Cut, _Flow, _Write, _Side; CBUFFER_END
            float4 _SilkStep[6]; // ripples in the web: x, z, age, strength
            Mid Vert(In v) { if (_Kind > 2.5 && _Kind < 3.5) v.pos.xyz -= v.n * (0.05 * smoothstep(0.5, 0.0, _Cut - v.uv.y)); return Place(v); } // a band gets thin where it lets go

            /// uv.x = -1..1 across, uv.y = metres along. A bundle of fine threads with light running through them.
            half4 Ribbon(Mid i)
            {
                float x = i.uv.x, y = i.uv.y, t = _Time.y * _Flow; float body = saturate(1 - x * x); float wave = Noise2(float2(y * 0.9 - t * 0.6, 3)) * 2 - 1;
                float threads = 0.5 + 0.5 * sin(x * 15 + wave * 4 + sin(y * 1.7 + t) * 1.5); threads = lerp(threads, 0.5, saturate(fwidth(x) * 6)); float spark = pow(saturate(Noise2(float2(y * 5 - t * 3.5, x * 2.5))), 6) * 2.4, pulse = 0.75 + 0.25 * sin(y * 2.2 - t * 4);
                float core = pow(body, 6), near = saturate((length(i.world - _WorldSpaceCameraPos) - 0.22) * 1.6), a = i.col.a * _Show * near; float3 c = ToLinear(i.col.rgb) * _Tint.rgb * _Glow;
                float k = body * (0.22 + 0.45 * threads * pulse) + core * 0.35 + spark * body; return half4(Hazed(c * k, i.world) * a, a * body * 0.22);
            }
            /// uv = metres from the middle. Something like a spider's idea of a floor.
            half4 Web(Mid i)
            {
                float2 p = i.uv; float r = length(p), a = atan2(p.y, p.x); float sway = sin(a * 3 + _Time.y * 0.7) * 0.02, ray = abs(frac(a / 6.28318 * 22 + sin(r * 4) * 0.05) - 0.5) / 22 * 6.28318 * r; float ring = abs(frac(r * 4.2 + a / 6.28318 + sway + 0.06 * sin(a * 22)) - 0.5) / 4.2; float px = max(fwidth(p.x) + fwidth(p.y), 0.001);
                float ripple = 0, lift = 0; for (int q = 0; q < 6; q++) { float4 s = _SilkStep[q]; float d = length(p - s.xy), f = s.z * 2.6; float w = exp(-pow((d - f) * 4.5, 2)) * s.w * exp(-s.z * 1.7); ripple += w; lift += exp(-d * d * 7) * s.w * exp(-s.z * 3); }
                float thread = smoothstep(0.011 + px, 0.0, ray) * step(0.12, r) * 0.8 + smoothstep(0.009 + px, 0.0, ring); float edge = smoothstep(2.35, 1.7, r), hum = 0.6 + 0.4 * sin(_Time.y * 1.7 - r * 2); float k = thread * (0.16 + 0.14 * hum + ripple * 1.5 + lift * 0.8) + ripple * 0.10 + lift * 0.05 + 0.014;
                float near = saturate((length(i.world - _WorldSpaceCameraPos) - 0.3) * 1.4); float3 c = lerp(float3(1.0, 0.80, 0.52), float3(1.0, 0.93, 0.80), saturate(ripple + lift)) * _Tint.rgb * _Glow; return half4(c * k * edge * _Show * near, saturate(thread * 0.18 + 0.03) * edge * _Show * near);
            }
            half4 Frag(Mid i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_Kind < 0.5) return Ribbon(i);
                if (_Kind < 1.5) return Web(i);
                if (_Kind > 5.5) { Look p = Plain(ToLinear(i.col.rgb) * _Tint.rgb, normalize(i.n) * (front ? 1 : -1)); p.wrap = 0.7; p.gloss = 0.1; p.emit = p.albedo * _Glow; return half4(Hazed(Lit(p, i.world), i.world), 1); }
                if (_Kind > 4.5) { float3 n = normalize(i.n) * (front ? 1 : -1), v = normalize(_WorldSpaceCameraPos - i.world); float rim = pow(1 - saturate(dot(n, v)), 2.5); float3 h = normalize(_BT_SunDir.xyz + v); float3 c = SkyColor(reflect(-v, n)) * (0.10 + rim * 0.8) + pow(saturate(dot(n, h)), 90) * _BT_SunColor.rgb * 2 + _Tint.rgb * (_Glow * rim * 0.35); return half4(c * _Show, (0.05 + rim * 0.35) * _Show); }
                if (_Kind > 3.5) { float3 v = normalize(_WorldSpaceCameraPos - i.world); float rim = 1 - abs(dot(normalize(i.n), v)); float swirl = Noise3(i.world * 1.6 + float3(0, -_Time.y * 0.8 * _Flow, 0)); float k = (pow(rim, 2.2) * 0.9 + 0.10 + swirl * 0.22) * _Show; return half4(ToLinear(i.col.rgb) * _Tint.rgb * _Glow * k, k * 0.25); }
                i.n *= front ? 1 : -1; Mid s = i; if (_Kind > 2.5) s.uv = i.uv * float2(2.6, 0.22); Look l = Dress(s, _Tint); l.emit /= max(1, lerp(0.18, 1, _BT_Night) * 1.5); /* fine threads along the band */ float hum = 0.5 + 0.5 * sin(_Time.y * 1.7 - i.uv.y * 1.2);
                if (_Kind > 2.5) // a band: gone from its loose end up to _Cut, and glowing where it lets go
                {
                    float left = _Cut - i.uv.y; clip(left); float edge = saturate(1 - left / 0.45); l.albedo = lerp(l.albedo, ToLinear(i.col.rgb) * _Tint.rgb * 0.75, 0.45) * lerp(0.5, 1, i.col.a); l.gloss = 0.5; l.fuzz = 1; l.wrap = 0.5; l.emit += l.albedo * (_Glow * (0.20 + 0.18 * hum)) + float3(1.0, 0.50, 0.20) * (edge * edge * edge * 1.9 * _Show); return half4(Hazed(Lit(l, i.world), i.world), 1);
                }
                // wings: light runs outward through the veins, and the moon shines through
                float wing = saturate((i.fx.x - 0.2) * 8) * saturate((0.5 - i.fx.x) * 12), far = length(i.uv); float run = pow(0.5 + 0.5 * sin(far * 1.7 - _Time.y * 2.1 * _Flow), 5); l.wrap = lerp(l.wrap, 0.9, wing); l.fuzz = 0.9;
                l.emit += l.albedo * _Glow * lerp(0.35, 0.42 + 0.75 * run, wing); float3 c = Hazed(Lit(l, i.world), i.world); float a = lerp(1, 0.90, wing) * _Show; return half4(c * a, a);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SVert
            #pragma fragment SFrag
            #include "Shadow.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Tint; float _Kind, _Glow, _Show, _Cut, _Flow, _Write, _Side; CBUFFER_END
            struct SIn { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID }; struct SMid { float4 pos : SV_POSITION; float y : TEXCOORD0; };
            SMid SVert(SIn v) { SMid o; UNITY_SETUP_INSTANCE_ID(v); o.pos = ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.n)); o.y = v.uv.y; return o; }
            half4 SFrag(SMid i) : SV_Target { if (_Kind > 2.5) clip(_Cut - i.y); return 0; }
            ENDHLSL
        }
    }
}
