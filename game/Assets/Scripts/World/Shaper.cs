using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Makes meshes in code, with the same vertices as the modelled things: colour (alpha = shade), metres as UV, glow and material. Also reads and thins out modelled ones.</summary>
    public sealed class Shaper
    {
        /// <summary>What a surface is made of, the codes of Prop.hlsl.</summary>
        public const int Paint = 0,
            Metal = 1,
            Knit = 2,
            Wool = 3,
            Glass = 4,
            Neon = 5,
            Wood = 6,
            Rope = 7;
        readonly List<Vector3> p = new(),
            n = new();
        readonly List<Color32> c = new();
        readonly List<Vector2> uv = new(),
            fx = new(),
            bend = new();
        readonly List<int> t = new();
        bool bends;

        /// <summary>Glow 0..1 and how far the wind moves the next pieces (only seen with the Wind material).</summary>
        public float Glow,
            Sway;
        public bool Empty => t.Count == 0;
        public int Count => p.Count;

        public static Color Hex(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        int Point(Vector3 at, Vector3 normal, Color color, Vector2 map, int mat, float thin = 0)
        {
            p.Add(at);
            n.Add(normal);
            c.Add(color);
            uv.Add(map);
            fx.Add(new Vector2(Glow, (mat + 0.5f) / 8));
            bend.Add(new Vector2(Sway, thin));
            bends |= Sway > 0 || thin > 0;
            return p.Count - 1;
        }

        void Tri(int a, int b, int d)
        {
            t.Add(a);
            t.Add(b);
            t.Add(d);
        }

        /// <summary>A flat four cornered face, corners clockwise as seen from outside.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color, int mat = Paint, bool both = false)
        {
            var m = Vector3.Cross(b - a, d - a).normalized;
            float w = (b - a).magnitude,
                h = (e - a).magnitude;
            int i = Point(a, m, color, Vector2.zero, mat);
            Point(b, m, color, new(0, w), mat);
            Point(d, m, color, new(h, w), mat);
            Point(e, m, color, new(h, 0), mat);
            Tri(i, i + 1, i + 2);
            Tri(i, i + 2, i + 3);
            if (both)
                Quad(e, d, b, a, color, mat);
        }

        /// <summary>A box. Its UV runs along the longest side, for the grain of wood. low = colour at the bottom.</summary>
        public void Box(Vector3 mid, Vector3 size, Quaternion turn, Color color, int mat = Wood, Color? low = null)
        {
            var s = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                int ax = f / 2,
                    u = (ax + 1) % 3,
                    v = (ax + 2) % 3;
                float sign = f % 2 == 0 ? 1 : -1;
                if (s[u] > s[v])
                    (u, v) = (v, u);
                var m = Vector3.zero;
                m[ax] = sign;
                int i = p.Count;
                var flip = Vector3.Dot(Vector3.Cross(Unit(u), Unit(v)), m) < 0;
                for (int k = 0; k < 4; k++)
                {
                    var q = Vector3.zero;
                    float a = k is 1 or 2 ? 1 : -1,
                        b = k > 1 ? 1 : -1;
                    q[ax] = sign * s[ax];
                    q[u] = a * s[u];
                    q[v] = b * s[v];
                    Point(mid + turn * q, turn * m, low.HasValue && q.y < 0 ? low.Value : color, new(q[u] + ax * 0.37f, q[v] + mid.x * 0.7f), mat);
                }
                if (flip)
                {
                    Tri(i, i + 2, i + 1);
                    Tri(i, i + 3, i + 2);
                }
                else
                {
                    Tri(i, i + 1, i + 2);
                    Tri(i, i + 2, i + 3);
                }
            }
        }

        static Vector3 Unit(int i) =>
            i == 0 ? Vector3.right
            : i == 1 ? Vector3.up
            : Vector3.forward;

        /// <summary>A round bar through points. thin = it stays at least a pixel wide (wires). radius can change along the way.</summary>
        public void Tube(
            IReadOnlyList<Vector3> way,
            float radius,
            Color color,
            int mat = Rope,
            int sides = 6,
            bool closed = false,
            bool caps = false,
            bool thin = false,
            System.Func<float, float> fat = null,
            System.Func<int, Color> paint = null,
            System.Func<float, float> swing = null
        )
        {
            int m = way.Count,
                first = p.Count;
            if (m < 2)
                return;
            float run = 0;
            int strands = radius > 0.05f ? 5 : 3;
            float girth = mat == Rope ? strands / 26f : radius * 6.28f,
                lay = mat == Rope ? strands / (radius * 6.28f) / 13 : 1; // the strands of a rope lie at half a right angle, however fat it is
            var side = Vector3.zero;
            for (int i = 0; i < m; i++)
            {
                var dir = ((closed || i < m - 1 ? way[(i + 1) % m] : way[i]) - (closed || i > 0 ? way[(i + m - 1) % m] : way[i])).normalized;
                if (side == Vector3.zero)
                    side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                side = Vector3.ProjectOnPlane(side, dir).normalized;
                var up = Vector3.Cross(dir, side);
                if (i > 0)
                    run += (way[i] - way[i - 1]).magnitude;
                var r = radius * (fat?.Invoke(i / (m - 1f)) ?? 1);
                var col = paint?.Invoke(i) ?? color;
                if (swing != null)
                    Sway = swing(i / (m - 1f));
                for (int k = 0; k <= sides; k++)
                {
                    var a = k * Mathf.PI * 2 / sides;
                    var o = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Point(way[i] + o * r, o, col, new(k * girth / sides, run * lay), mat, thin ? radius : 0);
                }
            }
            if (swing != null)
                Sway = 0;
            int rows = closed ? m : m - 1;
            for (int i = 0; i < rows; i++)
            for (int k = 0; k < sides; k++)
            {
                int a = first + i * (sides + 1) + k,
                    b = first + (i + 1) % m * (sides + 1) + k;
                Tri(a, a + 1, b);
                Tri(a + 1, b + 1, b);
            }
            if (caps && !closed)
                for (int e = 0; e < 2; e++)
                {
                    int at = e == 0 ? 0 : m - 1;
                    var d = (e == 0 ? way[0] - way[1] : way[m - 1] - way[m - 2]).normalized;
                    var r = radius * (fat?.Invoke(e) ?? 1);
                    var col = paint?.Invoke(at) ?? color;
                    int i = Point(way[at] + d * r * 0.35f, d, col, Vector2.zero, mat);
                    for (int k = 0; k < sides; k++)
                    {
                        int a = first + at * (sides + 1) + k;
                        if (e == 0)
                            Tri(i, a + 1, a);
                        else
                            Tri(i, a, a + 1);
                    }
                }
        }

        /// <summary>A turned shape: pairs of radius and height, from the bottom to the top.</summary>
        public void Lathe(Vector3 at, Vector2[] shape, Color color, int mat = Paint, int sides = 8, Quaternion? turn = null, Color[] bands = null)
        {
            var q = turn ?? Quaternion.identity;
            for (int i = 0; i + 1 < shape.Length; i++)
            {
                Vector2 a = shape[i],
                    b = shape[i + 1];
                var col = bands != null ? bands[i % bands.Length] : color;
                var slope = new Vector2(b.y - a.y, a.x - b.x).normalized;
                int first = p.Count;
                for (int k = 0; k <= sides; k++)
                {
                    var w = k * Mathf.PI * 2 / sides;
                    var d = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                    var m = q * (d * slope.x + Vector3.up * slope.y);
                    Point(at + q * (d * a.x + Vector3.up * a.y), m, col, new(k * 0.3f, a.y), mat);
                    Point(at + q * (d * b.x + Vector3.up * b.y), m, col, new(k * 0.3f, b.y), mat);
                }
                for (int k = 0; k < sides; k++)
                {
                    int v = first + k * 2;
                    if (a.x > 0.0001f)
                        Tri(v, v + 1, v + 2);
                    if (b.x > 0.0001f)
                        Tri(v + 2, v + 1, v + 3);
                }
            }
        }

        /// <summary>A round thing.</summary>
        public void Ball(Vector3 at, float radius, Color color, int mat = Paint, int sides = 7, int rows = 4, Vector3? squash = null, float lumps = 0)
        {
            int first = p.Count;
            var q = squash ?? Vector3.one;
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= sides; x++)
            {
                float a = x % sides * Mathf.PI * 2 / sides,
                    b = y * Mathf.PI / rows;
                var d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                var r = radius * (1 + lumps * (Mathf.PerlinNoise(at.x * 7 + d.x * 1.7f + 20, at.z * 7 + d.z * 1.7f + d.y * 2 + 20) - 0.5f));
                Point(at + Vector3.Scale(d, q) * r, Vector3.Scale(d, new(1 / q.x, 1 / q.y, 1 / q.z)).normalized, color, new(a * radius, b * radius), mat);
            }
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < sides; x++)
            {
                int a = first + y * (sides + 1) + x,
                    b = a + sides + 1;
                if (y > 0)
                    Tri(a, a + 1, b);
                if (y < rows - 1)
                    Tri(a + 1, b + 1, b);
            }
        }

        /// <summary>A blade of grass: leaves the ground at `at`, ends at `tip`, bends over on the way. The wind takes the tip `much` metres.</summary>
        public void Blade(Vector3 at, Vector3 tip, float wide, Color low, Color high, float much)
        {
            var d = tip - at;
            var flat = new Vector3(d.x, 0, d.z);
            var side = Vector3.Cross(Vector3.up, flat.sqrMagnitude > 0.0001f ? flat : Vector3.right).normalized * (wide / 2);
            var mid = at + new Vector3(d.x * 0.35f, d.y * 0.62f, d.z * 0.35f);
            var m = (Vector3.up * 1.6f + flat.normalized * 0.6f).normalized;
            var was = Sway;
            low.a = 0.5f;
            high.a = 1;
            var half = Color.Lerp(low, high, 0.6f);
            int i = p.Count;
            Sway = 0;
            Point(at - side, m, low, Vector2.zero, Wool);
            Point(at + side, m, low, Vector2.zero, Wool);
            Sway = much * 0.4f;
            Point(mid - side * 0.8f, m, half, Vector2.zero, Wool);
            Point(mid + side * 0.8f, m, half, Vector2.zero, Wool);
            Sway = much;
            Point(tip, m, high, Vector2.zero, Wool);
            Sway = was;
            Tri(i, i + 2, i + 1);
            Tri(i + 1, i + 2, i + 3);
            Tri(i + 2, i + 4, i + 3);
        }

        /// <summary>Darkens what was made since vertex `from`, the more the lower it is: the shade where things stand on the ground.</summary>
        public void Ground(int from, float high, float dark = 0.45f)
        {
            for (int i = from; i < p.Count; i++)
            {
                var k = c[i];
                k.a = (byte)(255 * Mathf.Lerp(dark, 1, Mathf.Clamp01(p[i].y / high)));
                c[i] = k;
            }
        }

        /// <summary>Wind for everything made since vertex `from`, growing with its height.</summary>
        public void Waves(int from, float high, float much)
        {
            bends = true;
            for (int i = from; i < p.Count; i++)
            {
                var k = Mathf.Clamp01(p[i].y / high);
                bend[i] = new Vector2(k * k * much, bend[i].y);
            }
        }

        /// <summary>Moves everything made since vertex `from`.</summary>
        public void Move(int from, Matrix4x4 m)
        {
            var q = m.rotation;
            for (int i = from; i < p.Count; i++)
            {
                p[i] = m.MultiplyPoint3x4(p[i]);
                n[i] = q * n[i];
            }
        }

        public void Clear()
        {
            p.Clear();
            n.Clear();
            c.Clear();
            uv.Clear();
            fx.Clear();
            bend.Clear();
            t.Clear();
            bends = false;
            Glow = Sway = 0;
        }

        public Mesh Make(string name, Mesh into = null)
        {
            var m = into ? into : new Mesh { name = name };
            m.Clear();
            m.indexFormat = p.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(p);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetUVs(1, fx);
            if (bends)
                m.SetUVs(2, bend);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---- writing ----------------------------------------------------------------------------------------------------------------------------------
        // strokes on a grid four wide and six high; a space lifts the pen
        static readonly Dictionary<char, string> Pen = new()
        {
            ['A'] = "002640 1232",
            ['B'] = "0006 063645443303 3342413000",
            ['C'] = "4536160501103041",
            ['D'] = "00062644422000",
            ['E'] = "46060040 0333",
            ['F'] = "460600 0333",
            ['G'] = "45361605011030414323",
            ['H'] = "0006 4046 0343",
            ['I'] = "1636 2620 1030",
            ['J'] = "4641301001",
            ['K'] = "0006 460340",
            ['L'] = "060040",
            ['M'] = "0006234640",
            ['N'] = "00064046",
            ['O'] = "103041453616050110",
            ['P'] = "00063645443303",
            ['Q'] = "103041453616050110 2240",
            ['R'] = "00063645443303 2340",
            ['S'] = "453616050413334241301001",
            ['T'] = "0646 2620",
            ['U'] = "060110304146",
            ['V'] = "062046",
            ['W'] = "0610233046",
            ['X'] = "0046 0640",
            ['Y'] = "062346 2320",
            ['Z'] = "06460040",
            ['0'] = "103041453616050110",
            ['1'] = "152620 1030",
            ['2'] = "05163645440040",
            ['3'] = "05163645443313 334241301001",
            ['4'] = "30360242",
            ['5'] = "460603334241301001",
            ['6'] = "4536160501103041423303",
            ['7'] = "064610",
            ['8'] = "13334445361605041302011030414233",
            ['9'] = "0110304145361605041343",
            ['.'] = "2021",
            ['-'] = "1333",
            [','] = "2110",
            ['!'] = "2622 2120",
            ['?'] = "05163645442322 2120",
            ['&'] = "40051626250201102042",
            ['/'] = "0046",
            [':'] = "2221 2524",
            ['$'] = "453616050413334241301001 2620",
            ['\''] = "2625",
        };

        /// <summary>Writes a line of capital letters with strokes, centred on `at`, reading along right, its back to the board. fat = thickness of the pen; round = with rope instead of paint.</summary>
        public void Write(
            string text,
            Vector3 at,
            Vector3 right,
            Vector3 up,
            float size,
            Color color,
            float fat = 0.16f,
            bool round = false,
            int mat = Paint,
            float wobble = 0
        )
        {
            var k = size / 6;
            var step = 5.6f * k;
            var x0 = -(text.Length * step - 1.6f * k) / 2;
            var front = Vector3.Cross(up, right).normalized;
            if (front.sqrMagnitude < 0.5f)
                return;
            var way = new List<Vector3>(8);
            for (int i = 0; i < text.Length; i++)
            {
                if (!Pen.TryGetValue(text[i], out var strokes))
                    continue;
                var tilt = wobble * Mathf.Sin(i * 2.7f + 1);
                var origin = at + right * (x0 + i * step) + up * (-size / 2 + wobble * size * 0.4f * Mathf.Sin(i * 4.1f));
                foreach (var s in strokes.Split(' '))
                {
                    way.Clear();
                    for (int j = 0; j + 1 < s.Length; j += 2)
                    {
                        float a = (s[j] - '0') * k,
                            b = (s[j + 1] - '0') * k;
                        way.Add(origin + right * (a + b * tilt) + up * (b - a * tilt));
                    }
                    if (way.Count > 1)
                        Stroke(way, front, size * fat, color, round, mat);
                }
            }
        }

        void Stroke(List<Vector3> way, Vector3 front, float fat, Color color, bool round, int mat)
        {
            if (round)
            {
                Tube(way, fat / 2, color, mat, 6, false, true);
                return;
            }
            for (int i = 0; i + 1 < way.Count; i++)
            {
                var d = (way[i + 1] - way[i]).normalized;
                var s = Vector3.Cross(d, front) * (fat / 2);
                var e = d * (fat * 0.42f);
                var lift = front * (0.0006f * (i % 3));
                Vector3 a = way[i] - e + lift,
                    b = way[i + 1] + e + lift;
                Quad(a - s, a + s, b + s, b - s, color, mat);
            }
        }

        // ---- modelled meshes -----------------------------------------------------------------------------------------------------------------------------
        static readonly Dictionary<(Mesh, int), Mesh> thin = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => thin.Clear();

        /// <summary>A coarser copy of a mesh for a distance: corners closer together than `cell` that look the same way become one, and crumbs smaller than that go (unless they glow). Made once for each mesh.</summary>
        public static Mesh Thin(Mesh m, float cell, bool keep = true)
        {
            var id = (m, Mathf.RoundToInt(cell * 1000));
            if (thin.TryGetValue(id, out var done) && done)
                return done;
            var p = m.vertices;
            var n = m.normals;
            var c = m.colors32;
            var uv = m.uv;
            var fx = m.uv2;
            var t = m.triangles;
            int count = p.Length;
            if (n.Length == 0)
                return m;
            if (c.Length == 0)
            {
                c = new Color32[count];
                System.Array.Fill(c, new Color32(255, 255, 255, 255));
            }
            if (uv.Length == 0)
                uv = new Vector2[count];
            if (fx.Length == 0)
                fx = new Vector2[count];
            var place = new int[count];
            var point = new int[count];
            var places = new Dictionary<(int, int, int, int), int>(count);
            var points = new Dictionary<(int, int), int>(count);
            var sum = new List<Vector4>();
            var v = new List<Vector3>();
            var vn = new List<Vector3>();
            var from = new List<int>();
            var home = new List<int>();
            for (int i = 0; i < count; i++)
            {
                Vector3 q = p[i] / cell,
                    d = n[i];
                float ax = Mathf.Abs(d.x),
                    ay = Mathf.Abs(d.y),
                    az = Mathf.Abs(d.z);
                int side =
                    ay >= ax && ay >= az
                        ? d.y > 0
                            ? 0
                            : 1
                        : ax > az
                            ? d.x > 0
                                ? 2
                                : 3
                            : d.z > 0
                                ? 4
                                : 5;
                var key = (Mathf.RoundToInt(q.x), Mathf.RoundToInt(q.y), Mathf.RoundToInt(q.z), side);
                if (!places.TryGetValue(key, out var a))
                {
                    places[key] = a = sum.Count;
                    sum.Add(Vector4.zero);
                }
                sum[a] += new Vector4(p[i].x, p[i].y, p[i].z, 1);
                place[i] = a;
                var k = c[i];
                int look = k.r >> 6 | k.g >> 6 << 2 | k.b >> 6 << 4 | (int)(fx[i].y * 8) << 6 | (fx[i].x > 0.3f ? 1 : 0) << 10;
                if (!points.TryGetValue((a, look), out var b))
                {
                    points[(a, look)] = b = from.Count;
                    from.Add(i);
                    vn.Add(Vector3.zero);
                    home.Add(a);
                }
                vn[b] += d;
                point[i] = b;
            }
            int[] root = new int[sum.Count];
            for (int i = 0; i < root.Length; i++)
                root[i] = i;
            int Find(int i)
            {
                while (root[i] != i)
                    i = root[i] = root[root[i]];
                return i;
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                root[Find(place[t[i + 1]])] = Find(place[t[i]]);
                root[Find(place[t[i + 2]])] = Find(place[t[i]]);
            }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < count; i++)
            {
                var k = Vector3Int.RoundToInt(p[i] * 400);
                if (same.TryGetValue(k, out var j))
                    root[Find(place[i])] = Find(j);
                else
                    same[k] = place[i];
            } // pieces that only touch at a seam belong together
            var low = new Vector3[sum.Count];
            var high = new Vector3[sum.Count];
            System.Array.Fill(low, Vector3.one * 1e6f);
            System.Array.Fill(high, Vector3.one * -1e6f);
            for (int i = 0; i < count; i++)
            {
                var r0 = Find(place[i]);
                low[r0] = Vector3.Min(low[r0], p[i]);
                high[r0] = Vector3.Max(high[r0], p[i]);
            }
            for (int i = 0; i < from.Count; i++)
            {
                var w = sum[home[i]];
                v.Add(new Vector3(w.x, w.y, w.z) / w.w);
                vn[i] = vn[i].normalized;
            }
            var tris = new List<int>(t.Length / 2);
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = point[t[i]],
                    b = point[t[i + 1]],
                    d = point[t[i + 2]];
                if (home[a] == home[b] || home[b] == home[d] || home[a] == home[d])
                    continue;
                var r0 = Find(home[a]);
                if (fx[t[i]].x < 0.3f && (high[r0] - low[r0]).magnitude < cell * 1.8f)
                    continue;
                if (Vector3.Cross(v[b] - v[a], v[d] - v[a]).sqrMagnitude < cell * cell * cell * cell * 0.01f)
                    continue;
                tris.Add(a);
                tris.Add(b);
                tris.Add(d);
            }
            var r = new Mesh { name = m.name + " thin" };
            if (v.Count > 65000)
                r.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var cc = new Color32[v.Count];
            var u2 = new Vector2[v.Count];
            var f2 = new Vector2[v.Count];
            for (int i = 0; i < cc.Length; i++)
            {
                cc[i] = c[from[i]];
                u2[i] = uv[from[i]];
                f2[i] = fx[from[i]];
            }
            r.SetVertices(v);
            r.SetNormals(vn);
            r.colors32 = cc;
            r.uv = u2;
            r.uv2 = f2;
            r.SetTriangles(tris, 0);
            r.RecalculateBounds();
            r.Optimize();
            if (keep)
                thin[id] = r;
            return r;
        }

        /// <summary>A copy of a mesh that the wind moves: `much` says how far each point goes.</summary>
        public static Mesh Swaying(Mesh m, System.Func<Vector3, float> much)
        {
            var r = Object.Instantiate(m);
            var p = m.vertices;
            var b = new Vector2[p.Length];
            for (int i = 0; i < b.Length; i++)
                b[i] = new Vector2(much(p[i]), 0);
            r.uv3 = b;
            return r;
        }
    }
}
