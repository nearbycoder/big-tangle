// The frayed ends of cut strands: every end comes apart into a dozen thin yarns that taper and droop. One mesh for all ends of a strap (StrandMesh.Frays); here each yarn finds its end and bends.
Shader "Big Tangle/Fray"
{
    Properties { _Kind ("Kind of twine", Float) = 0 _Number ("Number of the strap", Float) = 0 _Line ("Chalk line: metres, how much, 2 / length", Vector) = (0, 0, 0.5, 0) _Shove ("Shove: where, how much", Vector) = (0, 0, 0, 0) _Form ("Rise, swell, wave, chosen", Vector) = (0, 0, 0, 0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" } Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Rope.hlsl"
            #include "Strand.hlsl"
            float _Kind, _Number; float4 _Line, _Shove, _Form; float4 _Ends[60]; // 20 ends: where and how thick; then which way and how open; then up and the light
            struct Yarn { float3 at : POSITION; float4 code : COLOR; }; // along it 0..1, corner, which of them; code: end, number, the one in the middle
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; float4 color : TEXCOORD2; float2 way : TEXCOORD3; };
            Mid Vert(Yarn v)
            {
                Mid o = (Mid)0; int e = (int)(v.code.x * 255 + 0.5); float y = floor(v.code.y * 255 + 0.5), k = floor(e * 0.5), t = v.at.x; float4 end = _Ends[e], way = _Ends[20 + e], up = _Ends[40 + e]; int q = (int)(_Kind + 0.5);
                if (end.w <= 0) { o.pos = float4(2, 2, 2, 1); return o; } // this strand is whole
                float side = e % 2 == 0 ? 1 : -1, seed = e * 13.7 + _Number * 3.1; float3 a = way.xyz, b = cross(a * side, up.xyz); float h1 = Hash2(float2(y, seed)), h2 = Hash2(float2(y + 20, seed)), h3 = Hash2(float2(y + 40, seed)), h4 = Hash2(float2(y + 60, seed));
                float ply = fmod(y, 3), turn = RopePhase(_Number, k) + _BT_TwineA[q].w * 0.5 + ply * 2.0943951 + (floor(y / 3) - 2) * 0.36 + (h4 - 0.5) * 0.7, mid = v.code.z; float3 out1 = up.xyz * cos(turn) + b * sin(turn), aside = cross(a, out1);
                float open = way.w, r = end.w, len = lerp(0.095, 0.155, h2) * (0.35 + 0.65 * open), splay = lerp(lerp(0.02, 0.50, h3 * h3), 0.06, mid) * open, curl = (h4 - 0.5) * 1.1 * open + 0.3 * side;
                float3 down = float3(0, -1, 0); down -= a * dot(down, a); float sag = 0.40 * open;
                #define AT(x) (a * (len * (x) * cos(splay) - 0.06) + out1 * (r * lerp(0.20 + 0.66 * sqrt(h1), 0.1, mid) * (1 + 0.2 * (x)) + len * sin(splay) * (x) * (0.45 + 0.55 * (x))) + aside * (len * curl * (x) * (x) * 0.5) + down * (len * sag * (x) * (x)))
                float3 c = AT(t), go = normalize(AT(t + 0.04) - AT(t - 0.04)), n = normalize(cross(go, aside + 0.01)), m = cross(go, n); float corner = v.at.y * 6.2831853; n = n * cos(corner) + m * sin(corner);
                float3 p = end.xyz + (Moved(end.xyz, a * side, up.xyz, float2(_Line.x, 1), k, _Number, _Form, _Shove, _Line.z, _BT_Tension) - end.xyz) + c; float3 world = TransformObjectToWorld(p); float far = distance(world, _WorldSpaceCameraPos);
                float thick = lerp(0.0088, 0.0062, h2) * (r / 0.06) * lerp(1, 0.22, t * sqrt(t)); thick = max(thick, far * 0.0007);
                o.world = world + n * thick; o.pos = TransformWorldToHClip(o.world); o.n = n; o.way = float2(t, corner / 6.2831853 * 3 + h1 * 7);
                float3 tone = ply > 1.5 ? _BT_TwineB[q].rgb : _BT_TwineA[q].rgb; o.color = float4(tone * (0.82 + 0.30 * h4), lerp(0.30, 1, smoothstep(0.0, 0.65, t)) * up.w); return o;
            }
            half4 Frag(Mid i) : SV_Target
            {
                float fine = Noise2(float2(i.way.y * 3 + i.way.x * 2, i.way.x * 26 + i.way.y)); Look l = Plain(i.color.rgb * (0.78 + 0.40 * fine), normalize(i.n)); l.wrap = 0.35; l.fuzz = 0.12; l.gloss = 0.02; l.ao = i.color.a; l.albedo *= lerp(0.45, 1, i.color.a);
                l.emit += l.albedo * 0.05 * _Form.w; return half4(Hazed(Lit(l, i.world), i.world), 1);
            }
            ENDHLSL
        }
    }
}
