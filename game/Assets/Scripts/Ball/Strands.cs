using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>One knot of a strand: where it lies at rest, where it wants to be, where it is and where it was a step ago.</summary>
    public struct Knot
    {
        public float3 rest,
            goal,
            pos,
            was;
        public float left, // metres to the cut, along the strand
            light,
            free; // 0 glued to the ball .. 1 the very tip
    }

    /// <summary>
    /// One strap as a bundle of round strands. Every strand is two halves that meet at the cut, with the knots close together there. Lays them out, moves the
    /// ones that are cut (a light rope simulation in fixed steps: springs towards the way a slack end hangs, and lengths that stay) and wraps tubes around them.
    /// </summary>
    [BurstCompile]
    struct StrandJob : IJob
    {
        public struct Vert
        {
            public float3 pos; // in the middle of the strand
            public half4 along, // and the radius
                up; // and the light
            public float2 way; // metres along, how free
        }

        /// <summary>What never changes: strand, corner, ply (0: all three) and how far along a tuft.</summary>
        public static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4, 0),
            new(VertexAttribute.Tangent, VertexAttributeFormat.Float16, 4, 0),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 0),
        };
        public const int Rings = 18; // of one half of a strand
        public const int Tuft = 5; // rings of a loose ply, the last one closes it
        public const float Step = 1 / 120f;

        public Lay s;
        public int rings,
            sides;
        public bool lay, // put everything to rest first
            relight, // only find out again how much light there is
            join, // it was a ribbon a moment ago: start from its shape
            loose;

        [ReadOnly]
        public NativeArray<Lay> all;

        [ReadOnly]
        public NativeArray<int> near;
        public int2 range;
        public NativeArray<Knot> knots;

        [ReadOnly]
        public NativeArray<float> cutFor; // per strand: for how many seconds it has been cut, below 0: it is whole
        public NativeArray<bool> kick; // per strand: it was cut just now
        public int steps;
        public float part, // between the last two steps
            strain;
        public float3 eye;

        // the pull
        public float pull; // below 0: nobody pulls
        public float dt;
        public float3 hand;

        [WriteOnly]
        public NativeArray<Vert> verts;
        public NativeArray<float> busy; // out: how far the fastest knot moved in the last step

        int At(int strand, int half, int ring) => (strand * 2 + half) * rings + ring;

        public void Execute()
        {
            if (lay || relight)
                Rest();
            if (pull >= 0)
                Reel();
            else
            {
                Aim();
                for (int i = 0; i < steps; i++)
                    Move();
            }
            for (int k = 0; k < s.n; k++)
                Wrap(k);
        }

        // ---- at rest ---------------------------------------------------------------------------------------------------------------
        float U(int k) => (k + 0.5f) / s.n * 2 - 1;

        /// <summary>Where a whole strand lies on the ball, v along the strap.</summary>
        float3 Lie(int k, float at, out float u, out float v)
        {
            float u0 = U(k),
                sway = Lay.Odd(s.id, k, 1) * 6.28f;
            v = at;
            u = u0 + (s.Wander(u0, v) + 0.10f * sin(v * 7 + sway)) * 2 / s.n;
            var p = s.Core(u, v);
            return p + normalize(p) * ((Lay.Odd(s.id, k, 2) - 0.5f) * 0.016f + 0.007f * sin(v * 5.3f + sway * 2));
        }

        void Rest()
        {
            for (int k = 0; k < s.n; k++)
            {
                for (int h = 0; h < 2; h++)
                {
                    float far = h == 0 ? -1 : 1,
                        reach = abs(s.cutV - far) * s.Half;
                    for (int r = 0; r < rings; r++)
                    {
                        float left = reach * pow(1 - r / (rings - 1f), 1.8f);
                        var p = Lie(k, s.cutV + far * left / s.Half, out var u, out var v);
                        var light = RibbonJob.Shade(all, near, range, p, s.Top(u, v));
                        if (!lay)
                        {
                            var old = knots[At(k, h, r)];
                            old.light = light;
                            knots[At(k, h, r)] = old;
                            continue;
                        }
                        knots[At(k, h, r)] = new Knot
                        {
                            rest = p,
                            goal = p,
                            pos = p,
                            was = p,
                            left = left,
                            light = light,
                        };
                    }
                }
            }
        }

        // ---- cut ends ----------------------------------------------------------------------------------------------------------------
        Curl CurlOf(int k, float reach)
        {
            float a = Lay.Odd(s.id, k, 3),
                b = Lay.Odd(s.id, k, 4),
                c = Lay.Odd(s.id, k, 5);
            if (loose)
            {
                var m = Curl.Loose(reach, U(k), s.across.y);
                m.length *= lerp(0.90f, 1.10f, a);
                m.turn *= lerp(0.88f, 1.15f, b);
                m.weight *= lerp(0.85f, 1.15f, c);
                m.lean += (a - 0.5f) * 0.35f;
                return m;
            }
            return new Curl
            {
                length = min(lerp(0.28f, 0.46f, a), reach * 0.8f),
                turn = lerp(0.8f, 1.6f, b),
                weight = 0.15f,
                lean = (c - 0.5f) * 1.2f,
            };
        }

        void Aim()
        {
            for (int k = 0; k < s.n; k++)
            for (int h = 0; h < 2; h++)
            {
                bool cut = cutFor[k] >= 0;
                var root = knots[At(k, h, 0)];
                float far = h == 0 ? -1 : 1;
                var curl = cut ? CurlOf(k, root.left) : default;
                var mean = Curl.Loose(root.left, U(k), s.across.y);
                SlackEnd walk = default,
                    from = default;
                bool free = false;
                float3 before = root.rest,
                    start = before,
                    way = 0;
                float left = root.left,
                    whole = left;
                for (int r = 0; r < rings; r++)
                {
                    var i = At(k, h, r);
                    var n = knots[i];
                    if (!cut || r == 0 || n.left >= curl.length)
                    {
                        n.goal = n.pos = n.was = n.rest;
                        n.free = 0;
                    }
                    else
                    {
                        if (!free)
                        {
                            free = true;
                            whole = left;
                            way = n.rest - before;
                            walk = new SlackEnd(before, way, left, curl);
                            from = new SlackEnd(before, way, left, mean);
                        }
                        n.goal = walk.Next(left - n.left, n.left);
                        n.free = saturate(1 - n.left / whole);
                        if (join)
                            n.pos = n.was = loose ? from.Next(left - n.left, n.left) : n.goal;
                        if (kick[k])
                        {
                            var up = normalize(n.rest);
                            float hard = loose ? lerp(2.2f, 4.2f, Lay.Odd(s.id, k, 6)) : lerp(1.8f, 3.6f, Lay.Odd(s.id, k, 6));
                            var go = (up * hard + s.along * far * hard * 0.75f + s.across * (Lay.Odd(s.id, k, 7 + h) - 0.5f) * 2.4f) * n.free;
                            n.was -= go * Step;
                        }
                    }
                    left = n.left;
                    before = n.rest;
                    knots[i] = n;
                }
            }
            for (int k = 0; k < s.n; k++)
                kick[k] = false;
        }

        void Move()
        {
            float most = 0;
            float stiff = loose ? 0.010f : 0.030f,
                keep = loose ? 0.955f : 0.925f;
            for (int k = 0; k < s.n; k++)
            {
                if (cutFor[k] < 0)
                    continue;
                for (int h = 0; h < 2; h++)
                {
                    for (int r = 1; r < rings; r++)
                    {
                        var i = At(k, h, r);
                        var n = knots[i];
                        if (n.free <= 0)
                            continue;
                        var v = (n.pos - n.was) * keep;
                        var m = length(v);
                        if (m > 0.09f)
                            v *= 0.09f / m;
                        n.was = n.pos;
                        n.pos += v + (n.goal - n.pos) * (stiff * lerp(5f, 1f, sqrt(n.free)));
                        knots[i] = n;
                    }
                    for (int again = 0; again < 2; again++)
                    for (int r = 1; r < rings; r++)
                    {
                        var i = At(k, h, r);
                        var n = knots[i];
                        if (n.free <= 0)
                            continue;
                        var b = knots[i - 1];
                        var d = n.pos - b.pos;
                        float m = max(length(d), 1e-5f),
                            off = (m - length(n.goal - b.goal)) / m;
                        if (b.free > 0)
                        {
                            b.pos += d * (off * 0.3f);
                            n.pos -= d * (off * 0.7f);
                            knots[i - 1] = b;
                        }
                        else
                            n.pos -= d * off;
                        knots[i] = n;
                    }
                    for (int r = 1; r < rings - 1; r++) // twine is stiff: no kinks
                    {
                        var i = At(k, h, r);
                        var n = knots[i];
                        if (n.free <= 0)
                            continue;
                        var (b, e) = (knots[i - 1], knots[i + 1]);
                        n.pos += (n.goal - (b.goal + e.goal) * 0.5f - (n.pos - (b.pos + e.pos) * 0.5f)) * 0.35f;
                        knots[i] = n;
                    }
                    for (int r = 1; r < rings; r++)
                    {
                        var i = At(k, h, r);
                        var n = knots[i];
                        if (n.free <= 0)
                            continue;
                        // not into the player's face
                        var e = n.pos - eye;
                        var m = length(e);
                        const float face = 0.75f;
                        if (m < face)
                            n.pos += normalizesafe(e, normalize(n.rest)) * ((face - m) * 0.12f);
                        float low = lerp(length(n.rest), max(length(n.rest), 8.98f), saturate(n.free * 4)),
                            high = length(n.pos);
                        if (high < low)
                            n.pos *= low / high;
                        most = max(most, lengthsq(n.pos - n.was));
                        knots[i] = n;
                    }
                }
            }
            busy[0] = sqrt(most);
        }

        // ---- coming off --------------------------------------------------------------------------------------------------------------
        /// <summary>
        /// Hauls the strap in: the slack ends first, then it peels off the ball towards its ends, taut between there and the hand, and all of it runs together in the hand.
        /// The knots, which lay close together at the cut, spread out evenly on the way: now the bend is somewhere else.
        /// </summary>
        void Reel()
        {
            for (int k = 0; k < s.n; k++)
            for (int h = 0; h < 2; h++)
            {
                float late = Lay.Odd(s.id, k, 9) * 0.10f + (h == 0 ? 0 : 0.04f),
                    t = saturate((pull - late) / (1 - 0.14f)),
                    reach = knots[At(k, h, 0)].left,
                    off = reach * 1.06f * smoothstep(0.02f, 0.66f, t), // so much of it has left the ball
                    tip = smoothstep(0, 0.46f, t),
                    tail = t < 0.60f ? 0 : smoothstep(0.60f, 1, t),
                    even = smoothstep(0, 0.35f, t),
                    side = h == 0 ? -1 : 1;
                float turn = Lay.Odd(s.id, k, 10) * 6.28f;
                // the place where it is coming off just now, and which way it lies there
                float v = clamp(s.cutV + side * min(off, reach) / s.Half, -1, 1);
                var edge = Lie(k, v, out _, out _);
                var up = normalize(edge);
                var on = normalizesafe(edge - Lie(k, v - side * 0.06f, out _, out _), s.along * side);
                var root = lerp(edge, hand, tail);
                for (int r = 0; r < rings; r++)
                {
                    var i = At(k, h, r);
                    var n = knots[i];
                    float x = 1 - r / (rings - 1f);
                    n.left = reach * lerp(pow(x, 1.8f), x, even);
                    if (n.left < off)
                    {
                        float w = saturate(n.left / max(off, 0.05f)); // 0 at the tip, 1 where it still holds
                        var end = lerp(lerp(n.pos, n.rest, 0.2f), hand, tip);
                        float far = distance(root, end);
                        var near = lerp(end, root, 0.3f) + up * (0.06f + 0.16f * far) * (1 - tail);
                        var down = root - on * (0.34f * far) * (1 - tail) + up * (0.05f * far * (1 - tail)); // it comes down flat onto the ball
                        var p = lerp(lerp(lerp(end, near, w), lerp(near, down, w), w), lerp(lerp(near, down, w), lerp(down, root, w), w), w);
                        // a wave runs along it, and the strands wind around each other on the way
                        float calm = w * (1 - w) * 4 * (1 - tail),
                            wave = sin(w * 7 - t * 17 + s.id) * 0.13f * calm;
                        var bundle = s.across * sin(turn + w * 4) + s.at * cos(turn + w * 4);
                        p += s.across * wave + up * (wave * 0.6f) + bundle * (0.035f * (1 - w) + 0.07f * calm);
                        n.goal = p;
                        n.free = 1;
                        n.was = n.pos;
                        n.pos = lerp(n.pos, p, 1 - exp(-dt * lerp(26, 60, t)));
                    }
                    else if (n.free <= 0)
                        n.pos = n.rest = Lie(k, s.cutV + side * n.left / s.Half, out _, out _);
                    knots[i] = n;
                }
                for (int r = 1; r < rings - 1; r++) // no corners
                {
                    var i = At(k, h, r);
                    var n = knots[i];
                    if (n.free <= 0)
                        continue;
                    n.pos = lerp(n.pos, (knots[i - 1].pos + knots[i + 1].pos) * 0.5f, 0.45f * even);
                    knots[i] = n;
                }
            }
            busy[0] = 1;
        }

        // ---- tubes -------------------------------------------------------------------------------------------------------------------------
        float3 Now(Knot n) => pull >= 0 ? n.pos : lerp(n.was, n.pos, part);

        void Wrap(int k)
        {
            float phase = Lay.Phase(s.id, k),
                girth = lerp(0.94f, 1.05f, Lay.Odd(s.id, k, 8));
            bool cut = cutFor[k] >= 0 || pull >= 0;
            for (int h = 0; h < 2; h++)
            {
                float side = h == 0 ? 1 : -1; // which way the tip points
                var before = Now(knots[At(k, h, 0)]);
                var up = normalize(before);
                int o = At(k, h, 0) * sides;
                float3 pos = before,
                    way = s.along;
                float radius = 0,
                    along = 0;
                for (int r = 0; r < rings; r++)
                {
                    var n = knots[At(k, h, r)];
                    pos = Now(n);
                    var next =
                        r < rings - 1 ? Now(knots[At(k, h, r + 1)])
                        : cut ? pos
                        : Now(knots[At(k, 1 - h, rings - 2)]);
                    var go = normalizesafe(next - before, way * side) * side;
                    // a round strand cannot bend tighter than it is thick
                    way = r == 0 ? go : normalizesafe(lerp(way, go, saturate(distance(pos, before) / (radius * 0.8f))), go);
                    if (n.free <= 0)
                        up = normalize(pos);
                    up = normalizesafe(up - way * dot(up, way), normalize(pos));
                    float v = s.cutV - side * n.left / s.Half;
                    along = s.cutV * s.Half - side * n.left;
                    radius = s.Radius(v) * girth * (1 - 0.07f * strain * (cut ? 0 : 1));
                    if (pull >= 0)
                        radius *= lerp(1, 0.62f, smoothstep(1.6f, 0.2f, distance(pos, hand)));
                    var vert = new Vert
                    {
                        pos = pos,
                        along = new half4((half3)way, (half)radius),
                        up = new half4((half3)up, (half)lerp(n.light, 1, saturate(n.free * 5))),
                        way = float2(along, n.free),
                    };
                    for (int j = 0; j < sides; j++)
                        verts[o++] = vert;
                    before = pos;
                }
                Fray(k, h, pos, way, up, radius, along, phase, side, cut);
            }
        }

        /// <summary>At the cut the three plies come apart.</summary>
        void Fray(int k, int h, float3 end, float3 way, float3 up, float radius, float along, float phase, float side, bool cut)
        {
            int o = (s.n * 2 * rings + (k * 2 + h) * 3 * Tuft) * sides;
            float open =
                    pull >= 0 ? 1
                    : cut ? smoothstep(0, 0.22f, cutFor[k] + 0.02f)
                    : 0,
                len = lerp(0.055f, 0.105f, Lay.Odd(s.id, k, 11 + h)) * (0.4f + 0.6f * open);
            var out2 = cross(way, up);
            for (int p = 0; p < 3; p++)
            {
                float a = phase + s.turns * along + p * 2.0943951f,
                    wide = lerp(0.30f, 0.85f, Lay.Odd(s.id, k * 3 + p, 13 + h)) * open;
                var dir = up * cos(a) + out2 * sin(a);
                for (int r = 0; r < Tuft; r++)
                {
                    float t = min(r / (Tuft - 2f), 1);
                    var pos = end + way * side * (len * t * (1 - 0.25f * wide * t) - radius * 0.35f) + dir * (radius * 0.52f + len * wide * t * t * 0.8f);
                    var go = normalize(way * side * (1 - 0.5f * wide * t) + dir * (wide * t * 1.6f));
                    var vert = new Vert
                    {
                        pos = cut ? pos : end,
                        along = new half4((half3)(go * side), (half)(cut ? radius * lerp(0.50f, 0.62f, t) : 0)),
                        up = new half4((half3)normalize(dir - go * dot(dir, go)), (half)1),
                        way = float2(along + side * len * t, 1),
                    };
                    for (int j = 0; j < sides; j++)
                        verts[o++] = vert;
                }
            }
        }
    }
}
