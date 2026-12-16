using System;
using System.Collections.Generic;
using System.IO;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace BigTangle
{
    public struct Bite
    {
        public float volume;
        public Mat blockedBy;
        public NativeArray<float> per;
    }

    /// <summary>The solid yarn as a grid of distances (metres, positive = yarn). All positions are relative to the centre of the ball.</summary>
    public sealed class BallField : IDisposable
    {
        public const int N = 80,
            Chunk = 16,
            Per = N / Chunk;
        public const float H = 0.25f,
            Clamp = 1.2f,
            Half = N * H / 2;
        public NativeArray<float> d,
            whole;
        public NativeArray<byte> lights,
            braid,
            tape;
        NativeArray<float> tally;
        public readonly bool[] dirty = new bool[Per * Per * Per];

        public BallField(int seed)
        {
            int n = N * N * N;
            d = new(n, Allocator.Persistent);
            whole = new(n, Allocator.Persistent);
            lights = new(n, Allocator.Persistent);
            braid = new(n, Allocator.Persistent);
            tape = new(n, Allocator.Persistent);
            tally = new(16, Allocator.Persistent);
            new FillJob { whole = whole, d = d }
                .Schedule(n, 2048)
                .Complete();
            foreach (var p in BallShape.Pockets(seed))
                Splat(p);
            AllDirty();
        }

        public void Dispose()
        {
            d.Dispose();
            whole.Dispose();
            lights.Dispose();
            braid.Dispose();
            tape.Dispose();
            tally.Dispose();
        }

        public static int Index(int x, int y, int z) => x + N * (y + N * z);

        public static float3 Pos(int x, int y, int z) => (float3(x, y, z) - (N - 1) * 0.5f) * H;

        public static float3 Grid(float3 p) => p / H + (N - 1) * 0.5f;

        public void AllDirty()
        {
            for (int i = 0; i < dirty.Length; i++)
                dirty[i] = true;
        }

        [BurstCompile]
        struct FillJob : IJobParallelFor
        {
            public NativeArray<float> whole,
                d;

            public void Execute(int i)
            {
                int x = i % N,
                    y = i / N % N,
                    z = i / (N * N);
                whole[i] = clamp(BallShape.Whole(Pos(x, y, z)), -Clamp, Clamp);
                d[i] = whole[i];
            }
        }

        /// <summary>Pockets are stored as a smooth 0..255 weight, 128 is their edge.</summary>
        void Splat(Pocket p)
        {
            var map =
                p.mat == Mat.Lights ? lights
                : p.mat == Mat.Braid ? braid
                : tape;
            var lo = (int3)floor(Grid(p.at - p.r - 0.6f));
            var hi = (int3)ceil(Grid(p.at + p.r + 0.6f));
            lo = max(lo, 0);
            hi = min(hi, N - 1);
            for (int z = lo.z; z <= hi.z; z++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int x = lo.x; x <= hi.x; x++)
            {
                var q = Pos(x, y, z);
                var s = p.r - distance(q, p.at) + BallShape.Wave(q * 3.1f) * 0.08f;
                var v = (byte)clamp(128 + s / 0.5f * 127, 0, 255);
                int i = Index(x, y, z);
                if (v > map[i])
                    map[i] = v;
            }
        }

        // ---- sampling ---------------------------------------------------------------------------------------------------
        public static float Sample(in NativeArray<float> a, float3 p)
        {
            var g = Grid(p);
            if (any(g < 0) || any(g >= N - 1))
                return -Clamp;
            var i = (int3)g;
            var f = g - i;
            int o = Index(i.x, i.y, i.z);
            return lerp(
                lerp(lerp(a[o], a[o + 1], f.x), lerp(a[o + N], a[o + N + 1], f.x), f.y),
                lerp(lerp(a[o + N * N], a[o + N * N + 1], f.x), lerp(a[o + N * N + N], a[o + N * N + N + 1], f.x), f.y),
                f.z
            );
        }

        public static float Sample(in NativeArray<byte> a, float3 p)
        {
            var g = Grid(p);
            if (any(g < 0) || any(g >= N - 1))
                return 0;
            var i = (int3)g;
            var f = g - i;
            int o = Index(i.x, i.y, i.z);
            return lerp(
                lerp(lerp(a[o], a[o + 1], f.x), lerp(a[o + N], a[o + N + 1], f.x), f.y),
                lerp(lerp(a[o + N * N], a[o + N * N + 1], f.x), lerp(a[o + N * N + N], a[o + N * N + N + 1], f.x), f.y),
                f.z
            );
        }

        /// <summary>Metres of yarn around a point: positive inside, negative in the open.</summary>
        public float At(float3 p) => Sample(d, p);

        public float3 Out(float3 p)
        {
            const float e = 0.2f;
            var g = float3(
                At(p + float3(e, 0, 0)) - At(p - float3(e, 0, 0)),
                At(p + float3(0, e, 0)) - At(p - float3(0, e, 0)),
                At(p + float3(0, 0, e)) - At(p - float3(0, 0, e))
            );
            return lengthsq(g) < 1e-9f ? normalizesafe(p, up()) : -normalize(g);
        }

        public Mat MatAt(float3 p)
        {
            var layer = BallShape.Layer(p);
            if (layer is Mat.Wool && Sample(lights, p) > 127)
                return Mat.Lights;
            if (layer is Mat.Hose or Mat.Cable)
            {
                if (Sample(braid, p) > 127)
                    return Mat.Braid;
                if (Sample(tape, p) > 127)
                    return Mat.Tape;
            }
            return layer;
        }

        public bool Cast(float3 from, float3 dir, float far, out float3 hit, out float dist)
        {
            hit = default;
            dist = 0;
            float t = 0; // skip ahead to the ball
            var b = dot(from, dir);
            var c = lengthsq(from) - 81.5f;
            if (c > 0)
            {
                var disc = b * b - c;
                if (disc < 0 || b > 0)
                    return false;
                t = -b - sqrt(disc);
            }
            float prev = t;
            for (int i = 0; i < 160 && t < far; i++)
            {
                var v = At(from + dir * t);
                if (v > 0)
                {
                    float lo = prev,
                        hi = t;
                    for (int k = 0; k < 7; k++)
                    {
                        var m = (lo + hi) / 2;
                        if (At(from + dir * m) > 0)
                            hi = m;
                        else
                            lo = m;
                    }
                    dist = hi;
                    hit = from + dir * hi;
                    return true;
                }
                prev = t;
                t += max(-v * 0.7f, 0.06f);
            }
            return false;
        }

        // ---- digging ------------------------------------------------------------------------------------------------------
        /// <summary>Takes a ball-shaped bite. Only materials a tool of this strength can handle come out. tally receives the volume per material.</summary>
        public Mat Dig(float3 at, float radius, int tool, float[] volume)
        {
            var lo = max((int3)floor(Grid(at - radius - 0.5f)), 0);
            var hi = min((int3)ceil(Grid(at + radius + 0.5f)), N - 1);
            for (int i = 0; i < tally.Length; i++)
                tally[i] = 0;
            new DigJob
            {
                d = d,
                lights = lights,
                braid = braid,
                tape = tape,
                tally = tally,
                lo = lo,
                hi = hi,
                at = at,
                radius = radius,
                tool = tool,
            }.Run();
            for (int i = 0; i < 10; i++)
                volume[i] = tally[i];
            Touch(lo, hi);
            return tally[10] > 0 ? (Mat)(int)tally[11] : Mat.None;
        }

        [BurstCompile]
        struct DigJob : IJob
        {
            public NativeArray<float> d,
                tally;

            [ReadOnly]
            public NativeArray<byte> lights,
                braid,
                tape;
            public int3 lo,
                hi;
            public float3 at;
            public float radius;
            public int tool;

            static float Full(float v) => saturate(v / H + 0.5f);

            static int Need(Mat m) =>
                m switch
                {
                    Mat.Wool or Mat.Lights => 1,
                    Mat.Hose or Mat.Braid => 2,
                    Mat.Tape => 3,
                    Mat.Cable => 4,
                    Mat.Knot => 5,
                    _ => 6,
                };

            public void Execute()
            {
                for (int z = lo.z; z <= hi.z; z++)
                for (int y = lo.y; y <= hi.y; y++)
                for (int x = lo.x; x <= hi.x; x++)
                {
                    var p = Pos(x, y, z);
                    var s = distance(p, at) - radius * (1 + BallShape.Wave(p * 4.3f) * 0.16f);
                    int i = Index(x, y, z);
                    var old = d[i];
                    if (s >= old)
                        continue;
                    var m = BallShape.Layer(p);
                    if (m == Mat.Wool)
                    {
                        if (lights[i] > 127)
                            m = Mat.Lights;
                    }
                    else if (m is Mat.Hose or Mat.Cable)
                    {
                        if (braid[i] > 127)
                            m = Mat.Braid;
                        else if (tape[i] > 127)
                            m = Mat.Tape;
                    }
                    if (Need(m) > tool)
                    {
                        if (old > 0 && s < 0)
                        {
                            tally[10] = 1;
                            if (tally[11] == 0 || Need(m) < Need((Mat)(int)tally[11]))
                                tally[11] = (int)m;
                        }
                        continue;
                    }
                    var now = max(s, -Clamp);
                    d[i] = now;
                    tally[(int)m] += (Full(old) - Full(now)) * H * H * H;
                }
            }
        }

        /// <summary>The ball winds itself shut: every hole gets smaller by this many metres, except around the pins.</summary>
        public bool Wind(float metres, List<Vector3> pins, float pinRadius)
        {
            var keep = new NativeArray<float3>(pins.Count, Allocator.TempJob);
            for (int i = 0; i < pins.Count; i++)
                keep[i] = pins[i];
            var any = new NativeArray<int>(Per * Per * Per, Allocator.TempJob);
            new WindJob
            {
                d = d,
                whole = whole,
                keep = keep,
                metres = metres,
                r = pinRadius,
                changed = any,
            }.Run();
            bool did = false;
            for (int i = 0; i < any.Length; i++)
                if (any[i] != 0)
                {
                    did = true;
                    int x = i % Per,
                        y = i / Per % Per,
                        z = i / (Per * Per);
                    for (int a = 0; a < 8; a++)
                        Mark(x - (a & 1), y - (a >> 1 & 1), z - (a >> 2));
                }
            keep.Dispose();
            any.Dispose();
            if (did)
                packed = null;
            return did;
        }

        [BurstCompile]
        struct WindJob : IJob
        {
            public NativeArray<float> d;

            [ReadOnly]
            public NativeArray<float> whole;

            [ReadOnly]
            public NativeArray<float3> keep;
            public float metres,
                r;
            public NativeArray<int> changed;

            public void Execute()
            {
                for (int z = 0; z < N; z++)
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = Index(x, y, z);
                    if (d[i] >= whole[i])
                        continue;
                    var p = Pos(x, y, z);
                    float k = 1;
                    if (lengthsq(p) < 3.1f * 3.1f)
                        continue; // what is open in the middle stays open
                    for (int j = 0; j < keep.Length; j++)
                        k = min(k, saturate((distance(p, keep[j]) - r) * 1.5f));
                    if (k <= 0)
                        continue;
                    d[i] = min(whole[i], d[i] + metres * k);
                    changed[x / Chunk + Per * (y / Chunk + Per * (z / Chunk))] = 1;
                }
            }
        }

        void Mark(int x, int y, int z)
        {
            if (x >= 0 && y >= 0 && z >= 0 && x < Per && y < Per && z < Per)
                dirty[x + Per * (y + Per * z)] = true;
        }

        void Touch(int3 lo, int3 hi)
        {
            packed = null;
            lo = max(lo - 2, 0) / Chunk;
            hi = min(hi + 2, N - 1) / Chunk;
            for (int z = lo.z; z <= hi.z; z++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int x = lo.x; x <= hi.x; x++)
                Mark(x, y, z);
        }

        // ---- saving: the difference to a whole ball, runs of "unchanged" packed ---------------------------------------------
        public string Pack()
        {
            if (packed != null)
                return packed;
            using var to = new NativeList<byte>(1 << 16, Allocator.TempJob);
            new PackJob
            {
                d = d,
                whole = whole,
                to = to,
            }.Run();
            return packed = to.Length == 0 ? "" : Convert.ToBase64String(to.AsArray().AsReadOnlySpan());
        }

        string packed;

        [BurstCompile]
        struct PackJob : IJob
        {
            [ReadOnly]
            public NativeArray<float> d,
                whole;
            public NativeList<byte> to;
            int run;

            public void Execute()
            {
                for (int i = 0; i < d.Length; i++)
                {
                    if (d[i] >= whole[i] - 0.004f)
                    {
                        run++;
                        continue;
                    }
                    Flush();
                    to.Add(0);
                    to.Add((byte)round((clamp(d[i], -Clamp, Clamp) + Clamp) / (2 * Clamp) * 255));
                }
            }

            void Flush()
            {
                while (run > 0)
                {
                    int n = min(run, 127 * 256);
                    if (n < 128)
                        to.Add((byte)n);
                    else
                    {
                        to.Add((byte)(128 + n / 256));
                        to.Add((byte)(n % 256));
                    }
                    run -= n;
                }
            }
        }

        public void Unpack(string s)
        {
            packed = null;
            d.CopyFrom(whole);
            AllDirty();
            if (string.IsNullOrEmpty(s))
                return;
            try
            {
                var b = Convert.FromBase64String(s);
                int i = 0,
                    k = 0;
                while (k < b.Length && i < d.Length)
                {
                    int c = b[k++];
                    if (c == 0)
                        d[i++] = b[k++] / 255f * 2 * Clamp - Clamp;
                    else if (c < 128)
                        i += c;
                    else
                        i += (c - 128) * 256 + b[k++];
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("The ball in the save could not be read: " + e.Message);
                d.CopyFrom(whole);
            }
        }
    }
}
