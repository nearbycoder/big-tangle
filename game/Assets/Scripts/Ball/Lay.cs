using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>The sorts of twine on the ball: how many strands lie side by side, how steeply they are twisted, and their colours. The shaders get the same table.</summary>
    public static class Twines
    {
        struct Sort
        {
            public int strands; // side by side in one strap
            public float turns, // radians per metre; below zero: twisted the other way round
                fuzz,
                share; // how much of the ball
            public Color tone,
                odd; // the colour of two of the three plies, and of the third
            public float gloss;
        }

        static readonly Sort[] All =
        {
            new() // golden jute
            {
                strands = 8,
                turns = 14.5f,
                fuzz = 1,
                share = 0.34f,
                tone = new(0.870f, 0.680f, 0.385f),
                odd = new(0.815f, 0.610f, 0.325f),
                gloss = 0.05f,
            },
            new() // pale cotton
            {
                strands = 10,
                turns = 15.5f,
                fuzz = 0.55f,
                share = 0.18f,
                tone = new(0.910f, 0.840f, 0.695f),
                odd = new(0.865f, 0.785f, 0.625f),
                gloss = 0.03f,
            },
            new() // tarred
            {
                strands = 7,
                turns = 13.5f,
                fuzz = 0.7f,
                share = 0.16f,
                tone = new(0.560f, 0.365f, 0.215f),
                odd = new(0.490f, 0.305f, 0.175f),
                gloss = 0.22f,
            },
            new() // weathered, and twisted the other way
            {
                strands = 9,
                turns = -13f,
                fuzz = 1.2f,
                share = 0.13f,
                tone = new(0.745f, 0.665f, 0.530f),
                odd = new(0.665f, 0.590f, 0.470f),
                gloss = 0.03f,
            },
            new() // baker's twine, tomato
            {
                strands = 9,
                turns = 16f,
                fuzz = 0.45f,
                share = 0.11f,
                tone = new(0.950f, 0.865f, 0.700f),
                odd = new(0.850f, 0.235f, 0.140f),
                gloss = 0.05f,
            },
            new() // baker's twine, teal
            {
                strands = 9,
                turns = 15f,
                fuzz = 0.45f,
                share = 0.11f,
                tone = new(0.945f, 0.870f, 0.715f),
                odd = new(0.085f, 0.500f, 0.500f),
                gloss = 0.05f,
            },
        };
        public const int Most = 10; // strands in one strap

        public static int Strands(int kind) => All[kind].strands;

        public static float Turns(int kind) => All[kind].turns;

        public static float Share(int kind) => All[kind].share;

        /// <summary>The colour of a kind as a whole, for dust and flying bits.</summary>
        public static Color Tone(int kind) => Color.Lerp(All[kind].tone, All[kind].odd, 0.33f);

        /// <summary>Hands the table to the shaders.</summary>
        public static void Tell()
        {
            var a = new Vector4[All.Length];
            var b = new Vector4[All.Length];
            var c = new Vector4[All.Length];
            for (int i = 0; i < All.Length; i++)
            {
                var s = All[i];
                Color t = s.tone.linear,
                    o = s.odd.linear;
                a[i] = new Vector4(t.r, t.g, t.b, s.turns);
                b[i] = new Vector4(o.r, o.g, o.b, s.fuzz);
                c[i] = new Vector4(s.strands, s.gloss, 0, 0);
            }
            Shader.SetGlobalVectorArray("_BT_TwineA", a);
            Shader.SetGlobalVectorArray("_BT_TwineB", b);
            Shader.SetGlobalVectorArray("_BT_TwineC", c);
        }
    }

    /// <summary>How a strap lies on the ball, as plain numbers for the jobs. Everything is relative to the centre of the ball.</summary>
    public struct Lay
    {
        public float3 at,
            along,
            across;
        public float len,
            wid,
            lift,
            cutV,
            grow,
            damage,
            turns;
        public int id,
            n,
            kind;
        public bool on,
            cut,
            flip, // the shears come from the other side
            shown; // drawn as real strands at the moment, see StrapStage

        public float Half => len * 0.5f;

        public float HalfWidth(float v) => wid * 0.5f * (1 - 0.55f * v * v * v * v);

        /// <summary>Half as thick as one strand. They press into each other a little.</summary>
        public float Radius(float v) => HalfWidth(v) * 2 / n * 0.585f;

        /// <summary>How far from the centre of the ball the top of the twine is, u across -1..1, v along -1..1.</summary>
        public float Top(float u, float v) => Top(lift, u, v);

        public static float Top(float lift, float u, float v)
        {
            float uu = u * u,
                end = smoothstep(0.66f, 1f, abs(v));
            return lift + 0.085f * (1 - uu) - 0.10f * uu * uu - end * 0.55f;
        }

        public float3 Dir(float u, float v)
        {
            float a = v * len * 0.5f / BallShape.R,
                b = u * HalfWidth(v) / BallShape.R;
            return (at * cos(a) + along * sin(a)) * cos(b) + across * sin(b);
        }

        /// <summary>The middle of the strand that lies there.</summary>
        public float3 Core(float u, float v) => Dir(u, v) * (Top(u, v) - Radius(v));

        /// <summary>Strands never lie quite straight: how far all of them wander, in strands.</summary>
        public float Wander(float u, float v) => 0.30f * sin(v * 4.2f + id * 1.7f) * (1 - u * u);

        /// <summary>The peculiarities of one strand, 0..1.</summary>
        public static float Odd(int id, int k, float salt) => frac(sin((id * 13 + k) * 12.9898f + salt * 78.233f) * 43758.547f);

        /// <summary>How its plies are turned where it begins. The shaders use the same formula.</summary>
        public static float Phase(int id, int k) => frac((k + 1) * 0.381966f + id * 0.618034f) * 2 * PI;
    }

    /// <summary>How a cut end stands off the ball: how long it is, how far it curls outwards, how heavy it hangs and how much it leans to one side.</summary>
    public struct Curl
    {
        public float length,
            turn,
            weight,
            lean;

        /// <summary>How long the slack end of a loose strap is, for an end that reaches `reach` metres from the cut to where it goes under.</summary>
        public static float Slack(float reach) => clamp(reach * 0.52f, 0.55f, 1.25f);

        /// <summary>
        /// What a loose strap looks like, u across it. The strands that fall across the others on their way down (`over`: which side is up) stand off farther, so that
        /// they lie over them like a curtain.
        /// </summary>
        public static Curl Loose(float reach, float u, float over) =>
            new()
            {
                length = Slack(reach) * (1 + 0.15f * u * over),
                turn = 1 + 0.6f * u * over,
                weight = 1.5f,
                lean = u * 0.35f,
            };
    }

    /// <summary>Walks along a cut end from where it leaves the ball to its tip.</summary>
    public struct SlackEnd
    {
        float3 pos,
            along,
            up,
            side;
        Curl c;
        float from,
            low;
        const float Ground = -8.4f + 0.10f;

        public SlackEnd(float3 start, float3 along, float left, Curl c)
        {
            pos = start;
            up = normalize(start);
            this.along = normalize(along - up * dot(along, up));
            side = cross(this.along, up);
            this.c = c;
            from = max(left, 0.01f);
            low = length(start);
        }

        /// <summary>The next point, `left` metres before the tip.</summary>
        public float3 Next(float step, float left)
        {
            float x = saturate(1 - (left + step * 0.5f) / from),
                a = c.turn * x * (0.55f + 0.45f * x) * 1.35f;
            var d = along * cos(a) + (up * cos(c.lean) + side * sin(c.lean)) * sin(a);
            d.y -= c.weight * x * (1 + max(0, along.y)); // what points upwards falls over
            pos += normalizesafe(d, up) * step;
            var r = length(pos);
            var floor = lerp(low, max(low, 9.02f), saturate(x * 3));
            if (r < floor)
                pos *= floor / r;
            pos.y = max(pos.y, Ground);
            return pos;
        }
    }
}
