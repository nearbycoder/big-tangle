Shader "Big Tangle/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Town.hlsl"
            struct In { float4 pos : POSITION; }; struct Mid { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            Mid Vert(In v) { Mid o; o.pos = TransformObjectToHClip(v.pos.xyz); o.d = v.pos.xyz; return o; }
            float Stars(float3 d, float n, float rare) { float3 q = d * n, i = floor(q), f = q - i - 0.5; float h = Hash3(i); float3 o = (float3(Hash3(i + 7), Hash3(i + 13), Hash3(i + 29)) - 0.5) * 0.6; float s = saturate(1 - length(f - o) * 7); return step(rare, h) * s * s * (0.65 + 0.35 * sin(_Time.y * (1.5 + h * 4) + h * 90)); }
            half4 Frag(Mid i) : SV_Target
            {
                float3 d = normalize(i.d), c = SkyColor(d); float s = dot(d, _BT_SunDir.xyz), day = 1 - _BT_Night; c += _BT_SunColor.rgb * _BT_SunColor.a * smoothstep(0.9985, 0.9991, s) * lerp(1.6, 2.6 * lerp(0.5, 1, saturate(_BT_SunDir.y * 2.6 - 0.2)), day); c += _BT_SunColor.rgb * pow(saturate(s), 220) * 0.5;
                // high thin clouds, brushed sideways
                if (d.y > 0.02) { float2 p = d.xz / (d.y + 0.16); float2 q = p * float2(0.9, 2.6) + _Time.y * 0.004; float n = Noise2(q) * 0.5 + Noise2(q * 2.3 + 5) * 0.3 + Noise2(q * 5.1) * 0.2; float k = smoothstep(0.55, 0.85, n) * smoothstep(0.02, 0.2, d.y) * smoothstep(0.95, 0.4, d.y); c = lerp(c, lerp(_BT_SkyLow.rgb, _BT_SunColor.rgb * 0.42 + _BT_SkyMid.rgb * 0.55, 0.6), k * lerp(0.55, 0.18, _BT_Night)); }
                if (_BT_Stars > 0.01)
                {
                    float up = smoothstep(0.0, 0.25, d.y), b = dot(d, normalize(float3(0.5, 0.35, -0.8))), band = exp(-b * b * 14); float dust = Noise3(d * 5) * 0.6 + Noise3(d * 13) * 0.4;
                    c += up * _BT_Stars * (Stars(d, 60, 0.962) * 1.7 + Stars(d, 120, 0.94) * 0.7 * float3(0.8, 0.9, 1.2) + Stars(d, 200, lerp(0.97, 0.86, band)) * 0.5 + band * smoothstep(0.35, 0.9, dust) * float3(0.10, 0.09, 0.20));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
