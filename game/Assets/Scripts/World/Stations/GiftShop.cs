using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The Curio Counter in the gift shop: lost things get looked at, priced and paid for. The first of its kind goes on a cushion in the museum on the back wall.
    /// The thing counts as "in the pack" until the money is booked, so quitting in the middle never loses it.
    /// </summary>
    public sealed class GiftShop : Station
    {
        public static GiftShop I { get; private set; }

        /// <summary>The second one of a kind pays this much of the price.</summary>
        public const float Again = 0.75f;
        static readonly Vector3 Top = new(-0.25f, 1.0f, 2.25f),
            Bell = new(0.55f, 1.25f, 2.25f),
            Till = new(-1.12f, 1.95f, 2.2f),
            Box = new(-0.25f, 0.15f, 1.2f);

        sealed class Deal
        {
            public CurioDef def;
            public bool first,
                booked,
                pocket,
                rung,
                shown;
            public float pay,
                t,
                size,
                spin;
            public Transform go;
            public Vector3 from;
            public Quaternion turn;
            public Bounds box;
            public int ticks;
        }

        sealed class Piece
        {
            public CurioDef def;
            public Transform go;
            public float yaw,
                hop,
                hopV,
                lift;
            public Vector3 foot;
        }

        sealed class Slip
        {
            public Transform go;
            public float t;
            public Vector3 at;
        }

        readonly List<Deal> deals = new();
        readonly List<Piece> shelf = new();
        readonly List<Slip> slips = new();
        Light spot;
        Piece seen;
        float glare,
            glareWant,
            rung,
            near;
        string prompt;
        CurioDef promptFor;
        float promptPay;
        int rings;
        static readonly string[] Alone =
        {
            "Nobody comes. It's a nice bell, though",
            "Ding. That's all it does",
            "The sign says ring for service. It's an old sign",
            "Somewhere, Dot looks up, and down again",
        };

        protected override void Start()
        {
            base.Start();
            I = this;
            var c = Interactable.On(gameObject, new Vector3(-0.1f, 1.15f, 2.35f), Label, Use, 3.4f);
            c.Size = 0.7f;
            var b = Interactable.On(gameObject, Bell, () => Place.Open && Offer(out _) == null && rung <= 0 ? "Ring the bell" : null, Ring, 2.6f);
            b.Size = 0.12f;
            var g = new GameObject("Museum light");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0, 3.3f, 0.5f);
            spot = g.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1, 0.88f, 0.66f);
            spot.range = 6;
            spot.spotAngle = 30;
            spot.innerSpotAngle = 12;
            spot.shadows = LightShadows.None;
            spot.intensity = 0;
            spot.enabled = false;
            foreach (var id in S.museum)
                if (Content.Curio(id) is { } d)
                    Show(d);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (I == this)
                I = null;
        }

        /// <summary>Where a lost thing stands in the museum: eight to a shelf, in the order of Content.Curios.</summary>
        Vector3 Cushion(CurioDef d)
        {
            int i = System.Array.IndexOf(Content.Curios, d);
            return new Vector3(3.15f - 0.9f * (i % 8), 1.30f + 0.8f * (i / 8 % 3), -2.28f);
        }

        static Bounds Measure(Transform t)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>())
            {
                var m = t.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var k = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(k.center + Vector3.Scale(k.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    if (any)
                        b.Encapsulate(p);
                    else
                    {
                        b = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                }
            }
            return b;
        }

        static float Fit(Bounds b) => Mathf.Min(1, 0.60f / Mathf.Max(0.05f, b.size.y), 0.80f / Mathf.Max(0.05f, new Vector2(b.size.x, b.size.z).magnitude));

        static void Dim(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Piece Show(CurioDef d, Transform go = null)
        {
            foreach (var old in shelf)
                if (old.def == d)
                    return old;
            var p = new Piece { def = d, foot = Cushion(d) };
            var t = go ? go : Lib.Make("curio_" + d.id).transform;
            var b = Measure(t);
            var size = Fit(b);
            var root = new GameObject("Museum " + d.id).transform;
            root.SetParent(transform, false);
            root.localPosition = p.foot;
            t.SetParent(root, false);
            t.localScale = Vector3.one * size;
            t.localRotation = Quaternion.identity;
            t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * size;
            Dim(t);
            p.go = root;
            shelf.Add(p);
            var line = d.name + ". " + d.line;
            var look = Interactable.On(
                root.gameObject,
                new Vector3(0, 0.28f, 0),
                () =>
                {
                    near = 0.3f;
                    seen = p;
                    return line;
                },
                () => Poke(p),
                4.6f
            );
            look.Size = 0.08f;
            return p;
        }

        void Poke(Piece p)
        {
            if (p.lift > 0.02f)
                return;
            p.hopV = 2.6f;
            int i = System.Array.IndexOf(Content.Curios, p.def);
            Sfx.Play("plink_" + (1 + i % 16).ToString("00"), p.go.position, 0.8f, 1, 0);
            Fx.Sparkle(p.go.position + Vector3.up * 0.3f, new Color(1, 0.88f, 0.5f), 6, 0.3f);
        }

        // ---- at the counter ----------------------------------------------------------------------------------------------------------------------
        /// <summary>What the player could hand over: what is in the arms, else what is in the pack.</summary>
        CurioDef Offer(out bool pocket)
        {
            pocket = false;
            if (Hands.I && Hands.I.Carrying)
                return Hands.I.carried.pearl ? null : Hands.I.carried.def;
            var d = Content.Curio(S.pocket);
            if (d == null)
                return null;
            foreach (var k in deals)
                if (k.pocket && !k.booked)
                    return null;
            pocket = true;
            return d;
        }

        public static float Worth(CurioDef d) => S.museum.Contains(d.id) ? Mathf.Round(E.CurioPrice(d) * Again) : E.CurioPrice(d);

        bool Busy
        {
            get
            {
                foreach (var d in deals)
                    if (!d.shown || d.t < 1.7f)
                        return true;
                return false;
            }
        }

        string Label()
        {
            if (!Place.Open || Busy)
                return null;
            var d = Offer(out _);
            if (d == null)
                return null;
            var w = Worth(d);
            if (d != promptFor || w != promptPay)
            {
                promptFor = d;
                promptPay = w;
                prompt = "Hand over the " + d.name + " ($" + w.ToString("0") + ")";
            }
            return prompt;
        }

        void Use()
        {
            var d = Offer(out var pocket);
            if (d == null || Busy)
                return;
            var k = new Deal
            {
                def = d,
                pocket = pocket,
                first = !S.museum.Contains(d.id),
                pay = Worth(d),
            };
            if (pocket)
            {
                k.go = Lib.Make("curio_" + d.id, transform).transform;
                k.go.position = Player.I.BasketMouth;
                k.go.rotation = Player.I.Cam.transform.rotation * Quaternion.Euler(0, 180, 0);
                k.size = 0.15f;
            }
            else
            {
                var c = Hands.I.carried;
                Hands.I.Consume();
                k.go = c.transform;
                foreach (var i in c.GetComponents<Interactable>())
                    Destroy(i);
                Destroy(c);
                k.go.SetParent(transform, true);
                k.size = 1;
                if (S.pocket == "")
                {
                    S.pocket = d.id;
                    k.pocket = true;
                }
            }
            k.from = transform.InverseTransformPoint(k.go.position);
            k.turn = Quaternion.Inverse(transform.rotation) * k.go.rotation;
            k.box = Measure(k.go);
            Dim(k.go);
            deals.Add(k);
            Sfx.Play("jump", null, 0.5f, 1.1f);
        }

        void Ring()
        {
            rung = 1.1f;
            Ding(1);
            if (++rings % 3 == 0)
                Bus.Note(Alone[rings / 3 % Alone.Length]);
        }

        void Ding(float volume)
        {
            var at = transform.TransformPoint(Bell);
            Sfx.Play("striker_bell", at, 0.42f * volume, 2.1f, 0.01f, 0, 30);
            Fx.Glow(at, new Color(1, 0.85f, 0.45f, 0.8f), 0.5f, 0.35f);
            Fx.Sparkle(at, new Color(1, 0.88f, 0.5f), 4, 0.15f);
        }

        /// <summary>The money and the museum, all at once.</summary>
        void BookIt(Deal d)
        {
            if (d.booked)
                return;
            d.booked = true;
            if (d.pocket && S.pocket == d.def.id)
                S.pocket = "";
            S.stats.curiosSold++;
            S.todayCurios += d.pay;
            if (d.first && !S.museum.Contains(d.def.id))
                S.museum.Add(d.def.id);
            E.Earn(d.pay, d.def.name, transform.TransformPoint(Till));
            Bus.CurioSold(d.def, d.first);
            Bus.Did(Deed.Curio, d.def.id);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0 || !Player.I)
                return;
            rung -= dt;
            near -= dt;
            for (int i = deals.Count - 1; i >= 0; i--)
                if (Deal1(deals[i], dt))
                    deals.RemoveAt(i);
            for (int i = slips.Count - 1; i >= 0; i--)
                if (Flutter(slips[i], dt))
                    slips.RemoveAt(i);
            Museum(dt);
        }

        bool Deal1(Deal d, float dt)
        {
            d.t += dt;
            var t = d.t;
            var b = d.box;
            var rest = Top - new Vector3(b.center.x, b.min.y, b.center.z);
            var fit = Mathf.Min(1, 0.85f / Mathf.Max(b.size.y, b.size.x));
            rest = Top - new Vector3(b.center.x, b.min.y, b.center.z) * fit;
            const float land = 0.42f,
                look = 0.60f,
                paid = 1.30f,
                go = 2.05f;
            if (t < land)
            {
                var k = t / land;
                d.go.localPosition = Vector3.Lerp(d.from, rest, Mathf.SmoothStep(0, 1, k)) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.55f);
                d.go.localRotation = Quaternion.Slerp(d.turn, Quaternion.identity, k * 1.2f);
                d.go.localScale = Vector3.one * Mathf.Lerp(d.size, fit, Mathf.Clamp01(k * 1.6f));
                return false;
            }
            if (!d.rung)
            {
                d.rung = true;
                Sfx.Play("land", d.go.position, 0.7f, 1.2f);
                Fx.Dust(transform.TransformPoint(Top), Vector3.up, new Color(0.95f, 0.85f, 0.7f), 5);
                Bus.Shake(0.05f);
                Ding(1);
                if (!d.pocket)
                    BookIt(d);
            }
            if (t < go)
            {
                var since = t - land;
                var squash = Mathf.Exp(-since * 9) * Mathf.Cos(since * 26) * 0.22f;
                var turn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(look, paid, t));
                var up = Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(look, paid, t)) * Mathf.PI) * 0.12f;
                d.go.localScale = new Vector3(1 + squash * 0.6f, 1 - squash, 1 + squash * 0.6f) * fit;
                d.go.localRotation = Quaternion.Euler(0, turn * 360, 0);
                d.go.localPosition = Top + Vector3.up * up - d.go.localRotation * Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), d.go.localScale);
                int tick = (int)(Mathf.InverseLerp(look, paid, t) * 4);
                if (tick > d.ticks && tick < 4)
                {
                    d.ticks = tick;
                    Sfx.Play("ui_tick", null, 0.5f, 0.9f + tick * 0.15f, 0);
                    Fx.Sparkle(transform.TransformPoint(Top + Vector3.up * 0.3f), new Color(1, 0.95f, 0.8f), 3, 0.35f);
                }
                if (t >= paid && !d.shown)
                {
                    d.shown = true;
                    BookIt(d);
                    Sfx.Play("curio_sold", null, 0.8f, d.first ? 1 : 0.92f, 0);
                    Bus.Shake(0.05f);
                    Fx.Puff(transform.TransformPoint(Till), new Color(1, 0.95f, 0.85f), 3, 0.2f, 1.2f);
                    var g = Paper(d.pay);
                    slips.Add(new Slip { go = g, at = Till });
                    if (d.first && S.museum.Count == 1)
                        Bus.Banner("The museum", "One thing in it");
                    else if (!d.first)
                        Bus.Note("Got one already. Three quarters, then");
                }
                return false;
            }
            if (d.first)
            {
                var k = (t - go) / 0.85f;
                var foot = Cushion(d.def);
                var size = Mathf.Lerp(fit, Fit(b), k);
                if (k < 1)
                {
                    var e = Mathf.SmoothStep(0, 1, k);
                    d.go.localScale = Vector3.one * size;
                    d.go.localRotation = Quaternion.Euler(Mathf.Sin(k * Mathf.PI) * 14, k * 360, 0);
                    d.go.localPosition =
                        Vector3.Lerp(Top, foot, e)
                        + Vector3.up * (Mathf.Sin(k * Mathf.PI) * Mathf.Min(0.6f, 3.0f - foot.y * 0.8f))
                        - d.go.localRotation * new Vector3(b.center.x, b.min.y, b.center.z) * size;
                    if (k > 0.1f)
                        glareWant = 1;
                    seenAt = foot;
                    if (t - dt < go)
                        Sfx.Play("jump", d.go.position, 0.6f, 1.3f);
                    return false;
                }
                var p = Show(d.def, d.go);
                p.hopV = -1.2f;
                p.lift = 0;
                Sfx.Play("pin", p.go.position, 0.7f, 0.9f);
                Sfx.Play("coin_1", null, 0.4f, 1.3f, 0);
                Fx.Puff(p.go.position, new Color(1, 0.75f, 0.7f), 5, 0.25f, 1.3f);
                Fx.Sparkle(p.go.position + Vector3.up * 0.3f, new Color(1, 0.88f, 0.5f), 12, 0.4f);
                seen = p;
                near = 2.2f;
                return true;
            }
            {
                var k = (t - go) / 0.5f;
                if (k < 1)
                {
                    d.go.localPosition =
                        Vector3.Lerp(Top, Box, k)
                        + Vector3.up * (Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI) * 0.45f)
                        - new Vector3(b.center.x, b.min.y, b.center.z) * fit;
                    d.go.localRotation = Quaternion.Euler(-40 * k, 0, 25 * k);
                    d.go.localScale = Vector3.one * (fit * Mathf.Lerp(1, 0.6f, k));
                    return false;
                }
                Sfx.Play("land", transform.TransformPoint(Box), 0.7f, 0.8f);
                Fx.Puff(transform.TransformPoint(Box + Vector3.up * 0.7f), new Color(0.9f, 0.8f, 0.65f), 5, 0.3f, 1.4f);
                Destroy(d.go.gameObject);
                return true;
            }
        }

        Vector3 seenAt;

        // ---- the price slip -------------------------------------------------------------------------------------------------------------------------
        Transform Paper(float pay)
        {
            var text = "$" + pay.ToString("0");
            float w = 0.16f + text.Length * 0.10f;
            var s = new Smith();
            s.Ink("#F6E2B8").Box(Vector3.zero, new Vector3(w, 0.26f, 0.012f), 0.004f);
            s.Ink("#FFFDF6").Box(new Vector3(0, 0, 0.004f), new Vector3(w - 0.03f, 0.23f, 0.008f), 0.003f);
            s.Ink("#E2482E").Box(new Vector3(0, 0.088f, 0.009f), new Vector3(w - 0.08f, 0.012f, 0.004f), 0.001f);
            s.Ink("#2B2230").Write(text, new Vector3(0, -0.085f, 0.010f), 0.13f, 0.0095f);
            var g = s.Done("Price slip", transform);
            Dim(g.transform);
            g.transform.localScale = Vector3.zero;
            return g.transform;
        }

        bool Flutter(Slip s, float dt)
        {
            s.t += dt;
            var cam = Player.I.Cam.transform;
            var home = transform.TransformPoint(s.at);
            var up = Mathf.Clamp01(s.t / 0.35f);
            var over = 1 + Mathf.Sin(up * Mathf.PI) * 0.35f;
            var k = Mathf.Clamp01((s.t - 1.5f) / 0.4f);
            k *= k;
            var p = home + Vector3.up * (0.42f * (1 - Mathf.Pow(1 - up, 3))) + Vector3.up * (Mathf.Sin(s.t * 3) * 0.015f);
            s.go.position = Vector3.Lerp(p, Player.I.BasketMouth, k);
            s.go.rotation = Quaternion.LookRotation(cam.position - s.go.position) * Quaternion.Euler(0, (1 - up) * 200, Mathf.Sin(s.t * 5) * 4 * (1 - k));
            s.go.localScale = Vector3.one * (up * over * Mathf.Lerp(1.15f, 0.2f, k));
            if (k < 1)
                return false;
            Sfx.Play("page", null, 0.6f, 1.2f);
            Sfx.Play("coin", null, 0.4f, 1.2f);
            Destroy(s.go.gameObject);
            return true;
        }

        // ---- the museum -----------------------------------------------------------------------------------------------------------------------------
        void Museum(float dt)
        {
            var d = transform.InverseTransformPoint(Player.I.Eye);
            bool here = (d - new Vector3(0, 1.5f, -0.5f)).sqrMagnitude < 8 * 8;
            if (!here && glare < 0.01f && deals.Count == 0)
            {
                if (spot.enabled)
                    spot.enabled = false;
                return;
            }
            if (Interactable.Current == null || near < 0)
                seen = near > -0.2f ? seen : null;
            foreach (var p in shelf)
            {
                bool me = p == seen && near > -0.1f;
                p.yaw += dt * (me ? 46 : 14);
                p.hopV += (-p.hop * 190 - p.hopV * 9) * dt;
                p.hop += p.hopV * dt;
                p.lift = Mathf.Lerp(p.lift, me ? 0.035f : 0, 1 - Mathf.Exp(-7 * dt));
                p.go.localRotation = Quaternion.Euler(0, Mathf.Sin(p.yaw * Mathf.Deg2Rad) * 60, 0);
                p.go.localPosition = p.foot + Vector3.up * (p.lift + Mathf.Max(0, p.hop));
                var s = Mathf.Clamp(p.hop, -0.12f, 0.12f);
                p.go.localScale = new Vector3(1 - s * 0.7f, 1 + s, 1 - s * 0.7f) * (me ? 1.06f : 1);
            }
            if (seen != null && near > -0.1f)
            {
                seenAt = seen.foot;
                glareWant = 1;
            }
            glare = Mathf.MoveTowards(glare, glareWant, dt * 2.6f);
            glareWant = 0;
            spot.enabled = glare > 0.01f;
            if (spot.enabled)
            {
                spot.intensity = glare * glare * 26;
                var to = transform.TransformPoint(seenAt + Vector3.up * 0.25f) - spot.transform.position;
                spot.transform.rotation = Quaternion.Slerp(spot.transform.rotation, Quaternion.LookRotation(to), 1 - Mathf.Exp(-9 * dt));
            }
        }
    }
}
