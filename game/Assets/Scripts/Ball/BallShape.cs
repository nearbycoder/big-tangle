using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace BigTangle
{
    public struct Pocket
    {
        public float3 at;
        public float r;
        public Mat mat;
    }

    public struct Spot
    {
        public float3 at;
        public float r;
        public string curio;
        public quaternion turn;
    }

    /// <summary>What is where inside the ball. Positions are relative to its centre. The noise is the same as in Yarn.hlsl, so the shader agrees with the rules.</summary>
    public static class BallShape
    {
        public const float R = 9f,
            Skin = 8.55f,
            WoolTo = 7.0f,
            HoseTo = 5.5f,
            CableTo = 4.0f,
            KnotTo = 3.0f,
            Hollow = 1.6f;
        public static readonly float3 Centre = new(0, 8.4f, 0);

        public static float Wave(float3 p) =>
            (sin(p.x * 1.7f + sin(p.y * 1.3f) * 1.2f) + sin(p.y * 1.9f + sin(p.z * 1.1f) * 1.3f) + sin(p.z * 1.6f + sin(p.x * 1.5f) * 1.1f)) / 3f;

        /// <summary>Distance to the surface of the untouched ball, positive inside.</summary>
        public static float Whole(float3 p)
        {
            var r = length(p);
            return min(Skin - r + Wave(p * 1.4f) * 0.06f, r - Hollow);
        }

        public static Mat Layer(float3 p)
        {
            var r = length(p);
            var w = r + Wave(p) * 0.26f * saturate((r - 2.6f) * 0.8f);
            return w > WoolTo ? Mat.Wool
                : w > HoseTo ? Mat.Hose
                : w > CableTo ? Mat.Cable
                : w > KnotTo ? Mat.Knot
                : Mat.Silk;
        }

        static float3 Dir(ref Unity.Mathematics.Random g) => g.NextFloat3Direction();

        /// <summary>Lights, gold braid and tape.</summary>
        public static List<Pocket> Pockets(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 7919u + 17u);
            var list = new List<Pocket>();
            for (int i = 0; i < 34; i++) // lights: little nests of three blobs under the skin. Seven in reach from the ground, the rest in the upper half
            {
                var d = Dir(ref g);
                d.y = abs(d.y) * 0.9f + 0.12f;
                if (i < 7)
                {
                    var a = (i + g.NextFloat(0.2f, 0.8f)) / 7f * 2 * PI + 0.4f;
                    d = float3(sin(a), g.NextFloat(-0.58f, -0.40f), cos(a));
                }
                d = normalize(d);
                var r = g.NextFloat(7.5f, 8.3f);
                var c = d * r;
                var side = normalize(cross(d, Dir(ref g)));
                var s = g.NextFloat(0.50f, 0.78f);
                for (int k = -1; k <= 1; k++)
                    list.Add(
                        new Pocket
                        {
                            at = normalize(c + side * k * 0.75f) * (r - abs(k) * 0.1f),
                            r = s * (1 - abs(k) * 0.25f),
                            mat = Mat.Lights,
                        }
                    );
            }
            for (int i = 0; i < 26; i++) // braid: veins that wander through hose and cable
            {
                var d = Dir(ref g);
                var r = g.NextFloat(4.6f, 6.9f);
                var c = d * r;
                var go = normalize(cross(d, Dir(ref g)) + d * g.NextFloat(-0.5f, 0.5f));
                int n = g.NextInt(5, 9);
                for (int k = 0; k < n; k++)
                {
                    if (length(c) is > 4.3f and < 7.0f)
                        list.Add(
                            new Pocket
                            {
                                at = c,
                                r = g.NextFloat(0.32f, 0.46f),
                                mat = Mat.Braid,
                            }
                        );
                    go = normalize(go + Dir(ref g) * 0.45f);
                    c += go * 0.42f;
                }
            }
            for (int i = 0; i < 34; i++)
            {
                var c = Dir(ref g) * g.NextFloat(4.4f, 6.7f);
                list.Add(
                    new Pocket
                    {
                        at = c,
                        r = g.NextFloat(0.6f, 0.95f),
                        mat = Mat.Tape,
                    }
                );
            }
            return list;
        }

        /// <summary>Lost things. The first ones sit low and shallow where a beginner digs.</summary>
        public static List<Spot> Curios(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 104729u + 5u);
            var list = new List<Spot>();
            var bag = new List<string>[3];
            for (int k = 0; k < 3; k++)
            {
                bag[k] = new List<string>();
                foreach (var c in Content.Curios)
                    if (c.depth == k)
                        bag[k].Add(c.id);
            }
            var deck = new[] { new List<string>(), new List<string>(), new List<string>() };
            string Draw(int depth, ref Unity.Mathematics.Random q)
            {
                if (deck[depth].Count == 0)
                    deck[depth].AddRange(bag[depth]);
                int i = q.NextInt(deck[depth].Count);
                var s = deck[depth][i];
                deck[depth].RemoveAt(i);
                return s;
            }
            int[] want = { 26, 24, 18 };
            float[] lo =  { 7.35f, 5.75f, 4.25f },
                hi =  { 7.95f, 6.9f, 5.3f };
            for (int depth = 0; depth < 3; depth++)
            for (int i = 0, tries = 0; i < want[depth] && tries < 4000; tries++)
            {
                float3 d;
                if (depth == 0 && i < 9)
                {
                    d = Ring((i + g.NextFloat(0.2f, 0.8f)) / 9f, g.NextFloat(-0.80f, -0.62f));
                } // a ring where you can reach from the ground
                else
                    d = Dir(ref g);
                var c = d * g.NextFloat(lo[depth], hi[depth]);
                bool clear = true;
                foreach (var o in list)
                    if (distance(o.at, c) < 1.9f)
                    {
                        clear = false;
                        break;
                    }
                if (!clear)
                    continue;
                i++;
                list.Add(
                    new Spot
                    {
                        at = c,
                        r = 0.5f,
                        curio = Draw(depth, ref g),
                        turn = g.NextQuaternionRotation(),
                    }
                );
            }
            return list;
        }

        static float3 Ring(float turn, float y)
        {
            var a = turn * 2 * PI;
            var r = sqrt(1 - y * y);
            return float3(sin(a) * r, y, cos(a) * r);
        }

        /// <summary>Button tins, down in the hose. The first five can be dug out from the ground.</summary>
        public static List<Spot> Tins(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 1299709u + 3u);
            var list = new List<Spot>();
            var curios = Curios(seed);
            for (int i = 0, tries = 0; i < 18 && tries < 4000; tries++)
            {
                float3 d;
                if (i < 5)
                    d = Ring((i + g.NextFloat(0.25f, 0.75f)) / 5f, g.NextFloat(-0.82f, -0.68f));
                else
                    d = Dir(ref g);
                var c = d * (i < 5 ? g.NextFloat(6.4f, 6.8f) : g.NextFloat(4.7f, 6.7f));
                bool clear = true;
                foreach (var o in list)
                    if (distance(o.at, c) < 2.4f)
                        clear = false;
                foreach (var o in curios)
                    if (distance(o.at, c) < 1.3f)
                        clear = false;
                if (!clear)
                    continue;
                i++;
                list.Add(
                    new Spot
                    {
                        at = c,
                        r = 0.46f,
                        curio = "tin",
                        turn = g.NextQuaternionRotation(),
                    }
                );
            }
            return list;
        }
    }
}
