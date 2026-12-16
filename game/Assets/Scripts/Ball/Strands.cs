using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>Which twine goes where in the ball that a pulled strap winds itself into.</summary>
    public struct Skein
    {
        public const float Size = 0.16f; // of the finished one
        public const float From = 0.28f, // so far into the pull the first strand arrives
            Full = 0.80f,
            Pop = 0.94f; // from here on it swells until it bursts

        /// <summary>The share of the twine that is wound up, t: 0..1 through the pull.</summary>
        public static float Wound(float t) => smoothstep(From, Full, t);

        /// <summary>How big the ball is, in metres.</summary>
        public static float Radius(float t)
        {
            float x = Wound(t);
            return Size * pow(x, 0.4f) * (t < Pop ? 1 : 1 + 0.16f * sin((t - Pop) / (1 - Pop) * 2.2f));
        }
    }

    /// <summary>
    /// One strap as a bundle of round strands. Every strand is two halves that meet at the cut. Where a strand is depends on nothing but the time: since it was cut (its
    /// ends spring back and droop), since the strap gave way (the halves become two hanks, see Hank) and since somebody pulls (they run together and wind up). So there
    /// is nothing to simulate, nothing can explode or fold, and whatever rests costs nothing. Writes the rings from which the shader builds round ropes.
    /// </summary>
    [BurstCompile(FloatPrecision.Low, FloatMode.Fast, DisableSafetyChecks = true)]
    struct StrandJob : IJob
    {
        public struct Vert
        {
            public float3 pos; // in the middle of the strand
            public half4 along, // and the radius
                up; // and the light
            public float2 way; // metres along, how free
        }

        public static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4, 0),
            new(VertexAttribute.Tangent, VertexAttributeFormat.Float16, 4, 0),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 0),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1), // never changes: strand, corner
        };
        public const int Rings = 21, // of one half of a strand; the last one closes it
            Sides = 8,
            Lights = 9, // places along one half where the light is worked out
            Marks = 24; // places along one half where it is known how the strand lies
        public const float Wave = 0.55f; // so long after the strap gave way even the part that still holds shivers
        const float Near = 0.62f, // twine keeps that far from the eye
            Far = 0.98f;

        public Lay s;
        public int rings,
            sides,
            moving; // so many rings from the cut on are written, the others have not changed
        public bool relight, // something around it has changed
            fresh; // it is another strap now, or will be cut somewhere else

        [ReadOnly]
        public NativeArray<Lay> all;

        [ReadOnly]
        public NativeArray<int> near;
        public int2 range;
        public NativeArray<float> lights;
        public NativeArray<float3> marks; // how the whole strands lie

        [ReadOnly]
        public NativeArray<float> cutFor; // per strand: for how many seconds it has been cut, below 0: it is whole
        public NativeArray<float> held; // per half: how much of it can come loose, now and in the end; see Hank.Held
        public float since, // the strap gave way, below 0: it has not
            strain, // on those that are still whole
            last, // 0..1: the very last ones are about to give way
            clock,
            dt;
        public float3 eye,
            shun; // where the eye was when the strap gave way: no end comes to rest pointing there

        // the pull
        public float pull; // 0..1, below 0: nobody pulls
        public float3 hand;

        [WriteOnly]
        public NativeArray<Vert> verts;

        [WriteOnly]
        public NativeArray<float4> ends; // for the frayed ends, three for every half strand: where and how thick, which way and how open, up and the light
        public NativeArray<float> busy; // out: how near the twine is to the eye

        struct Half
        {
            public Hank now,
                late;
            public float far,
                reach,
                slack;

            // the pull
            public float off, // so many metres have left the ball
                wound,
                tail;
            public float3 edge, // where it is just coming off
                moved, // and how far the end has flown from there
                ahead, // and which way it lies there, towards the cut
                up,
                come, // how it arrives at the skein
                contact,
                axis,
                start, // the way through the air: from the skein to the ball
                bend1,
                bend2;
        }

        float U(int k) => (k + 0.5f) / s.n * 2 - 1;

        float Odd(int k, float salt) => Lay.Odd(s.id, k, salt);

        static float Soft(float x)
        {
            x = saturate(x);
            return x * x * (3 - 2 * x);
        }

        static float3 Bezier(float3 a, float3 b, float3 c, float3 d, float x)
        {
            var (p, q, r) = (lerp(a, b, x), lerp(b, c, x), lerp(c, d, x));
            return lerp(lerp(p, q, x), lerp(q, r, x), x);
        }

        /// <summary>Where a whole strand lies on the ball, v along the strap.</summary>
        float3 Lie(int k, float v, out float u)
        {
            float u0 = U(k),
                sway = Odd(k, 1) * 6.28f;
            u = u0 + (s.Wander(u0, v) + 0.10f * sin(v * 7 + sway)) * 2 / s.n;
            var p = s.Core(u, v);
            return p + normalize(p) * ((Odd(k, 2) - 0.5f) * 0.016f + 0.007f * sin(v * 5.3f + sway * 2));
        }

        int MarkAt(int k, int h, int i) => (k * 2 + h) * Marks + i;

        void Mark()
        {
            for (int k = 0; k < s.n; k++)
            for (int h = 0; h < 2; h++)
            for (int i = 0; i < Marks; i++)
                marks[MarkAt(k, h, i)] = Lie(k, lerp(s.cutV, h == 0 ? -1 : 1, i / (Marks - 1f)), out _);
        }

        /// <summary>The same from memory: l metres from the cut.</summary>
        float3 Lies(int k, int h, float l, float reach)
        {
            float x = saturate(l / reach) * (Marks - 1);
            int i = min((int)x, Marks - 2);
            return lerp(marks[MarkAt(k, h, i)], marks[MarkAt(k, h, i + 1)], x - i);
        }

        // ---- light -------------------------------------------------------------------------------------------------------------------
        int LightAt(int k, int h, int i) => (k * 2 + h) * Lights + i;

        void Relight()
        {
            for (int h = 0; h < 2; h++)
            {
                float far = h == 0 ? -1 : 1;
                held[h + 2] = Hank.Held(s, far, all, near, range);
                if (held[h] <= 0)
                    held[h] = held[h + 2];
                for (int k = 0; k < s.n; k++)
                {
                    for (int i = 0; i < Lights; i++)
                    {
                        float v = lerp(s.cutV, far, i / (Lights - 1f));
                        var p = Lie(k, v, out var u);
                        lights[LightAt(k, h, i)] = RibbonJob.Shade(all, near, range, p, s.Top(u, v));
                    }
                }
            }
        }

        float Light(int k, int h, float share)
        {
            float x = saturate(share) * (Lights - 1);
            int i = min((int)x, Lights - 2);
            return lerp(lights[LightAt(k, h, i)], lights[LightAt(k, h, i + 1)], x - i);
        }

        // ---- everything --------------------------------------------------------------------------------------------------------------
        public void Execute()
        {
            if (fresh)
                Mark();
            if (relight)
                Relight();
            var pos = new NativeArray<float3>(rings, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var left = new NativeArray<float>(rings, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var girth = new NativeArray<float>(rings, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var free = new NativeArray<float>(rings, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var rooms = new NativeArray<Hank.Node>(Hank.Nodes * 2, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            float closest = 99;
            for (int h = 0; h < 2; h++)
            {
                var b = new Half
                {
                    far = h == 0 ? -1 : 1,
                    reach = abs(s.cutV - (h == 0 ? -1 : 1)) * s.Half,
                    off = -1,
                };
                held[h] = abs(held[h + 2] - held[h]) < 0.004f ? held[h + 2] : lerp(held[h], held[h + 2], 1 - exp(-dt * 6));
                if (since >= 0)
                {
                    b.now = new Hank(s, b.far, held[h], since, rooms.GetSubArray(0, Hank.Nodes), shun);
                    b.late = since > 3 ? b.now : new Hank(s, b.far, held[h], max(0, since - 0.06f), rooms.GetSubArray(Hank.Nodes, Hank.Nodes), shun); // after that nothing sways any more
                    b.slack = b.now.slack;
                }
                if (pull >= 0)
                    Haul(ref b);
                for (int r = 0; r < rings; r++)
                    left[r] = Left(r, b);
                for (int k = 0; k < s.n; k++)
                {
                    Place(k, h, b, pos, left, girth, free, ref closest);
                    if (cutFor[k] >= 0 || pull >= 0)
                        Round(pos, girth, free);
                    Wrap(k, h, b, pos, left, girth, free);
                }
            }
            busy[0] = closest;
        }

        /// <summary>How many metres before the cut a ring lies. Close together at the cut while the ends droop there, more evenly once the strap is loose, and where the twine is in the air while it comes off.</summary>
        float Left(int r, in Half b)
        {
            float x = 1 - min(r / (rings - 2f), 1),
                dense = since < 0 ? 1.9f : lerp(1.9f, 1.25f, Soft(since / 0.2f)),
                at = b.reach * pow(x, dense);
            if (pull < 0)
                return at;
            float tip = max(0, b.wound - 0.24f),
                even = tip + (b.reach - tip) * x;
            return lerp(at, even, Soft(pull / 0.18f));
        }

        // ---- where the strands are ----------------------------------------------------------------------------------------------------
        void Place(
            int k,
            int h,
            in Half b,
            NativeArray<float3> pos,
            NativeArray<float> left,
            NativeArray<float> girth,
            NativeArray<float> free,
            ref float closest
        )
        {
            float u = U(k),
                cut = cutFor[k],
                own = lerp(0.94f, 1.05f, Odd(k, 8)) * (1 + 0.20f * u * u * u * u), // at the edge, where the strap bends down, they would part
                loose = since < 0 ? 0 : Soft(since / 0.14f),
                stretch = since < 0 ? 1 : lerp(1, b.now.Stretch(u), 1 - exp(-30 * since) * cos(min(since, 1) * 40)),
                lag = Odd(k, 9),
                along = 0;
            // the bitten end: springs back along itself, then hangs its head
            float end = min(lerp(0.34f, 0.48f, Odd(k, 3 + h)), b.reach * 0.7f),
                spring = cut < 0 ? 0 : 1 - exp(-11 * cut) * cos(min(cut, 2) * 19),
                back = lerp(0.12f, 0.19f, Odd(k, 5 + h)) * spring,
                droop = 0;
            float3 from = default,
                ahead = default,
                over = default;
            if (cut >= 0 && loose < 1)
            {
                from = Lies(k, h, end, b.reach);
                ahead = normalize(Lies(k, h, end - 0.05f, b.reach) - Lies(k, h, end + 0.05f, b.reach));
                var up = normalize(from);
                var down = float3(0, -1, 0);
                down -= up * dot(down, up);
                over = down + up * lerp(0.25f, 0.45f, Odd(k, 7)) + s.across * (0.5f * (Odd(k, 6 + h) - 0.5f));
                over = normalizesafe(over - ahead * dot(over, ahead), up);
                droop = lerp(0.55f, 0.95f, Odd(k, 10 + h)) * spring + 0.5f * exp(-9 * cut) * sin(min(cut, 2) * 24);
            }
            float late = Odd(k, 11) * 0.06f,
                go = pull < 0 ? 0 : Soft((pull - late) / 0.24f), // so far it follows the pull
                only = go < 1 ? -1 : lerp(b.wound + (b.off - b.wound) * 0.7f, b.reach + 1, floor(b.tail)); // and up to here nothing else matters any more
            sincos(k * 2.4f + h, out float turnSin, out float turnCos);
            int first = max(0, rings - moving - 1);
            float before = b.reach;
            for (int r = 0; r < rings; r++)
            {
                float l = left[r];
                float v = s.cutV + b.far * l / s.Half;
                if (since >= 0 && l < b.slack)
                    along = b.now.Along(along, (min(before, b.slack) - l) * stretch, u * s.HalfWidth(v));
                bool seen = r >= first;
                before = l;
                girth[r] = s.Radius(v) * own;
                free[r] = 0;
                if (!seen)
                    continue;
                if (l < only)
                {
                    free[r] = 1;
                    pos[r] = Reel(k, b, l, default, 1, float2(turnSin, turnCos), girth, r);
                    continue;
                }
                var p = Lies(k, h, l, b.reach);
                float loosely = 0;
                if (cut < 0)
                {
                    girth[r] *= 1 - 0.07f * strain - 0.30f * last * exp(-l * 1.2f);
                    if (last > 0)
                        p += normalize(p) * (0.012f * last * exp(-l * 2) * sin(clock * 190 + k * 2));
                }
                else if (loose < 1 && l < end)
                {
                    float x = (end - l) / end,
                        a = droop * x * x * 0.62f; // the mean of the way it has turned until here
                    sincos(a, out float sn, out float cs);
                    p = from + (ahead * cs + over * sn) * ((end - l) * (1 - back / end));
                    loosely = x;
                }
                if (since >= 0)
                {
                    if (since < Wave) // the jerk runs along the part that still holds
                    {
                        float x = l - since * 5.5f;
                        p += normalize(p) * (0.045f * exp(-x * x * 14 - since * 4) * saturate(1 - l / b.reach));
                    }
                    if (l < b.slack)
                    {
                        float off = u * s.HalfWidth(v),
                            high = ((k & 1) == 0 ? 0 : 1.4f * girth[r]) + 0.018f * sin(along * 4 + k * 2.1f);
                        off += 0.014f * sin(along * 5 + k * 3.7f) * Soft(along * 2);
                        var q = lerp(b.now.Point(along, off, high), b.late.Point(along, off, high), lag);
                        p = lerp(p, q, loose * Soft((b.slack - l) / 0.28f));
                        loosely = max(loosely * (1 - loose), (b.slack - l) / b.slack);
                    }
                }
                // not into the player's face
                var e = p - eye;
                float m = length(e);
                if (loosely > 0)
                    closest = min(closest, m);
                if (m < Far && loosely > 0)
                    p = eye + e * ((Near + (Far - Near) * pow(m / Far, Far / (Far - Near))) / max(m, 0.01f));
                if (go > 0 && l <= b.off + 0.001f) // a hair more: the last ring lies exactly at the end
                {
                    p = Reel(k, b, l, p, go, float2(turnSin, turnCos), girth, r);
                    loosely = max(loosely, go);
                }
                pos[r] = p;
                free[r] = saturate(loosely);
            }
        }

        /// <summary>Twine is stiff: walks along a strand and never lets it turn faster than in an arc of `Stiff` times its own radius. Where it had to leave its way it steers back.</summary>
        void Round(NativeArray<float3> pos, NativeArray<float> girth, NativeArray<float> free)
        {
            const float Stiff = 2.7f;
            int first = max(0, rings - moving - 1);
            var old = pos[min(first + 1, rings - 1)]; // where the ring before was meant to be
            for (int r = first + 2; r < rings - 1; r++)
            {
                var meant = pos[r];
                var off = pos[r - 1] - old;
                float go = distance(meant, old);
                if (free[r] > 0 && go > 1e-4f)
                {
                    var ahead = normalizesafe(pos[r - 1] - pos[r - 2], (meant - old) / go);
                    var want = meant - pos[r - 1] + (meant - old) * saturate(length(off) / go);
                    want = normalizesafe(want, ahead);
                    float most = min(go, distance(pos[r - 1], pos[r - 2])) / (Stiff * max(girth[r], 0.01f));
                    if (dot(want, ahead) < cos(min(most, PI)))
                    {
                        sincos(min(most, 1.2f), out float sn, out float cs);
                        want = ahead * cs + normalizesafe(want - ahead * dot(want, ahead), normalize(meant)) * sn;
                        pos[r] = pos[r - 1] + want * go;
                    }
                    else if (lengthsq(off) > 1e-6f)
                        pos[r] = pos[r - 1] + want * go;
                }
                old = meant;
            }
            pos[rings - 1] = pos[rings - 2];
        }

        // ---- coming off --------------------------------------------------------------------------------------------------------------
        /// <summary>What a half as a whole does while it is hauled in: it peels off the ball towards its end, the end flies after it, and all of it runs onto the skein.</summary>
        void Haul(ref Half b)
        {
            float t = pull;
            b.off = lerp(max(b.slack, 0.3f), b.reach, Soft(t / 0.42f));
            b.wound = min(b.off * 0.999f, b.reach * Skein.Wound(t));
            float v = s.cutV + b.far * b.off / s.Half,
                size = Skein.Radius(t);
            b.edge = s.Core(0, v);
            var up = b.up = normalize(b.edge);
            b.ahead = normalize(s.Core(0, v - b.far * 0.03f) - s.Core(0, v + b.far * 0.03f));
            // the end cannot be farther away than there is twine left
            float rest = b.reach - b.wound;
            b.tail = Soft((t - 0.40f) / 0.16f) * saturate(1 - 1.02f * rest / max(distance(hand, b.edge), 0.01f));
            b.come = normalizesafe(hand - b.edge, b.ahead);
            b.axis = normalizesafe(s.across - b.come * dot(s.across, b.come), up);
            b.contact = cross(b.come, b.axis) * size;
            // the end flies in on an arc
            b.moved = (hand + b.contact - b.edge) * b.tail + (up * 0.30f + s.across * (b.far * 0.22f)) * (sin(b.tail * PI) * min(1, rest / 0.6f));
            b.edge += b.moved;
            b.start = hand + b.contact;
            float air = distance(b.start, b.edge);
            b.bend1 = b.start - b.come * (air * 0.34f);
            b.bend2 = b.edge + b.ahead * (air * 0.30f * (1 - b.tail)) + up * (0.03f + 0.04f * air);
        }

        /// <summary>Where a strand is l metres from its cut end on its way to the skein. p: where it would be if nobody pulled, go: how much of that is over. turn: sine and cosine of where it lies in the bundle.</summary>
        float3 Reel(int k, in Half b, float l, float3 p, float go, float2 turn, NativeArray<float> girth, int r)
        {
            float size = Skein.Radius(pull),
                u = U(k),
                thick = girth[r];
            float3 q;
            if (l < b.wound)
            {
                // the last piece of it lies on the skein already and slips under the next turn
                float a = min((b.wound - l) / max(size, 0.03f), 2.2f);
                sincos(a, out float sn, out float cs);
                q = hand + (b.contact * cs + b.come * (size * sn)) * ((1 - 0.16f * a) * sqrt(1 - u * u * 0.38f)) + b.axis * (u * size * 0.62f);
                girth[r] = thick * 0.5f * (1 - smoothstep(0.9f, 1.4f, a)) * (1 - smoothstep(Skein.Full - 0.04f, Skein.Full + 0.04f, pull)); // it ends in there, and at last all of it is inside
            }
            else
            {
                float x = (l - b.wound) / max(b.off - b.wound, 0.01f),
                    wide = x * x * (3 - 2 * x) * (1 - b.tail);
                q = Bezier(b.start, b.bend1, b.bend2, b.edge, x);
                // flat where it comes off, round in the air, and a wave runs along it
                sincos(x * 3, out float sn, out float cs);
                float air = 4 * x * (1 - x);
                float together = 1 - 0.8f * b.tail * Soft(x * 3); // the ends fly in as one tuft
                q += lerp(b.axis * (u * size * 0.62f * together), s.across * (u * s.HalfWidth(0.5f) * together), wide);
                q += (s.across * (turn.y * cs - turn.x * sn) + b.up * (turn.x * cs + turn.y * sn)) * (0.045f * (1 - wide) * min(1, x * 6) * together);
                q += s.across * (0.07f * air * sin(x * 6 - pull * 15 + s.id + b.far * 0.5f));
                girth[r] = thick * lerp(lerp(0.5f, 0.75f, min(1, x * 8)), 1, wide);
                q = lerp(q, p + b.moved, Soft((x - 0.7f) / 0.3f) * (1 - b.tail)); // where it still lies on the ball, every strand has its own place
                // the last piece has no slack left for loops: it lays itself around the skein
                float lay = smoothstep(0.46f, 0.16f, b.reach - b.wound);
                if (lay > 0)
                {
                    sincos((b.wound - l) / max(size, 0.03f), out sn, out cs);
                    q = lerp(q, hand + (b.contact * cs + b.come * (size * sn)) * sqrt(1 - u * u * 0.38f) + b.axis * (u * size * 0.62f), lay);
                }
            }
            girth[r] = lerp(thick, girth[r], go);
            // on the way to the hand, too, it goes around the head
            q = lerp(p, q, go);
            var e = q - eye;
            float m = length(e);
            return m < 0.85f ? eye + normalizesafe(e, normalize(p)) * (0.5f + 0.35f * pow(m / 0.85f, 0.85f / 0.35f)) : q; // without a kink
        }

        /// <summary>Another strap lies over this place: a frayed end there would only stick out through it.</summary>
        bool Buried(float3 p)
        {
            float high = length(p);
            for (int i = range.x; i < range.x + range.y; i++)
            {
                var b = all[near[i]];
                if (b.on && !b.cut && b.grow > 0.5f && b.Covers(p / high, high))
                    return true;
            }
            return false;
        }

        // ---- tubes -------------------------------------------------------------------------------------------------------------------------
        void Wrap(int k, int h, in Half b, NativeArray<float3> pos, NativeArray<float> left, NativeArray<float> girth, NativeArray<float> free)
        {
            float side = h == 0 ? 1 : -1; // which way the end points, along the strap
            bool cut = cutFor[k] >= 0 || since >= 0 || pull >= 0;
            int first = max(0, rings - moving);
            int at = k * 2 + h;
            float3 up = default,
                way = default;
            for (int r = first; r < rings; r++)
            {
                var p = pos[r];
                if (r >= rings - 2 && !cut)
                { // both halves must agree on the place where they meet, or the light shines through
                    way = normalize(Lies(k, 1, 0.04f, abs(1 - s.cutV) * s.Half) - Lies(k, 0, 0.04f, abs(1 + s.cutV) * s.Half));
                }
                else
                {
                    var (a, c) = (pos[max(min(r, rings - 2) - 1, 0)], pos[min(r + 1, rings - 2)]);
                    way = normalizesafe(c - a, s.along * side) * side;
                }
                if (r == rings - 1 && cut)
                    p = pos[r - 1] - way * (side * 0.05f); // the bottom of the frayed end
                var out1 = normalize(p);
                if (free[r] <= 0 || r == first)
                    up = out1; // from there on it is carried along
                up = normalizesafe(up - way * dot(up, way), out1);
                float l = left[r],
                    thick = girth[r] * (cut ? lerp(0.66f, 1, smoothstep(0, 0.09f, l)) : 1) * (pull >= 0 ? lerp(0.4f, 1, smoothstep(0, 0.12f, b.reach - l)) : 1),
                    loosely = free[r];
                var vert = new Vert
                {
                    pos = p,
                    along = new half4((half3)way, (half)thick),
                    up = new half4((half3)up, (half)(r == rings - 1 && cut ? 0.4f : lerp(Light(k, h, l / b.reach), 1, saturate(loosely * 5)))),
                    way = float2(s.cutV * s.Half - side * (r == rings - 1 && cut ? -0.05f : l), loosely),
                };
                int o = ((rings - 1 - r) * Twines.Most * 2 + k * 2 + h) * sides;
                for (int j = 0; j < sides; j++)
                    verts[o++] = vert;
            }
            float open =
                pull >= 0 ? 1 - smoothstep(0.22f, 0.40f, pull)
                : cut ? smoothstep(0, 0.10f, max(cutFor[k], since))
                : 0;
            ends[at] = float4(pos[rings - 1], cut && open > 0 && !Buried(pos[rings - 1]) ? girth[rings - 1] : 0);
            ends[at + Twines.Most * 2] = float4(way * side, open);
            ends[at + Twines.Most * 4] = float4(up, 1);
        }
    }
}
