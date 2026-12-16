using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BigTangle
{
    /// <summary>The outside of the ball as an animal feels it: straps where there are straps, bare yarn (or the bottom of a hole) where there are none.</summary>
    public static class Surf
    {
        /// <summary>From the centre of the ball to its surface in a direction. strap is the twine that lies there, or null.</summary>
        public static float Height(Vector3 dir, out Strap strap)
        {
            float3 d = dir;
            float r = 2.9f;
            strap = Ball.I.straps.At(d);
            if (strap != null)
            {
                float v = math.atan2(math.dot(d, strap.along), math.dot(d, strap.at)) * Ball.R / (strap.len * 0.5f),
                    u = math.asin(math.clamp(math.dot(d, strap.across), -1, 1)) * Ball.R / math.max(0.1f, strap.HalfWidth(v));
                r = math.length(strap.Point(math.clamp(u, -1, 1), math.clamp(v, -1, 1)));
            }
            if (Ball.I.field.Cast(d * 9.4f, -d, 7f, out var p, out _))
                r = Mathf.Max(r, math.length(p));
            return r;
        }

        public static float Height(Vector3 dir) => Height(dir, out _);

        /// <summary>Some metres along the surface from dir towards go.</summary>
        public static Vector3 Along(Vector3 dir, Vector3 go, float metres, float r)
        {
            var a = metres / Mathf.Max(r, 1);
            return (dir * Mathf.Cos(a) + go * Mathf.Sin(a)).normalized;
        }
    }

    /// <summary>Runs an animal's plans: coroutines that stand still with the game, can be nested, and can be dropped at any moment for a better plan.</summary>
    public sealed class Mind
    {
        readonly Stack<IEnumerator> doing = new();
        int changes;
        public bool Idle => doing.Count == 0;

        public void Do(IEnumerator plan)
        {
            changes++;
            doing.Clear();
            doing.Push(plan);
        }

        public void Stop()
        {
            changes++;
            doing.Clear();
        }

        public void Step()
        {
            for (int guard = 0; guard < 32 && doing.Count > 0; guard++)
            {
                var top = doing.Peek();
                int was = changes;
                bool more = top.MoveNext();
                if (was != changes)
                    continue; // somebody had a better idea meanwhile
                if (!more)
                {
                    doing.Pop();
                    continue;
                }
                if (top.Current is IEnumerator inner)
                {
                    doing.Push(inner);
                    continue;
                }
                return;
            }
        }
    }

    /// <summary>Finds its way over the ground: round the ball, the buildings, the player and the others. Looks ahead ten times a second.</summary>
    public struct Way
    {
        public Vector3 dir;
        float wait,
            clock;
        int side,
            turn;
        Vector3 was;
        public int Stuck;

        public void Reset(Vector3 at)
        {
            dir = Vector3.zero;
            wait = clock = 0;
            side = turn = 0;
            was = at;
            Stuck = 0;
        }

        /// <summary>The closest something of this radius can come to the middle of the dish without touching the ball.</summary>
        public static float Keep(float radius) => Mathf.Sqrt(Mathf.Max(0, (Ball.Centre.y + 9f) * (9f - Ball.Centre.y + 2 * radius)));

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v;
        }

        static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

        /// <summary>Which way now? size = radius of the animal, keep = see Keep, crowd = other moving things (null: only the player).</summary>
        public Vector3 Go(Vector3 at, Vector3 to, float size, float keep, float dt, List<Vector4> crowd = null, int me = -1)
        {
            if ((clock += dt) > 1)
            {
                clock = 0;
                Stuck = Flat(at - was).sqrMagnitude < 0.16f ? Stuck + 1 : 0;
                if (Stuck == 2)
                {
                    side = -side;
                    turn = -turn;
                }
                was = at;
            }
            if ((wait -= dt) > 0 && dir != Vector3.zero)
                return dir;
            wait = 0.1f;
            var goal = Round(at, to, keep);
            var want = Flat(goal - at);
            var far = Mathf.Min(want.magnitude, 2.8f);
            want = want.sqrMagnitude < 1e-4f ? (dir == Vector3.zero ? Vector3.forward : dir) : want.normalized;
            if (side == 0)
                side = Random.value < 0.5f ? 1 : -1;
            for (int k = 0; k < 10; k++)
            {
                var a = (k + 1) / 2 * 24f * (k % 2 == 1 ? side : -side);
                var d = Quaternion.AngleAxis(a, Vector3.up) * want;
                if (!Free(at, d, size, k == 0 ? far : Mathf.Min(far, 1.9f), keep, crowd, me))
                    continue;
                if (k > 0)
                    side = a > 0 ? 1 : -1;
                return dir = d;
            }
            return dir = Quaternion.AngleAxis(130 * side, Vector3.up) * want;
        }

        /// <summary>The next corner of the way round the ball.</summary>
        Vector3 Round(Vector3 at, Vector3 to, float keep)
        {
            var a = Flat(at);
            var b = Flat(to);
            if (b.magnitude < keep)
                b = (b.sqrMagnitude < 0.01f ? a : b).normalized * (keep + 0.05f);
            var d = b - a;
            var k = Mathf.Clamp01(Vector3.Dot(-a, d) / Mathf.Max(0.001f, d.sqrMagnitude));
            if ((a + d * k).magnitude >= keep - 0.1f || k <= 0.001f)
            {
                turn = 0;
                return b;
            }
            if (turn == 0)
                turn = Cross(a, b) >= 0 ? 1 : -1;
            var m = Mathf.Max(a.magnitude, 0.1f);
            var ang = Mathf.Atan2(a.z, a.x) + turn * (m > keep + 0.05f ? Mathf.Acos(keep / m) : 0.35f);
            return new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (keep + 0.12f);
        }

        static bool Free(Vector3 at, Vector3 d, float size, float far, float keep, List<Vector4> crowd, int me)
        {
            var next = Flat(at + d * 0.7f);
            if (next.magnitude < keep - 0.05f && next.magnitude < Flat(at).magnitude)
                return false;
            if (Player.I && Near(at, d, far, Player.I.Feet, size + 0.55f))
                return false;
            if (crowd != null)
                for (int i = 0; i < crowd.Count; i++)
                    if (i != me && crowd[i].w > 0 && Near(at, d, Mathf.Min(far, 1.6f), crowd[i], size + crowd[i].w))
                        return false;
            return !Physics.SphereCast(at + Vector3.up * (size + 0.14f), size * 0.94f, d, out _, far, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);
        }

        static bool Near(Vector3 at, Vector3 d, float far, Vector3 thing, float r)
        {
            if (Mathf.Abs(thing.y - at.y) > 1.8f)
                return false;
            var to = Flat(thing - at);
            var m = to.magnitude;
            if (m < r)
                return Vector3.Dot(d, to) > 0;
            var k = Vector3.Dot(to, d);
            return k > 0 && k < far + r && (to - d * k).magnitude < r;
        }

        /// <summary>Is there a wall within the next step?</summary>
        public static bool Wall(Vector3 at, Vector3 d, float size, float step) =>
            Physics.SphereCast(at + Vector3.up * (size + 0.14f), size * 0.8f, d, out _, step + size * 0.2f, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);

        /// <summary>Height of the ground or of something low that can be stepped on.</summary>
        public static float Floor(Vector3 at, float step = 0.35f) =>
            Physics.Raycast(at + Vector3.up * step, Vector3.down, out var hit, step + 0.4f, 1 << Layers.Solid, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0, hit.point.y)
                : 0;

        /// <summary>Nothing solid in the way of an animal here?</summary>
        public static bool Clear(Vector3 at, float size) =>
            !Physics.CheckSphere(at + Vector3.up * (size + 0.15f), size, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);
    }

    /// <summary>How four legs take turns: diagonal pairs when walking, front and back pairs when running.</summary>
    public static class Gait
    {
        /// <summary>leg: 0 front left, 1 front right, 2 back left, 3 back right. swing -1 (forward) .. 1 (back), lift 0..1 while the foot is in the air.</summary>
        public static void Leg(float phase, int leg, float run, out float swing, out float lift)
        {
            float trot = leg is 0 or 3 ? 0 : Mathf.PI,
                dash = leg switch
                {
                    0 => 0f,
                    1 => 0.7f,
                    2 => 3.4f,
                    _ => 4.1f,
                };
            var p = phase + Mathf.Lerp(trot, dash, run);
            swing = Mathf.Sin(p);
            lift = Mathf.Max(0, -Mathf.Cos(p));
        }
    }

    /// <summary>A value on a spring. Kick it and it wobbles back to zero.</summary>
    public struct Wobble
    {
        public float at,
            v;

        public void Kick(float by) => v += by;

        public float Tick(float dt, float stiff = 190, float damp = 11)
        {
            for (int i = 0; i < 2; i++)
            {
                v -= (at * stiff + v * damp) * dt * 0.5f;
                at += v * dt * 0.5f;
            }
            return at = Mathf.Clamp(at, -0.5f, 0.5f);
        }
    }

    /// <summary>Gives a model a new coat: a copy of its mesh with other vertex colours. Made once per coat and kept.</summary>
    public static class Dye
    {
        /// <summary>Surface codes of Prop.hlsl.</summary>
        public const int Paint = 0,
            Metal = 1,
            Knit = 2,
            Wool = 3,
            Neon = 5,
            Wood = 6,
            Rope = 7;
        static readonly Dictionary<string, Mesh> made = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => made.Clear();

        public delegate Color32 Brush(Color32 old, Vector3 at, string part);

        /// <summary>Dyes every part of a model. key names the coat. surface says which code a part gets (-1 = as it was).</summary>
        public static void Coat(Transform root, string key, Brush brush, Func<string, int> surface = null)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var id = key + "/" + f.name;
                if (!made.TryGetValue(id, out var m) || !m)
                {
                    m = UnityEngine.Object.Instantiate(f.sharedMesh);
                    m.name = id;
                    var v = m.vertices;
                    var c = m.colors32;
                    for (int i = 0; i < c.Length; i++)
                    {
                        var n = brush(c[i], v[i], f.name);
                        n.a = c[i].a;
                        c[i] = n;
                    }
                    m.colors32 = c;
                    int code = surface?.Invoke(f.name) ?? -1;
                    if (code >= 0)
                    {
                        var fx = m.uv2;
                        for (int i = 0; i < fx.Length; i++)
                            fx[i].y = (code + 0.5f) / 8;
                        m.uv2 = fx;
                        if (code == Knit)
                        {
                            var uv = m.uv;
                            for (int i = 0; i < uv.Length; i++)
                                uv[i] *= 2.6f;
                            m.uv = uv;
                        }
                    }
                    made[id] = m;
                }
                f.sharedMesh = m;
            }
        }

        public static bool Is(Color32 a, int r, int g, int b, int slack = 9) =>
            Mathf.Abs(a.r - r) <= slack && Mathf.Abs(a.g - g) <= slack && Mathf.Abs(a.b - b) <= slack;

        public static Color H(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }
    }

    /// <summary>Builds small models out of boxes and turned shapes, in the colours and surfaces of the rest of the town.</summary>
    public sealed class Shape
    {
        readonly List<Vector3> v = new(),
            n = new();
        readonly List<Color32> c = new();
        readonly List<Vector2> uv = new(),
            fx = new();
        readonly List<int> t = new();

        void Corner(Vector3 at, Vector3 normal, Color col, int code, float glow, Vector2 map)
        {
            v.Add(at);
            n.Add(normal);
            var k = (Color32)col;
            k.a = 255;
            c.Add(k);
            uv.Add(map);
            fx.Add(new Vector2(glow, (code + 0.5f) / 8));
        }

        /// <summary>A flat face, corners clockwise seen from outside.</summary>
        public Shape Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, int code = 0, float glow = 0)
        {
            var normal = Vector3.Cross(b - a, e - a);
            if (normal.sqrMagnitude < 1e-10f)
                normal = Vector3.Cross(d - b, e - b);
            normal.Normalize();
            int i = v.Count;
            float w = (b - a).magnitude,
                h = (e - a).magnitude;
            Corner(a, normal, col, code, glow, default);
            Corner(b, normal, col, code, glow, new(w, 0));
            Corner(d, normal, col, code, glow, new(w, h));
            Corner(e, normal, col, code, glow, new(0, h));
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            return this;
        }

        /// <summary>A box, tapered towards its top.</summary>
        public Shape Box(Vector3 mid, Vector3 size, Color col, Quaternion? turn = null, float taper = 1, int code = 0, float glow = 0)
        {
            var q = turn ?? Quaternion.identity;
            Vector3 P(int x, int y, int z) =>
                mid + q * new Vector3(x * size.x * 0.5f * (y > 0 ? taper : 1), y * size.y * 0.5f, z * size.z * 0.5f * (y > 0 ? taper : 1));
            Face(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), col, code, glow, true);
            Face(P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), P(-1, -1, -1), col, code, glow, true);
            Face(P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), P(1, -1, -1), col, code, glow, true);
            Face(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), col, code, glow, true);
            Face(P(-1, 1, 1), P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), col, code, glow, true);
            return Face(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), col, code, glow, true);
        }

        Shape Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, int code, float glow, bool turned) =>
            turned ? Face(e, d, b, a, col, code, glow) : Face(a, b, d, e, col, code, glow);

        /// <summary>A shape turned on a lathe around Y: (radius, height) from the bottom to the top, round shading.</summary>
        public Shape Turn(Vector3 foot, Color col, int seg, int code, float glow, params Vector2[] p)
        {
            for (int k = 0; k < p.Length - 1; k++)
            {
                var d = p[k + 1] - p[k];
                var slope = new Vector2(d.y, -d.x).normalized;
                int i0 = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2 / seg;
                    var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var nn = (o * slope.x + Vector3.up * slope.y).normalized;
                    Corner(foot + o * p[k].x + Vector3.up * p[k].y, nn, col, code, glow, new(a * p[k].x, p[k].y));
                    Corner(foot + o * p[k + 1].x + Vector3.up * p[k + 1].y, nn, col, code, glow, new(a * p[k].x, p[k + 1].y));
                    if (s == seg)
                        break;
                    int i = i0 + s * 2;
                    t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
                }
            }
            return this;
        }

        /// <summary>A puffy cushion with this outline (clockwise, seen from +Z).</summary>
        public Shape Puff(Vector3 mid, float depth, Color col, params Vector2[] line)
        {
            foreach (var s in new[] { 1, -1 })
            {
                int i0 = v.Count;
                Corner(mid + Vector3.forward * (depth * s), Vector3.forward * s, col, Dye.Wool, 0, default);
                foreach (var q in line)
                    Corner(mid + new Vector3(q.x * 0.72f, q.y * 0.72f, depth * 0.72f * s), new Vector3(q.x, q.y, 0.9f * s).normalized, col, Dye.Wool, 0, q);
                foreach (var q in line)
                    Corner(mid + (Vector3)q, new Vector3(q.x, q.y, 0.12f * s).normalized, col, Dye.Wool, 0, q);
                int m = line.Length;
                for (int i = 0; i < m; i++)
                {
                    int a = i0 + 1 + i,
                        b = i0 + 1 + (i + 1) % m,
                        a2 = a + m,
                        b2 = b + m;
                    if (s > 0)
                        t.AddRange(new[] { i0, a, b, a, a2, b, b, a2, b2 });
                    else
                        t.AddRange(new[] { i0, b, a, a, b, a2, b, b2, a2 });
                }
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
            m.SetUVs(1, fx);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject Put(string name, Transform parent, Vector3 local, Material mat = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.AddComponent<MeshFilter>().sharedMesh = Done(name);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat ? mat : Lib.I.prop;
            return g;
        }
    }

    /// <summary>What animals say: hearts, Zs and exclamation marks that pop out of them and float away.</summary>
    public sealed class Emote : MonoBehaviour
    {
        public enum Kind
        {
            Heart,
            Zed,
            Bang,
            Star,
        }

        sealed class Bit
        {
            public Transform t;
            public MeshFilter f;
            public float age = 9,
                life,
                size,
                sway;
            public Vector3 p,
                v;
        }

        static Emote me;
        readonly Mesh[] mesh = new Mesh[4];
        readonly Bit[] bits = new Bit[26];
        int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => me = null;

        void Awake()
        {
            me = this;
            Color pink = Dye.H("#FF6F9C"),
                cream = Dye.H("#FFF3DC"),
                sun = Dye.H("#FFC23D");
            var heart = new Vector2[18];
            for (int i = 0; i < heart.Length; i++)
            {
                float a = i * Mathf.PI * 2 / heart.Length,
                    s = Mathf.Sin(a);
                heart[i] = new Vector2(-s * s * s * 0.5f, (13 * Mathf.Cos(a) - 5 * Mathf.Cos(2 * a) - 2 * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) / 32f + 0.06f);
            }
            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                var a = i * Mathf.PI / 5;
                star[i] = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (i % 2 == 0 ? 0.5f : 0.23f);
            }
            mesh[0] = new Shape().Puff(Vector3.zero, 0.2f, pink, heart).Done("Heart");
            mesh[3] = new Shape().Puff(Vector3.zero, 0.14f, sun, star).Done("Star");
            mesh[1] = new Shape()
                .Box(new(0, 0.4f, 0), new(0.8f, 0.2f, 0.2f), cream, null, 1, 0, 0.3f)
                .Box(new(0, -0.4f, 0), new(0.8f, 0.2f, 0.2f), cream, null, 1, 0, 0.3f)
                .Box(Vector3.zero, new(0.22f, 0.92f, 0.19f), cream, Quaternion.Euler(0, 0, 44), 1, 0, 0.3f)
                .Done("Zed");
            mesh[2] = new Shape()
                .Box(new(0, 0.18f, 0), new(0.16f, 0.62f, 0.16f), sun, null, 1.7f)
                .Box(new(0, -0.36f, 0), new(0.2f, 0.2f, 0.2f), sun)
                .Done("Bang");
            for (int i = 0; i < bits.Length; i++)
            {
                var g = new GameObject("Emote");
                g.transform.SetParent(transform, false);
                var f = g.AddComponent<MeshFilter>();
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = Lib.I.fluff;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.SetActive(false);
                bits[i] = new Bit { t = g.transform, f = f };
            }
        }

        void OnDestroy()
        {
            foreach (var m in mesh)
                Destroy(m);
            if (me == this)
                me = null;
        }

        public static void Show(Kind k, Vector3 at, float size = 0.2f, float life = 1.5f, float rise = 0.7f)
        {
            if (!me)
            {
                if (!Game.I)
                    return;
                var g = new GameObject("Emotes");
                g.transform.SetParent(Game.I.transform, false);
                g.AddComponent<Emote>();
            }
            var far = Camera.main ? (Camera.main.transform.position - at).magnitude : 0;
            if (far > 45)
                return;
            size *= Mathf.Clamp(far / 6, 1, 2.4f);
            var b = me.bits[me.next];
            me.next = (me.next + 1) % me.bits.Length;
            b.f.sharedMesh = me.mesh[(int)k];
            b.age = 0;
            b.life = life;
            b.size = size;
            b.p = at;
            b.v = Vector3.up * rise;
            b.sway = k is Kind.Bang ? 0 : Random.Range(0.6f, 1.2f) * (Random.value < 0.5f ? -1 : 1);
            b.t.localScale = Vector3.zero;
            b.t.gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var cam = Camera.main ? Camera.main.transform : transform;
            foreach (var b in bits)
            {
                if (b.age >= b.life)
                    continue;
                b.age += dt;
                if (b.age >= b.life)
                {
                    b.t.gameObject.SetActive(false);
                    continue;
                }
                var k = b.age / b.life;
                b.p += b.v * (dt * (1 - k * 0.6f));
                var pop = Mathf.Min(1, b.age / 0.16f);
                pop = pop < 1 ? pop * (2.3f - 1.3f * pop) : 1 + 0.18f * Mathf.Exp(-(b.age - 0.16f) * 9) * Mathf.Cos((b.age - 0.16f) * 30);
                b.t.SetPositionAndRotation(
                    b.p + cam.right * (Mathf.Sin(b.age * 3.4f) * 0.09f * b.sway),
                    cam.rotation * Quaternion.Euler(0, 180, Mathf.Sin(b.age * 3.4f + 0.8f) * 11 * b.sway)
                );
                b.t.localScale = Vector3.one * (b.size * pop * Mathf.Clamp01((1 - k) * 4));
            }
        }
    }
}
