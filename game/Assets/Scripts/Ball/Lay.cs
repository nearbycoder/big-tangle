using Unity.Collections;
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

        public static Color Ply(int kind, bool odd) => odd ? All[kind].odd : All[kind].tone;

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
            cutU,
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

        /// <summary>Does it lie over something in this direction from the centre, whose top is at `height`?</summary>
        public bool Covers(float3 q, float height)
        {
            if (abs(dot(q, across)) * BallShape.R > wid * 0.5f || dot(q, at) < 0.9f)
                return false;
            float a = atan2(dot(q, along), dot(q, at)) * BallShape.R / Half;
            if (abs(a) > 0.97f)
                return false;
            float c = asin(clamp(dot(q, across), -1, 1)) * BallShape.R / HalfWidth(a);
            return abs(c) < 1 && Top(c, a) > height;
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

    /// <summary>
    /// In which order the strands of a strap give way. First a group around the place where the player looked at the first bite, then its neighbours on the side the shears
    /// come from, out to that edge, then the others. So the ones that are through always lie together. Twine.shader works out the same.
    /// </summary>
    public readonly struct Order
    {
        readonly int n,
            group;
        readonly bool flip;

        /// <summary>The first strand of the group that goes first.</summary>
        public readonly int Low;

        /// <summary>u: where the first bite comes, across the strap. flip: the shears come from the side of the last strand.</summary>
        public Order(int n, float u, bool flip)
        {
            this.n = n;
            this.flip = flip;
            group = max(1, (int)round(n / 3f));
            Low = clamp((int)round((u * 0.5f + 0.5f) * n - group * 0.5f), 0, n - group);
        }

        /// <summary>The strand that goes as number i.</summary>
        public int this[int i]
        {
            get
            {
                if (i < group) // from the middle of the group outwards
                    return Low + (group - 1) / 2 + ((i & 1) == 1 ? (i + 1) / 2 : -i / 2);
                i -= group;
                int above = Low + group;
                if (flip)
                    return above + i < n ? above + i : Low - 1 - (i - (n - above));
                return i < Low ? Low - 1 - i : above + (i - Low);
            }
        }

        /// <summary>How many strands are through at this damage.</summary>
        public static int Through(int n, float damage) =>
            damage >= 1 ? n
            : damage < 0.004f ? 0
            : clamp((int)round(damage * n), 1, n - 1);

        /// <summary>The middle of the strands that go as numbers from..to, across the strap, -1..1. If they lie on both sides of the wound: the larger part of them.</summary>
        public float Middle(int from, int to)
        {
            float best = 0,
                sum = 0;
            int most = 0,
                many = 0,
                low = 0,
                high = 0;
            for (int i = from; i < to; i++)
            {
                int k = this[i];
                if (many > 0 && (k < low - 1 || k > high + 1))
                    many = 0;
                if (many == 0)
                {
                    sum = 0;
                    low = high = k;
                }
                low = min(low, k);
                high = max(high, k);
                sum += k;
                if (++many <= most)
                    continue;
                most = many;
                best = sum / many;
            }
            return (best + 0.5f) / n * 2 - 1;
        }
    }

    /// <summary>
    /// One half of a loose strap as a whole: the line its middle follows from where the ball still holds it to its end, and how the strands lie around that line. It bends
    /// in one plane, in one wide arc, from the way it lay into the way it hangs: down along the ball, a little away from it, or over itself if it stood upwards. The strands
    /// gather into a hank of two layers on the way. Everything is a function of the time since the strap gave way, so it looks the same at every frame rate.
    /// </summary>
    public struct Hank
    {
        public struct Node
        {
            public float3 pos,
                side,
                up;
        }

        public const int Nodes = 22;
        public const float Rest = 60, // seconds after which nothing moves any more
            Tight = 0.62f; // how close the strands come together
        const float Ground = -8.4f + 0.12f;

        /// <summary>So many metres of it are loose.</summary>
        public float slack;
        float arc, // so long is the bend
            angle,
            toward, // how far the width of the strap lies in the plane of the bend
            step;
        NativeArray<Node> nodes;

        /// <summary>How much of this half could come loose if nothing lay across it.</summary>
        public static float Most(in Lay s, float far)
        {
            float reach = abs(s.cutV - far) * s.Half;
            return min(1.45f, max(reach - 0.26f * s.Half, reach * 0.5f));
        }

        /// <summary>How much of this half can come loose: the straps that lie across it hold it down. far: which half, -1 or 1.</summary>
        public static float Held(in Lay s, float far, NativeArray<Lay> all, NativeArray<int> near, int2 range)
        {
            float most = Most(s, far);
            for (float l = 0.35f; l < most; l += 0.09f)
            {
                float v = s.cutV + far * l / s.Half;
                for (int i = range.x; i < range.x + range.y; i++)
                {
                    var b = all[near[i]];
                    if (!b.on || b.cut || b.grow < 0.5f)
                        continue;
                    int on = 0; // what only touches an edge does not hold it
                    for (int side = -1; side <= 1; side++)
                        if (b.Covers(normalize(s.Dir(side * 0.55f, v)), s.Top(side * 0.55f, v)))
                            on += side == 0 ? 2 : 1;
                    if (on > 1)
                        return max(0.35f, l - 0.06f);
                }
            }
            return most;
        }

        /// <summary>t: seconds since the strap gave way. held: see Held. room: Nodes of them, they are written here. eye: a place at which the end must not point.</summary>
        public Hank(in Lay s, float far, float held, float t, NativeArray<Node> room, float3 eye = default)
        {
            nodes = room;
            slack = min(1.1f, held);
            arc = angle = toward = 0;
            float3 root = default,
                up = default,
                ahead = default,
                over = default;
            float fold = 0;
            for (int again = 0; again < 2; again++)
            {
                float v = s.cutV + far * slack / s.Half;
                root = s.Core(0, v);
                ahead = normalize(s.Core(0, v - far * 0.03f) - s.Core(0, v + far * 0.03f));
                up = normalize(root);
                up = normalize(up - ahead * dot(up, ahead));
                var down = float3(0, -1, 0);
                down -= up * dot(down, up);
                float beside = dot(down, s.across),
                    to = abs(beside) > 0.08f ? sign(beside)
                    : Lay.Odd(s.id, 0, 21) > 0.5f ? 1
                    : -1;
                down = normalize(down - ahead * 0.06f);
                var hang = normalize(down + up * (0.10f + 0.34f * saturate(-up.y)));
                float turn = acos(clamp(dot(ahead, hang), -1, 1));
                // what hangs straight down already swings aside a little, away from the other half, so that the gap opens
                hang = normalize(hang + s.across * (0.50f * smoothstep(1.2f, 0.2f, turn) * to));
                turn = acos(clamp(dot(ahead, hang), -1, 1));
                fold = smoothstep(1.85f, 2.8f, turn);
                over = hang - ahead * dot(hang, ahead) + up * lerp(0.06f, 0.75f, fold);
                // too short to fold over itself: it flops aside instead of pointing at the player
                float stiff = fold * smoothstep(0.95f, 0.65f, held);
                over = normalize(lerp(over, s.across * to + up * 0.42f, stiff));
                over = normalize(over - ahead * dot(over, ahead));
                fold *= 1 - stiff;
                toward = dot(s.across, over);
                float round = s.HalfWidth(v) * Tight * abs(toward) + 0.19f + 0.08f * abs(dot(up, over));
                angle = min(turn * lerp(0.76f, 0.92f, fold), held / (1.5f * round));
                arc = max(0.05f, 1.5f * round * angle);
                slack = clamp(arc + lerp(0.52f, 0.30f, fold), min(0.5f, held), held);
            }
            step = slack * 1.6f / (Nodes - 1);
            float sway = t - 0.14f,
                swing = sway <= 0 ? 0 : 0.30f * exp(-2.5f * sway) * sin(5.6f * sway),
                aside = sway <= 0 ? 0 : 0.17f * exp(-2.3f * sway) * sin(4.1f * sway),
                hop = 1.0f * exp(-8f * t) * sin(min(15f * t, 60));
            var axis = cross(ahead, over);
            float upOver = dot(up, over),
                upAxis = dot(up, axis),
                sideAxis = dot(s.across, axis),
                low = length(root),
                high = max(low, 9.03f + 0.20f * fold),
                climb = 1 / max(0.5f, (high - low) * 2.6f);
            // a cut end that looks the player in the face is all dots and plates: it turns aside, rather down than up
            float3 away = default;
            float turned = 0;
            if (lengthsq(eye) > 0)
            {
                float a = angle * (1 - (1 + 10 * t) * exp(-10 * t)) + swing;
                sincos(a, out float sn, out float cs);
                var tip = normalize(cs * ahead + sn * over + (upOver * (cs * over - sn * ahead) + upAxis * axis) * (hop + aside));
                var sight = normalizesafe(eye - root - (ahead + tip) * (slack * 0.5f), up);
                turned = Soft((1.1f - acos(clamp(dot(tip, sight), -1, 1))) / 1.1f) * 1.1f;
                away = tip + float3(0, -0.5f, 0);
                away -= sight * dot(away, sight);
                away -= up * min(0, dot(away, up));
                away = normalizesafe(away, s.across);
            }
            var pos = root;
            for (int i = 0; i < Nodes; i++)
            {
                float at = i * step,
                    x = saturate(at / slack),
                    own = t - max(0, slack - at) * 0.07f,
                    fall = own <= 0 ? 0 : 1 - (1 + 10 * own) * exp(-10 * own),
                    a = angle * Soft(at / arc) * fall + swing * x;
                sincos(a, out float sn, out float cs);
                var bent = cs * over - sn * ahead;
                var go = cs * ahead + sn * over;
                var n = upOver * bent + upAxis * axis;
                go = normalize(go + n * (hop * x * sqrt(x) + aside * x));
                if (turned > 0)
                {
                    sincos(turned * x * sqrt(x), out sn, out cs);
                    go = normalize(go * cs + normalizesafe(away - go * dot(away, go)) * sn);
                }
                n = normalize(n - go * dot(n, go));
                if (i > 0)
                    pos += go * step;
                float r = length(pos),
                    floor = lerp(low, high, Soft(at * climb));
                if (r < floor)
                    pos *= floor / r;
                pos.y = max(pos.y, Ground);
                nodes[i] = new Node
                {
                    pos = pos,
                    side = Beside(toward * bent + sideAxis * axis, go),
                    up = n,
                };
            }
        }

        static float3 Beside(float3 side, float3 go)
        {
            float wide = length(side);
            return normalizesafe(side - go * dot(side, go)) * wide;
        }

        static float Soft(float x)
        {
            x = saturate(x);
            return x * x * (3 - 2 * x);
        }

        /// <summary>How far along the middle line a strand gets with `go` metres of its own, when it lies `off` metres beside it: shorter on the outside of the bend, farther on the inside.</summary>
        public float Along(float at, float go, float off)
        {
            for (int i = 0; i < 2; i++)
            {
                float x = saturate(at / arc),
                    round = angle * 6 * x * (1 - x) / arc;
                at += go * 0.5f / max(0.22f, 1 - round * off * toward * Gathered(at));
            }
            return at;
        }

        /// <summary>1 where the strands lie as wide as on the ball.</summary>
        public static float Gathered(float at) => lerp(1, Tight, Soft(at / 0.55f));

        /// <summary>A place in the hank: at metres from where it holds, off metres beside its middle, high metres above.</summary>
        public float3 Point(float at, float off, float high)
        {
            float x = clamp(at / step, 0, Nodes - 1.001f);
            int i = min((int)x, Nodes - 2);
            x = at / step - i;
            var (a, b) = (nodes[i], nodes[i + 1]);
            return lerp(a.pos, b.pos, x) + lerp(a.side, b.side, min(x, 1)) * (off * Gathered(at)) + lerp(a.up, b.up, min(x, 1)) * (high * Soft(at / 0.45f));
        }

        /// <summary>How much longer or shorter a strand is than it was: it has lost its tension, most of all a short piece, and the ones outside in the bend reach a little farther down.</summary>
        public float Stretch(float across) => lerp(0.66f, 0.93f, smoothstep(0.35f, 0.85f, slack)) - 0.13f * across * toward * saturate(angle);
    }
}
