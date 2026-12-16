using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All moths: how many, when, what keeps them away. They are no objects, just positions drawn with instancing.</summary>
    public sealed class Moths : MonoBehaviour
    {
        public static Moths I { get; private set; }
        readonly Moth[] all = new Moth[36];
        readonly List<Vector3> lamps = new();
        readonly Vector3?[] lampAt = new Vector3?[6];
        float next,
            stars = -1,
            check;
        bool finale;
        Zapper barn,
            dish;

        sealed class Part
        {
            public Mesh mesh,
                pale;
            public Vector3 at;
            public float flap;
        }

        readonly List<Part> parts = new();
        readonly Matrix4x4[] grid = new Matrix4x4[36],
            gridPale = new Matrix4x4[36];
        readonly Vector4[] tint = new Vector4[36],
            tintPale = new Vector4[36];
        MaterialPropertyBlock block,
            blockPale;
        static readonly int Tint = Shader.PropertyToID("_Tint");

        /// <summary>The finale can tell them what to circle. Null: the ball, and the water tower once Pearl is free.</summary>
        public static (Vector3 at, float radius)? Round;
        static readonly string[] lit = { "barn", "diner", "hank", "slack", "motel", "gift" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Round = null;

        void Awake()
        {
            I = this;
            Round = null;
            Bus.OnDayStart += Clear;
            Bus.OnDayEnd += Home;
            Bus.OnSnapback += Snap;
            block = new();
            blockPale = new();
            for (int i = 0; i < all.Length; i++)
                all[i] = new Moth();
            var g = Lib.Make("moth", transform);
            Read(g.transform, false);
            Dye.Coat(g.transform, "pale moth", Pale);
            Read(g.transform, true);
            Destroy(g);
        }

        void OnDestroy()
        {
            Bus.OnDayStart -= Clear;
            Bus.OnDayEnd -= Home;
            Bus.OnSnapback -= Snap;
            foreach (var m in all)
                m?.End();
            if (I == this)
                I = null;
        }

        void Read(Transform root, bool pale)
        {
            int i = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (pale)
                {
                    parts[i++].pale = f.sharedMesh;
                    continue;
                }
                var n = f.name;
                parts.Add(
                    new Part
                    {
                        mesh = f.sharedMesh,
                        at = root.InverseTransformPoint(f.transform.position),
                        flap = n switch
                        {
                            "wing_l" => -1,
                            "wing_r" => 1,
                            "lower_l" => -0.8f,
                            "lower_r" => 0.8f,
                            _ => 0,
                        },
                    }
                );
            }
        }

        static Color32 Pale(Color32 c, Vector3 at, string part) =>
            Dye.Is(c, 119, 62, 110, 14) ? Dye.H("#B79B7E")
            : Dye.Is(c, 205, 143, 169, 14) ? Dye.H("#F4E4C4")
            : Dye.Is(c, 166, 106, 142, 14) ? Dye.H("#DCC3A0")
            : Dye.Is(c, 248, 193, 194, 14) ? Dye.H("#FFF6DF")
            : c;

        /// <summary>The closest moth that can be hit, for the marker.</summary>
        public Vector3? Nearest(Vector3 from)
        {
            Vector3? best = null;
            float bd = 1e9f;
            foreach (var m in all)
            {
                if (!m.CanHit || m.mood == Moth.Mood.Leave)
                    continue;
                var d = (m.p - from).sqrMagnitude;
                if (d < bd)
                {
                    bd = d;
                    best = m.p;
                }
            }
            return best;
        }

        /// <summary>How many are about.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (var m in all)
                    if (m.Alive)
                        n++;
                return n;
            }
        }
        internal IReadOnlyList<Moth> All => all;

        // ---- what moths know ---------------------------------------------------------------------------------------------------------------
        /// <summary>Is this place protected, by a moth ball or by a zapper?</summary>
        public static bool Covered(Vector3 p) => Mothball.Covers(p) || Zapper.Covers(p);

        /// <summary>Which way is away from what smells or crackles here, and how strongly.</summary>
        internal static Vector3 Stink(Vector3 p)
        {
            var sum = Vector3.zero;
            foreach (var b in Mothball.All)
            {
                var d = p - b.transform.position;
                var m = d.magnitude;
                if (m < Mothball.Radius + 0.8f && Mothball.Covers(b.transform.position))
                    sum += d / Mathf.Max(m, 0.1f);
            }
            foreach (var z in Zapper.All)
            {
                var d = p - z.Light;
                var m = d.magnitude;
                if (m < Zapper.Radius + 0.8f)
                {
                    sum += d / Mathf.Max(m, 0.1f);
                    if (m > Zapper.Radius - 1.5f)
                        z.Crackle();
                }
            }
            return sum;
        }

        /// <summary>A place with light to dance around.</summary>
        internal static Vector3 Lamp(Vector3 from, float seed)
        {
            if (!I)
                return from;
            if (I.lamps.Count == 0)
                foreach (var id in lit)
                    if (Town.Find(id) is { go: { } g })
                        I.lamps.Add(g.transform.TransformPoint(new Vector3(id == "barn" ? 1.5f : 0, 3.1f, id is "barn" ? 4.4f : 3.6f)));
            if (I.lamps.Count == 0)
                return from;
            if (Player.I && Player.I.Lamp && Player.I.Lamp.enabled && DayLight.Night > 0.4f && (Player.I.Eye - from).sqrMagnitude < 15 * 15 && seed % 3 < 1.2f)
                return Player.I.Eye + Player.I.Look * 2.6f + Vector3.up * 0.5f;
            var k = (int)(seed * 1.7f);
            for (int i = 0; i < I.lamps.Count; i++)
            {
                var l = I.lamps[(k + i) % I.lamps.Count];
                if (!Covered(l))
                    return l;
            }
            return new Vector3(Mathf.Cos(seed), 0.25f, Mathf.Sin(seed)) * 20;
        }

        internal static bool Food(Vector3 from, Moth me, out Vector3 at)
        {
            at = default;
            return Loose.I && Loose.I.Heap(from, out at, tasty);
        }

        static readonly System.Func<Loose.Piece, bool> tasty = Tasty;

        static bool Tasty(Loose.Piece a)
        {
            if (a.p.y > 0.8f || a.mat == Mat.Button || Player.I && (Player.I.Feet - a.p).sqrMagnitude < 9 || Covered(a.p))
                return false;
            foreach (var m in I.all)
                if (m.mood is Moth.Mood.Eat or Moth.Mood.Land && (m.Goal - a.p).sqrMagnitude < 0.7f)
                    return false;
            return true;
        }

        /// <summary>What they circle on the last night.</summary>
        internal static (Vector3 at, float radius) Sky
        {
            get
            {
                if (Round.HasValue)
                    return Round.Value;
                var s = Game.I.Save;
                if (s.sawPearl || s.chore < Content.Chores.Length && Content.Chores[s.chore].id == "choose")
                    return (Town.Find("tower").At + Vector3.up * 15, 7.5f);
                return (Ball.Centre + Vector3.up, 12.5f);
            }
        }

        // ---- how many --------------------------------------------------------------------------------------------------------------------------
        void Clear()
        {
            foreach (var m in all)
                m.End();
            next = 1.5f;
            stars = -1;
            finale = false;
        }

        void Home()
        {
            foreach (var m in all)
                if (m.CanHit)
                    m.Go(Moth.Mood.Leave, 8);
        }

        void Snap(bool start)
        {
            if (start)
                Home();
            else
                next = 4;
        }

        /// <summary>How many there should be at this hour.</summary>
        int Wanted(out bool pale)
        {
            var s = Game.I.Save;
            pale = false;
            if (Tension.Snapping)
                return 0;
            if (Game.I.Hour >= 18.5f)
                return Mathf.Clamp(Mathf.RoundToInt(3 + (s.day - 1) * 1.2f), 3, Game.Light ? 8 : 14);
            pale = true;
            if (Game.I.Chores.Now?.id == "moths")
                return 3;
            if (s.day <= 4)
                return 0;
            int n = Loose.I.All.Count;
            return n <= 60 ? 0
                : n > 180 ? 3
                : n > 110 ? 2
                : 1;
        }

        void Update()
        {
            if (!Game.I || !Game.I.Ready || !Player.I)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            bool playing = Game.Playing;
            if ((check -= dt) < 0)
            {
                check = 0.4f;
                if (Game.I.Econ.Has("zapper"))
                    Zap();
            }
            if (Game.I.Finale && Game.I.Save.started)
                Stars(dt);
            else if (finale)
            {
                finale = false;
                Home();
                foreach (var m in all)
                    if (m.mood == Moth.Mood.Star)
                        m.Go(Moth.Mood.Leave, 10);
            }
            else if (playing && (next -= dt) < 0)
            {
                int want = Wanted(out var pale),
                    have = 0;
                Moth free = null;
                foreach (var m in all)
                    if (m.Alive)
                    {
                        if (m.mood is not (Moth.Mood.Leave or Moth.Mood.Dizzy))
                            have++;
                    }
                    else
                        free ??= m;
                next = Random.Range(0.8f, 2f);
                if (have < want && free != null)
                {
                    var a = Random.value * 6.283f;
                    free.Start(new Vector3(Mathf.Cos(a) * 48, Random.Range(4f, 10f), Mathf.Sin(a) * 48), pale, Moth.Mood.Come);
                    if (have >= want - 1)
                        next = Random.Range(4f, 8f);
                }
                else if (have > want)
                    foreach (var m in all)
                        if (m.CanHit && m.mood is Moth.Mood.Lamp or Moth.Mood.Seek)
                        {
                            m.Go(Moth.Mood.Leave, 14);
                            break;
                        }
            }
            Moth loud = null;
            float near = 11 * 11;
            foreach (var m in all)
            {
                if (!m.Alive)
                    continue;
                m.Tick(dt, playing);
                if (!m.Flying || m.mood == Moth.Mood.Star)
                    continue;
                var d = (m.p - Player.I.Eye).sqrMagnitude;
                if (d < near)
                {
                    near = d;
                    loud = m;
                }
            }
            if (loud != null && playing)
            {
                var k = 1 - Mathf.Sqrt(near) / 11;
                Sfx.Loop("moth_loop", 0.5f * k * k + 0.05f, 0.95f + loud.v.magnitude * 0.03f, loud.p, 12);
            }
            Draw();
        }

        void Stars(float dt)
        {
            if (!finale)
            {
                finale = true;
                bool sudden = stars < 0 && Game.I.Save.stats.seconds < 1 || DayLight.Stars > 0.9f;
                stars = 0;
                foreach (var m in all)
                    if (m.Alive)
                        m.Go(Moth.Mood.Star);
                if (sudden)
                    stars = 99;
            }
            int want = Game.Light ? 18 : all.Length,
                have = 0;
            foreach (var m in all)
                if (m.Alive)
                {
                    have++;
                    if (m.mood != Moth.Mood.Star && m.mood != Moth.Mood.Dizzy)
                        m.Go(Moth.Mood.Star);
                }
            if ((stars -= dt) > 50)
            {
                foreach (var m in all)
                    if (!m.Alive && have++ < want)
                    {
                        m.Start(default, false, Moth.Mood.Star);
                        m.Place();
                    }
                stars = 1;
            }
            else if (stars < 0 && have < want)
            {
                stars = Random.Range(0.3f, 0.9f);
                foreach (var m in all)
                    if (!m.Alive)
                    {
                        var a = Random.value * 6.283f;
                        m.Start(new Vector3(Mathf.Cos(a) * 52, Random.Range(6f, 20f), Mathf.Sin(a) * 52), false, Moth.Mood.Star);
                        break;
                    }
            }
        }

        // ---- pictures ----------------------------------------------------------------------------------------------------------------------------
        void Draw()
        {
            int n = 0,
                o = 0;
            var cam = Player.I.Cam ? Player.I.Cam.transform.position : Vector3.zero;
            for (int k = 0; k < parts.Count; k++)
            {
                var part = parts[k];
                n = o = 0;
                foreach (var m in all)
                {
                    if (!m.Alive || (m.p - cam).sqrMagnitude > 80 * 80)
                        continue;
                    var j = m.Squash;
                    var t =
                        Matrix4x4.TRS(m.p, m.Turn, new Vector3(1 + j * 0.5f, 1 - j, 1 + j * 0.5f) * (m.size * 1.25f))
                        * Matrix4x4.TRS(part.at, part.flap == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, part.flap * m.Flap), Vector3.one);
                    var c = Vector4.one * (m.glow * 1.12f);
                    if (m.pale)
                    {
                        gridPale[o] = t;
                        tintPale[o++] = c;
                    }
                    else
                    {
                        grid[n] = t;
                        tint[n++] = c;
                    }
                }
                Show(part.mesh, grid, tint, n, block, k == 0);
                Show(part.pale, gridPale, tintPale, o, blockPale, k == 0);
            }
        }

        static void Show(Mesh mesh, Matrix4x4[] grid, Vector4[] tint, int n, MaterialPropertyBlock b, bool first)
        {
            if (n == 0 || !mesh)
                return;
            if (first)
                b.SetVectorArray(Tint, tint);
            var rp = new RenderParams(Lib.I.loose)
            {
                matProps = b,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 160),
            };
            Graphics.RenderMeshInstanced(rp, mesh, 0, grid, n);
        }

        // ---- the zapper --------------------------------------------------------------------------------------------------------------------------------
        void Zap()
        {
            bool late = Time.timeSinceLevelLoad > 4;
            if (!barn && Town.Find("barn").go is { } b)
                barn = Zapper.Put(b.transform.TransformPoint(new Vector3(4.6f, 0, 5.2f)), b.transform.position, late);
            if (!dish)
                dish = Zapper.Put(new Vector3(7.9f, 0, -11.2f), Vector3.zero, late);
        }
    }

    /// <summary>The porch zapper: a violet lantern on a crook. Moths keep nine metres away from it. Bzzt.</summary>
    public sealed class Zapper : MonoBehaviour
    {
        public static readonly List<Zapper> All = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => All.Clear();

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        public const float Radius = 9;
        Transform lantern;
        float born,
            swing,
            spark,
            quiet;
        Wobble land;
        bool landed;
        public Vector3 Light => transform.position + Vector3.up * 1.9f;

        public static bool Covers(Vector3 p)
        {
            foreach (var z in All)
                if ((z.Light - p).sqrMagnitude < Radius * Radius)
                    return true;
            return false;
        }

        /// <summary>Puts one up. fresh: it falls from the sky and digs itself in.</summary>
        internal static Zapper Put(Vector3 at, Vector3 towards, bool fresh)
        {
            Color wood = Dye.H("#6C4330"),
                iron = Dye.H("#4C4F59"),
                teal = Dye.H("#1F8F8E"),
                plum = Dye.H("#5E2C50"),
                cream = Dye.H("#FFF0D2"),
                violet = Dye.H("#8A45FF");
            var g = new GameObject("Porch zapper");
            g.transform.SetParent(I(at), false);
            g.transform.position = at;
            g.transform.rotation = Quaternion.LookRotation(Way.Flat(towards - at));
            var s = new Shape()
                .Turn(Vector3.zero, Dye.H("#B9AC9C"), 8, 0, 0, new(0.0f, 0f), new(0.24f, 0f), new(0.22f, 0.10f), new(0.09f, 0.15f), new(0, 0.15f))
                .Turn(Vector3.zero, wood, 8, Dye.Wood, 0, new(0.062f, 0.1f), new(0.05f, 2.5f), new(0.066f, 2.52f), new(0.04f, 2.6f), new(0, 2.6f))
                .Box(new(0, 2.42f, 0.25f), new(0.055f, 0.06f, 0.56f), wood, null, 1, Dye.Wood)
                .Box(new(0, 2.25f, 0.13f), new(0.045f, 0.05f, 0.42f), wood, Quaternion.Euler(-48, 0, 0), 1, Dye.Wood);
            s.Box(new(0, 1.55f, -0.062f), new(0.34f, 0.20f, 0.02f), teal, Quaternion.Euler(0, 180, -4))
                .Box(new(0, 1.55f, -0.074f), new(0.27f, 0.03f, 0.012f), cream, Quaternion.Euler(0, 180, 4));
            for (float y = 0.9f; y < 1.2f; y += 0.06f)
                s.Turn(new(0, y, 0), Dye.H("#CFA468"), 8, Dye.Rope, 0, new(0.056f, 0), new(0.072f, 0.03f), new(0.056f, 0.06f));
            s.Put("post", g.transform, Vector3.zero);
            var l = new Shape()
                .Box(new(0, -0.07f, 0), new(0.02f, 0.14f, 0.02f), iron, null, 1, Dye.Metal)
                .Turn(new(0, -0.26f, 0), plum, 6, 0, 0, new(0.21f, 0), new(0.06f, 0.10f), new(0.035f, 0.14f), new(0, 0.14f))
                .Turn(new(0, -0.74f, 0), plum, 6, 0, 0, new(0, 0), new(0.17f, 0), new(0.19f, 0.03f), new(0.17f, 0.06f), new(0, 0.06f));
            for (int i = 0; i < 6; i++)
            {
                var a = i * Mathf.PI / 3;
                l.Box(new(Mathf.Cos(a) * 0.155f, -0.47f, Mathf.Sin(a) * 0.155f), new(0.016f, 0.44f, 0.016f), iron, null, 1, Dye.Metal);
            }
            foreach (var x in new[] { -0.055f, 0.055f })
                l.Turn(new(x, -0.67f, 0), violet, 8, Dye.Neon, 0.22f, new(0, 0), new(0.032f, 0.02f), new(0.032f, 0.36f), new(0, 0.38f));
            l.Turn(new(0, -0.47f, 0), iron, 6, Dye.Metal, 0, new(0.158f, -0.01f), new(0.172f, 0), new(0.158f, 0.01f));
            var z = g.AddComponent<Zapper>();
            z.lantern = l.Put("lantern", g.transform, new Vector3(0, 2.4f, 0.48f)).transform;
            DayLight.AddLamp(z.lantern, new Vector3(0, -0.5f, 0), new Color(0.66f, 0.42f, 1f), 7, 8.5f);
            var c = g.AddComponent<CapsuleCollider>();
            c.radius = 0.14f;
            c.height = 2.5f;
            c.center = Vector3.up * 1.25f;
            g.layer = Layers.Solid;
            z.born = fresh ? 0 : 9;
            z.landed = !fresh;
            if (fresh)
                g.transform.position = at + Vector3.up * 9;
            return z;
            static Transform I(Vector3 _) => Moths.I ? Moths.I.transform : null;
        }

        /// <summary>A moth tries its luck.</summary>
        internal void Crackle()
        {
            if (quiet > 0)
                return;
            quiet = Random.Range(0.5f, 1.4f);
            spark = 0.25f;
            swing += Random.Range(-40f, 40f);
            Fx.Sparks(lantern.TransformPoint(new Vector3(0, -0.5f, 0)), Vector3.up, 5, new Color(0.75f, 0.5f, 1f));
            Sfx.Play("spark", Light, 0.45f, 1.5f, 0.1f, 0.1f, 20);
        }

        void OnDestroy()
        {
            foreach (var f in GetComponentsInChildren<MeshFilter>())
                Destroy(f.sharedMesh);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.034f);
            quiet -= dt;
            spark -= dt;
            born += dt;
            if (!landed)
            {
                var y = Mathf.Max(0, 9 - 16 * born * born);
                var p = transform.position;
                p.y = y;
                transform.position = p;
                if (y <= 0)
                {
                    landed = true;
                    land.Kick(4);
                    swing = 160;
                    Fx.Puff(p, Dye.H("#E3B57E"), 10, 0.5f, 2.4f);
                    Sfx.Play("land", p, 0.9f, 0.7f, 0, 0, 40);
                    Crackle();
                }
            }
            var j = land.Tick(dt, 170, 9);
            transform.localScale = new Vector3(1 + j * 0.5f, 1 - j, 1 + j * 0.5f);
            swing *= Mathf.Exp(-0.9f * dt);
            var t = Time.time;
            lantern.localRotation = Quaternion.Euler(
                Mathf.Sin(t * 1.3f + transform.position.x) * 4,
                0,
                Mathf.Sin(t * 5.2f) * Mathf.Clamp(swing * 0.2f, -24, 24)
            );
            lantern.localScale = Vector3.one * (spark > 0 ? 1 + spark * 0.35f : 1);
        }
    }
}
