using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    public sealed class Strap
    {
        public int id,
            sector,
            first;
        public float3 at,
            along,
            across;
        public float len,
            wid,
            lift,
            tint,
            hp,
            grow = 1,
            hurt;
        public bool on = true,
            cut;
        public float cutAt;

        public float HalfWidth(float v) => wid * 0.5f * (1 - 0.55f * v * v * v * v);

        /// <summary>u across -1..1, v along -1..1. rise lifts the whole ribbon.</summary>
        public float3 Point(float u, float v, float rise = 0)
        {
            float a = v * len * 0.5f / BallShape.R,
                b = u * HalfWidth(v) / BallShape.R;
            var q = at * cos(a) + along * sin(a);
            q = q * cos(b) + across * sin(b);
            float end = smoothstep(0.72f, 1f, abs(v)),
                side = smoothstep(0.62f, 1f, abs(u)),
                r = lift + 0.085f * (1 - u * u) - max(end * 0.36f, side * 0.24f);
            return q * (r + rise);
        }
    }

    /// <summary>The outside of the ball: a few hundred overlapping ribbons of twine, drawn as eight meshes.</summary>
    public sealed class Straps
    {
        public const int Count = 400,
            Rows = 15,
            Cols = 6,
            PerStrap = Rows * Cols,
            Sectors = 8;

        struct Vert
        {
            public float3 pos,
                normal;
            public Color32 state;
            public float2 uv;
            public float2 info;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };
        public readonly List<Strap> All = new();
        readonly Mesh[] mesh = new Mesh[Sectors];
        readonly List<Strap>[] bySector = new List<Strap>[Sectors];
        readonly Vert[] buf = new Vert[PerStrap];
        readonly HashSet<Strap> stale = new();
        public int Left
        {
            get
            {
                int n = 0;
                foreach (var s in All)
                    if (s.on)
                        n++;
                return n;
            }
        }

        public Straps(int seed, Transform parent, Material mat)
        {
            Arrange(seed);
            for (int k = 0; k < Sectors; k++)
            {
                bySector[k] = new List<Strap>();
                foreach (var s in All)
                    if (s.sector == k)
                    {
                        s.first = bySector[k].Count * PerStrap;
                        bySector[k].Add(s);
                    }
                int n = bySector[k].Count;
                var m = mesh[k] = new Mesh { name = "Straps " + k };
                m.MarkDynamic();
                m.SetVertexBufferParams(n * PerStrap, Layout);
                var idx = new List<int>();
                for (int i = 0; i < n; i++)
                for (int r = 0; r < Rows - 1; r++)
                for (int c = 0; c < Cols - 1; c++)
                {
                    int a = i * PerStrap + r * Cols + c;
                    idx.Add(a);
                    idx.Add(a + Cols);
                    idx.Add(a + 1);
                    idx.Add(a + 1);
                    idx.Add(a + Cols);
                    idx.Add(a + Cols + 1);
                }
                m.SetIndices(idx, MeshTopology.Triangles, 0, false);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 20);
                var g = new GameObject("Straps " + k) { layer = parent.gameObject.layer };
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            foreach (var s in All)
                stale.Add(s);
            Flush();
        }

        /// <summary>Spreads the ribbons evenly. Each one pushes its neighbours away, more along its length than across it.</summary>
        void Arrange(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 31337u + 11u);
            var home = new float3[16];
            var axis = new float3[16];
            for (int i = 0; i < 16; i++)
            {
                home[i] = g.NextFloat3Direction();
                axis[i] = g.NextFloat3Direction();
            }
            void Aim(Strap s)
            {
                int best = 0;
                float bd = -9;
                for (int i = 0; i < 16; i++)
                {
                    var v = dot(s.at, home[i]) + BallShape.Wave(s.at * 5 + i) * 0.06f;
                    if (v > bd)
                    {
                        bd = v;
                        best = i;
                    }
                }
                var t = cross(axis[best], s.at);
                s.along = lengthsq(t) < 0.01f ? normalize(cross(s.at, float3(0.3f, 1, 0.1f))) : normalize(t);
                s.across = cross(s.at, s.along);
            }
            for (int i = 0; i < Count; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / Count,
                    r = sqrt(1 - y * y),
                    a = i * 2.3999632f;
                var s = new Strap { id = i, at = normalize(float3(cos(a) * r, y, sin(a) * r) + g.NextFloat3(-0.02f, 0.02f)) };
                s.len = g.NextFloat(3.1f, 4.1f);
                s.wid = g.NextFloat(0.95f, 1.2f);
                s.lift = g.NextFloat(8.72f, 8.94f);
                s.tint = g.NextFloat();
                s.hp = 3;
                Aim(s);
                All.Add(s);
            }
            var push = new float3[Count];
            for (int it = 0; it < 26; it++)
            {
                for (int i = 0; i < Count; i++)
                    push[i] = 0;
                for (int i = 0; i < Count; i++)
                for (int j = i + 1; j < Count; j++)
                {
                    var A = All[i];
                    var B = All[j];
                    if (dot(A.at, B.at) < 0.90f)
                        continue;
                    var e = (B.at - A.at) * BallShape.R;
                    float Near(Strap s)
                    {
                        float x = dot(e, s.along) / 3.1f,
                            y = dot(e, s.across) / 0.82f;
                        return sqrt(x * x + y * y);
                    }
                    var k = min(Near(A), Near(B));
                    if (k >= 1)
                        continue;
                    var f = e - A.at * dot(e, A.at);
                    var w = (1 - k) * 0.16f;
                    var dirA = A.across * sign(dot(f, A.across)) * 0.75f + normalizesafe(f) * 0.25f;
                    push[i] -= dirA * w;
                    push[j] += dirA * w;
                }
                for (int i = 0; i < Count; i++)
                {
                    var s = All[i];
                    s.at = normalize(s.at + push[i] / BallShape.R);
                    Aim(s);
                }
            }
            foreach (var s in All)
                s.sector = (s.at.x > 0 ? 1 : 0) + (s.at.y > 0 ? 2 : 0) + (s.at.z > 0 ? 4 : 0);
        }

        // ---- looking for straps ---------------------------------------------------------------------------------------------
        static bool Over(Strap s, float3 q, float slack)
        {
            var c = dot(q, s.at);
            if (c < 0.94f)
                return false;
            var a = atan2(dot(q, s.along), c) * BallShape.R / (s.len * 0.5f);
            if (abs(a) > 0.98f + slack)
                return false;
            return abs(asin(clamp(dot(q, s.across), -1, 1))) * BallShape.R < s.HalfWidth(a) * (1 + slack);
        }

        /// <summary>The top strap over a point (relative to the centre), or null.</summary>
        public Strap At(float3 p, float slack = 0)
        {
            var q = normalizesafe(p, float3(0, 1, 0));
            Strap best = null;
            foreach (var s in All)
                if (s.on && s.grow > 0.6f && (best == null || s.lift > best.lift) && Over(s, q, slack))
                    best = s;
            return best;
        }

        public void Near(float3 p, float metres, List<Strap> into)
        {
            into.Clear();
            var q = normalizesafe(p);
            foreach (var s in All)
                if (s.on && distance(q, s.at) * BallShape.R < metres)
                    into.Add(s);
        }

        // ---- changing them -----------------------------------------------------------------------------------------------------
        public void Touch(Strap s) => stale.Add(s);

        public void Update(float dt)
        {
            foreach (var s in All)
            {
                if (s.on && s.grow < 1)
                {
                    s.grow = min(1, s.grow + dt / 1.6f);
                    stale.Add(s);
                }
                if (s.hurt > 0)
                {
                    s.hurt = max(0, s.hurt - dt * 5);
                    stale.Add(s);
                }
            }
            Flush();
        }

        void Flush()
        {
            foreach (var s in stale)
            {
                Write(s, buf);
                mesh[s.sector].SetVertexBufferData(buf, 0, s.first, PerStrap, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            }
            stale.Clear();
        }

        static void Write(Strap s, Vert[] b)
        {
            var state = new Color32((byte)(saturate(1 - s.hp / 3) * 255), (byte)(s.cut ? 255 : 0), (byte)(s.tint * 255), (byte)(saturate(s.hurt) * 255));
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                float v = r / (Rows - 1f) * 2 - 1,
                    u = c / (Cols - 1f) * 2 - 1;
                if (!s.on || s.grow <= 0)
                {
                    b[r * Cols + c] = default;
                    continue;
                }
                float gr = saturate(s.grow),
                    gv = v * gr,
                    rise = (1 - gr) * 0.5f;
                var p = s.Point(u, gv, rise);
                const float e = 0.03f;
                var du = s.Point(u + e, gv) - s.Point(u - e, gv);
                var dv = s.Point(u, gv + e) - s.Point(u, gv - e);
                if (s.cut)
                {
                    var curl = smoothstep(0.45f, 1f, abs(v));
                    p += normalize(p) * (curl * curl * 0.55f + 0.05f) - s.along * sign(v) * curl * 0.25f;
                }
                b[r * Cols + c] = new Vert
                {
                    pos = p,
                    normal = normalize(cross(du, dv)) * (dot(cross(du, dv), p) < 0 ? -1 : 1),
                    state = state,
                    uv = float2(u * s.HalfWidth(v), v * s.len * 0.5f),
                    info = float2(s.id, v),
                };
            }
        }

        /// <summary>A free-flying copy for the pull animation.</summary>
        public static Mesh Loose(out int[] tri)
        {
            var idx = new List<int>();
            for (int r = 0; r < Rows - 1; r++)
            for (int c = 0; c < Cols - 1; c++)
            {
                int a = r * Cols + c;
                idx.AddRange(new[] { a, a + Cols, a + 1, a + 1, a + Cols, a + Cols + 1 });
            }
            tri = idx.ToArray();
            var m = new Mesh { name = "Pulled strap" };
            m.MarkDynamic();
            m.SetVertexBufferParams(PerStrap, Layout);
            m.SetIndices(tri, MeshTopology.Triangles, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
            return m;
        }

        /// <summary>t 0..1: the ribbon unzips from one end to the other and whips towards `to` (relative to the centre).</summary>
        public static void Peel(Mesh m, Strap s, float t, float3 to, float dir)
        {
            var b = new Vert[PerStrap];
            float front = lerp(-1.1f, 1.35f, t);
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                float v = r / (Rows - 1f) * 2 - 1,
                    u = c / (Cols - 1f) * 2 - 1,
                    k = saturate(front - v * dir),
                    fly = k * k;
                var p = s.Point(u, v);
                var home = normalize(p);
                p += home * (fly * 1.1f + sin(k * 9 + t * 14) * 0.12f * k) + (to - p) * fly * 0.34f * saturate(t * 1.2f);
                p = lerp(p, lerp(p, s.Point(0, v) + (p - s.Point(u, v)), 0.45f), k); // the free part rolls up and narrows
                b[r * Cols + c] = new Vert
                {
                    pos = p,
                    normal = normalize(home + s.across * u * k + s.along * dir * sin(k * 6) * 0.6f * k),
                    state = new Color32(255, 255, (byte)(s.tint * 255), (byte)(90 * (1 - t))),
                    uv = float2(u * s.HalfWidth(v), v * s.len * 0.5f),
                    info = float2(s.id, -2),
                };
            }
            m.SetVertexBufferData(b, 0, 0, PerStrap, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        public string Pack()
        {
            var b = new byte[(Count + 3) / 4];
            foreach (var s in All)
            {
                int v =
                    !s.on ? 2
                    : s.cut ? 1
                    : 0;
                b[s.id / 4] |= (byte)(v << s.id % 4 * 2);
            }
            return Convert.ToBase64String(b);
        }

        public void Unpack(string t)
        {
            foreach (var s in All)
            {
                s.on = true;
                s.cut = false;
                s.hp = 3;
                s.grow = 1;
                stale.Add(s);
            }
            if (!string.IsNullOrEmpty(t))
                try
                {
                    var b = Convert.FromBase64String(t);
                    foreach (var s in All)
                    {
                        if (s.id / 4 >= b.Length)
                            break;
                        int v = b[s.id / 4] >> s.id % 4 * 2 & 3;
                        s.on = v != 2;
                        s.cut = v == 1;
                        s.hp = s.cut ? 0 : 3;
                    }
                }
                catch (FormatException) { }
            Flush();
        }
    }
}
