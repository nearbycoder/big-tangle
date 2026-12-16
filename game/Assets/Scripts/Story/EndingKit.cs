using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Small props made in code for the ending, cut from the same cloth as the models: vertex colours, metric UVs and material codes (see Prop.hlsl). Set At to move what comes next.</summary>
    public sealed class EndingKit
    {
        public const int Paint = 0,
            Metal = 1,
            Knit = 2,
            Wool = 3,
            Glass = 4,
            Neon = 5,
            Wood = 6,
            Rope = 7;
        readonly List<Vector3> v = new(),
            n = new();
        readonly List<Color> c = new();
        readonly List<Vector2> uv = new(),
            fx = new();
        readonly List<int> t = new();
        public Matrix4x4 At = Matrix4x4.identity;

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        /// <summary>A flat polygon that faces `outward`, whatever the order of its corners.</summary>
        void Face(Vector3 outward, Color col, int mat, float glow, params Vector3[] p)
        {
            for (int i = 0; i < p.Length; i++)
                p[i] = At.MultiplyPoint3x4(p[i]);
            outward = At.MultiplyVector(outward);
            var q = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            if (Vector3.Dot(q, outward) < 0)
            {
                System.Array.Reverse(p);
                q = -q;
            }
            var a = Mathf.Abs(q.y) > 0.7f ? Vector3.right : Vector3.Cross(Vector3.up, q).normalized;
            var b = Vector3.Cross(q, a);
            int f = v.Count;
            foreach (var x in p)
            {
                v.Add(x);
                n.Add(q);
                c.Add(col);
                uv.Add(new Vector2(Vector3.Dot(x, a), Vector3.Dot(x, b)));
                fx.Add(new Vector2(glow, (mat + 0.5f) / 8));
            }
            for (int i = 2; i < p.Length; i++)
            {
                t.Add(f);
                t.Add(f + i - 1);
                t.Add(f + i);
            }
        }

        /// <summary>A box with soft edges.</summary>
        public EndingKit Box(Vector3 at, Vector3 size, Color col, int mat = Paint, float bevel = 0.015f, float glow = 0, Quaternion? turn = null)
        {
            var old = At;
            At *= Matrix4x4.TRS(at, turn ?? Quaternion.identity, Vector3.one);
            var h = size / 2;
            var b = Mathf.Min(bevel, Mathf.Min(h.x, h.y, h.z) * 0.9f);
            Vector3 S(int k) => new((k & 1) * 2 - 1, (k >> 1 & 1) * 2 - 1, (k >> 2) * 2 - 1); // corner k, pushed in by the bevel except along one axis
            Vector3 P(int k, int axis)
            {
                var s = S(k);
                var q = Vector3.Scale(s, h - Vector3.one * b);
                q[axis] = s[axis] * h[axis];
                return q;
            }
            for (int a = 0; a < 3; a++)
            for (int s = 0; s < 2; s++)
            {
                int i = 1 << (a + 1) % 3,
                    j = 1 << (a + 2) % 3,
                    o = s << a;
                var d = Vector3.zero;
                d[a] = s * 2 - 1;
                Face(d, col, mat, glow, P(o, a), P(o | i, a), P(o | i | j, a), P(o | j, a));
            }
            for (int a = 0; a < 3; a++)
            for (int k = 0; k < 4; k++)
            {
                int x = (a + 1) % 3,
                    y = (a + 2) % 3,
                    o = (k & 1) << x | (k >> 1) << y,
                    e = o | 1 << a;
                var d = S(o);
                d[a] = 0;
                Face(d, col, mat, glow, P(o, x), P(e, x), P(e, y), P(o, y));
            }
            for (int k = 0; k < 8; k++)
                Face(S(k), col, mat, glow, P(k, 0), P(k, 1), P(k, 2));
            At = old;
            return this;
        }

        /// <summary>A round thing along Y: radius and height of every ring from the bottom up.</summary>
        public EndingKit Round(Vector3 at, (float r, float y)[] rings, Color col, int mat = Paint, float glow = 0, int seg = 12)
        {
            for (int j = 0; j + 1 < rings.Length; j++)
            for (int i = 0; i < seg; i++)
            {
                float a = i * 6.28319f / seg,
                    b = (i + 1) * 6.28319f / seg,
                    m = (a + b) / 2;
                Vector3 P((float r, float y) k, float w) => at + new Vector3(Mathf.Cos(w) * k.r, k.y, Mathf.Sin(w) * k.r);
                var (lo, hi) = (rings[j], rings[j + 1]);
                var out2 = new Vector3(Mathf.Cos(m) * (hi.y - lo.y), lo.r - hi.r, Mathf.Sin(m) * (hi.y - lo.y));
                if (lo.r < 1e-4f)
                    Face(out2, col, mat, glow, P(lo, a), P(hi, a), P(hi, b));
                else if (hi.r < 1e-4f)
                    Face(out2, col, mat, glow, P(lo, a), P(hi, a), P(lo, b));
                else
                    Face(out2, col, mat, glow, P(lo, a), P(hi, a), P(hi, b), P(lo, b));
            }
            return this;
        }

        public EndingKit Ball(Vector3 at, float r, Color col, int mat = Paint, float glow = 0, int seg = 10, float squash = 1)
        {
            const int k = 7;
            var ring = new (float, float)[k];
            for (int i = 0; i < k; i++)
            {
                var a = Mathf.PI * i / (k - 1);
                ring[i] = (Mathf.Sin(a) * r, -Mathf.Cos(a) * r * squash);
            }
            return Round(at, ring, col, mat, glow, seg);
        }

        public EndingKit Rod(Vector3 a, Vector3 b, float r, Color col, int mat = Metal, float glow = 0, int seg = 6)
        {
            var old = At;
            At *= Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            var h = (b - a).magnitude;
            Round(Vector3.zero, new[] { (0f, 0f), (r, 0f), (r, h), (0f, h) }, col, mat, glow, seg);
            At = old;
            return this;
        }

        /// <summary>A chalk line on a board that looks along +Z. x runs to the reader's right. The hand shakes a little.</summary>
        public EndingKit Chalk(float w, Color col, params Vector2[] p)
        {
            Vector3 P(Vector2 q) => new(-q.x, q.y, 0);
            for (int i = 0; i + 1 < p.Length; i++)
            {
                var d = (p[i + 1] - p[i]).normalized;
                var s = new Vector2(-d.y, d.x) * (w * 0.5f);
                float a = 0.8f + 0.4f * Mathf.PerlinNoise(p[i].x * 31 + 5, p[i].y * 31),
                    b = 0.8f + 0.4f * Mathf.PerlinNoise(p[i + 1].x * 31 + 5, p[i + 1].y * 31);
                d *= w * 0.35f;
                Face(Vector3.forward, col, Paint, 0.12f, P(p[i] - d + s * a), P(p[i + 1] + d + s * b), P(p[i + 1] + d - s * b), P(p[i] - d - s * a));
            }
            return this;
        }

        public Mesh Make(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetUVs(1, fx);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject Object(string name, Transform parent, Material mat = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Make(name);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat ? mat : Lib.I.prop;
            return g;
        }

        // ---- shared little helpers -------------------------------------------------------------------------------------------------------------
        public static Material Silk(float kind, Color tint, float glow = 1)
        {
            var m = new Material(Lib.I.silk) { name = "Silk " + kind };
            m.SetFloat("_Kind", kind);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Glow", glow);
            if (kind is 2 or 3 or 6)
            {
                m.SetFloat("_Write", 1);
                m.renderQueue = kind == 2 ? 2900 : 2450;
            }
            else
                m.renderQueue = 3005;
            return m;
        }

        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Past the goal and back again.</summary>
        public static float Over(float t, float by = 1.7f)
        {
            t = Mathf.Clamp01(t) - 1;
            return 1 + t * t * ((by + 1) * t + by);
        }

        public static float Follow(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);

        /// <summary>A soft ball for a halo of light.</summary>
        public static Mesh Shell()
        {
            if (shell)
                return shell;
            const int a = 24,
                b = 16;
            var v = new Vector3[(a + 1) * (b + 1)];
            var c = new Color[v.Length];
            var t = new int[a * b * 6];
            int k = 0;
            for (int y = 0; y <= b; y++)
            for (int x = 0; x <= a; x++)
            {
                float u = x / (float)a * 6.28319f,
                    w = y / (float)b * Mathf.PI;
                int i = y * (a + 1) + x;
                v[i] = new Vector3(Mathf.Sin(w) * Mathf.Cos(u), Mathf.Cos(w), Mathf.Sin(w) * Mathf.Sin(u));
                c[i] = Color.white;
                if (x == a || y == b)
                    continue;
                t[k++] = i;
                t[k++] = i + 1;
                t[k++] = i + a + 1;
                t[k++] = i + 1;
                t[k++] = i + a + 2;
                t[k++] = i + a + 1;
            }
            shell = new Mesh
            {
                name = "Shell",
                vertices = v,
                normals = v,
                colors = c,
                triangles = t,
            };
            return shell;
        }

        static Mesh shell;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => shell = null;
    }
}
