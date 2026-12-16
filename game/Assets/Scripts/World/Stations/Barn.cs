using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>What a basket came to.</summary>
    public struct Sale
    {
        public int n;
        public float pay,
            full;
        public bool big,
            record;
        public Color color;
        public int[] mats;
    }

    /// <summary>The Yarn Barn: tip the basket into the hopper, get paid, and watch the old knitting machine wake up and eat it.</summary>
    public sealed class Barn : Station
    {
        public static Barn I { get; private set; }
        static readonly Vector3 Bin = new(-2.2f, 0.62f, 3.0f),
            Horn = new(-3.75f, 4.2f, 0.95f);
        const float Full = 22f,
            Most = 45f; // seconds of knitting in a full basket, and at most
        readonly Tipping tip = new();
        readonly Scarf scarf = new();
        Transform hopper,
            dial,
            gearA,
            gearB,
            needleL,
            needleR;
        float energy,
            spin,
            spinV,
            angle,
            clack,
            puffAt,
            wake = -1,
            squash,
            squashV,
            dialAt,
            dialV,
            dialTo,
            idle = 9,
            seen = -1,
            still;
        string prompt;

        protected override void Start()
        {
            base.Start();
            I = this;
            hopper = Smith.Free(Part("hopper"));
            dial = Smith.Free(Part("dial"));
            gearA = Smith.Free(Part("gear_a"));
            gearB = Smith.Free(Part("gear_b"));
            needleL = Smith.Free(Part("needle_l"));
            needleR = Smith.Free(Part("needle_r"));
            Smith.Block(transform, new Vector3(-2.2f, 0.54f, 3.0f), new Vector3(1.76f, 1.08f, 1.76f));
            Smith.Block(transform, new Vector3(-3.3f, 2.4f, 1.15f), new Vector3(2.2f, 2.4f, 0.4f));
            var u = Interactable.On(gameObject, new Vector3(-2.2f, 1.0f, 3.1f), Label, Use, 3.4f);
            u.Size = 0.95f;
            scarf.Make(transform, Part("body"));
            Loose.I.Poured += Landed;
            Bus.OnBought += Bought;
            if (E.Has("chute"))
                Chute.Build(transform, false);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Bus.OnBought -= Bought;
            if (Loose.I)
                Loose.I.Poured -= Landed;
            scarf.Dispose();
            if (I == this)
                I = null;
        }

        void Bought(ItemDef d)
        {
            if (d.slot == "chute")
                Chute.Build(transform, true);
        }

        protected override void Opened()
        {
            energy = Mathf.Max(energy, 7);
            wake = 0;
        }

        Vector3 Hole => transform.TransformPoint(Bin);

        // ---- money ---------------------------------------------------------------------------------------------------------------------------
        /// <summary>Sells the whole basket on the spot: books the yarn, the chores and the money. Showing it is up to the caller.</summary>
        public static Sale Book(Vector3 hopper)
        {
            var s = S;
            var mats = (int[])s.basket.Clone();
            int n = 0,
                kinds = 0,
                main = 0;
            float pay = 0;
            System.Array.Clear(s.basket, 0, s.basket.Length);
            var size = Mathf.Max(1, E.BasketSize);
            for (int i = 0; i < mats.Length; i++)
            {
                n += mats[i];
                if (mats[i] > 0)
                    kinds++;
                if (mats[i] > mats[main])
                    main = i;
            }
            if (n == 0)
                return default;
            pay = Pay(mats);
            var sale = new Sale
            {
                n = n,
                pay = pay,
                full = Mathf.Clamp01(n / (float)size),
                mats = mats,
                color = Loose.ColorOf((Mat)main, Random.Range(0, 8)),
                record = s.stats.bestSale > 0 && pay >= s.stats.bestSale * 1.25f && pay >= 15,
                big = pay >= 25 && pay >= s.stats.bestSale * 0.8f,
            };
            s.stats.bestSale = Mathf.Max(s.stats.bestSale, pay);
            s.stats.baskets++;
            E.Earn(pay, kinds == 1 ? Content.Of((Mat)main).name : "Yarn", hopper);
            Bus.Basket(-n);
            Bus.Did(Deed.SellBasket, null, Mathf.Min(1, sale.full / 0.8f));
            return sale;
        }

        static float Pay(int[] mats)
        {
            float all = 0;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] <= 0)
                    continue;
                var m = (Mat)i;
                var pay = mats[i] * E.Price(m);
                all += pay;
                E.Sold(m, mats[i], pay);
                Bus.Did(Deed.SellBalls, m.ToString(), mats[i]);
                Bus.Did(Deed.SellValue, m.ToString(), pay);
            }
            return all;
        }

        /// <summary>Sells the player's basket into any funnel: the yarn flies from the player to it. Returns what it paid.</summary>
        public static float Sell(Vector3 from, Vector3 hopper)
        {
            if (E.BasketCount == 0)
                return 0;
            var sale = Book(hopper);
            Throw(sale.mats, from, hopper, 24);
            return sale.pay;
        }

        /// <summary>Helpers bring yarn (balls per material, index = Mat). Pays at once and lets a few balls fly from where they stand. Returns what it paid.</summary>
        public float Deliver(int[] perMaterial, Vector3 from)
        {
            int n = 0;
            foreach (var k in perMaterial)
                n += Mathf.Max(0, k);
            if (n == 0)
                return 0;
            var pay = Pay(perMaterial);
            E.Earn(pay, "Armadillos", Hole);
            Throw(perMaterial, from, Hole, 9);
            Run(perMaterial, Mathf.Clamp(n * 0.5f, 2, 8));
            dialTo = Mathf.Max(dialTo, 50 + n * 2);
            return pay;
        }

        static void Throw(int[] mats, Vector3 from, Vector3 to, int most)
        {
            int n = 0;
            foreach (var k in mats)
                n += k;
            int step = Mathf.Max(1, Mathf.CeilToInt(n / (float)most)),
                sent = 0;
            for (int i = 0; i < mats.Length; i++)
            for (int k = mats[i]; k > 0; k -= step)
                Loose.I.Pour((Mat)i, from, to + Jitter(0.3f), sent++ * 0.07f, Mathf.Min(step, k));
        }

        internal static Vector3 Jitter(float r)
        {
            var c = Random.insideUnitCircle * r;
            return new Vector3(c.x, 0, c.y);
        }

        // ---- the hopper -------------------------------------------------------------------------------------------------------------------------
        string Label()
        {
            if (!Place.Open || tip.Busy)
                return null;
            var v = E.BasketValue;
            if (v <= 0)
                return idle < 3 ? null : "The hopper is hungry";
            if (v != seen)
            {
                seen = v;
                prompt = "Tip the basket ($" + v.ToString("0.00") + ")";
            }
            return prompt;
        }

        void Use()
        {
            idle = 0;
            if (E.BasketCount == 0)
            {
                Sfx.Play("deny", Hole, 0.6f);
                squashV -= 3;
                Fx.Puff(Hole, Smith.Hex("#C99A62"), 2, 0.25f, 1);
                return;
            }
            var sale = Book(Hole);
            tip.Start(sale, Hole, 0.42f);
            squashV -= 2;
        }

        void Landed(Loose.Piece a)
        {
            if ((a.hold - Hole).sqrMagnitude > 0.6f)
                return;
            squashV = Mathf.Max(squashV - 1.3f, -3.2f);
            var c = Loose.ColorOf(a.mat, a.tint);
            if (Random.value < 0.5f)
                Fx.Strands(a.hold + Vector3.up * 0.35f, Vector3.up, c, 2);
            if (tip.Busy)
            {
                tip.Coin(a);
                dialTo = 30 + 250 * tip.Sale.full * tip.Progress;
                dialV += 60;
            }
            else
                Sfx.Play("coin", a.hold, 0.22f, 0.95f, 0.1f, 0.07f, 30);
        }

        /// <summary>Yarn that arrives through the chute.</summary>
        public void Feed(Sale sale)
        {
            if (sale.n == 0)
                return;
            Run(sale.mats, 4 + Full * sale.full);
            Fx.Strands(transform.TransformPoint(new Vector3(-3.4f, 3.3f, 1.6f)), transform.forward, sale.color, 12);
        }

        void Run(int[] mats, float seconds)
        {
            if (energy <= 0)
                wake = 0;
            energy = Mathf.Min(Most, energy + seconds);
            scarf.Feed(mats);
        }

        void LateUpdate()
        {
            if (scarf.Watch() && Town.I)
                Town.I.Refresh(Place);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            idle = tip.Busy ? 0 : idle + dt;
            if (tip.Tick(dt))
            {
                var s = tip.Sale;
                Run(s.mats, 4 + Full * s.full);
                Bus.Shake(0.06f);
                Fx.Puff(Hole + Vector3.up * 0.4f, Color.Lerp(s.color, Color.white, 0.45f), 4, 0.3f, 1.4f);
                if (s.record)
                    Bus.Banner("Best basket yet", "$" + s.pay.ToString("0.00"));
            }
            squashV += (-squash * 260 - squashV * 13) * dt;
            squash += squashV * dt;
            hopper.localScale = new Vector3(1 - squash * 0.45f, 1 + squash, 1 - squash * 0.45f);
            if (!tip.Busy)
                dialTo = Mathf.MoveTowards(dialTo, 0, dt * (energy > 0 ? 34 : 70));
            dialV += ((dialTo - dialAt) * 130 - dialV * 9) * dt;
            dialAt += dialV * dt;
            dial.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(dialAt, -12, 300));
            Machine(dt);
        }

        /// <summary>Wakes with a cough, runs faster the more it has got, and slows down when the hopper is empty.</summary>
        void Machine(float dt)
        {
            var at = transform.TransformPoint(0, 2, 1);
            if (wake >= 0)
            {
                var was = wake;
                wake += dt;
                if (was == 0)
                {
                    Sfx.Play("creak", at, 0.6f, 1.2f);
                    spinV += 1.6f;
                }
                if (was < 0.35f && wake >= 0.35f)
                {
                    Sfx.Play("crank", at, 0.7f, 0.8f);
                    spinV -= 2.2f;
                }
                if (wake > 0.7f)
                {
                    wake = -1;
                    Sfx.Play("armadillo_pop", transform.TransformPoint(Horn), 0.6f, 0.9f);
                    Fx.Puff(transform.TransformPoint(Horn), scarf.Next, 5, 0.3f, 2f);
                }
            }
            bool on = energy > 0 && wake < 0;
            if (on && (energy -= dt) <= 0)
            {
                energy = 0;
                Sfx.Play("creak", at, 0.5f, 0.7f);
                still = 0;
            }
            var want = on ? Mathf.Lerp(0.55f, 1.5f, Mathf.InverseLerp(0, Full, energy)) : 0;
            if (wake < 0)
                spinV = Mathf.Lerp(spinV, want, 1 - Mathf.Exp(-(on ? 2.2f : 1.4f) * dt));
            else
                spinV = Mathf.Lerp(spinV, 0, 1 - Mathf.Exp(-5 * dt));
            if (Mathf.Abs(spinV) < 0.004f && !on && wake < 0)
            {
                if ((still += dt) > 1)
                    return;
            }
            else
                still = 0;
            spin = spinV;
            var far = Player.I ? (Player.I.Feet - at).sqrMagnitude : 0;
            angle += spin * 70 * dt;
            gearA.localRotation = Quaternion.Euler(0, 0, angle);
            gearB.localRotation = Quaternion.Euler(0, 0, -angle * 1.5f);
            if (spin > 0.05f)
                Sfx.Loop("knit_loop", Mathf.Clamp01(spin * 0.8f), 0.6f + spin * 0.45f, at, 38);
            clack += spin * dt * 7.2f;
            var k = Mathf.Clamp01(Mathf.Abs(spin) * 2);
            var rock = Mathf.Sin(clack);
            rock = Mathf.Sign(rock) * Mathf.Pow(Mathf.Abs(rock), 0.6f); // quick strokes with a rest at both ends
            needleL.localRotation = Quaternion.Euler(Mathf.Cos(clack) * 3 * k, 0, rock * 7 * k);
            needleR.localRotation = Quaternion.Euler(-Mathf.Cos(clack) * 3 * k, 0, rock * 7 * k);
            if (far > 60 * 60)
                return;
            scarf.Tick(dt, Mathf.Max(0, spin), clack);
            if (spin > 0.35f && (puffAt -= dt * spin) < 0)
            {
                puffAt = 0.55f;
                Fx.Puff(transform.TransformPoint(Horn), Color.Lerp(scarf.Next, Color.white, 0.35f), 1, 0.26f, 1.5f);
            }
        }

        // ---- the scarf -----------------------------------------------------------------------------------------------------------------------------
        /// <summary>
        /// The endless scarf. Takes the place of the one in the model and really runs: off the needles, along the floor and up the pile.
        /// New stripes have the colours of the yarn that was sold last.
        /// </summary>
        sealed class Scarf
        {
            const float Step = 0.285f;
            readonly List<Vector3> way = new(),
                side = new();
            readonly List<float> wide = new(),
                length = new();
            Mesh mesh;
            MeshFilter body;
            Without painted;
            int n;
            float end,
                run,
                gone;
            Color[] stripe;
            float[,] shade;
            Vector3[] v,
                nn;
            Color[] c;
            Vector2[] uv;
            Vector3[] ring;
            readonly List<Color> feed = new();
            int turn;
            static readonly string[] Pattern = { "#F2B134", "#F2B134", "#FFF0D2", "#1F8F8E", "#1F8F8E", "#FFF0D2", "#F29BB4", "#F29BB4", "#FFF0D2", "#5E2C50" };

            /// <summary>The colour on the needles.</summary>
            public Color Next { get; private set; } = Smith.Hex("#F2B134");

            void Line() // the same path as in art/models/town_a.py
            {
                const float nx = -0.1f;
                void P(float x, float y, float z, float sx, float sy, float sz, float w)
                {
                    way.Add(new Vector3(-x, z, -y));
                    side.Add(new Vector3(-sx, sz, -sy));
                    wide.Add(w);
                }
                foreach (
                    var (z, y, w) in new[]
                    {
                        (3.42f, -1.30f, 0.34f),
                        (3.1f, -1.34f, 0.55f),
                        (2.6f, -1.38f, 0.86f),
                        (2.0f, -1.42f, 0.98f),
                        (1.2f, -1.45f, 1.0f),
                        (0.62f, -1.50f, 1.0f),
                    }
                )
                    P(nx, y, z, 1, 0, 0, w);
                P(nx - 0.02f, -1.66f, 0.28f, 1, 0, 0, 1);
                foreach (var a in new[] { 8, 40, 75 })
                {
                    var q = a * Mathf.Deg2Rad;
                    P(nx - 0.75f + 0.72f * Mathf.Cos(q), -1.85f - 0.62f * Mathf.Sin(q), 0.2f, Mathf.Cos(q), -Mathf.Sin(q), 0, 0.95f);
                }
                for (int i = 0; i <= 46; i++)
                {
                    float t = i / 46f,
                        a = (-62 - t * 1010) * Mathf.Deg2Rad,
                        r = Mathf.Lerp(1.32f, 0.60f, Mathf.SmoothStep(0, 1, t / 0.9f));
                    P(
                        -2.62f + Mathf.Cos(a) * r * 1.08f,
                        -0.72f + Mathf.Sin(a) * r,
                        0.2f + Mathf.Max(0, t - 0.12f) * 0.86f + 0.03f * Mathf.Sin(i * 1.9f),
                        Mathf.Cos(a),
                        Mathf.Sin(a),
                        0.10f * Mathf.Sin(i * 0.8f),
                        Mathf.Lerp(0.92f, 0.72f, t)
                    );
                }
                length.Add(0);
                for (int i = 1; i < way.Count; i++)
                    length.Add(length[^1] + (way[i] - way[i - 1]).magnitude);
                end = length[^1];
                n = (int)(end / Step);
            }

            public void Make(Transform barn, Transform part)
            {
                body = part ? part.GetComponent<MeshFilter>() : null;
                Line();
                int rings = n + 2;
                stripe = new Color[n + 1];
                for (int i = 0; i <= n; i++)
                    stripe[i] = Smith.Hex(Pattern[i % Pattern.Length]);
                shade = new float[n + 1, 8];
                for (int i = 0; i <= n; i++)
                for (int k = 0; k < 8; k++)
                    shade[i, k] = 1;
                ring = new Vector3[rings * 8];
                Cut();
                int count = (n + 1) * 32 + 8;
                v = new Vector3[count];
                nn = new Vector3[count];
                c = new Color[count];
                uv = new Vector2[count];
                var fx = new Vector2[count];
                var tri = new int[(n + 1) * 48 + 18];
                for (int i = 0; i < count; i++)
                    fx[i] = new Vector2(0, (Smith.Knit + 0.5f) / 8);
                for (int q = 0; q < (n + 1) * 8; q++)
                {
                    int o = q * 4,
                        t = q * 6;
                    tri[t] = o;
                    tri[t + 1] = o + 2;
                    tri[t + 2] = o + 1;
                    tri[t + 3] = o;
                    tri[t + 4] = o + 3;
                    tri[t + 5] = o + 2;
                }
                for (int q = 0; q < 6; q++)
                {
                    int t = (n + 1) * 48 + q * 3;
                    tri[t] = count - 8;
                    tri[t + 1] = count - 6 + q;
                    tri[t + 2] = count - 7 + q;
                }
                mesh = new Mesh { name = "Scarf" };
                mesh.MarkDynamic();
                Shape(0, 0);
                mesh.vertices = v;
                mesh.normals = nn;
                mesh.colors = c;
                mesh.uv = uv;
                mesh.uv2 = fx;
                mesh.triangles = tri;
                mesh.bounds = new Bounds(new Vector3(1.4f, 1.8f, 1), new Vector3(7, 5, 5));
                var g = new GameObject("Scarf");
                g.transform.SetParent(barn, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = Lib.I.prop;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }

            public void Dispose()
            {
                if (mesh)
                    Object.Destroy(mesh);
                painted?.Dispose();
            }

            public bool Watch() => painted != null && painted.Watch();

            /// <summary>Takes the painted-on scarf out of the model, and keeps its baked shade.</summary>
            void Cut()
            {
                if (!body || !body.sharedMesh.isReadable)
                    return;
                var old = body.sharedMesh;
                var fx = old.uv2;
                var tri = old.triangles;
                var pts = old.vertices;
                var col = old.colors;
                if (fx.Length == 0)
                    return;
                bool Knit(int i) => Mathf.FloorToInt(fx[i].y * 8 + 0.01f) == Smith.Knit;
                var mine = new HashSet<int>();
                for (int i = 0; i < tri.Length; i++)
                    if (Knit(tri[i]))
                        mine.Add(tri[i]);
                if (mine.Count == 0)
                    return;
                Rings(0, 0);
                for (int i = 0; i <= n; i++)
                for (int k = 0; k < 8; k++)
                {
                    var at = ring[(i + 1) * 8 + k];
                    float best = 1e9f,
                        a = 1;
                    foreach (var m in mine)
                    {
                        var d = (pts[m] - at).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                            a = col[m].a;
                        }
                    }
                    shade[i, k] = a;
                }
                painted = new Without(body, m =>
                {
                    var f = m.uv2;
                    if (f.Length == 0)
                        return null;
                    return i => Mathf.FloorToInt(f[i].y * 8 + 0.01f) == Smith.Knit;
                });
            }

            Vector3 Along(List<Vector3> l, float s, ref int i)
            {
                while (i < length.Count - 2 && length[i + 1] <= s)
                    i++;
                return Vector3.Lerp(l[i], l[i + 1], Mathf.InverseLerp(length[i], length[i + 1], s));
            }

            float S(int i, float shift) => Mathf.Clamp((i - 1 + shift) * (end / n), 0, end);

            void Rings(float shift, float wobble)
            {
                int j = 0,
                    j1 = 0,
                    j2 = 0;
                var now = Time.time;
                for (int i = 0; i <= n + 1; i++)
                {
                    var s = S(i, shift);
                    var p = Along(way, s, ref j);
                    int a = j1,
                        b = j2;
                    var t = (Along(way, Mathf.Min(end, s + 0.14f), ref a) - Along(way, Mathf.Max(0, s - 0.14f), ref b)).normalized;
                    j1 = Mathf.Max(0, j - 1);
                    j2 = Mathf.Max(0, j - 2);
                    var w = Vector3.Lerp(side[j], side[j + 1], Mathf.InverseLerp(length[j], length[j + 1], s));
                    w = (w - t * Vector3.Dot(w, t)).normalized;
                    var up = Vector3.Cross(w, t);
                    var half = Mathf.Lerp(wide[j], wide[j + 1], Mathf.InverseLerp(length[j], length[j + 1], s)) / 2;
                    float thick = s < 2.8f ? 0.08f : 0.135f;
                    if (wobble > 0.001f)
                    {
                        var hang = Mathf.InverseLerp(3.4f, 0.3f, s);
                        p +=
                            up * (Mathf.Sin(now * 17 - s * 5) * wobble * Mathf.Lerp(0.018f, 0.05f, hang))
                            + w * (Mathf.Sin(now * 9 - s * 3) * wobble * 0.035f * hang);
                        thick *= 1 + 0.10f * wobble * Mathf.Sin(now * 13 - s * 4);
                    }
                    float cx = Mathf.Min(0.07f, half * 0.8f),
                        cy = Mathf.Min(0.07f, thick * 0.8f);
                    int o = i * 8;
                    void Put(int k, float x, float y) => ring[o + k] = p + w * x + up * y;
                    Put(0, half, -thick + cy);
                    Put(1, half, thick - cy);
                    Put(2, half - cx, thick);
                    Put(3, -half + cx, thick);
                    Put(4, -half, thick - cy);
                    Put(5, -half, -thick + cy);
                    Put(6, -half + cx, -thick);
                    Put(7, half - cx, -thick);
                }
            }

            void Shape(float shift, float wobble)
            {
                Rings(shift, wobble);
                var u0 = gone;
                for (int i = 0; i <= n; i++)
                {
                    float s0 = S(i, shift),
                        s1 = S(i + 1, shift);
                    var ink = stripe[i];
                    int a0 = Mathf.Clamp(i - 1, 0, n),
                        a1 = Mathf.Min(i, n);
                    float around = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        int l = (k + 1) & 7,
                            o = (i * 8 + k) * 4;
                        Vector3 a = ring[i * 8 + k],
                            b = ring[i * 8 + l],
                            d = ring[i * 8 + 8 + l],
                            e = ring[i * 8 + 8 + k];
                        v[o] = a;
                        v[o + 1] = b;
                        v[o + 2] = d;
                        v[o + 3] = e;
                        var m = Vector3.Cross(e - a, b - a).normalized;
                        nn[o] = nn[o + 1] = nn[o + 2] = nn[o + 3] = m;
                        var wd = (b - a).magnitude;
                        uv[o] = new Vector2(around, s0 - u0);
                        uv[o + 1] = new Vector2(around + wd, s0 - u0);
                        uv[o + 2] = new Vector2(around + wd, s1 - u0);
                        uv[o + 3] = new Vector2(around, s1 - u0);
                        around += wd;
                        Color Dye(int r, int q)
                        {
                            var x = ink;
                            x.a = shade[r, q];
                            return x;
                        }
                        c[o] = Dye(a0, k);
                        c[o + 1] = Dye(a0, l);
                        c[o + 2] = Dye(a1, l);
                        c[o + 3] = Dye(a1, k);
                    }
                }
                int z = v.Length - 8;
                var tip = (ring[^8] - ring[^16]).normalized;
                for (int k = 0; k < 8; k++)
                {
                    v[z + k] = ring[ring.Length - 8 + k];
                    nn[z + k] = tip;
                    c[z + k] = c[z - 1];
                    uv[z + k] = new Vector2(v[z + k].x, v[z + k].y);
                }
            }

            /// <summary>The next stripes take these colours.</summary>
            public void Feed(int[] mats)
            {
                feed.Clear();
                int all = 0;
                foreach (var k in mats)
                    all += Mathf.Max(0, k);
                if (all == 0)
                    return;
                for (int i = 0; i < mats.Length; i++)
                for (int k = Mathf.RoundToInt(mats[i] * 6f / all) + (mats[i] > 0 ? 1 : 0); k > 0; k--)
                {
                    var x = Loose.ColorOf((Mat)i, Random.Range(0, 8));
                    if ((Mat)i is Mat.Knot or Mat.Tape)
                        x = Color.Lerp(x, Smith.Hex("#5E2C50"), 0.35f);
                    feed.Add(x);
                }
                for (int i = feed.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (feed[i], feed[j]) = (feed[j], feed[i]);
                }
                Next = feed[0];
            }

            Color Pick()
            {
                turn++;
                if (feed.Count == 0)
                    return Smith.Hex(Pattern[turn % Pattern.Length]);
                if (turn % 3 == 2)
                    return Smith.Hex("#FFF0D2");
                Next = feed[turn / 3 % feed.Count];
                return Next;
            }

            public void Tick(float dt, float speed, float beat)
            {
                if (mesh == null)
                    return;
                run += speed * dt * (0.75f + 0.5f * Mathf.Abs(Mathf.Sin(beat))) * 0.9f;
                gone = Mathf.Repeat(gone + speed * dt * (0.75f + 0.5f * Mathf.Abs(Mathf.Sin(beat))) * 0.9f * (end / n), 2000);
                while (run >= 1)
                {
                    run -= 1;
                    for (int i = n; i > 0; i--)
                        stripe[i] = stripe[i - 1];
                    stripe[0] = Pick();
                }
                Shape(run, Mathf.Clamp01(speed));
                mesh.vertices = v;
                mesh.normals = nn;
                mesh.colors = c;
                mesh.uv = uv;
            }
        }
    }

    /// <summary>
    /// A basket on its way into a funnel, ball by ball, never longer than about two seconds. The money is already booked when this starts,
    /// so nothing gets lost if the player walks off, sleeps or quits in the middle.
    /// </summary>
    public sealed class Tipping
    {
        struct Lump
        {
            public Mat mat;
            public int n;
        }

        readonly List<Lump> queue = new();
        Vector3 to,
            from;
        float time,
            length,
            spread;
        int sent,
            landed;
        public Sale Sale { get; private set; }

        /// <summary>Balls still in the air or in the basket.</summary>
        public bool Busy { get; private set; }

        /// <summary>0..1: how much has landed.</summary>
        public float Progress => queue.Count == 0 ? 1 : Mathf.Clamp01(landed / (float)queue.Count);

        public void Start(Sale sale, Vector3 hopper, float spread)
        {
            Sale = sale;
            to = hopper;
            this.spread = spread;
            queue.Clear();
            sent = landed = 0;
            time = 0;
            Busy = true;
            int room = sale.n <= 26 ? sale.n : Mathf.Min(46, 26 + (sale.n - 26) / 6);
            var each = sale.n / (float)room;
            for (int i = 0; i < sale.mats.Length; i++)
            {
                int left = sale.mats[i];
                while (left > 0)
                {
                    int k = Mathf.Min(left, Mathf.Max(1, Mathf.RoundToInt(each)));
                    if (left - k < each * 0.5f)
                        k = left;
                    queue.Add(new Lump { mat = (Mat)i, n = k });
                    left -= k;
                }
            }
            for (int i = queue.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (queue[i], queue[j]) = (queue[j], queue[i]);
            }
            length = Mathf.Lerp(0.8f, 2.2f, Mathf.Sqrt(Mathf.Clamp01(sale.n / 160f))) - 0.42f;
            from = Lip;
            Sfx.Play("pour", null, 0.6f, Mathf.Clamp(1.5f / (length + 0.42f), 0.8f, 1.5f), 0.02f);
            if (Hands.I)
                Hands.I.Pour(length + 0.12f);
        }

        /// <summary>The far edge of the tipped basket.</summary>
        static Vector3 Lip => Player.I.Cam.transform.TransformPoint(0, -0.36f, 1.15f);

        /// <summary>True in the one frame in which the last ball is in.</summary>
        public bool Tick(float dt)
        {
            if (!Busy)
                return false;
            time += dt;
            if (Player.I && (Player.I.BasketMouth - to).sqrMagnitude < 36)
                from = Lip;
            while (sent < queue.Count && time >= 0.08f + length * Mathf.Pow(sent / (float)queue.Count, 0.85f))
            {
                var q = queue[sent++];
                Loose.I.Pour(q.mat, from + Barn.Jitter(0.12f), to + Barn.Jitter(spread), 0, q.n);
            }
            if (time < length + 0.6f)
                return false;
            Busy = false;
            landed = queue.Count;
            if (Sale.big)
            {
                Sfx.Play("cash_big", null, 0.85f, 1, 0);
                Fx.Sparkle(to + Vector3.up * 0.6f, new Color(1, 0.85f, 0.4f), 16, 0.7f);
                Bus.Shake(0.08f);
            }
            else
            {
                Sfx.Play("coin_3", null, 0.6f, 1.5f, 0);
                Sfx.Play("buy", null, 0.5f, 1.1f, 0);
            }
            return true;
        }

        /// <summary>One coin for every ball, each a little higher than the last.</summary>
        public void Coin(Loose.Piece a)
        {
            landed = Mathf.Min(landed + 1, queue.Count);
            var p = Progress;
            Sfx.Play("coin", null, 0.28f + 0.2f * p, 0.85f + p * 0.85f, 0.01f, 0.028f);
            if (landed % 3 == 0)
                Fx.Glow(a.hold + Vector3.up * 0.5f, new Color(1, 0.8f, 0.35f, 0.7f), 0.35f, 0.25f);
        }
    }
}
