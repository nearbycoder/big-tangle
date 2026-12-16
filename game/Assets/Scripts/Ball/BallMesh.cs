using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>Turns one chunk of the field into triangles (surface nets). Position, normal, pockets as colour, baked darkness of holes as uv.</summary>
    [BurstCompile]
    public struct BallMeshJob : IJob
    {
        public struct Vert
        {
            public float3 pos,
                normal;
            public Color32 pockets;
            public float2 uv;
        }

        const int N = BallField.N,
            C = BallField.Chunk,
            S = C + 1;
        const float H = BallField.H;
        public static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        [ReadOnly]
        public NativeArray<float> d;

        [ReadOnly]
        public NativeArray<byte> lights,
            braid,
            tape;
        public int3 chunk;
        public NativeList<Vert> verts;
        public NativeList<ushort> tris;
        public NativeArray<int> cell;

        public void Execute()
        {
            verts.Clear();
            tris.Clear();
            var o = chunk * C;
            for (int i = 0; i < cell.Length; i++)
                cell[i] = -1;
            for (int z = 0; z < S; z++)
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var g = o + int3(x, y, z) - 1;
                if (any(g < 0) || any(g >= N - 1))
                    continue;
                int b = BallField.Index(g.x, g.y, g.z);
                float3 sum = 0;
                int n = 0;
                int mask = 0;
                for (int k = 0; k < 8; k++)
                    if (d[b + (k & 1) + (k >> 1 & 1) * N + (k >> 2) * N * N] > 0)
                        mask |= 1 << k;
                if (mask is 0 or 255)
                    continue;
                for (int e = 0; e < 12; e++)
                {
                    int axis = e >> 2,
                        u = e & 1,
                        v = e >> 1 & 1;
                    int3 a =
                        axis == 0 ? int3(0, u, v)
                        : axis == 1 ? int3(u, 0, v)
                        : int3(u, v, 0);
                    int3 c = a;
                    c[axis] = 1;
                    float da = d[b + a.x + a.y * N + a.z * N * N],
                        dc = d[b + c.x + c.y * N + c.z * N * N];
                    if (da > 0 == dc > 0)
                        continue;
                    sum += lerp((float3)a, (float3)c, da / (da - dc));
                    n++;
                }
                var p = BallField.Pos(g.x, g.y, g.z) + sum / n * H;
                var nrm = Out(p);
                // how much open sky is there along the normal? Three steps are enough to make holes feel deep
                float open = 0;
                open += saturate(-BallField.Sample(d, p + nrm * 0.45f) / 0.36f);
                open += saturate(-BallField.Sample(d, p + nrm * 1.0f) / 0.75f);
                open += saturate(-BallField.Sample(d, p + nrm * 2.0f) / 1.15f);
                cell[x + S * (y + S * z)] = verts.Length;
                verts.Add(
                    new Vert
                    {
                        pos = p,
                        normal = nrm,
                        pockets = new Color32((byte)BallField.Sample(lights, p), (byte)BallField.Sample(braid, p), (byte)BallField.Sample(tape, p), 255),
                        uv = float2(open / 3f, 0),
                    }
                );
            }
            for (int z = 0; z < C; z++)
            for (int y = 0; y < C; y++)
            for (int x = 0; x < C; x++)
            {
                var g = o + int3(x, y, z);
                if (any(g >= N - 1) || any(g < 1))
                    continue;
                int b = BallField.Index(g.x, g.y, g.z);
                bool s = d[b] > 0;
                if (s != d[b + 1] > 0)
                    Quad(x, y, z, 0, s);
                if (s != d[b + N] > 0)
                    Quad(x, y, z, 1, s);
                if (s != d[b + N * N] > 0)
                    Quad(x, y, z, 2, s);
            }
        }

        float3 Out(float3 p)
        {
            const float e = 0.22f;
            var g = float3(
                BallField.Sample(d, p + float3(e, 0, 0)) - BallField.Sample(d, p - float3(e, 0, 0)),
                BallField.Sample(d, p + float3(0, e, 0)) - BallField.Sample(d, p - float3(0, e, 0)),
                BallField.Sample(d, p + float3(0, 0, e)) - BallField.Sample(d, p - float3(0, 0, e))
            );
            return -normalizesafe(g, float3(0, 1, 0));
        }

        int Cell(int x, int y, int z) => cell[x + S * (y + S * z)];

        void Quad(int x, int y, int z, int axis, bool flip)
        {
            // the four cells around an edge; cell (x, y, z) of the table is the one whose far corner is node (x, y, z)
            int a,
                b,
                c,
                e;
            x++;
            y++;
            z++;
            if (axis == 0)
            {
                a = Cell(x, y - 1, z - 1);
                b = Cell(x, y, z - 1);
                c = Cell(x, y, z);
                e = Cell(x, y - 1, z);
            }
            else if (axis == 1)
            {
                a = Cell(x - 1, y, z - 1);
                b = Cell(x - 1, y, z);
                c = Cell(x, y, z);
                e = Cell(x, y, z - 1);
            }
            else
            {
                a = Cell(x - 1, y - 1, z);
                b = Cell(x, y - 1, z);
                c = Cell(x, y, z);
                e = Cell(x - 1, y, z);
            }
            if (a < 0 || b < 0 || c < 0 || e < 0)
                return;
            if (flip)
            {
                Tri(a, b, c);
                Tri(a, c, e);
            }
            else
            {
                Tri(a, c, b);
                Tri(a, e, c);
            }
        }

        void Tri(int a, int b, int c)
        {
            tris.Add((ushort)a);
            tris.Add((ushort)b);
            tris.Add((ushort)c);
        }
    }
}
