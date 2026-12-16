// Soft light you can see: cones under lamps, halos round bulbs, fireflies, the big stars and the moon. All in one mesh, added to the picture, only at night.
// Vertex: COLOR = colour and strength, TEXCOORD0 = -1..1 across (cones: across, down), TEXCOORD1 = kind and size, NORMAL = cone wall, or a random number.
Shader "Big Tangle/Cone"
{
    Properties { _Power ("Strength", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Blend One One ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Town.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Power; CBUFFER_END
            struct In { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 how : TEXCOORD1; };
            struct Mid { float4 pos : SV_POSITION; float3 col : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 n : TEXCOORD2; nointerpolation float kind : TEXCOORD3; };
            Mid Vert(In v)
            {
                Mid o; float kind = floor(v.how.x + 0.5), size = v.how.y, k = _BT_Night, t = _Time.y, seed = v.n.x; float3 eye = _WorldSpaceCameraPos, world = TransformObjectToWorld(v.pos.xyz), right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz; bool sky = false;
                if (kind > 0.5 && kind < 1.5) { float3 to = eye - world; float m = length(to); world += to / max(m, 0.1) * min(0.35, m * 0.3); size *= 1 + 0.03 * sin(t * 7 + seed * 40); k *= saturate(m * 0.8 - 0.3); }               // halo
                else if (kind > 1.5 && kind < 2.5) { world = eye + normalize(v.pos.xyz) * 800; size *= 800; k = _BT_Stars * (0.65 + 0.35 * sin(t * (1 + seed * 3) + seed * 70)); sky = true; }                                          // star
                else if (kind > 2.5 && kind < 3.5) { float a = t * (0.25 + seed * 0.3) + seed * 60; world += float3(sin(a) * 1.5, sin(a * 1.7 + 2) * 0.45, cos(a * 0.8 + 4) * 1.5); k *= smoothstep(0.1, 0.9, sin(t * (1.1 + seed) + seed * 90)); } // firefly
                else if (kind > 3.5) { world = eye + _BT_SunDir.xyz * 800; size *= 800; k = smoothstep(0.55, 1, _BT_Night); sky = true; }                                                                                             // moon
                if (kind > 0.5) world += (right * v.uv.x + up * v.uv.y) * size;
                o.col = ToLinear(v.col.rgb) * (v.col.a * 2 * k * _Power); if (!sky) o.col *= exp(-length(world - eye) * _BT_Haze.a * 0.7) * Power(world);
                o.world = world; o.uv = v.uv; o.kind = kind; o.n = TransformObjectToWorldNormal(v.n); o.pos = TransformWorldToHClip(world);
                #if UNITY_REVERSED_Z
                if (sky) o.pos.z = o.pos.w * 1e-6;
                #else
                if (sky) o.pos.z = o.pos.w * 0.999999;
                #endif
                return o;
            }
            half4 Frag(Mid i) : SV_Target
            {
                if (i.kind < 0.5) { float3 to = _WorldSpaceCameraPos - i.world; float m = length(to), f = abs(dot(normalize(i.n), to / max(m, 0.01))); float dust = 0.75 + 0.5 * Noise3(i.world * 1.4 + float3(0, -_Time.y * 0.12, _Time.y * 0.07)); return half4(i.col * (f * f * pow(saturate(1 - i.uv.y), 1.6) * saturate(m * 0.6 - 0.4) * dust), 1); }
                float d = length(i.uv);
                if (i.kind > 3.5) // the moon, which looks a little like something wound by hand
                {
                    float e = max(fwidth(d), 0.001), disc = smoothstep(0.56, 0.56 - e * 1.5, d), halo = saturate(1 - d); float2 q = i.uv / 0.56; float3 s = float3(q, sqrt(saturate(1 - dot(q, q)))); float sea = smoothstep(0.42, 0.62, Noise3(s * 2.1 + 3.7)), wound = 0.5 + 0.5 * sin(s.y * 34 + s.x * 13 + sin(s.x * 5) * 3);
                    float3 c = i.col * disc * (0.80 + 0.2 * s.z) * lerp(1, 0.66, sea) * lerp(0.93, 1.03, wound); return half4(c + i.col * halo * halo * halo * 0.16 * (1 - disc), 1);
                }
                float soft = saturate(1 - d); return half4(i.col * (soft * soft * 0.55 + pow(soft, 6) * 1.6), 1);
            }
            ENDHLSL
        }
    }
}
