using UnityEngine;

namespace BigTangle
{
    /// <summary>The ground itself: how high it lies, the paths people have worn into it, and the picture of paths, dark earth and lamp light that Ground.shader reads.</summary>
    public static class Yard
    {
        /// <summary>Metres from edge to edge of the painted part.</summary>
        public const float Size = 132;
        static int n;
        static byte[] path,
            earth,
            straw;
        static float[] glow;
        static Color32[] pix;
        static Texture2D map;
        static readonly int MapId = Shader.PropertyToID("_BT_Yard"),
            SizeId = Shader.PropertyToID("_BT_YardSize");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            map = null;
            path = earth = straw = null;
            glow = null;
            pix = null;
        }

        public static void Begin()
        {
            n = Game.Light ? 512 : 768;
            path = new byte[n * n];
            earth = new byte[n * n];
            straw = new byte[n * n];
            glow = new float[n * n];
            pix = null;
            map = null;
        }

        /// <summary>How high the desert lies. Flat where people walk and along the highway.</summary>
        public static float Height(float x, float z)
        {
            var r = Mathf.Sqrt(x * x + z * z);
            if (r < 62)
                return 0;
            float flat = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 60, Mathf.Abs(z + 49.5f))),
                near = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(62, 90, r)),
                far = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(80, 230, r));
            float a = Mathf.PerlinNoise(x * 0.010f + 107, z * 0.010f + 53),
                b = Mathf.PerlinNoise(x * 0.034f + 11, z * 0.034f + 91);
            return flat * (near * b * 1.9f + far * (a * 15 - 4.5f));
        }

        // ---- painting -------------------------------------------------------------------------------------------------------------------------------------
        static float At(int i) => (i + 0.5f) / n * Size - Size / 2;

        static int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt((v + Size / 2) / Size * n), 0, n - 1);

        static void Max(byte[] on, int i, float v)
        {
            var b = (byte)(255 * Mathf.Clamp01(v));
            if (b > on[i])
                on[i] = b;
        }

        static void Walk(Vector2 a, Vector2 b, float half)
        {
            float w = half * 2;
            int x0 = Cell(Mathf.Min(a.x, b.x) - w),
                x1 = Cell(Mathf.Max(a.x, b.x) + w),
                y0 = Cell(Mathf.Min(a.y, b.y) - w),
                y1 = Cell(Mathf.Max(a.y, b.y) + w);
            var d = b - a;
            var len = Mathf.Max(d.sqrMagnitude, 0.0001f);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(At(x), At(y));
                var m = (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / len)).magnitude;
                if (m < w)
                    Max(path, y * n + x, 1 - m / w);
            }
        }

        /// <summary>A worn path, bent a little to one side the way people walk.</summary>
        public static void Path(Vector2 a, Vector2 b, float half, float bend = 0)
        {
            var side = new Vector2(b.y - a.y, a.x - b.x) * bend;
            var last = a;
            for (int i = 1; i <= 10; i++)
            {
                var t = i / 10f;
                var p = Vector2.Lerp(a, b, t) + side * (4 * t * (1 - t));
                Walk(last, p, half);
                last = p;
            }
        }

        /// <summary>The trodden ring round the dish.</summary>
        public static void Ring(float r, float half)
        {
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * 6.2832f,
                    b = (i + 1) / 48f * 6.2832f;
                Walk(new(Mathf.Cos(a) * r, Mathf.Sin(a) * r), new(Mathf.Cos(b) * r, Mathf.Sin(b) * r), half);
            }
        }

        /// <summary>Dark, damp earth (or shade) under something with corners.</summary>
        public static void Earth(float x, float z, float yaw, float w, float d, float much, float soft = 0.7f)
        {
            float far = Mathf.Sqrt(w * w + d * d) / 2 + soft;
            float c = Mathf.Cos(yaw * Mathf.Deg2Rad),
                s = Mathf.Sin(yaw * Mathf.Deg2Rad);
            for (int j = Cell(z - far); j <= Cell(z + far); j++)
            for (int i = Cell(x - far); i <= Cell(x + far); i++)
            {
                float px = At(i) - x,
                    pz = At(j) - z,
                    u = Mathf.Abs(px * c - pz * s) - w / 2,
                    v = Mathf.Abs(px * s + pz * c) - d / 2;
                var m = new Vector2(Mathf.Max(u, 0), Mathf.Max(v, 0)).magnitude;
                if (m < soft)
                    Max(earth, j * n + i, much * (1 - Mathf.SmoothStep(0, 1, m / soft)));
            }
        }

        public static void Straw(float x, float z, float r, float much)
        {
            for (int j = Cell(z - r); j <= Cell(z + r); j++)
            for (int i = Cell(x - r); i <= Cell(x + r); i++)
            {
                var m = new Vector2(At(i) - x, At(j) - z).magnitude / r;
                if (m < 1)
                    Max(straw, j * n + i, much * (1 - m * m));
            }
        }

        /// <summary>The pool of light under a lamp. Call Bake afterwards.</summary>
        public static void Pool(float x, float z, float r, float bright)
        {
            for (int j = Cell(z - r); j <= Cell(z + r); j++)
            for (int i = Cell(x - r); i <= Cell(x + r); i++)
            {
                var m = new Vector2(At(i) - x, At(j) - z).magnitude / r;
                if (m >= 1)
                    continue;
                var k = 1 - m * m;
                int at = j * n + i;
                glow[at] += bright * k * k;
                if (pix != null)
                    pix[at].b = Shine(glow[at]);
            }
        }

        static byte Shine(float v) => (byte)(255 * (1 - Mathf.Exp(-v)));

        /// <summary>0..1: how much of a path there is.</summary>
        public static float PathAt(float x, float z) => Mathf.Abs(x) < Size / 2 && Mathf.Abs(z) < Size / 2 ? path[Cell(z) * n + Cell(x)] / 255f : 0;

        /// <summary>Hands the picture to the shader.</summary>
        public static void Bake()
        {
            if (!map)
                map = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
                {
                    name = "Yard",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            if (pix == null)
            {
                pix = new Color32[n * n];
                for (int i = 0; i < pix.Length; i++)
                    pix[i] = new Color32(path[i], earth[i], Shine(glow[i]), straw[i]);
            }
            map.SetPixels32(pix);
            map.Apply(false);
            Shader.SetGlobalTexture(MapId, map);
            Shader.SetGlobalFloat(SizeId, Size);
        }

        /// <summary>The desert as far as one can see: rings that get wider.</summary>
        public static Mesh Ground()
        {
            var rings = new[]
            {
                0f,
                3,
                7,
                12,
                17,
                23,
                30,
                37,
                45,
                54,
                62,
                68,
                74,
                81,
                89,
                98,
                108,
                120,
                134,
                150,
                168,
                190,
                216,
                248,
                285,
                330,
                390,
                470,
                600,
                880,
            };
            const int turns = 96;
            var v = new Vector3[rings.Length * (turns + 1)];
            var m = new Vector3[v.Length];
            var t = new int[(rings.Length - 1) * turns * 6];
            int k = 0;
            for (int i = 0; i < rings.Length; i++)
            for (int j = 0; j <= turns; j++)
            {
                var a = j % turns * Mathf.PI * 2 / turns;
                float x = Mathf.Cos(a) * rings[i],
                    z = Mathf.Sin(a) * rings[i],
                    e = 2 + rings[i] * 0.02f;
                int at = i * (turns + 1) + j;
                v[at] = new(x, Height(x, z), z);
                m[at] = new Vector3(Height(x - e, z) - Height(x + e, z), e * 2, Height(x, z - e) - Height(x, z + e)).normalized;
                if (i == rings.Length - 1 || j == turns)
                    continue;
                int b = at + turns + 1;
                t[k++] = at;
                t[k++] = at + 1;
                t[k++] = b;
                t[k++] = at + 1;
                t[k++] = b + 1;
                t[k++] = b;
            }
            var mesh = new Mesh
            {
                name = "Desert",
                vertices = v,
                normals = m,
                triangles = t,
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
