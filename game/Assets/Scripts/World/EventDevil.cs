using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// A dust devil: ribbons of sand and bits of string that wind around each other. It walks from heap to heap, picks the loose yarn up
    /// and leaves all of it in one pile in front of the barn. Tidier than anybody else in town.
    /// </summary>
    public sealed class DustDevil : Happening
    {
        public override string Title => "Dust devil, sweeping up";
        const float High = 9.2f;
        const int Steps = 15,
            Sand = 21,
            String = 13;
        const int Mine = -77;
        static readonly Color[] Dusts =
        {
            EventShape.Hex("#EBC183"),
            EventShape.Hex("#F3D7A4"),
            EventShape.Hex("#DF9C5C"),
            EventShape.Hex("#FBE6C2"),
            EventShape.Hex("#E6AE78"),
        };

        struct Band
        {
            public float from,
                rise,
                wide,
                turn,
                spin,
                climb,
                near;
            public Color a,
                b;
        }

        readonly Band[] bands = new Band[Sand + String];
        readonly Vector3[] v,
            n;
        readonly Color32[] c;
        readonly Mesh mesh;
        readonly List<(Transform t, float h, float a, float s)> junk = new();
        Vector3 at,
            move,
            target,
            lean;
        float age,
            size,
            puff,
            look;
        bool unload;
        int brought;
        readonly Vector3 heap;
        readonly List<int> order = new();
        int laid;
        float lay;

        /// <summary>Where its foot is, and where the pile goes.</summary>
        public Vector3 At => at;
        public Vector3 Pile => heap;
        public int Laid => laid;

        public DustDevil()
            : base("Dust devil")
        {
            Left = 30;
            var barn = Town.Find("barn");
            heap = barn?.go ? barn.go.transform.TransformPoint(new Vector3(1.6f, 0, 6.6f)) : new Vector3(19, 0, 2);
            heap.y = 0;
            var p = Player.I;
            var best = -99f;
            for (int i = 0; i < 30; i++)
            {
                var a = Random.value * 6.283f;
                var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(19f, 30f);
                var s = -Mathf.Abs((q - p.Feet).magnitude - 17) + Vector3.Dot((q - p.Feet).normalized, p.Forward) * 6;
                if (!Room(q) || s < best)
                    continue;
                best = s;
                at = q;
            }
            target = at;
            int m = bands.Length * Steps * 2;
            v = new Vector3[m];
            n = new Vector3[m];
            c = new Color32[m];
            var t = new int[bands.Length * (Steps - 1) * 6];
            int k = 0;
            for (int b = 0; b < bands.Length; b++)
            for (int i = 0; i + 1 < Steps; i++)
            {
                int o = (b * Steps + i) * 2;
                t[k++] = o;
                t[k++] = o + 1;
                t[k++] = o + 2;
                t[k++] = o + 1;
                t[k++] = o + 3;
                t[k++] = o + 2;
            }
            for (int b = 0; b < bands.Length; b++)
                New(ref bands[b], b, (b % Sand + 0.5f) / (b < Sand ? Sand : String));
            mesh = Own(new Mesh { name = "Dust devil" });
            mesh.MarkDynamic();
            Wind(0.02f);
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(new Vector3(0, 5, 0), new Vector3(14, 14, 14));
            var g = new GameObject("Ribbons");
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.fluff;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var (name, scale, h) in new[] { ("tumbleweed", 0.62f, 5.6f), ("curio_rubber_duck", 0.85f, 3.4f), ("trash_can", 0.45f, 7.4f) })
                if (Lib.Has(name))
                {
                    var j = Lib.Make(name, Root).transform;
                    j.localScale = Vector3.one * scale;
                    junk.Add((j, h, Random.value * 6, scale));
                }
            Game.Bark("devil");
            Sfx.Play("rake_hose", at, 0.5f, 0.6f);
        }

        static void New(ref Band b, int i, float start)
        {
            bool s = i >= Sand;
            b.from = start * 0.9f;
            b.rise = s ? Random.Range(0.10f, 0.20f) : Random.Range(0.16f, 0.34f);
            b.wide = s ? Random.Range(0.045f, 0.07f) : Random.Range(0.26f, 0.5f);
            b.turn = Random.value * 6.283f;
            b.spin = s ? Random.Range(1.1f, 1.5f) : Random.Range(0.85f, 1.15f);
            b.climb = s ? Random.Range(0.12f, 0.2f) : Random.Range(0.075f, 0.095f);
            b.near = s ? Random.Range(0.75f, 1.25f) : Random.Range(0.8f, 1.08f);
            b.a = s ? Loose.ColorOf(Mat.Wool, Random.Range(0, 8)) : Dusts[Random.Range(0, Dusts.Length)];
            b.b = s ? b.a : Dusts[Random.Range(0, Dusts.Length)];
        }

        static bool Room(Vector3 p)
        {
            foreach (var o in EventKit.Walls)
                if (new Vector2(p.x - o.x, p.z - o.y).magnitude < (o.x == 0 && o.y == 0 ? 12.6f : o.z + 1.2f))
                    return false;
            return true;
        }

        /// <summary>The funnel: thin at the foot, wide at the top, with a waist that breathes.</summary>
        float Wide(float h) => (0.52f + 2.6f * Mathf.Pow(h, 1.55f) + 0.14f * Mathf.Sin(h * 9 - age * 3.2f)) * (0.35f + 0.65f * size);

        /// <summary>Where the middle of it is at some height: it lags behind and sways.</summary>
        Vector3 Axis(float h)
        {
            var y = h * High * size;
            return at
                + new Vector3(Mathf.Sin(age * 1.9f + h * 5.2f), 0, Mathf.Cos(age * 1.5f + h * 4.6f)) * (0.55f * h * size)
                - lean * (h * h * 1.5f)
                + Vector3.up * y;
        }

        public override void Tick(float dt)
        {
            age += dt;
            Left -= dt;
            bool leaving = Left < 1.6f;
            var full = leaving ? 0 : 1;
            size =
                leaving ? Mathf.Max(0, size - dt / 1.5f)
                : age < 1.8f ? EventKit.Overshoot(age / 1.8f)
                : Mathf.MoveTowards(size, 1, dt);
            if (Left <= 1.6f)
                Live = false;
            if (leaving && size <= 0.01f)
            {
                Finish();
                return;
            }
            Walk(dt);
            lean = Vector3.Lerp(lean, move * 0.28f, 1 - Mathf.Exp(-1.8f * dt));
            Wind(dt);
            Carry(dt);
            Loose.I.Devil(at, unload ? 0 : 0.75f * size);
            Sfx.Loop("dust_devil_loop", 0.75f * size, 0.92f + move.magnitude * 0.03f, at + Vector3.up * 2, 48);
            Push(dt);
            if ((puff -= dt) < 0)
            {
                puff = Game.Light ? 0.09f : 0.045f;
                var a = Random.value * 6.283f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Fx.Dust(at + d * Random.Range(0.4f, 1.5f), Vector3.Cross(Vector3.up, d) * 1.4f + Vector3.up * 0.5f + d * 0.4f, EventKit.Dust, full + 1);
                if (Random.value < 0.12f)
                    Fx.Puff(at + d * 0.8f, EventKit.Dust, 1, 0.7f, 0.8f);
                if (Random.value < 0.2f)
                    Fx.Strands(Axis(Random.Range(0.3f, 0.9f)), Vector3.up + d, Loose.ColorOf(Mat.Wool, Random.Range(0, 8)), 1);
            }
            for (int i = 0; i < junk.Count; i++)
            {
                var (t, h, a, s) = junk[i];
                var k = h / High;
                a += dt * (3.6f - k * 1.2f);
                junk[i] = (t, h, a, s);
                var y = Mathf.Clamp01(k + Mathf.Sin(age * 0.9f + i * 2) * 0.07f);
                t.position = Axis(y) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Wide(y) * 1.05f);
                t.rotation = Quaternion.Euler(age * 190 + i * 70, -a * Mathf.Rad2Deg, age * 130);
                t.localScale = Vector3.one * (s * Mathf.Clamp01(size * 1.4f - 0.3f));
            }
        }

        // ---- where it goes ------------------------------------------------------------------------------------------------------------------------------
        void Walk(float dt)
        {
            if (!unload && (Left < 12.5f || Holding >= 140))
            {
                target = heap;
                if ((at - heap).sqrMagnitude < 1.2f && age > 4)
                    unload = true;
            }
            else if (!unload && (look -= dt) < 0)
            {
                look = 1.6f;
                if (Loose.I.Heap(at, out var h, q => new Vector2(q.p.x - heap.x, q.p.z - heap.z).sqrMagnitude > 16))
                    target = new Vector3(h.x, 0, h.z);
                else if ((target - at).sqrMagnitude < 4)
                {
                    var a = Random.value * 6.283f;
                    var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(16f, 24f);
                    if (Room(q))
                        target = q;
                }
            }
            var r = new Vector2(target.x, target.z).magnitude;
            if (r < 12.9f)
                target = r < 0.1f ? at : target * (12.9f / r);
            var to = target - at;
            to.y = 0;
            var d = to.magnitude;
            var speed = unload ? 0 : Mathf.Min(target == heap ? 6.2f : 4.2f, d * 1.6f) * Mathf.Clamp01(age - 1.2f);
            var wish = d > 0.05f ? to / d * speed : Vector3.zero;
            foreach (var o in EventKit.Walls)
            {
                var a = new Vector3(at.x - o.x, 0, at.z - o.y);
                var m = a.magnitude;
                var room = (o.x == 0 && o.y == 0 ? 12.4f : o.z + 0.4f) + 0.2f;
                if (m > room + 2.2f || m < 0.01f || unload)
                    continue;
                a /= m;
                var k = Mathf.Clamp01((room + 2.2f - m) / 2.2f);
                var into = -Vector3.Dot(wish, a);
                if (into > 0)
                {
                    var side = Vector3.Cross(Vector3.up, a);
                    if (Vector3.Dot(side, to) < 0)
                        side = -side;
                    wish += a * (into * k) + side * (speed * 0.8f * k);
                }
                if (m < room)
                    wish += a * ((room - m) * 5);
            }
            wish += new Vector3(Mathf.Sin(age * 1.7f), 0, Mathf.Cos(age * 1.3f)) * (unload ? 0 : 0.7f);
            move = Vector3.Lerp(move, Vector3.ClampMagnitude(wish, 6.5f), 1 - Mathf.Exp(-2.6f * dt));
            at += move * dt;
            at.y = 0;
        }

        int Holding;

        /// <summary>Yarn that it has caught flies in circles up the funnel. In front of the barn every ball gets its own place in the pile.</summary>
        void Carry(float dt)
        {
            var all = Loose.I.All;
            Holding = 0;
            if (!unload && brought < 9 && age > 2.5f + brought * 1.1f && all.Count < 25)
            {
                brought++;
                var a = Random.value * 6.283f;
                Loose.I.Spawn(brought % 3 == 0 ? Mat.Wool : Mat.Twine, at + new Vector3(Mathf.Cos(a) * 1.6f, 0.4f, Mathf.Sin(a) * 1.6f), Vector3.up * 4, 1);
            } // an empty yard: it brings something from the next county
            if (unload)
                lay += dt * 34;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                bool mine = p.owner == Mine;
                if (p.state is not (Loose.State.Free or Loose.State.Rest))
                {
                    if (mine)
                    {
                        p.owner = -1;
                        all[i] = p;
                    }
                    continue;
                }
                if (mine && p.state == Loose.State.Rest)
                {
                    p.owner = -1;
                    all[i] = p;
                    continue;
                }
                if (!mine)
                {
                    if (unload || size < 0.5f || p.age < 0.5f)
                        continue;
                    float x = p.p.x - at.x,
                        z = p.p.z - at.z;
                    if (x * x + z * z > 6.2f || p.p.y > 4 || new Vector2(p.p.x - heap.x, p.p.z - heap.z).sqrMagnitude < 12)
                        continue;
                    p.owner = Mine;
                    p.state = Loose.State.Free;
                    p.hold = new Vector3(Mathf.Atan2(z, x), Mathf.Max(0.05f, p.p.y / High), 0);
                    if (Random.value < 0.5f)
                        Sfx.Play("pluck_" + Random.Range(5, 14).ToString("00"), p.p, 0.22f, 1, 0.02f, 0.06f, 24);
                }
                Holding++;
                var own = Mathf.Repeat(p.size * 97.31f + p.tint * 0.37f, 1);
                if (unload && Holding <= lay + 1)
                {
                    var slot = laid;
                    p.hold.z += dt;
                    var r = 0.165f * Mathf.Sqrt(slot);
                    var w = slot * 2.39996f;
                    var to = heap + new Vector3(Mathf.Cos(w) * r, Mathf.Max(0.15f, 0.98f - r * 0.66f), Mathf.Sin(w) * r);
                    var d = to - p.p;
                    if (d.magnitude < 0.35f || p.hold.z > 0.9f)
                    {
                        p.p = to;
                        p.v = p.spin = Vector3.zero;
                        p.state = Loose.State.Rest;
                        p.owner = -1;
                        laid++;
                        Sfx.Play("plink_" + (1 + laid % 12).ToString("00"), to, 0.3f, 1, 0.02f, 0.05f, 30);
                        if (laid % 4 == 0)
                            Fx.Dust(to, Vector3.up, EventKit.Dust, 1);
                    }
                    else
                        p.v = d.normalized * Mathf.Min(16, d.magnitude * 9 + 3) + Vector3.up * 0.5f;
                    all[i] = p;
                    continue;
                }
                p.hold.x += dt * (4.6f - p.hold.y * 1.7f) * (0.85f + own * 0.3f);
                p.hold.y = Mathf.MoveTowards(p.hold.y, 0.10f + own * 0.72f, dt * 0.22f);
                var goal = Axis(p.hold.y) + new Vector3(Mathf.Cos(p.hold.x), 0, Mathf.Sin(p.hold.x)) * (Wide(p.hold.y) + 0.25f);
                p.v = Vector3.ClampMagnitude((goal - p.p) * 11, 19);
                p.spin = new Vector3(5, 9, 3);
                p.age = Mathf.Max(p.age, 1);
                all[i] = p;
            }
            if (unload && Holding == 0 && Left > 2.6f)
                Left = 2.6f; // all done: no reason to hang around
        }

        void Finish()
        {
            Over = true;
            Fx.Puff(at + Vector3.up * 0.6f, EventKit.Dust, 12, 0.9f, 2.4f);
        }

        public override void Clear()
        {
            if (Loose.I)
            {
                var all = Loose.I.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].owner == Mine)
                    {
                        var p = all[i];
                        p.owner = -1;
                        p.v = Vector3.ClampMagnitude(p.v, 6);
                        all[i] = p;
                    }
            }
            base.Clear();
        }

        /// <summary>Leans on the player, no more than that.</summary>
        void Push(float dt)
        {
            var p = Player.I;
            var d = p.Feet - at;
            if (d.y > 5 || p.BootsOn)
                return;
            d.y = 0;
            var m = d.magnitude;
            if (m > 4.2f || m < 0.05f)
                return;
            var k = (1 - m / 4.2f) * size;
            var by = (Vector3.Cross(Vector3.up, d / m) * 2.6f + d / m * 0.5f) * (k * dt);
            if (p.Grounded)
                p.Carry(by);
            else
                p.Velocity += by * 2;
            if (k > 0.3f && Random.value < dt * 3)
                Sfx.Play("rake", null, 0.12f, 1.4f, 0.2f, 0.2f);
        }

        // ---- the picture ----------------------------------------------------------------------------------------------------------------------------------
        void Wind(float dt)
        {
            float pull = 5.4f;
            for (int b = 0; b < bands.Length; b++)
            {
                ref var q = ref bands[b];
                bool s = b >= Sand;
                q.from += q.climb * dt;
                q.turn += pull * q.spin * dt * (1.15f - q.from * 0.45f);
                if (q.from > 1)
                    New(ref q, b, s ? Random.Range(-0.2f, 0) : -0.02f);
                float arc = s ? 2.2f : 3.9f;
                for (int i = 0; i < Steps; i++)
                {
                    float u = i / (Steps - 1f),
                        h = q.from + q.rise * u + (s ? Mathf.Sin(u * 9 + age * 4 + b) * 0.018f : 0),
                        hh = Mathf.Clamp(h, 0.004f, 1.12f),
                        w = q.turn - arc * (1 - u),
                        taper = Mathf.Max(0, Mathf.Sin(u * Mathf.PI));
                    taper = s ? Mathf.Sqrt(taper) : taper * (1.2f - 0.2f * u);
                    taper *= Mathf.Clamp01((1.1f - h) * 6) * Mathf.Clamp01(h * 14 + 0.12f);
                    var dir = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                    var r = Wide(hh) * q.near;
                    var mid = Axis(hh) + dir * r;
                    var half = q.wide * taper * (0.55f + hh * 0.75f) * size;
                    int o = (b * Steps + i) * 2;
                    var tip = Vector3.up * half + dir * (half * 0.42f);
                    v[o] = mid + tip;
                    v[o + 1] = mid - tip;
                    n[o] = n[o + 1] = (dir + Vector3.up * 0.35f).normalized;
                    var col = Color.Lerp(q.a, q.b, u);
                    col *= s ? 1 : 0.86f + 0.16f * hh;
                    c[o] = col;
                    c[o + 1] = col * (s ? 0.8f : 0.88f);
                    c[o].a = c[o + 1].a = 255;
                }
            }
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.bounds = new Bounds(at + Vector3.up * 5, new Vector3(16, 14, 16));
        }
    }
}
