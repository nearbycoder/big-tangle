using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Small props made in code (a clipboard, a tie, a mallet), in the same paint as the models, and new colours for old meshes.</summary>
    public sealed class EventShape
    {
        /// <summary>The surfaces the Prop shader knows.</summary>
        public enum Stuff
        {
            Paint,
            Metal,
            Knit,
            Wool,
            Glass,
            Neon,
            Wood,
            Rope,
        }

        readonly List<Vector3> v = new();
        readonly List<Vector3> n = new();
        readonly List<Color32> c = new();
        readonly List<Vector2> uv = new(),
            uv2 = new();
        readonly List<int> t = new();

        public static Color Hex(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        void Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 na, Vector3 nb, Vector3 nd, Vector3 ne, Color col, Stuff s, float glow)
        {
            int k = v.Count;
            v.Add(a);
            v.Add(b);
            v.Add(d);
            v.Add(e);
            n.Add(na);
            n.Add(nb);
            n.Add(nd);
            n.Add(ne);
            var wide = (b - a).magnitude;
            var high = (e - a).magnitude;
            uv.Add(default);
            uv.Add(new(wide, 0));
            uv.Add(new(wide, high));
            uv.Add(new(0, high));
            for (int i = 0; i < 4; i++)
            {
                c.Add(col);
                uv2.Add(new(glow, ((int)s + 0.5f) / 8));
            }
            t.Add(k);
            t.Add(k + 1);
            t.Add(k + 2);
            t.Add(k);
            t.Add(k + 2);
            t.Add(k + 3);
        }

        /// <summary>One flat four-cornered piece, corners clockwise as seen from the front.</summary>
        public EventShape Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, Stuff s = Stuff.Paint, float glow = 0)
        {
            var m = Vector3.Cross(b - a, d - a).normalized;
            Face(a, b, d, e, m, m, m, m, col, s, glow);
            return this;
        }

        public EventShape Box(Vector3 at, Vector3 size, Color col, Quaternion? turn = null, Stuff s = Stuff.Paint, float glow = 0)
        {
            var q = turn ?? Quaternion.identity;
            var h = size / 2;
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), col, s, glow);
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), col, s, glow);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), col, s, glow);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), col, s, glow);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), col, s, glow);
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), col, s, glow);
            return this;
        }

        /// <summary>A turned shape (like a table leg) from a to b: each ring has its way along (0..1), its radius and its colour.</summary>
        public EventShape Turned(Vector3 a, Vector3 b, int sides, Stuff s, params (float along, float r, Color c)[] ring)
        {
            var up = (b - a).normalized;
            var x = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var z = Vector3.Cross(up, x);
            Vector3 D(int j)
            {
                var w = j * Mathf.PI * 2 / sides;
                return x * Mathf.Cos(w) + z * Mathf.Sin(w);
            }
            var len = (b - a).magnitude;
            for (int i = 0; i + 1 < ring.Length; i++)
            {
                var p = ring[i];
                var q = ring[i + 1];
                float rise = (q.along - p.along) * len,
                    slope = p.r - q.r;
                Vector3 N(int j) => (D(j) * Mathf.Max(Mathf.Abs(rise), 0.0001f) * Mathf.Sign(rise + 0.00001f) + up * slope).normalized;
                Vector3 o = Vector3.Lerp(a, b, p.along),
                    e = Vector3.Lerp(a, b, q.along);
                if (ring[i].along > 1)
                    o = a + up * (len * p.along);
                if (q.along > 1)
                    e = a + up * (len * q.along);
                for (int j = 0; j < sides; j++)
                    Face(o + D(j) * p.r, o + D(j + 1) * p.r, e + D(j + 1) * q.r, e + D(j) * q.r, N(j), N(j + 1), N(j + 1), N(j), q.c, s, 0);
            }
            return this;
        }

        /// <summary>An egg.</summary>
        public EventShape Egg(Vector3 at, Vector3 r, Color col, Stuff s = Stuff.Paint, Quaternion? turn = null, int sides = 10)
        {
            var q = turn ?? Quaternion.identity;
            int rows = sides / 2 + 1;
            Vector3 D(int i, int j)
            {
                float a = i * Mathf.PI / rows,
                    b = j * Mathf.PI * 2 / sides;
                return new(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
            }
            Vector3 P(Vector3 d) => at + q * Vector3.Scale(d, r);
            Vector3 N(Vector3 d) => (q * new Vector3(d.x / r.x, d.y / r.y, d.z / r.z)).normalized;
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < sides; j++)
            {
                Vector3 a = D(i, j),
                    b = D(i, j + 1),
                    d = D(i + 1, j + 1),
                    e = D(i + 1, j);
                Face(P(a), P(b), P(d), P(e), N(a), N(b), N(d), N(e), col, s, 0);
            }
            return this;
        }

        public Mesh Done(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetUVs(1, uv2);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The finished thing as an object of its own.</summary>
        public GameObject Make(string name, Transform parent, Material mat = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Done(name);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat ? mat : Lib.I.prop;
            return g;
        }

        // ---- new clothes ------------------------------------------------------------------------------------------------------------------------
        /// <summary>A copy of a mesh with other colours. paint gets the position and the colour of a corner and returns the new colour; alpha 0 takes that bit of the model away.</summary>
        public static Mesh Dye(Mesh src, Func<Vector3, Color, Color> paint)
        {
            var m = UnityEngine.Object.Instantiate(src);
            m.name = src.name + " dyed";
            var p = src.vertices;
            var col = src.colors32;
            if (col.Length == 0)
                return m;
            var gone = new bool[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                var a = col[i].a;
                var o = paint(p[i], col[i]);
                gone[i] = o.a == 0;
                if (gone[i])
                    continue;
                col[i] = o;
                col[i].a = a;
            }
            m.colors32 = col;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                int k = 0;
                for (int i = 0; i < t.Length; i += 3)
                    if (!gone[t[i]] && !gone[t[i + 1]] && !gone[t[i + 2]])
                    {
                        t[k++] = t[i];
                        t[k++] = t[i + 1];
                        t[k++] = t[i + 2];
                    }
                if (k < t.Length)
                    m.SetTriangles(t, 0, k, s);
            }
            return m;
        }

        /// <summary>Is this the same paint, only lighter or darker?</summary>
        public static bool Same(Color a, Color b, float tolerance = 0.11f)
        {
            Vector3 x = new Vector3(a.r, a.g, a.b) / Mathf.Max(a.maxColorComponent, 0.04f),
                y = new Vector3(b.r, b.g, b.b) / Mathf.Max(b.maxColorComponent, 0.04f);
            return (x - y).sqrMagnitude < tolerance * tolerance;
        }

        /// <summary>to, as light or dark as c was compared with from.</summary>
        public static Color Swap(Color c, Color from, Color to)
        {
            var k = Mathf.Clamp(c.maxColorComponent / Mathf.Max(from.maxColorComponent, 0.04f), 0.4f, 1.15f);
            return new Color(Mathf.Min(1, to.r * k), Mathf.Min(1, to.g * k), Mathf.Min(1, to.b * k), 1);
        }
    }
}
