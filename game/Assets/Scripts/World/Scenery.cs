using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BigTangle
{
    /// <summary>
    /// Everything that only stands there: fences, poles, lamps, strings of lights, plants, rocks, the dish's kerb and ropes, the desert and the mountains. Always in the same places.
    /// Things are gathered by neighbourhood and melted into a few meshes, with a coarser one for the distance, so that the whole town costs a handful of draw calls.
    /// </summary>
    public sealed class Scenery : MonoBehaviour
    {
        public static Scenery I { get; private set; }

        /// <summary>A knitted cover that belongs to a lamp post or a cactus, waiting to be put on.</summary>
        public readonly struct Cover
        {
            public readonly string model;
            public readonly Mesh mesh;
            public readonly Matrix4x4 at;

            public Cover(string model, Mesh mesh, Matrix4x4 at)
            {
                this.model = model;
                this.mesh = mesh;
                this.at = at;
            }
        }

        public readonly List<Cover> Covers = new();

        /// <summary>Wires that birds can sit on: both ends and how deep they hang.</summary>
        public readonly List<(Vector3 a, Vector3 b, float sag)> Wires = new();

        /// <summary>Where the bunting and the string lights hang, for things that need a pole.</summary>
        public Transform Walls { get; private set; }

        /// <summary>One neighbourhood.</summary>
        sealed class Block
        {
            public readonly List<CombineInstance> near = new(),
                far = new(),
                wind = new();
            public readonly Shaper shape = new(),
                soft = new(),
                low = new();
            public GameObject close,
                distant,
                grass;
            public Bounds box;
            public bool outside;
            public Renderer shade;
        }

        readonly Dictionary<int, Block> blocks = new();
        readonly List<Block> live = new();
        readonly Beams beams = new();
        readonly List<Vector3> quiet = new();
        System.Random dice;
        float check;
        Transform cam,
            fan;
        Vector3 was;
        Mesh flags;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        static Color Hex(string s) => Shaper.Hex(s);

        static readonly Color Wood = Hex("#A66B43"),
            WoodDark = Hex("#6C4330"),
            WoodLight = Hex("#CB9360"),
            Cream = Hex("#FFF0D2"),
            Tomato = Hex("#E2482E"),
            Teal = Hex("#1F8F8E"),
            Mustard = Hex("#F2B134"),
            Concrete = Hex("#B9AC9C"),
            Iron = Hex("#4C4F59"),
            Twine = Hex("#CFA468"),
            Plum = Hex("#5E2C50"),
            Bulb = Hex("#FFD98A"),
            Pink = Hex("#F29BB4"),
            Cactus = Hex("#4F9160"),
            Paper = Hex("#F6E2B8"),
            Mint = Hex("#9AD8BC");
        static readonly Color Warm = new(1, 0.74f, 0.42f);

        void Awake()
        {
            I = this;
            dice = new System.Random(212);
            Yard.Begin();
            Walls = new GameObject("Walls").transform;
            Walls.SetParent(transform, false);
            if (Lib.Has("flag_line"))
                flags = Shaper.Swaying(Lib.MeshOf("flag_line"), p => Mathf.Clamp01((3.45f - p.y) / 0.7f) * 0.10f + 0.03f * (1 - Mathf.Pow(p.x / 3.03f, 2)));
            Paths();
            Dish();
            Road();
            Gate();
            Yards();
            Garlands();
            Fence();
            Plants();
            Horizon();
            foreach (var p in Town.Places)
                LampsOf(p.id, true);
            Build();
            beams.Make("Night lights", transform);
            Yard.Bake();
            var g = new GameObject("Ground");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = Yard.Ground();
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.ground;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (I == this)
                I = null;
        }

        float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());

        bool Maybe(float k) => dice.NextDouble() < k;

        static Vector2 Round(float degrees, float r) => new(Mathf.Sin(degrees * Mathf.Deg2Rad) * r, Mathf.Cos(degrees * Mathf.Deg2Rad) * r); // clockwise from north, like a compass

        // ---- putting things down ------------------------------------------------------------------------------------------------------------------------------
        Block Near(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z),
                a = Mathf.Repeat(Mathf.Atan2(x, z) / 6.2832f, 1);
            int ring = r < 24 ? 0
                : r < 64 ? 1
                : r < 130 ? 2
                : 3,
                n = ring == 0 ? 6
                : ring == 1 ? 12
                : ring == 2 ? 6
                : 6,
                k = ring * 100 + Mathf.FloorToInt(a * n) % n;
            if (!blocks.TryGetValue(k, out var b))
                blocks[k] = b = new Block { outside = ring > 1 };
            return b;
        }

        /// <summary>Adds a model to the scenery. Covers are kept aside, the rest melts in.</summary>
        void Put(string model, float x, float z, float yaw = 0, float scale = 1, bool solid = true, float y = 0, float shade = 0.5f)
        {
            var prefab = Lib.Prefab(model);
            if (!prefab)
                return;
            var b = Near(x, z);
            var h = Yard.Height(x, z) + y;
            var m = Matrix4x4.TRS(new(x, h, z), Quaternion.Euler(0, yaw, 0), Vector3.one * scale);
            var up = prefab.transform.worldToLocalMatrix;
            var size = Vector3.zero;
            bool away = new Vector2(x, z).magnitude > 64;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var to = m * up * f.transform.localToWorldMatrix;
                if (f.name == "cozy")
                {
                    if (!away)
                        Covers.Add(new Cover(model, f.sharedMesh, to));
                    continue;
                }
                if (f.name == "fan")
                {
                    Fan(f, to);
                    continue;
                }
                var cell = Mathf.Clamp(
                    f.sharedMesh.bounds.size.magnitude
                        * (
                            model[0] is 'c' or 'j' or 's' && !model.StartsWith("st") || model.StartsWith("rock") ? 0.05f
                            : model == "boom_shed" ? 0.014f
                            : 0.03f
                        )
                        * (Game.Light ? 1.5f : 1),
                    0.06f,
                    1.4f
                );
                if (!away)
                    b.near.Add(
                        new CombineInstance
                        {
                            mesh = Shaper.Thin(
                                f.sharedMesh,
                                Mathf.Clamp(f.sharedMesh.bounds.size.magnitude * 0.0065f, 0.012f, 0.03f) * (Game.Light ? 1.5f : 1)
                            ),
                            transform = to,
                        }
                    );
                b.far.Add(new CombineInstance { mesh = Shaper.Thin(f.sharedMesh, cell), transform = to });
                size = Vector3.Max(size, f.sharedMesh.bounds.size);
            }
            if (solid && !away)
                Solid.Make(Walls, model, new(x, h, z), yaw, scale);
            if (shade > 0 && !away && y < 0.1f)
                Yard.Earth(x, z, yaw, Mathf.Min(size.x, 3) * scale * 0.7f, Mathf.Min(size.z, 3) * scale * 0.7f, shade, 0.5f);
        }

        void Fan(MeshFilter f, Matrix4x4 at)
        {
            var g = new GameObject("Fan");
            g.transform.SetParent(transform, false);
            g.transform.SetPositionAndRotation(at.GetPosition(), at.rotation);
            g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
            fan = g.transform;
        }

        /// <summary>Melts every neighbourhood into a near and a far mesh, and one that the wind moves.</summary>
        void Build()
        {
            foreach (var (k, b) in blocks)
            {
                var name = "Block " + k;
                if (!b.shape.Empty)
                {
                    var s = new CombineInstance { mesh = b.shape.Make(name), transform = Matrix4x4.identity };
                    b.near.Add(s);
                    b.far.Add(s);
                }
                if (!b.soft.Empty)
                    b.wind.Add(new CombineInstance { mesh = b.soft.Make(name), transform = Matrix4x4.identity });
                if (b.far.Count > 0)
                    b.distant = Melt(name + " far", b.far, Lib.I.prop, !b.outside);
                if (!b.outside && b.near.Count > 0)
                {
                    b.close = Melt(name, b.near, Lib.I.prop, true);
                    b.box = b.close.GetComponent<MeshRenderer>().bounds;
                    b.shade = b.distant.GetComponent<Renderer>();
                    live.Add(b);
                    b.distant.SetActive(false);
                }
                if (b.wind.Count > 0)
                    Melt(name + " wind", b.wind, Lib.I.wind, false);
                if (!b.low.Empty)
                    b.grass = Melt(
                        name + " grass",
                        new List<CombineInstance>
                        {
                            new() { mesh = b.low.Make(name), transform = Matrix4x4.identity },
                        },
                        Lib.I.wind,
                        false
                    );
            }
            blocks.Clear();
        }

        GameObject Melt(string name, List<CombineInstance> parts, Material mat, bool shadows)
        {
            var m = new Mesh { name = name };
            long n = 0;
            foreach (var p in parts)
                n += p.mesh.vertexCount;
            if (n > 65000)
                m.indexFormat = IndexFormat.UInt32;
            m.CombineMeshes(parts.ToArray(), true, true);
            m.UploadMeshData(true);
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return g;
        }

        void Update()
        {
            if (fan)
                fan.Rotate(0, 0, (38 + 24 * Mathf.Sin(Time.time * 0.21f)) * Time.deltaTime, Space.Self);
            if (!cam)
            {
                var c = Camera.main;
                if (!c)
                    return;
                cam = c.transform;
            }
            var eye = cam.position;
            if ((check -= Time.deltaTime) > 0 && (eye - was).sqrMagnitude < 4)
                return;
            check = 0.15f;
            was = eye;
            float far = Game.Light ? 10 : 17;
            foreach (var b in live)
            {
                var d = Mathf.Sqrt(b.box.SqrDistance(eye));
                if (b.grass && b.grass.activeSelf != d < far + 9)
                    b.grass.SetActive(!b.grass.activeSelf);
                var casts = !Game.Light && d < 42;
                if (b.shade.shadowCastingMode == ShadowCastingMode.On != casts)
                    b.shade.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
                var near = d < (b.close.activeSelf ? far + 2 : far);
                if (near == b.close.activeSelf)
                    continue;
                b.close.SetActive(near);
                b.distant.SetActive(!near);
            }
        }

        // ---- the ground --------------------------------------------------------------------------------------------------------------------------------------------
        void Paths()
        {
            static Vector2 F(string id, float back = 0)
            {
                var p = Town.Find(id);
                var s = p.World(p.spot + Vector3.forward * back);
                return new(s.x, s.z);
            }
            Vector2 Rim(Vector2 to, float turn = 0)
            {
                var q = Quaternion.Euler(0, 0, turn) * to.normalized * 14.6f;
                return q;
            }
            Yard.Ring(14.7f, 1.35f);
            Yard.Path(new(0, -46), new(0, -13), 1.55f);
            Yard.Path(new(0, -44.8f), new(7, -44.6f), 1.2f);
            void To(string id, float half, float bend, float turn = 0, float back = 0.2f)
            {
                var f = F(id, back);
                Yard.Path(Rim(f, turn), f, half, bend);
            }
            To("barn", 1.5f, 0.05f, -5);
            To("barn", 1.0f, -0.10f, 14, 0.8f);
            To("hank", 1.15f, 0.08f);
            To("slack", 1.05f, -0.08f);
            To("gift", 1.25f, 0.05f, -6);
            To("cattery", 1.0f, 0.08f);
            To("ranch", 1.0f, 0.10f);
            To("motel", 1.1f, -0.06f, 12);
            To("diner", 1.15f, 0.07f);
            To("striker", 0.9f, -0.14f, 8);
            To("tower", 0.95f, 0.10f, 5);
            Yard.Path(F("diner", 0.5f), new(-1.5f, -33), 1.05f, -0.10f);
            Yard.Path(new(1.5f, -33), F("striker", 1), 0.9f, 0.05f);
            Yard.Path(F("striker", 1), F("motel", 1), 0.9f, 0.10f);
            Yard.Path(new(-1, -30), F("booth", 0.4f), 1.1f, 0.08f);
            Yard.Path(F("booth", 1), F("diner", 1), 0.75f, 0.15f);
            Yard.Path(F("gift", 1), new(-27, -14), 0.75f, 0.12f);
            Yard.Path(new(-27, -14), F("diner", 1), 0.75f, -0.10f);
            Yard.Path(F("hank", 1), new(27, -12.6f), 0.8f, 0.18f);
            Yard.Path(F("cattery", 1), F("ranch", 1), 0.75f, 0.12f);
            Yard.Path(F("gift", 1.5f), F("cattery", 1.5f), 0.7f, -0.12f);
            Yard.Path(F("slack", 1), F("tower", 1), 0.7f, 0.14f);
            Yard.Path(F("barn", 2), F("slack", 1.5f), 0.75f, -0.10f);
            foreach (var p in Town.Places)
            {
                var b = new Bounds();
                foreach (var f in p.go.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.name is "boom_a" or "boom_b" or "platform")
                        continue;
                    var q = f.sharedMesh.bounds;
                    var o = p.go.transform.InverseTransformPoint(f.transform.position);
                    b.Encapsulate(new Bounds(q.center + o, q.size));
                }
                var c = p.World(new(b.center.x, 0, b.center.z));
                if (p.id != "arch" && p.id != "tower")
                    Yard.Earth(c.x, c.z, p.Turn, b.size.x * 0.82f, b.size.z * 0.82f, 0.85f, 1.5f);
            }
            foreach (var s in new[] { -1, 1 })
            {
                Yard.Earth(s * 5, -38, 0, 1.6f, 1.2f, 0.7f, 0.7f);
                foreach (var u in new[] { -1, 1 })
                {
                    var q = Town.Find("tower").World(new(s * 2.75f, 0, u * 2.75f));
                    Yard.Earth(q.x, q.z, 0, 1.1f, 1.1f, 0.7f, 0.8f);
                }
            }
            var ranch = Town.Find("ranch").At;
            Yard.Straw(ranch.x, ranch.z, 5, 0.8f);
            Yard.Straw(-12, 33, 3.5f, 1);
            Yard.Straw(21.5f, 4, 4.5f, 0.5f);
            Yard.Straw(-22, 18, 4, 0.35f);
        }

        /// <summary>The dish: a low kerb, short stretches of rope on posts with wide gaps, signs nobody reads, and four floodlights.</summary>
        void Dish()
        {
            const int n = 72;
            const float r0 = 12.48f,
                r1 = 12.80f,
                h = 0.085f;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * 360,
                    b = (i + 1) / (float)n * 360 - 0.22f;
                Vector2 a0 = Round(a, r0),
                    b0 = Round(b, r0),
                    a1 = Round(a, r0 + 0.04f),
                    b1 = Round(b, r0 + 0.04f),
                    a2 = Round(a, r1 - 0.06f),
                    b2 = Round(b, r1 - 0.06f),
                    a3 = Round(a, r1),
                    b3 = Round(b, r1);
                Vector3 V(Vector2 q, float y) => new(q.x, y, q.y);
                var s = Near(a0.x, a0.y).shape;
                var c = Color.Lerp(Concrete, Cream, R(0, 0.28f));
                if (i % 9 == 4)
                    c = Color.Lerp(c, WoodDark, 0.18f);
                s.Quad(V(a0, 0), V(a1, h), V(b1, h), V(b0, 0), c);
                s.Quad(V(a1, h), V(a2, h), V(b2, h), V(b1, h), c);
                s.Quad(V(a2, h), V(a3, -0.02f), V(b3, -0.02f), V(b2, h), Color.Lerp(c, Hex("#B47A4C"), 0.35f));
            }
            var say = new[]
            {
                "DO NOT|CLIMB",
                "THE BALL|IS SHY",
                "NO KITES",
                "KEEP 10 FT|IT KNOWS",
                "PLEASE DO|NOT PULL",
                "HUMMING IS|NORMAL",
                "NO REFUNDS",
                "LOOK UP",
            };
            int k = 0;
            foreach (var mid in new[] { 22, 66, 111, 158, 202, 241, 286, 330 })
            {
                var ends = new Vector3[3];
                for (int i = 0; i < 3; i++)
                {
                    var q = Round(mid + (i - 1) * 5.4f, 13.15f);
                    ends[i] = new(q.x, 0.86f, q.y);
                    Post(q.x, q.y);
                }
                for (int i = 0; i < 2; i++)
                    Rope(ends[i], ends[i + 1], 0.16f, 0.032f, k % 2 == 0 ? Tomato : Mustard, 8, 0.01f);
                var at = Round(mid, 13.15f);
                if (k % 2 == 0)
                    Sign(new(at.x, 0, at.y), mid, say[k], 0.78f, 0.44f, 1.28f, k % 4 == 0 ? Cream : Mustard, k % 4 == 0 ? Tomato : Plum);
                k++;
            }
            foreach (var a in new[] { 33, 124, 214, 303 })
                Flood(Round(a, 19.6f));
        }

        void Post(float x, float z)
        {
            var s = Near(x, z).shape;
            int from = s.Count;
            s.Lathe(
                new(x, 0, z),
                new Vector2[] { new(0.13f, 0), new(0.13f, 0.07f), new(0.055f, 0.10f), new(0.05f, 0.5f), new(0.05f, 0.72f), new(0.05f, 0.88f) },
                Concrete,
                Shaper.Paint,
                8,
                null,
                new[] { Concrete, Concrete, Cream, Tomato, Cream }
            );
            s.Ball(new(x, 0.93f, z), 0.075f, Mustard, Shaper.Paint, 7, 4);
            s.Ground(from, 0.25f);
            Yard.Earth(x, z, 0, 0.2f, 0.2f, 0.5f, 0.3f);
            Can(x, z, 0.07f, 0.9f);
        }

        void Can(float x, float z, float r, float h)
        {
            var c = Walls.gameObject.GetComponent<Transform>();
            var g = new GameObject("Post") { layer = Layers.Solid };
            g.transform.SetParent(c, false);
            g.transform.position = new(x, 0, z);
            var b = g.AddComponent<CapsuleCollider>();
            b.radius = r;
            b.height = h + r * 2;
            b.center = new(0, h / 2, 0);
            Town.Obstacles.Add(new(x, z, r));
        }

        /// <summary>A board on a stick, facing outwards from the ball (or wherever yaw says). Lines are separated by |.</summary>
        void Sign(Vector3 at, float yaw, string text, float w, float h, float top, Color board, Color ink, float lean = 3)
        {
            at.y += Yard.Height(at.x, at.z);
            var s = Near(at.x, at.z).shape;
            int from = s.Count;
            s.Box(new(0, top / 2 - 0.05f, -0.045f), new(0.07f, top + 0.1f, 0.05f), Quaternion.identity, Wood, Shaper.Wood, WoodDark);
            s.Box(new(0, top - h / 2, 0), new(w, h, 0.035f), Quaternion.identity, board, Shaper.Paint);
            s.Box(new(0, top - h / 2, -0.006f), new(w + 0.06f, h + 0.06f, 0.03f), Quaternion.identity, ink, Shaper.Paint);
            var lines = text.Split('|');
            int longest = 1;
            foreach (var l in lines)
                longest = Mathf.Max(longest, l.Length);
            var size = Mathf.Min((h - 0.10f) / (lines.Length * 1.35f - 0.35f), (w - 0.12f) / (longest * 0.95f));
            for (int i = 0; i < lines.Length; i++)
                s.Write(lines[i], new(0, top - h / 2 + ((lines.Length - 1) / 2f - i) * size * 1.35f, 0.0195f), Vector3.left, Vector3.up, size, ink, 0.15f);
            for (int e = -1; e <= 1; e += 2)
                s.Ball(new(0, top - h / 2 + e * (h / 2 - 0.04f), 0.02f), 0.013f, Iron, Shaper.Metal, 5, 3);
            s.Ground(from, 0.25f);
            s.Move(from, Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, R(-lean, lean)), Vector3.one));
        }

        /// <summary>A mast with two round lamps that look at the ball all night.</summary>
        void Flood(Vector2 q)
        {
            var s = Near(q.x, q.y).shape;
            int from = s.Count;
            var foot = new Vector3(q.x, 0, q.y);
            var yaw = Mathf.Atan2(-q.x, -q.y) * Mathf.Rad2Deg;
            for (int i = 0; i < 3; i++)
            {
                var a = Round(i * 120 + 60, 0.62f);
                s.Tube(new[] { new Vector3(a.x, 0, a.y), new(a.x * 0.12f, 1.25f, a.y * 0.12f) }, 0.035f, Teal, Shaper.Paint, 6);
                s.Ball(new(a.x, 0.02f, a.y), 0.07f, Iron, Shaper.Paint, 6, 3, new(1, 0.5f, 1));
            }
            s.Lathe(
                Vector3.zero,
                new Vector2[] { new(0.06f, 0.35f), new(0.06f, 1.2f), new(0.09f, 1.22f), new(0.09f, 1.32f), new(0.045f, 1.34f), new(0.04f, 4.3f) },
                Teal,
                Shaper.Paint,
                8,
                null,
                new[] { Teal, Mustard, Mustard, Mustard, Teal }
            );
            s.Box(new(0, 4.3f, 0), new(1.5f, 0.07f, 0.07f), Quaternion.identity, Teal, Shaper.Paint);
            for (int e = -1; e <= 1; e += 2)
            {
                var up = Quaternion.Euler(-31, e * 3, 0) * Quaternion.Euler(90, 0, 0);
                var at = new Vector3(e * 0.55f, 4.48f, 0.06f);
                s.Lathe(
                    at,
                    new Vector2[] { new(0.0f, -0.24f), new(0.14f, -0.22f), new(0.24f, -0.06f), new(0.29f, 0.10f), new(0.31f, 0.12f), new(0.26f, 0.12f) },
                    Tomato,
                    Shaper.Paint,
                    12,
                    up,
                    new[] { Tomato, Tomato, Cream, Mustard, Cream }
                );
                s.Glow = 1;
                s.Lathe(at, new Vector2[] { new(0.265f, 0.10f), new(0.15f, 0.135f), new(0, 0.145f) }, Bulb, Shaper.Glass, 12, up);
                s.Glow = 0;
            }
            s.Tube(
                new[]
                {
                    new Vector3(0.03f, 4.2f, -0.03f),
                    new(0.07f, 2.4f, -0.05f),
                    new(0.06f, 0.5f, -0.06f),
                    new(0.3f, 0.03f, -0.5f),
                    new(0.9f, 0.02f, -0.8f),
                },
                0.014f,
                Iron,
                Shaper.Paint,
                4
            );
            s.Ground(from, 0.4f);
            var m = Matrix4x4.TRS(foot, Quaternion.Euler(0, yaw, 0), Vector3.one);
            s.Move(from, m);
            Can(q.x, q.y, 0.14f, 4);
            Yard.Earth(q.x, q.y, yaw, 0.8f, 0.8f, 0.4f, 0.5f);
            for (int e = -1; e <= 1; e += 2)
            {
                var at = m.MultiplyPoint3x4(new(e * 0.55f, 4.56f, 0.24f));
                beams.Halo(at, Warm, 1.1f, 0.75f);
                beams.Halo(at, Warm, 0.35f, 0.9f);
                beams.Cone(at, Vector3.Lerp(at, Ball.Centre + Vector3.up * e * 1.5f, 0.52f), 0.22f, 2.1f, Warm, 0.13f);
            }
            DayLight.AddFlood(transform, m.MultiplyPoint3x4(new(0, 4.6f, 0.3f)), Ball.Centre + Vector3.up * 0.8f, new Color(1, 0.80f, 0.56f), 330, 34, 74);
        }

        // ---- along the highway -----------------------------------------------------------------------------------------------------------------------------------------
        void Road()
        {
            Vector3? last = null;
            for (int i = -8; i <= 8; i++)
            {
                float x = i * 27 + 12,
                    z = -56.3f;
                if (Mathf.Abs(i) < 4)
                    Put("telephone_pole", x, z, R(-2, 2), 1, true);
                else
                    Pole(x, z);
                var at = new Vector3(x, Yard.Height(x, z), z);
                if (last.HasValue)
                    Spans(last.Value, at, 0, 0);
                last = at;
            }
            // a second line turns off into town and ends at the Yarn Barn
            var way = new[] { new Vector3(39, 0, -56.3f), new(47.5f, 0, -30), new(50, 0, -5), new(46, 0, 20), new(35, 0, 40) };
            for (int i = 1; i < way.Length; i++)
            {
                var d = way[Mathf.Min(i + 1, way.Length - 1)] - way[i - 1];
                Put("telephone_pole", way[i].x, way[i].z, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 90);
            }
            for (int i = 0; i + 1 < way.Length; i++)
            {
                float Yaw(int k)
                {
                    if (k == 0)
                        return 0;
                    var d = way[Mathf.Min(k + 1, way.Length - 1)] - way[k - 1];
                    return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 90;
                }
                Spans(way[i], way[i + 1], Yaw(i), Yaw(i + 1));
            }
            Wire(new(50, 6.2f, -5), Town.Find("barn").World(new(0, 7.1f, -3.6f)), 0.9f, 0.016f, false);
            var pole = Town.Find("diner").World(new(-3.5f, 4.9f, -1));
            Wire(new(-42, 7.1f, -56.3f), pole, 1.6f, 0.016f, false);
            Put("bus_stop", 11.5f, -43.1f, 180);
            Put("gas_pump", -17, -41.4f, 180);
            Put("phone_booth", -22.6f, -40.2f, 158);
            Put("trash_can", -14.2f, -40.7f, 30);
            Put("barrel", -19.4f, -40.6f, 20);
            Put("barrel", -20.1f, -41.2f, 80);
            Put("crate", -13.2f, -41.6f, 12);
            Put("street_lamp", -12.6f, -42.9f, -70);
            Put("street_lamp", 7.4f, -43.6f, 80);
            Lamp(-12.6f, -42.9f, -70);
            Lamp(7.4f, -43.6f, 80);
            Put("billboard", -27, -67, 36);
            Put("billboard", 33, -69, -32);
            foreach (var (x, z, yaw) in new[] { (-27f, -67f, 36f), (33, -69, -32) })
            {
                var q = Quaternion.Euler(0, yaw, 0);
                for (int i = -1; i <= 1; i++)
                {
                    var at = new Vector3(x, Yard.Height(x, z) + 5.6f, z) + q * new Vector3(i * 2, 0, 1.1f);
                    beams.Halo(at, Warm, 0.8f, 0.5f);
                    beams.Cone(at, at + q * new Vector3(0, -2.6f, -0.9f), 0.12f, 1.1f, Warm, 0.2f, 10);
                }
            }
            Sign(new(22.5f, 0, -54.4f), 5, "TOWN LIMIT|POP. 212|GIVE OR TAKE", 2.0f, 1.25f, 2.35f, Teal, Cream, 1);
            Sign(new(-31, 0, -54.6f), 8, "NEXT TOWN|90 MILES|WHY THOUGH", 1.8f, 1.15f, 2.2f, Cream, Tomato, 2);
        }

        /// <summary>A telephone pole for far away.</summary>
        void Pole(float x, float z)
        {
            var s = Near(x, z).shape;
            var y = Yard.Height(x, z);
            s.Tube(new[] { new Vector3(x, y - 0.5f, z), new(x + 0.09f, y + 7.45f, z) }, 0.14f, WoodDark, Shaper.Wood, 5);
            s.Box(new(x + 0.2f, y + 6.95f, z), new(0.14f, 0.16f, 1.96f), Quaternion.identity, Wood);
            s.Box(new(x + 0.2f, y + 6.35f, z), new(0.12f, 0.13f, 1.2f), Quaternion.identity, Wood);
        }

        /// <summary>The wires between two telephone poles.</summary>
        void Spans(Vector3 a, Vector3 b, float yawA, float yawB)
        {
            foreach (var o in new[] { -0.86f, -0.45f, 0.45f, 0.86f })
            {
                Vector3 p = a + Quaternion.Euler(0, yawA, 0) * new Vector3(0.11f, 7.2f, o),
                    q = b + Quaternion.Euler(0, yawB, 0) * new Vector3(0.11f, 7.2f, o);
                Wire(p, q, 1.15f + 0.22f * o, 0.013f, o is -0.86f or 0.45f && a.x > -70 && a.x < 60 && b.x < 60);
            }
        }

        void Wire(Vector3 a, Vector3 b, float sag, float r, bool birds)
        {
            if (birds)
                Wires.Add((a, b, sag));
            var mid = (a + b) / 2;
            var way = Hang(a, b, sag, 12);
            Near(mid.x, mid.z).soft.Tube(way, r, Hex("#3A2E38"), Shaper.Paint, 3, false, false, true, null, null, t => 0.30f * t * (1 - t));
        }

        static Vector3[] Hang(Vector3 a, Vector3 b, float sag, int n)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                var t = i / (float)n;
                p[i] = Vector3.Lerp(a, b, t) + Vector3.down * (4 * t * (1 - t) * sag);
            }
            return p;
        }

        void Rope(Vector3 a, Vector3 b, float sag, float r, Color c, int n = 8, float swing = 0, int sides = 6)
        {
            var mid = (a + b) / 2;
            Near(mid.x, mid.z).soft.Tube(Hang(a, b, sag, n), r, c, Shaper.Rope, sides, false, false, false, null, null, t => 4 * swing * t * (1 - t));
        }

        // ---- strings of lights ---------------------------------------------------------------------------------------------------------------------------------------------
        static readonly Color[] Bulbs = { Hex("#FFD98A"), Hex("#FF8A5C"), Hex("#FFD98A"), Hex("#8FE0D0"), Hex("#FFD98A"), Hex("#F7A0BE") };

        /// <summary>A string of bulbs. Every bulb glows, and leaves a little light on the ground at night.</summary>
        void Lights(Vector3 a, Vector3 b, float sag, float gap = 0.95f, float swing = 0.08f)
        {
            var len = (b - a).magnitude;
            int n = Mathf.Max(2, Mathf.RoundToInt(len / gap));
            var mid = (a + b) / 2;
            var s = Near(mid.x, mid.z).soft;
            s.Tube(Hang(a, b, sag, Mathf.Max(8, n)), 0.014f, Hex("#3D3038"), Shaper.Paint, 3, false, false, true, null, null, t => 4 * swing * t * (1 - t));
            for (int i = 0; i < n; i++)
            {
                var t = (i + 0.5f) / n;
                var p = Vector3.Lerp(a, b, t) + Vector3.down * (4 * t * (1 - t) * sag);
                var c = Bulbs[(i + (int)(Mathf.Abs(a.x) * 3)) % Bulbs.Length];
                s.Sway = 4 * swing * t * (1 - t);
                s.Lathe(p, new Vector2[] { new(0.035f, -0.07f), new(0.028f, 0.01f) }, Teal, Shaper.Paint, 5);
                s.Glow = 1;
                s.Ball(p + Vector3.down * 0.125f, 0.07f, c, Shaper.Neon, 6, 4, new(1, 1.25f, 1));
                s.Glow = s.Sway = 0;
                beams.Halo(p + Vector3.down * 0.12f, c, 0.62f, 0.42f);
                if (i % 3 == 1)
                    Yard.Pool(p.x, p.z, 4.2f, 0.13f);
            }
        }

        void LightPole(float x, float z, float yaw = 0)
        {
            Put("string_light_pole", x, z, yaw);
            var q = Quaternion.Euler(0, yaw, 0);
            beams.Halo(new Vector3(x, 3.0f, z) + q * new Vector3(0, 0, 0.2f), Warm, 0.8f, 0.5f);
            Yard.Pool(x, z, 3.2f, 0.22f);
        }

        static Vector3 Hook(Vector2 p, float y = 3.46f) => new(p.x, y, p.y);

        void Bunting(Vector3 a, Vector3 b)
        {
            if (!flags)
                return;
            var d = b - a;
            var flat = new Vector2(d.x, d.z).magnitude;
            var mid = (a + b) / 2;
            int n = Mathf.Max(1, Mathf.RoundToInt(flat / 6));
            for (int i = 0; i < n; i++)
            {
                var c = Vector3.Lerp(a, b, (i + 0.5f) / n);
                Near(mid.x, mid.z)
                    .wind.Add(
                        new CombineInstance
                        {
                            mesh = flags,
                            transform = Matrix4x4.TRS(
                                new Vector3(c.x, c.y - 3.5f, c.z),
                                Quaternion.LookRotation(Vector3.Cross(new Vector3(d.x, 0, d.z).normalized, Vector3.up)),
                                new(flat / n / 6.0f, 1, 1)
                            ),
                        }
                    );
            }
        }

        void Garlands()
        {
            // both sides of the way in, with the lights going to and fro over it
            var left = new Vector2[] { new(-4.5f, -35.2f), new(-4.6f, -30), new(-4.9f, -24.6f), new(-5.6f, -19.6f) };
            var right = new Vector2[] { new(4.5f, -35.2f), new(4.6f, -30), new(4.9f, -24.6f), new(5.6f, -19.6f) };
            foreach (var p in left)
                LightPole(p.x, p.y, 90);
            foreach (var p in right)
                LightPole(p.x, p.y, -90);
            for (int i = 0; i < 3; i++)
            {
                var lit = i % 2 == 0 ? left : right;
                var flags2 = i % 2 == 0 ? right : left;
                Lights(Hook(lit[i]), Hook(lit[i + 1]), 0.42f, 0.8f);
                Bunting(Hook(flags2[i]), Hook(flags2[i + 1]));
            }
            Lights(Hook(left[0]), Hook(right[0]), 0.3f, 0.8f);
            // a ring round the ball, high enough to walk under
            var ring = new List<Vector2>();
            foreach (var a in new[] { 19, 64, 109, 157, 203, 241, 284, 329 })
            {
                var p = Round(a, 20.6f);
                ring.Add(p);
                LightPole(p.x, p.y, a + 180);
            }
            for (int i = 0; i < ring.Count; i++)
                Lights(Hook(ring[i]), Hook(ring[(i + 1) % ring.Count]), 0.75f, 1.05f);
            // over the place in front of the diner, and over the picnic tables
            var diner = Town.Find("diner");
            Vector2 D(float x, float z)
            {
                var p = diner.World(new(x, 0, z));
                return new(p.x, p.z);
            }
            var d0 = D(-4.6f, 7.2f);
            var d1 = D(4.9f, 7.4f);
            LightPole(d0.x, d0.y, diner.Turn + 180);
            LightPole(d1.x, d1.y, diner.Turn + 180);
            for (int e = -1; e <= 1; e++)
            {
                var w = diner.World(new(e * 4.4f, 4.35f, 1.4f));
                Lights(
                    w,
                    Hook(
                        e < 0 ? d0
                        : e > 0 ? d1
                        : Vector2.Lerp(d0, d1, 0.5f)
                    ),
                    0.35f,
                    0.8f
                );
            }
            Lights(Hook(d0), Hook(d1), 0.2f, 0.8f);
            var picnic = new Vector2[] { new(-25.2f, -18.6f), new(-32.8f, -19.6f), new(-33.6f, -12.4f) };
            foreach (var p in picnic)
                LightPole(p.x, p.y, 200);
            for (int i = 0; i < 3; i++)
                Lights(Hook(picnic[i]), Hook(picnic[(i + 1) % 3]), 0.45f, 0.9f);
        }

        // ---- lamps ---------------------------------------------------------------------------------------------------------------------------------------------------------------
        /// <summary>The light of a street lamp whose model stands at x, z.</summary>
        void Lamp(float x, float z, float yaw, float scale = 1)
        {
            var head = new Vector3(x, 0, z) + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 3.34f, 0.88f) * scale;
            Shine(beams, head, Warm, 1, 3.1f, new(x, 0, z));
            DayLight.AddLamp(transform, head + Vector3.down * 0.35f, new Color(1, 0.76f, 0.46f), 26, 13);
        }

        static void Shine(Beams b, Vector3 head, Color c, float much, float wide, Vector3? post = null)
        {
            b.Halo(head, c, 1.5f, 0.55f * much);
            b.Halo(head, c, 0.4f, 0.8f * much);
            b.Cone(head + Vector3.up * 0.05f, new(head.x, 0.02f, head.z), 0.2f, wide * 0.72f, c, 0.20f * much, 18, post);
            Yard.Pool(head.x, head.z, wide * 1.7f, 0.95f * much);
        }

        readonly struct Glim
        {
            public readonly string place;
            public readonly Vector3 at;
            public readonly Color c;
            public readonly float bright,
                range,
                halo,
                pool;
            public readonly bool cone;

            public Glim(string place, float x, float y, float z, string c, float bright, float range, float halo, float pool, bool cone = false)
            {
                this.place = place;
                at = new(x, y, z);
                this.c = Hex(c);
                this.bright = bright;
                this.range = range;
                this.halo = halo;
                this.pool = pool;
                this.cone = cone;
            }
        }

        /// <summary>Where every place glows, in its own space.</summary>
        static readonly Glim[] Glims =
        {
            new("arch", -2.4f, 4.2f, 3.2f, "#FFC77E", 20, 13, 0, 0.8f),
            new("arch", 2.4f, 4.2f, 3.2f, "#FFC77E", 20, 13, 0, 0.8f),
            new("arch", 0, 4.4f, -3.0f, "#FFC77E", 20, 13, 0, 0.8f),
            new("booth", 0.3f, 2.5f, 1.2f, "#FFC27A", 12, 8, 1.3f, 0.8f),
            new("barn", 0, 3.7f, 1.6f, "#FFC27A", 26, 12, 2.0f, 0.7f),
            new("barn", 0, 4.6f, 7.0f, "#FFB468", 24, 14, 0, 1.0f),
            new("hank", 1.3f, 2.3f, 1.1f, "#FFC27A", 14, 9, 1.5f, 0.9f),
            new("slack", 0.2f, 3.4f, 2.3f, "#FFB07A", 16, 10, 1.8f, 0.9f),
            new("gift", 0.4f, 2.5f, 0.4f, "#FFCB8C", 16, 9, 1.4f, 0.4f),
            new("gift", 0, 3.4f, 5.4f, "#FFB0B4", 18, 11, 0, 0.9f),
            new("cattery", 0, 3.0f, 2.3f, "#FFB68C", 14, 10, 1.8f, 0.8f),
            new("ranch", 0, 2.3f, 2.6f, "#FFC27A", 12, 9, 1.4f, 0.8f),
            new("diner", -2.2f, 3.6f, 4.0f, "#FF8FA8", 20, 12, 0, 0.9f),
            new("diner", 1.7f, 3.1f, 2.8f, "#FFC98A", 18, 10, 1.8f, 0.9f),
            new("diner", -1.4f, 2.2f, 2.0f, "#FFD08E", 9, 7, 2.2f, 0.7f),
            new("motel", 6.1f, 4.6f, 6.4f, "#FF8FB0", 24, 15, 0, 1.0f),
            new("motel", 1.2f, 2.5f, 2.1f, "#FFC27A", 12, 10, 1.2f, 0.7f),
            new("motel", -2.9f, 2.5f, 2.1f, "#FFC27A", 10, 9, 1.2f, 0.7f),
            new("motel", -6.6f, 2.5f, -0.6f, "#FFC98A", 14, 9, 1.3f, 0.7f),
            new("tower", 0, 3.0f, 4.6f, "#FFC27A", 12, 9, 1.2f, 0.8f, true),
            new("tower", 0, 22.9f, 0, "#FF4A38", 0, 0, 2.2f, 0),
            new("striker", 0, 4.2f, 2.6f, "#FFC27A", 14, 10, 0, 0.9f),
        };

        /// <summary>Lights up a place: what shines around it, and the pools on the ground. Places that are still tied up get theirs when the ropes come off.</summary>
        public void LampsOf(string id, bool first = false)
        {
            var p = Town.Find(id);
            if (p?.go == null || !p.Open)
                return;
            var own = first ? beams : new Beams();
            bool any = false;
            foreach (var g in Glims)
                if (g.place == id)
                {
                    any = true;
                    var at = p.World(g.at);
                    if (g.halo > 0)
                        own.Halo(at, g.c, g.halo, 0.34f);
                    if (g.cone)
                        own.Cone(at, new(at.x, 0.02f, at.z), 0.15f, 1.9f, g.c, 0.2f);
                    if (g.pool > 0)
                        Yard.Pool(at.x, at.z, 3.2f + g.at.y, g.pool);
                    if (g.bright > 0)
                        DayLight.AddLamp(p.go.transform, g.at, g.c, g.bright, g.range);
                }
            if (any && !first)
            {
                own.Make("Lights of " + id, transform);
                Yard.Bake();
            }
        }

        // ---- the gate, the yards --------------------------------------------------------------------------------------------------------------------------------------------------------
        void Gate()
        {
            foreach (
                var (x, z, yaw) in new[]
                {
                    (-9f, -38.6f, 4f),
                    (-12, -38.9f, 8),
                    (9, -38.5f, -3),
                    (-28.6f, -41.4f, 8),
                    (-31.6f, -41.9f, 12),
                    (17, -40.4f, -6),
                    (20, -40.9f, -12),
                }
            )
                Put("fence_wood", x, z, yaw + R(-1.5f, 1.5f));
            Put("mailbox", -7.4f, -35.6f, 140);
            Put("signpost", 6.4f, -26.2f, 184);
            Put("hay_bale", -8.9f, -37.4f, 12);
            Put("hay_bale", -9.0f, -37.4f, 20, 1, false, 0.63f);
            Put("hay_bale", -10.4f, -37.5f, -6);
            Put("barrel", 7.4f, -37.5f, 0);
            Put("cactus_c", 8.5f, -37.3f, 40);
            Put("cactus_c", -6.9f, -39.6f, 120, 0.9f);
            foreach (
                var (x, z, yaw) in new[]
                {
                    (22.6f, -4.9f, 10f),
                    (-23.4f, 2.6f, 165),
                    (-19.9f, -26.4f, -70),
                    (18.8f, -33.6f, 70),
                    (14.9f, -24.2f, 40),
                    (25.4f, 15.4f, -60),
                    (-16.1f, 21.6f, 200),
                    (-1.4f, 28.4f, -50),
                    (7.8f, 37.4f, 35),
                    (26, -14.6f, 60),
                    (-25, -12.2f, 215),
                }
            )
            {
                Put("street_lamp", x, z, yaw);
                Lamp(x, z, yaw);
            }
            for (int i = 0; i < 4; i++)
            {
                var a = new[] { 55, 168, 235, 301 }[i];
                var p = Round(a, 22.2f);
                Put("porch_speaker", p.x, p.y, a + 180);
            }
        }

        void Yards()
        {
            Put("boom_shed", 30.6f, -11.8f, -69);
            quiet.Add(new(26.6f, -10.3f, 4));
            Put("crate", 28.4f, -15.2f, 20);
            Put("crate", 29.3f, -15.6f, 48);
            Put("crate", 28.8f, -15.4f, 5, 0.8f, true, 0.84f);
            Put("barrel", 33, -8.4f); // boom shed
            Put("hay_bale", 22.9f, 9.0f, 70);
            Put("hay_bale", 23.5f, 9.7f, 78);
            Put("hay_bale", 23.2f, 9.4f, 60, 1, true, 0.63f);
            Put("barrel", 22.5f, -2.9f, 40);
            Put("barrel", 23.2f, -3.6f, 10);
            Put("crate", 31.8f, 8.8f, 25); // barn
            Put("barrel", 24.2f, 18.6f);
            Put("barrel", 24.6f, 19.4f, 90);
            Put("crate", 17.9f, 24.2f, 35);
            Put("paddling_pool", -15.4f, 27.0f, 20);
            Put("trash_can", -18.3f, 22.2f, 80);
            Put("crate", -25.6f, 20.9f, 33);
            Put("crate", -25.2f, 15.2f, 12, 0.9f); // slack shack, cats
            Put("hay_bale", -11.4f, 33.3f, 15);
            Put("hay_bale", -12.7f, 33.1f, 8);
            Put("hay_bale", -12.0f, 33.2f, 20, 1, true, 0.63f);
            Put("hay_bale", -11.8f, 34.7f, 80);
            Put("barrel", -1.6f, 33.6f);
            Put("windmill", -38, 27, 126);
            Put("rock_a", -36.4f, 25.2f, 30, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector2(-12.9f, 37.5f) + Round(80, 3.05f) * i;
                Put("fence_wood", p.x, p.y, -10 + R(-2, 2));
            } // ranch
            Put("picnic_table", -28.4f, -16.0f, 25);
            Put("picnic_table", -32.2f, -15.0f, -30);
            Put("picnic_table", -29.6f, -20.2f, 70);
            Put("trash_can", -25.6f, -16.6f, 10);
            Put("cactus_b", -35.4f, -16.2f, 70); // picnic
            var d = Town.Find("diner");
            var q = d.World(new(4.2f, 0, 3.4f));
            Chalk(q.x, q.z, d.Turn + 12, "TODAY|EGGS", "TOMORROW|EGGS");
            q = d.World(new(-4.4f, 0, 2.6f));
            Put("barrel", q.x, q.z);
            q = d.World(new(6.6f, 0, -1.2f));
            Put("trash_can", q.x, q.z, 40);
            q = d.World(new(6.8f, 0, 0.2f));
            Put("cactus_b", q.x, q.z, 10, 0.9f);
            var g = Town.Find("gift");
            q = g.World(new(-4.5f, 0, 4.1f));
            Chalk(q.x, q.z, g.Turn - 14, "LOST IT?|WE SOLD IT", "ASK ABOUT|THE MOOSE");
            q = g.World(new(5.1f, 0, 1.6f));
            Put("barrel", q.x, q.z, 60);
            q = g.World(new(5.3f, 0, 0.6f));
            Put("cactus_c", q.x, q.z, 60, 0.9f);
            q = g.World(new(5.0f, 0, -1.6f));
            Put("cactus_a", q.x, q.z, 100, 0.9f);
            var m = Town.Find("motel");
            q = m.World(new(1, 0, 9));
            quiet.Add(new(q.x, q.z, 5.5f));
            q = m.World(new(-5, 0, 7));
            quiet.Add(new(q.x, q.z, 4));
            q = m.World(new(9.9f, 0, 2.6f));
            Put("cactus_a", q.x, q.z, 60);
            q = m.World(new(3.6f, 0, 4.6f));
            Put("cactus_c", q.x, q.z, 0);
            q = m.World(new(4.6f, 0, 4.3f));
            Put("rock_a", q.x, q.z, 40, 0.5f);
            q = m.World(new(-3.4f, 0, 4.4f));
            Put("trash_can", q.x, q.z);
            q = Town.Find("booth").World(new(2.5f, 0, -0.6f));
            Put("barrel", q.x, q.z, 10);
            q = Town.Find("booth").World(new(2.4f, 0, 0.4f));
            Put("cactus_c", q.x, q.z, 30, 0.75f);
            Sign(new(-6.2f, 0, -18.9f), 190, "QUEUE|STARTS HERE|AND ENDS HERE", 1.15f, 0.72f, 1.5f, Cream, Teal);
            Sign(new(14.3f, 0, -33.6f), 160, "RING THE BELL|WIN A SMALL THING", 1.5f, 0.6f, 1.55f, Pink, Plum);
            Sign(new(-14, 0, 24.2f), 160, "NO LIFEGUARD|NO WATER", 1.15f, 0.6f, 1.3f, Cream, Teal);
        }

        /// <summary>A chalkboard with something written on its front.</summary>
        void Chalk(float x, float z, float yaw, string top, string low)
        {
            Put("chalkboard", x, z, yaw);
            var s = Near(x, z).shape;
            int from = s.Count;
            var up = new Vector3(0, 0.73f, -0.17f).normalized;
            var mid = new Vector3(0, 0.635f, 0.157f);
            int i = 0;
            foreach (var line in (top + "|" + low).Split('|'))
            {
                var size = Mathf.Min(0.10f, 0.50f / (line.Length * 0.95f));
                s.Write(line, mid + up * (0.25f - 0.165f * i), Vector3.left, up, size, i < 2 ? Cream : Mustard, 0.14f, false, Shaper.Paint, 0.03f);
                i++;
            }
            s.Move(from, Matrix4x4.TRS(new(x, 0, z), Quaternion.Euler(0, yaw, 0), Vector3.one));
        }

        /// <summary>The edge of town: posts with two strands of twine, open where the highway runs through.</summary>
        void Fence()
        {
            const int n = 112;
            var last = new Vector3();
            bool had = false;
            for (int i = 0; i <= n; i++)
            {
                var p = Round(i / (float)n * 360, 55.4f);
                if (Mathf.Abs(p.y + 49.5f) < 6.2f)
                {
                    if (had)
                        Barrier(last);
                    had = false;
                    continue;
                }
                var lean = Quaternion.Euler(Mathf.Sin(i * 1.7f) * 5, i * 37, Mathf.Sin(i * 2.9f) * 6);
                var s = Near(p.x, p.y).shape;
                int from = s.Count;
                float h = 1.22f + 0.08f * Mathf.Sin(i * 4.1f);
                s.Box(
                    new(0, h / 2 - 0.12f, 0),
                    new(0.12f, h + 0.1f, 0.12f),
                    Quaternion.identity,
                    Color.Lerp(Wood, WoodLight, Mathf.Repeat(i * 0.37f, 1) * 0.6f),
                    Shaper.Wood,
                    WoodDark
                );
                s.Ground(from, 0.3f);
                s.Move(from, Matrix4x4.TRS(new(p.x, 0, p.y), lean, Vector3.one));
                var at = new Vector3(p.x, 0, p.y);
                if (had)
                    foreach (var y in new[] { 0.55f, 0.98f })
                        Rope(
                            last + Vector3.up * (y + 0.03f * Mathf.Sin(i * 3)),
                            at + Vector3.up * (y + 0.03f * Mathf.Sin(i * 3 + 3)),
                            0.07f + 0.05f * Mathf.Repeat(i * 0.618f, 1),
                            0.022f,
                            Twine,
                            3,
                            0,
                            4
                        );
                else if (i > 0)
                    Barrier(at);
                last = at;
                had = true;
            }
        }

        void Barrier(Vector3 at)
        {
            Sign(
                new(at.x * 1.01f, 0, at.z < -49.5f ? -54.9f : -44.1f),
                at.x > 0 ? -90 : 90,
                at.z < -49.5f ? "ROAD ENDS|EVENTUALLY" : "THANKS FOR|STOPPING",
                1.2f,
                0.62f,
                1.6f,
                Mustard,
                Plum,
                5
            );
        }

        // ---- what grows here ------------------------------------------------------------------------------------------------------------------------------------------------------------
        /// <summary>Room for a plant: not on paths, in the working ring, on the lanes, in anybody's way or on the road.</summary>
        bool Room(float x, float z, float r)
        {
            var m = Mathf.Sqrt(x * x + z * z);
            if (m < 18.5f + r || Mathf.Abs(z + 49.5f) < 6.4f + r || Mathf.Abs(x) < 6 && z < 0 && z > -46)
                return false;
            if (m > 66)
                return true;
            foreach (var q in quiet)
                if (new Vector2(q.x - x, q.y - z).sqrMagnitude < (q.z + r) * (q.z + r))
                    return false;
            foreach (var p in Town.Places)
            {
                var s = p.World(p.spot + Vector3.forward * 3);
                if (new Vector2(s.x - x, s.z - z).sqrMagnitude < (4.6f + r) * (4.6f + r))
                    return false;
            }
            return Yard.PathAt(x, z) < 0.22f && Town.Clear(x, z, r + 0.35f);
        }

        bool Find(float r0, float r1, float size, out float x, out float z)
        {
            for (int i = 0; i < 14; i++)
            {
                var p = Round(R(0, 360), Mathf.Sqrt(R(r0 * r0, r1 * r1)));
                x = p.x;
                z = p.y;
                if (Room(x, z, size))
                    return true;
            }
            x = z = 0;
            return false;
        }

        void Plants()
        {
            float k = Game.Light ? 0.45f : 1;
            float x,
                z;
            void Some(string model, int n, float r0, float r1, float size, float s0, float s1)
            {
                for (int i = 0; i < n * (k < 1 ? 0.45f : 1); i++)
                    if (Find(r0, r1, size * s1, out x, out z))
                        Put(model, x, z, R(0, 360), R(s0, s1), true, r0 > 60 ? -0.15f : 0);
            }
            Some("cactus_a", 7, 36, 53, 0.7f, 0.85f, 1.15f);
            Some("cactus_b", 5, 34, 53, 0.8f, 0.8f, 1.15f);
            Some("cactus_c", 5, 24, 52, 0.7f, 0.7f, 1.1f);
            Some("joshua_tree", 6, 38, 53, 1.2f, 0.9f, 1.25f);
            Some("rock_c", 4, 42, 53, 1.8f, 0.55f, 0.9f);
            Some("rock_b", 5, 38, 53, 1.1f, 0.5f, 0.95f);
            Some("rock_a", 10, 23, 53, 1.0f, 0.35f, 0.8f);
            Some("shrub_a", 6, 22, 52, 0.7f, 0.7f, 1.15f);
            Some("shrub_b", 6, 22, 52, 0.6f, 0.7f, 1.2f);
            Some("dry_grass", (int)(34 * k), 19, 48, 0.4f, 0.7f, 1.2f);
            Some("cactus_a", 10, 58, 120, 1, 0.9f, 1.4f);
            Some("joshua_tree", (int)(12 * k), 58, 120, 1.5f, 0.9f, 1.5f);
            Some("rock_c", 12, 59, 125, 2, 0.8f, 2.4f);
            Some("rock_b", 9, 58, 120, 1.5f, 0.8f, 2.2f);
            Some("cactus_b", 8, 57, 90, 1, 0.8f, 1.4f);
            for (int i = 0; i < 60 * k; i++)
                if (Find(74, 260, 1, out x, out z))
                    Saguaro(x, z, R(0.8f, 1.35f));
            int sage = k < 1 ? 46 : 135;
            for (int i = 0; i < sage; i++)
                if (Find(i % 3 == 0 ? 20 : 45, i % 3 == 0 ? 54 : 190, 0.5f, out x, out z))
                    Sage(x, z, R(0.55f, 1.2f) * (new Vector2(x, z).magnitude > 70 ? 1.6f : 1));
            int tufts = (int)(1500 * k);
            for (int i = 0; i < tufts; i++)
            {
                var p = Round(R(0, 360), Mathf.Sqrt(R(18.6f * 18.6f, 78 * 78)));
                if (Mathf.PerlinNoise(p.x * 0.09f + 40, p.y * 0.09f + 60) < R(0.30f, 0.55f))
                    continue;
                var on = Yard.PathAt(p.x, p.y);
                if (on > 0.30f || Mathf.Abs(p.y + 49.5f) < 4.9f || !Town.Clear(p.x, p.y, 0.05f) && Maybe(0.7f))
                    continue;
                int n = on > 0.03f ? 2 : 1 + dice.Next(3);
                for (int j = 0; j < n; j++)
                    Tuft(p.x + R(-0.6f, 0.6f), p.y + R(-0.6f, 0.6f), R(0.6f, 1.3f), j > 0);
            }
            // grass collects where nobody steps: along walls and fences
            foreach (var o in Town.Obstacles.ToArray())
            {
                if (new Vector2(o.x, o.y).magnitude < 18 || Maybe(1 - 0.75f * k))
                    continue;
                for (int j = 0; j < 2; j++)
                {
                    var p = new Vector2(o.x, o.y) + Round(R(0, 360), o.z + R(0.02f, 0.2f));
                    if (Yard.PathAt(p.x, p.y) < 0.5f && Mathf.Abs(p.y + 49.5f) > 4.8f)
                        Tuft(p.x, p.y, R(0.5f, 1.0f), true);
                }
            }
            for (int i = 0; i < 120 * k; i++)
                if (Find(19, 60, 0.1f, out x, out z) && !Indoors(x, z))
                    beams.Firefly(new(x, R(0.4f, 1.9f), z), Color.Lerp(Hex("#FFE27A"), Hex("#B8F07A"), R(0, 1)), R(0.10f, 0.17f), R(0, 1));
        }

        static readonly Color GrassLow = Hex("#9C7A3E"),
            Grass1 = Hex("#E3C46C"),
            Grass2 = Hex("#CBB46A"),
            Grass3 = Hex("#F0D68C");

        /// <summary>Floors where nothing grows: x from, x to, z from, z to in the space of the building.</summary>
        static readonly (string id, Vector4 floor)[] Floors =
        {
            ("barn", new(-4.9f, 4.9f, -3.75f, 4)),
            ("gift", new(-4.1f, 4.1f, -3.2f, 3.1f)),
            ("motel", new(-9.1f, 9.1f, -3.7f, 2.9f)),
            ("diner", new(-5.2f, 5.2f, -2.3f, 1.5f)),
            ("booth", new(-1.1f, 1.6f, -1.7f, 1.1f)),
            ("ranch", new(-2.7f, 2.7f, -2.2f, 2.2f)),
            ("slack", new(-1.2f, 1.7f, -1.3f, 1.4f)),
            ("cattery", new(-2, 2, -1.8f, 1.5f)),
        };

        static bool Indoors(float x, float z)
        {
            foreach (var (id, f) in Floors)
            {
                var p = Town.Find(id);
                var q = Quaternion.Euler(0, -p.Turn, 0) * (new Vector3(x, 0, z) - p.At);
                if (q.x > f.x && q.x < f.y && q.z > f.z && q.z < f.w)
                    return true;
            }
            return false;
        }

        /// <summary>A tuft of dry grass.</summary>
        void Tuft(float x, float z, float size, bool small = false)
        {
            if (Indoors(x, z))
                return;
            var s = small && new Vector2(x, z).magnitude < 64 ? Near(x, z).low : Near(x, z).soft;
            float y = Yard.Height(x, z);
            int n = 7 + dice.Next(4);
            var top = Color.Lerp(Maybe(0.5f) ? Grass1 : Grass2, Grass3, R(0, 0.7f));
            var turn = R(0, 360);
            for (int i = 0; i < n; i++)
            {
                var a = turn + i * 360f / n + R(-25, 25);
                var o = Round(a, R(0.01f, 0.06f) * size);
                var lean = Round(a + R(-20, 20), R(0.10f, 0.34f) * size);
                s.Blade(
                    new(x + o.x, y - 0.02f, z + o.y),
                    new(x + o.x + lean.x, y + R(0.20f, 0.50f) * size, z + o.y + lean.y),
                    0.042f * size,
                    GrassLow,
                    top,
                    0.07f * size
                );
            }
        }

        /// <summary>A round dusty bush.</summary>
        void Sage(float x, float z, float size)
        {
            var b = Near(x, z);
            var s = b.soft;
            int from = s.Count;
            float y = Yard.Height(x, z);
            var c = Color.Lerp(Hex("#8C9A72"), Maybe(0.35f) ? Hex("#C0A265") : Hex("#70875F"), R(0, 0.9f));
            int n = 3 + dice.Next(2);
            for (int i = 0; i < n; i++)
            {
                var o = Round(i * 360f / n + R(-30, 30), i == 0 ? 0 : R(0.22f, 0.40f) * size);
                var r = (i == 0 ? 0.42f : R(0.22f, 0.34f)) * size;
                s.Ball(
                    new(x + o.x, y + r * 0.62f, z + o.y),
                    r,
                    Color.Lerp(c, Hex("#E0D2A0"), R(0, 0.22f)),
                    Shaper.Wool,
                    7,
                    size > 1 ? 3 : 4,
                    new(1, 0.85f, 1),
                    0.5f
                );
            }
            s.Ground(from, 0.5f * size + y, 0.35f);
            if (new Vector2(x, z).magnitude < 64)
                Yard.Earth(x, z, 0, 0.4f * size, 0.4f * size, 0.45f, 0.5f);
        }

        /// <summary>A tall cactus for the distance.</summary>
        void Saguaro(float x, float z, float size)
        {
            var s = Near(x, z).shape;
            int from = s.Count;
            var c = Color.Lerp(Cactus, Hex("#7FA66A"), R(0, 0.5f));
            float h = R(3.2f, 5.2f);
            static float Fat(float t) => t < 0.85f ? 0.86f + 0.14f * Mathf.Sin(t * 3) : Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow((t - 0.85f) / 0.15f, 2)));
            Color Rib(int i) => i == 0 ? Color.Lerp(c, WoodDark, 0.4f) : c;
            s.Tube(
                new[] { new Vector3(0, -0.4f, 0), new(0, h * 0.3f, 0), new(0.03f, h * 0.6f, 0), new(0.02f, h * 0.87f, 0), new(0, h * 0.96f, 0), new(0, h, 0) },
                0.30f,
                c,
                Shaper.Paint,
                8,
                false,
                false,
                false,
                Fat,
                Rib
            );
            int arms = dice.Next(4);
            for (int i = 0; i < arms; i++)
            {
                var a = Round(i * 150 + R(-30, 30), 1);
                float y = h * R(0.34f, 0.56f),
                    up = R(0.8f, 1.7f),
                    o = R(0.62f, 0.85f);
                s.Tube(
                    new[]
                    {
                        new Vector3(a.x * 0.2f, y, a.y * 0.2f),
                        new(a.x * o * 0.85f, y + 0.02f, a.y * o * 0.85f),
                        new(a.x * o, y + 0.3f, a.y * o),
                        new(a.x * o, y + up * 0.85f, a.y * o),
                        new(a.x * o, y + up, a.y * o),
                    },
                    0.19f,
                    c,
                    Shaper.Paint,
                    6,
                    false,
                    false,
                    false,
                    t => t < 0.8f ? 1 : 0.45f + (1 - t) * 2.5f
                );
            }
            s.Move(from, Matrix4x4.TRS(new(x, Yard.Height(x, z), z), Quaternion.Euler(R(-3, 3), R(0, 360), R(-3, 3)), Vector3.one * size));
        }

        // ---- the horizon -----------------------------------------------------------------------------------------------------------------------------------------------------------------------
        void Horizon()
        {
            foreach (
                var (model, a, r, yaw, scale) in new[]
                {
                    ("mesa_b", -19f, 300f, 20f, 1.7f),
                    ("mesa_a", 24, 330, 190, 1.5f),
                    ("mesa_c", -47, 250, 60, 1.25f),
                    ("mesa_b", 47, 420, 140, 2.0f),
                    ("mesa_a", 78, 260, 10, 1.2f),
                    ("mesa_c", 108, 380, 80, 1.8f),
                    ("mesa_b", 139, 290, 250, 1.1f),
                    ("mesa_a", 168, 400, 30, 1.7f),
                    ("mesa_c", 197, 310, 200, 1.4f),
                    ("mesa_b", 226, 390, 100, 1.6f),
                    ("mesa_a", 258, 280, 300, 1.3f),
                    ("mesa_c", 288, 400, 15, 1.9f),
                    ("mesa_b", 312, 210, 45, 0.8f),
                    ("mesa_a", 3, 520, 75, 2.3f),
                    ("rock_c", 60, 170, 20, 9),
                    ("rock_b", 208, 180, 140, 10),
                    ("rock_c", 331, 160, 200, 7),
                    ("rock_b", 92, 190, 60, 8),
                }
            )
            {
                var p = Round(a, r);
                Put(model, p.x, p.y, yaw, scale, false, model[0] == 'm' ? -1.5f : -scale * 0.3f);
            }
            Ridge(450, 16, 34, 3.1f, "#A8533C", "#D98A5C", 0.6f);
            Ridge(590, 34, 62, 7.7f, "#8A4C5C", "#C07A6C", 0.45f);
            Ridge(760, 60, 112, 12.4f, "#6E5585", "#9A7FA6", 0.2f);
            for (int i = 0; i < 9; i++)
            {
                var p = Round(R(0, 360), R(190, 420));
                beams.Halo(new(p.x, Yard.Height(p.x, p.y) + 2.2f, p.y), Warm, R(1.6f, 2.8f), 0.8f);
            } // somebody lives out there
            var star = new Color[] { new(0.85f, 0.9f, 1), new(1, 0.93f, 0.8f), new(1, 1, 1), new(1, 0.82f, 0.75f) };
            var sky = new Beams();
            for (int i = 0; i < 150; i++)
            {
                var d = new Vector3(R(-1, 1), R(0.05f, 1.1f), R(-1, 1));
                sky.Star(d, star[i % 4], i % 11 == 0 ? R(0.011f, 0.015f) : R(0.004f, 0.008f), i % 11 == 0 ? 0.8f : 0.5f, R(0, 1));
            }
            sky.Moon(new(1, 0.95f, 0.82f), 0.105f);
            sky.Make("Moon and stars", transform, true);
        }

        /// <summary>A chain of mountains all the way round: steps and peaks, with a lit and a dark side.</summary>
        void Ridge(float r, float low, float high, float seed, string dark, string light, float steps)
        {
            const int n = 132;
            var s = new Shaper();
            Color a = Hex(dark),
                b = Hex(light);
            float High(int i)
            {
                var w = (i % n) / (float)n * 6.2832f;
                float x = Mathf.Cos(w) * 4,
                    z = Mathf.Sin(w) * 4;
                var v = Mathf.PerlinNoise(x + seed, z + seed) * 0.65f + (1 - Mathf.Abs(Mathf.PerlinNoise(x * 2.7f + seed * 2, z * 2.7f) * 2 - 1)) * 0.35f;
                var q = Mathf.Round(v * 5) / 5;
                v = Mathf.Lerp(v, q, steps);
                return Mathf.Lerp(low * 0.35f, high, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.28f, 0.8f, v)));
            }
            Vector3 At(int i, float out2, float y)
            {
                var p = Round((i % n) / (float)n * 360, r + out2 + 14 * Mathf.Sin(i % n * 2.4f));
                return new(p.x, y, p.y);
            }
            Vector3 Half(int i, float k, float out2)
            {
                var p = Round(((i + 0.5f) % n) / n * 360, r + out2 + 9 * Mathf.Sin(i % n * 3.1f));
                return new(p.x, Mathf.Lerp(High(i), High(i + 1), 0.5f) * k, p.y);
            }
            void Face(Vector3 x, Vector3 y, Vector3 z, int i)
            {
                var m = Vector3.Cross(y - x, z - x).normalized;
                s.Quad(x, y, z, z, Color.Lerp(a, b, Mathf.Clamp01(0.45f + m.x * 0.3f + m.y * 0.4f + (Mathf.Repeat(i * 0.618f, 1) - 0.5f) * 0.22f)));
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 t0 = At(i, 0, High(i)),
                    t1 = At(i + 1, 0, High(i + 1)),
                    m0 = Half(i, 0.52f + 0.12f * Mathf.Sin(i * 1.9f), -20),
                    m1 = Half(i + 1, 0.52f + 0.12f * Mathf.Sin((i + 1) % n * 1.9f), -20),
                    b0 = At(i, -52, -12),
                    b1 = At(i + 1, -52, -12);
                Face(m0, t0, t1, i * 4);
                Face(m0, t1, m1, i * 4 + 1);
                Face(b0, m0, b1, i * 4 + 2);
                Face(b1, m0, m1, i * 4 + 3);
            }
            var g = new GameObject("Mountains");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = s.Make("Mountains");
            var e = g.AddComponent<MeshRenderer>();
            e.sharedMaterial = Lib.I.prop;
            e.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
