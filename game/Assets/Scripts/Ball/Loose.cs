using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All the loose yarn in the yard: hundreds of little balls with their own cheap physics, drawn with instancing.</summary>
    public sealed class Loose : MonoBehaviour
    {
        public static Loose I { get; private set; }

        public enum State : byte
        {
            Free,
            Rest,
            ToBasket,
            Stuck,
            Pour,
        }

        public struct Piece
        {
            public Vector3 p,
                v,
                spin;
            public Quaternion q;
            public Mat mat;
            public State state;
            public byte n,
                tint;
            public float age,
                size;
            public int owner;
            public Vector3 hold;

            /// <summary>For twine off a strap: of which kind it is, counted from 1. 0: just twine.</summary>
            public byte kind;
        }

        /// <summary>Instead of an owner: it hops, and then it goes into the basket of the player.</summary>
        const int Hopper = -2;

        public const float Radius = 0.16f;
        const float Gravity = 15f;
        public const float Edge = 56f;
        public readonly List<Piece> All = new(1024);
        int Cap => Game.Light ? 420 : 900;
        float swirl;
        Vector3 devil;
        float devilPower;
        int cursor;
        static readonly Color[] Wool = { H("#E2482E"), H("#F2B134"), H("#1F8F8E"), H("#F29BB4"), H("#FFF0D2"), H("#8B4C86"), H("#F47F5C"), H("#9AD8BC") };

        static Color H(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        static readonly string[] Models =
        {
            "twine_ball",
            "yarn_ball",
            "bulb_ball",
            "hose_ball",
            "braid_ball",
            "tape_ball",
            "cable_ball",
            "knot_ball",
            "silk_ball",
            "button_a",
        };
        readonly Mesh[] mesh = new Mesh[10];
        readonly Matrix4x4[][] grid = new Matrix4x4[10][];
        readonly Vector4[] woolTint = new Vector4[511],
            twineTint = new Vector4[511];
        readonly int[] fill = new int[10];
        MaterialPropertyBlock plain,
            tinted;
        static readonly int Tint = Shader.PropertyToID("_Tint");

        /// <summary>Called when a piece arrives in the basket / in the hopper.</summary>
        public System.Action<Piece> Caught,
            Poured;

        void Awake()
        {
            I = this;
            plain = new();
            tinted = new();
            for (int i = 0; i < 10; i++)
                grid[i] = new Matrix4x4[511];
        }

        void Start()
        {
            for (int i = 0; i < 10; i++)
                mesh[i] = Lib.MeshOf(Models[i]);
        }

        public static Color ColorOf(Mat m, int tint) => m == Mat.Wool ? Wool[tint % Wool.Length] : Content.Of(m).color;

        public void Spawn(Mat m, Vector3 at, Vector3 v, int n = 1)
        {
            if (All.Count >= Cap)
                Merge();
            All.Add(
                new Piece
                {
                    p = at,
                    v = v,
                    spin = Random.insideUnitSphere * 9,
                    q = Random.rotationUniform,
                    mat = m,
                    state = State.Free,
                    n = (byte)n,
                    tint = (byte)Random.Range(0, 8),
                    size = Random.Range(0.9f, 1.15f),
                    owner = -1,
                }
            );
        }

        /// <summary>What becomes of a strap: a ball of its own twine. catches: it hops, and then the player's basket gets it if there is room, see Claim.</summary>
        public void Spawn(Strap s, Vector3 at, Vector3 v, bool catches)
        {
            Spawn(Mat.Twine, at, v);
            var a = All[^1];
            a.kind = (byte)(s.kind + 1);
            if (catches)
            {
                a.owner = Hopper;
                due++;
            }
            All[^1] = a;
        }

        int due; // so many of them hop at the moment
        const float Hop = 0.2f;

        /// <summary>Sends the pieces of the last strap that have hopped long enough to the basket. Without room they stay what they are: yarn that lies around. Returns how many are still in the air.</summary>
        public int Claim(int room)
        {
            if (due == 0)
                return 0;
            due = 0;
            foreach (var a in All)
                if (a.state == State.ToBasket)
                    room -= a.n;
            for (int i = 0; i < All.Count; i++)
            {
                var a = All[i];
                if (a.owner != Hopper)
                    continue;
                if (a.state is State.Free or State.Rest)
                {
                    due++;
                    if (a.age < Hop + due * 0.03f)
                        continue;
                    if (room >= a.n)
                    {
                        a.state = State.ToBasket;
                        a.age = 0;
                        room -= a.n;
                    }
                    else
                        a.owner = -1;
                }
                else if (a.state == State.ToBasket)
                    due++;
                else
                    a.owner = -1;
                All[i] = a;
            }
            return due;
        }

        /// <summary>Too many balls: two that lie around become one fatter one. Nothing is ever lost.</summary>
        void Merge()
        {
            for (int tries = 0; tries < All.Count; tries++)
            {
                cursor = (cursor + 1) % All.Count;
                var a = All[cursor];
                if (a.state != State.Rest || a.n > 8)
                    continue;
                int best = -1;
                float bd = 25f;
                for (int j = 0; j < All.Count; j++)
                {
                    if (j == cursor)
                        continue;
                    var b = All[j];
                    if (b.mat != a.mat || b.state != State.Rest || b.n + a.n > 12)
                        continue;
                    var d = (b.p - a.p).sqrMagnitude;
                    if (d < bd)
                    {
                        bd = d;
                        best = j;
                        if (d < 0.5f)
                            break;
                    }
                }
                if (best < 0)
                    continue;
                var k = All[best];
                k.n += a.n;
                k.size = 1 + 0.16f * (k.n - 1);
                All[best] = k;
                All.RemoveAt(cursor);
                return;
            }
            if (All.Count > Cap + 150)
                for (int i = 0; i < All.Count; i++)
                    if (All[i].state == State.Rest)
                    {
                        All.RemoveAt(i);
                        return;
                    }
        }

        // ---- what the player and the helpers do with it ------------------------------------------------------------------------------
        /// <summary>Calls every ball in front of the player into the basket. Returns how many are on their way now.</summary>
        public int Gather(Vector3 eye, Vector3 look, float reach, int room, int max)
        {
            int got = 0;
            foreach (var a in All)
                if (a.state == State.ToBasket)
                    room -= a.n;
            for (int i = 0; i < All.Count && got < max && room > 0; i++)
            {
                var a = All[i];
                if (a.state is not (State.Free or State.Rest) || a.age < 0.22f)
                    continue;
                var d = a.p - eye;
                var m = d.magnitude;
                if (m > reach + 0.8f)
                    continue;
                var cos = m < 0.01f ? 1 : Vector3.Dot(d / m, look);
                if (cos < (m < 1.9f ? -0.2f : 0.45f))
                    continue;
                a.state = State.ToBasket;
                a.age = 0;
                All[i] = a;
                room -= a.n;
                got++;
            }
            return got;
        }

        public int CountNear(Vector3 at, float r)
        {
            int n = 0;
            r *= r;
            foreach (var a in All)
                if (a.state is State.Free or State.Rest && (a.p - at).sqrMagnitude < r)
                    n += a.n;
            return n;
        }

        /// <summary>The densest heap (roughly) for the armadillos, the moths and the marker.</summary>
        public bool Heap(Vector3 from, out Vector3 at, System.Func<Piece, bool> ok = null)
        {
            at = default;
            float best = -1;
            int step = Mathf.Max(1, All.Count / 24);
            for (int i = Random.Range(0, step); i < All.Count; i += step)
            {
                var a = All[i];
                if (a.state != State.Rest || a.p.y > 1.5f || ok != null && !ok(a))
                    continue;
                var v = (1 + CountNear(a.p, 2.2f)) / (6 + Vector3.Distance(from, a.p));
                if (v > best)
                {
                    best = v;
                    at = a.p;
                }
            }
            return best > 0;
        }

        public int Take(Vector3 at, float r, int owner, System.Func<Vector3, Vector3> hold, int max)
        {
            int got = 0;
            r *= r;
            for (int i = 0; i < All.Count && got < max; i++)
            {
                var a = All[i];
                if (a.state is not (State.Free or State.Rest) || (a.p - at).sqrMagnitude > r)
                    continue;
                a.state = State.Stuck;
                a.owner = owner;
                a.hold = hold(a.p);
                All[i] = a;
                got += a.n;
            }
            return got;
        }

        /// <summary>Moths eat.</summary>
        public bool Eat(Vector3 at, float r, out Mat m)
        {
            m = Mat.None;
            for (int i = 0; i < All.Count; i++)
                if (All[i].state == State.Rest && (All[i].p - at).sqrMagnitude < r * r)
                {
                    var a = All[i];
                    m = a.mat;
                    if (a.n > 1)
                    {
                        a.n--;
                        All[i] = a;
                    }
                    else
                        All.RemoveAt(i);
                    return true;
                }
            return false;
        }

        public void Pour(Mat m, Vector3 from, Vector3 to, float delay, int n = 1) =>
            All.Add(
                new Piece
                {
                    p = from,
                    v = from,
                    hold = to,
                    spin = Random.insideUnitSphere * 12,
                    q = Random.rotationUniform,
                    mat = m,
                    state = State.Pour,
                    n = (byte)Mathf.Min(n, 255),
                    tint = (byte)Random.Range(0, 8),
                    size = 1,
                    age = -delay,
                    owner = -1,
                }
            );

        public void Release(int owner, System.Func<Piece, bool> each)
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].state == State.Stuck && All[i].owner == owner)
                {
                    var a = All[i];
                    if (each(a))
                        All.RemoveAt(i);
                    else
                    {
                        a.state = State.Free;
                        a.age = 0;
                        All[i] = a;
                    }
                }
        }

        public System.Func<int, (Vector3 p, Quaternion q)> OwnerAt;

        public void Swirl(float seconds)
        {
            swirl = seconds;
            for (int i = 0; i < All.Count; i++)
            {
                var a = All[i];
                if (a.state == State.Rest)
                {
                    a.state = State.Free;
                    All[i] = a;
                }
            }
        }

        public void Devil(Vector3 at, float power)
        {
            devil = at;
            devilPower = power;
        }

        public void Wake(Vector3 at, float r)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var a = All[i];
                if (a.state == State.Rest && (a.p - at).sqrMagnitude < r * r)
                {
                    a.state = State.Free;
                    All[i] = a;
                }
            }
        }

        void Update()
        {
            if (!Ball.I || !Ball.I.Ready)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.034f);
            swirl -= dt;
            var basket = Player.I ? Player.I.BasketMouth : Vector3.zero;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var a = All[i];
                a.age += dt;
                switch (a.state)
                {
                    case State.Rest:
                        if (devilPower > 0 && (a.p - devil).sqrMagnitude < 25)
                            a.state = State.Free;
                        else
                        {
                            All[i] = a;
                            continue;
                        }
                        break;
                    case State.ToBasket:
                    {
                        var to = basket - a.p;
                        var d = to.magnitude;
                        var speed = 7 + a.age * 34;
                        if (d < speed * dt + 0.12f)
                        {
                            All.RemoveAt(i);
                            Caught?.Invoke(a);
                            continue;
                        }
                        a.v = Vector3.Lerp(a.v, to / d * speed + Vector3.up * Mathf.Max(0, 2.2f - a.age * 9), 1 - Mathf.Exp(-14 * dt));
                        a.p += a.v * dt;
                        if (a.age > 2.5f)
                        {
                            a.owner = -1;
                            a.state = State.Free;
                            a.age = 0;
                        }
                        break;
                    }
                    case State.Stuck:
                        if (OwnerAt != null)
                        {
                            var o = OwnerAt(a.owner);
                            a.p = o.p + o.q * a.hold;
                            a.q = o.q;
                        }
                        break;
                    case State.Pour:
                    {
                        if (a.age < 0)
                        {
                            All[i] = a;
                            continue;
                        }
                        var t = a.age / 0.42f;
                        if (t >= 1)
                        {
                            All.RemoveAt(i);
                            Poured?.Invoke(a);
                            continue;
                        }
                        a.p = Vector3.Lerp(a.v, a.hold, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.9f);
                        break;
                    }
                    default:
                        Fall(ref a, dt);
                        break;
                }
                a.q = (Quaternion.Euler(a.spin * (60 * dt)) * a.q).normalized;
                All[i] = a;
            }
            devilPower = 0;
            Draw();
        }

        void Fall(ref Piece a, float dt)
        {
            var c = a.p - Ball.Centre;
            var flat = new Vector3(a.p.x, 0, a.p.z);
            if (swirl > 0 && c.magnitude < 34) // snapback: everything whirls around the ball
            {
                var r = c.magnitude;
                var up = Vector3.up;
                var tangent = Vector3.Cross(up, c).normalized;
                var want =
                    tangent * 11 - c / Mathf.Max(r, 0.1f) * ((r - 12f) * 1.6f) + up * ((Ball.Centre.y + Mathf.Sin(a.tint + a.size * 40) * 5 - a.p.y) * 1.3f);
                a.v = Vector3.Lerp(a.v, want, 1 - Mathf.Exp(-2.4f * dt));
                a.p += a.v * dt;
                return;
            }
            a.v.y -= Gravity * dt;
            if (devilPower > 0)
            {
                var d = devil - a.p;
                d.y = 0;
                var m = d.magnitude;
                if (m < 6)
                {
                    var k = devilPower * (1 - m / 6);
                    a.v += (d.normalized * 16 + Vector3.Cross(Vector3.up, d).normalized * 26 + Vector3.up * 24) * (k * dt);
                }
            }
            var step = a.v * dt;
            a.p += step;
            var rad = Radius * a.size;
            if (c.sqrMagnitude < 108)
            {
                var s = Ball.I.Solid(a.p, out var n);
                if (s > -rad)
                {
                    a.p += n * (s + rad);
                    var vn = Vector3.Dot(a.v, n);
                    if (vn < 0)
                    {
                        a.v -= n * (vn * 1.38f);
                        a.v *= 1 - 2.2f * dt;
                    }
                    if (n.y > 0.55f && a.v.sqrMagnitude < 0.35f && a.age > 0.6f)
                    {
                        a.state = State.Rest;
                        a.v = a.spin = Vector3.zero;
                    }
                }
            }
            if (a.p.y < rad)
            {
                a.p.y = rad;
                if (a.v.y < -0.6f)
                {
                    if (a.v.y < -5)
                        Sfx.Play("plink_03", a.p, 0.12f, 0.7f, 0.2f, 0.05f, 18);
                    a.v.y *= -0.42f;
                }
                else
                    a.v.y = 0;
                var f = Mathf.Exp(-2.1f * dt);
                a.v.x *= f;
                a.v.z *= f;
                a.spin = Vector3.Cross(Vector3.up, a.v) * 1.4f;
                if (a.v.sqrMagnitude < 0.05f && a.age > 0.5f)
                {
                    a.state = State.Rest;
                    a.v = a.spin = Vector3.zero;
                }
            }
            var e = flat.magnitude;
            if (e > Edge)
            {
                var n = flat / e;
                a.p -= n * (e - Edge);
                a.v -= n * (Vector3.Dot(a.v, n) * 1.5f);
            }
        }

        void Draw()
        {
            var mat = Lib.I.loose;
            if (!mat)
                return;
            for (int i = 0; i < 10; i++)
                fill[i] = 0;
            var eye = Camera.main ? Camera.main.transform.position : Vector3.up * 999; // a lump right in front of the eye shrinks out of the way
            foreach (var a in All)
            {
                int k = (int)a.mat;
                if (a.state == State.Pour && a.age < 0)
                    continue;
                var pop = Mathf.Clamp01(a.age < 0 ? 1 : a.age * 9 + (a.state == State.Pour || a.state == State.ToBasket ? 1 : 0.15f));
                grid[k][fill[k]] = Matrix4x4.TRS(a.p, a.q, Vector3.one * (a.size * pop * Mathf.SmoothStep(0.12f, 1, ((a.p - eye).magnitude - 0.35f) / 1.05f)));
                if (k == 1)
                    woolTint[fill[k]] = Wool[a.tint % Wool.Length];
                else if (k == 0)
                    twineTint[fill[k]] = new Vector4(1, 1, 1, -a.kind); // the shader knows the colours of the twine
                if (++fill[k] == 511)
                    Flush(k, mat);
            }
            for (int k = 0; k < 10; k++)
                Flush(k, mat);
        }

        void Flush(int k, Material mat)
        {
            if (fill[k] == 0 || !mesh[k])
            {
                fill[k] = 0;
                return;
            }
            var pb = k < 2 ? tinted : plain;
            if (k < 2)
                pb.SetVectorArray(Tint, k == 1 ? woolTint : twineTint);
            else if (pb.isEmpty)
            {
                var w = new Vector4[511];
                for (int i = 0; i < 511; i++)
                    w[i] = Vector4.one;
                pb.SetVectorArray(Tint, w);
            }
            var rp = new RenderParams(mat)
            {
                matProps = pb,
                shadowCastingMode = Game.Light ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 160),
            };
            Graphics.RenderMeshInstanced(rp, mesh[k], 0, grid[k], fill[k]);
            fill[k] = 0;
        }
    }
}
