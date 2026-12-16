using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>Writes one strap as a thin ribbon: two halves that meet where the cut is. The shader draws the strands on it.</summary>
    [BurstCompile]
    struct RibbonJob : IJob
    {
        public const int Rows = 11, // of one half
            Cols = 8,
            PerStrap = Rows * Cols * 2;

        public struct Vert
        {
            public float3 pos;
            public half4 normal, // and how much light gets there
                axis; // and how thick a strand is
            public Color32 state; // damage, cut, which strand goes first (+16: then those on the side of the last), just hurt
            public float2 uv; // strands across, metres along
            public float2 info; // number + 512 * kind, metres along where the cut is
        }

        public static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4),
            new(VertexAttribute.Tangent, VertexAttributeFormat.Float16, 4),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };

        [ReadOnly]
        public NativeArray<Lay> all;

        [ReadOnly]
        public NativeArray<int> near;
        public int2 range; // of its neighbours in near
        public int id;
        public float hurt;

        [WriteOnly]
        public NativeArray<Vert> verts;

        public void Execute()
        {
            var s = all[id];
            if (!s.on || s.shown || s.grow <= 0)
            {
                for (int i = 0; i < PerStrap; i++)
                    verts[i] = default;
                return;
            }
            float gr = saturate(s.grow),
                rise = (1 - gr) * 0.5f;
            var state = new Color32(
                (byte)(saturate(s.damage) * 255),
                (byte)(s.cut ? 255 : 0),
                (byte)(new Order(s.n, s.cutU, s.flip).Low + (s.flip ? 16 : 0)),
                (byte)(saturate(hurt) * 255)
            );
            var info = float2(s.id + 512 * s.kind, s.cutV * s.Half);
            var nodes = new NativeArray<Hank.Node>(Hank.Nodes, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            for (int h = 0; h < 2; h++)
            {
                float far = h == 0 ? -1 : 1,
                    reach = abs(s.cutV - far) * s.Half;
                var hank = s.cut ? new Hank(s, far, Hank.Held(s, far, all, near, range), Hank.Rest, nodes) : default;
                for (int c = 0; c < Cols; c++)
                {
                    float u = c / (Cols - 1f) * 2 - 1,
                        at = 0,
                        left = reach;
                    var pos = s.Core(u, far);
                    for (int r = 0; r < Rows; r++)
                    {
                        float next = reach * pow(1 - r / (Rows - 1f), 1.4f),
                            v = s.cutV + far * next / s.Half,
                            thick = s.Radius(v);
                        var q = s.Core(u, v * gr);
                        var ax = normalize(s.Core(u, v * gr + 0.02f) - s.Core(u, v * gr - 0.02f));
                        var up = normalize(q);
                        float light = 1;
                        if (s.cut && next < hank.slack)
                        {
                            float off = u * s.HalfWidth(v);
                            at = hank.Along(at, (min(left, hank.slack) - next) * hank.Stretch(u), off);
                            var p = lerp(q, hank.Point(at, off, 0), smoothstep(0, 0.28f, hank.slack - next));
                            ax = normalizesafe(p - pos, ax) * -far;
                            q = p;
                            up = normalizesafe(up - ax * dot(up, ax), up);
                            thick *= Hank.Gathered(at);
                        }
                        else
                            light = Shade(all, near, range, q, s.Top(u, v));
                        if (rise > 0)
                            q += up * rise;
                        pos = q;
                        left = next;
                        verts[(h * Rows + r) * Cols + c] = new Vert
                        {
                            pos = q,
                            normal = new half4((half3)up, (half)light),
                            axis = new half4((half3)ax, (half)thick),
                            state = state,
                            uv = float2((u * 0.5f + 0.5f) * s.n - s.Wander(u, v), v * s.Half),
                            info = info,
                        };
                    }
                }
            }
        }

        /// <summary>How much light gets to a point of a strap, 0..1: the ones that lie across it keep some of it away, most of all right beside their edges.</summary>
        public static float Shade(NativeArray<Lay> all, NativeArray<int> near, int2 range, float3 p, float height)
        {
            float light = 1;
            var q = normalize(p);
            for (int i = range.x; i < range.x + range.y; i++)
            {
                var b = all[near[i]];
                if (!b.on || b.grow < 0.5f)
                    continue;
                float a = atan2(dot(q, b.along), dot(q, b.at)) * BallShape.R,
                    c = asin(clamp(dot(q, b.across), -1, 1)) * BallShape.R,
                    v = clamp(a / b.Half, -1, 1),
                    w = b.HalfWidth(v);
                if (b.cut && abs(a - b.cutV * b.Half) < 0.6f)
                    continue;
                var d = float2(abs(c) - w, abs(a) - b.Half * 0.97f);
                float away = cmax(d) < 0 ? cmax(d) : length(max(d, 0));
                if (away > 0.26f)
                    continue;
                float over = saturate((b.Top(clamp(c / w, -1, 1), v) - height + 0.05f) / 0.12f);
                light *= 1 - 0.80f * over * (1 - smoothstep(-0.04f, 0.26f, away));
            }
            return light;
        }
    }

    /// <summary>All straps as ribbons, in eight meshes: what the ball looks like from some metres away. Keeps the jobs' copy of the straps, too.</summary>
    public sealed class Ribbons : IDisposable
    {
        const int Sectors = 8;
        readonly List<Strap> all;
        readonly Mesh[] mesh = new Mesh[Sectors];
        NativeArray<RibbonJob.Vert> verts;
        public NativeArray<Lay> lays;
        public NativeArray<int> near; // the neighbours of all straps, one after the other
        public readonly int2[] range;
        readonly bool[] empty; // there is nothing of it in the mesh, and that has not changed

        public Ribbons(List<Strap> straps, List<int>[] touching, Transform parent, Material mat)
        {
            all = straps;
            int n = all.Count,
                sum = 0;
            lays = new(n, Allocator.Persistent);
            verts = new(RibbonJob.PerStrap, Allocator.Persistent);
            range = new int2[n];
            empty = new bool[n];
            foreach (var t in touching)
                sum += t.Count;
            near = new(sum, Allocator.Persistent);
            sum = 0;
            for (int i = 0; i < n; i++)
            {
                range[i] = int2(sum, touching[i].Count);
                foreach (var k in touching[i])
                    near[sum++] = k;
                lays[i] = all[i].Lay;
            }
            const int rows = RibbonJob.Rows,
                cols = RibbonJob.Cols;
            for (int k = 0; k < Sectors; k++)
            {
                int have = 0;
                foreach (var s in all)
                    if (s.sector == k)
                        s.first = have++ * RibbonJob.PerStrap;
                var m = mesh[k] = new Mesh { name = "Straps " + k };
                m.MarkDynamic();
                m.SetVertexBufferParams(have * RibbonJob.PerStrap, RibbonJob.Layout);
                var idx = new List<int>();
                for (int i = 0; i < have * 2; i++)
                for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = (i * rows + r) * cols + c;
                    idx.Add(a);
                    idx.Add(a + cols);
                    idx.Add(a + 1);
                    idx.Add(a + 1);
                    idx.Add(a + cols);
                    idx.Add(a + cols + 1);
                }
                m.SetIndices(idx, MeshTopology.Triangles, 0, false);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 22);
                var g = new GameObject("Straps " + k) { layer = parent.gameObject.layer };
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        public void Dispose()
        {
            lays.Dispose();
            near.Dispose();
            verts.Dispose();
        }

        /// <summary>Draws a strap anew, after it has changed or one of its neighbours has.</summary>
        public void Write(Strap s)
        {
            bool none = !s.on || s.shown;
            if (none && empty[s.id])
                return;
            empty[s.id] = none;
            new RibbonJob
            {
                all = lays,
                near = near,
                range = range[s.id],
                id = s.id,
                hurt = s.hurt,
                verts = verts,
            }.Run();
            mesh[s.sector]
                .SetVertexBufferData(verts, 0, s.first, RibbonJob.PerStrap, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }
    }
}
