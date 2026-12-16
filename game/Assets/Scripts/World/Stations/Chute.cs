using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The Pneumatic Chute: a brass funnel at the foot of the ball. Sells like the barn and swallows everything with one big fwoomp.
    /// The barn makes it when it is owned, and lets it pop out of the ground when it has just been bought.
    /// </summary>
    public sealed class Chute : MonoBehaviour
    {
        public static Chute I { get; private set; }
        public static readonly Vector3 At = new(10.5f, 0, -8.5f);
        static readonly Vector3 Mouth = new(0, 0.94f, 0.28f),
            Dive = new(0, 0.02f, -1.40f),
            Exit = new(-5.5f, 0, 1.5f); // Exit: where the pipe comes up again, in the barn's own space
        static readonly Color Brass = Smith.Hex("#D9A441"),
            Dirt = Smith.Hex("#C99A62");

        sealed class Link
        {
            public Transform t;
            public float at;
        }

        readonly List<Link> links = new();
        readonly Tipping tip = new();
        Transform funnel,
            pump,
            needle,
            sign;
        float squash,
            squashV,
            puff,
            puffV,
            rise = 1,
            riseV,
            grown,
            gauge,
            gaugeV,
            idle,
            cheeks = -1,
            blow = -1;
        int lumps,
            puffed;
        Sale sale;
        float seen = -1;
        string prompt;
        Transform exit,
            arrow;
        const float Under = 1.25f,
            Gap = 0.2f;
        const int Puffs = 11; // seconds a lump needs under the yard, and between two lumps

        /// <summary>Puts the chute into the yard. fresh: with a show.</summary>
        public static void Build(Transform barn, bool fresh)
        {
            if (I)
                return;
            var g = new GameObject("Chute");
            g.transform.SetParent(Town.I ? Town.I.transform : null, false);
            g.transform.SetPositionAndRotation(At, Quaternion.LookRotation(new Vector3(-At.x, 0, -At.z)));
            var c = g.AddComponent<Chute>();
            I = c;
            c.Make(barn);
            if (!fresh)
                return;
            c.rise = 0.001f;
            c.idle = -1.1f;
            c.Pose();
            Sfx.Play("boom_lift_loop", At, 0.5f, 0.6f);
        }

        void OnDestroy()
        {
            if (Loose.I)
                Loose.I.Poured -= Landed;
            if (I == this)
                I = null;
        }

        // ---- the model -------------------------------------------------------------------------------------------------------------
        void Make(Transform barn)
        {
            var body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            const string brass = "#D9A441",
                dark = "#A9772B",
                teal = "#1F8F8E",
                cream = "#FFF0D2",
                plum = "#5E2C50",
                tomato = "#E2482E";
            // a concrete pad with a brass ring, and the dug up earth where the pipe goes down
            var s = new Smith(0.5f, 0.55f);
            s.Ink("#B9AC9C").Lathe(26, (0.98f, 0), (0.96f, 0.07f), (0.91f, 0.11f), (0, 0.12f));
            s.At(Dive).Ink("#B47A4C").Lathe(11, (0.52f, -0.02f), (0.42f, 0.05f), (0.30f, 0.10f), (0.2f, 0.11f));
            s.At(Dive).Ink(dark, Smith.Metal).Lathe(16, (0.30f, 0.06f), (0.30f, 0.15f), (0.27f, 0.17f), (0.17f, 0.17f));
            for (int i = 0; i < 6; i++)
            {
                var a = i / 6f * 6.283f;
                s.At(Dive + new Vector3(Mathf.Cos(a) * 0.245f, 0.17f, Mathf.Sin(a) * 0.245f)).Ink(cream, Smith.Metal).Ball(0.024f, 6, 4);
            }
            for (int i = 0; i < 9; i++)
            {
                var a = i * 2.4f;
                var r = 0.44f + 0.1f * Mathf.Sin(i * 5.1f);
                s.At(Dive + new Vector3(Mathf.Cos(a) * r, 0.01f, Mathf.Sin(a) * r), i * 40, i * 25)
                    .Ink(i % 3 == 0 ? "#C95F3F" : "#B47A4C")
                    .Ball(0.05f + 0.02f * Mathf.Cos(i * 3f), 6, 4);
            }
            s.Done("Base", body, true);

            // the pump: a fat teal drum on a foot, with a gauge and two portholes
            pump = Pivot("Pump", new Vector3(0, 0.12f, 0));
            s = new Smith(0.5f, 0.6f);
            s.Ink(plum, Smith.Metal).Lathe(18, (0.44f, 0), (0.44f, 0.05f), (0.38f, 0.08f), (0.36f, 0.08f));
            s.Ink(teal, Smith.Metal)
                .Lathe(22, (0.36f, 0.07f), (0.41f, 0.12f), (0.425f, 0.22f), (0.425f, 0.36f), (0.40f, 0.45f), (0.30f, 0.50f), (0.18f, 0.51f));
            s.Shade(0).Ink("#0B070E", Smith.Wood).Lathe(16, (0.18f, 0.51f), (0.17f, 0.22f), (0, 0.22f));
            s.Shade(1);
            foreach (var y in new[] { 0.15f, 0.42f })
            {
                s.Ink(brass, Smith.Metal).Lathe(22, (0.415f, y - 0.03f), (0.445f, y - 0.022f), (0.445f, y + 0.022f), (0.415f, y + 0.03f));
                for (int i = 0; i < 12; i++)
                {
                    var a = (i + 0.5f) / 12f * 6.283f;
                    s.At(new Vector3(Mathf.Sin(a) * 0.445f, y, Mathf.Cos(a) * 0.445f)).Ink(cream, Smith.Metal).Ball(0.016f, 5, 3);
                    s.Home();
                }
            }
            foreach (var k in new[] { -1, 1 })
            {
                s.At(Quaternion.Euler(0, k * 58, 0) * new Vector3(0, 0.285f, 0.40f), k * 58, 90)
                    .Ink(brass, Smith.Metal)
                    .Lathe(14, (0.105f, 0), (0.105f, 0.045f), (0.08f, 0.055f), (0.075f, 0.035f));
                s.Ink("#FFD98A", Smith.Paint, 0.5f).Lathe(14, (0.076f, 0.036f), (0.04f, 0.05f), (0, 0.054f));
                s.Home();
            }
            s.At(new Vector3(0, 0.285f, 0.40f), 0, 90).Ink(tomato, Smith.Metal).Lathe(20, (0.15f, 0), (0.15f, 0.06f), (0.125f, 0.075f), (0.12f, 0.055f));
            s.Ink(cream).Lathe(20, (0.122f, 0.056f), (0, 0.056f));
            s.Home();
            for (int i = 0; i < 7; i++)
            {
                var a = (-120 + i * 40) * Mathf.Deg2Rad;
                s.At(new Vector3(-Mathf.Sin(a) * 0.098f, 0.285f + Mathf.Cos(a) * 0.098f, 0.458f), 0, 0, (-120 + i * 40))
                    .Ink(i > 4 ? tomato : "#2B2230")
                    .Box(Vector3.zero, new Vector3(0.011f, 0.026f, 0.006f), 0.001f);
            }
            s.Home();
            s.Done("Drum", pump);
            needle = new GameObject("Needle").transform;
            needle.SetParent(pump, false);
            needle.localPosition = new Vector3(0, 0.285f, 0.466f);
            s = new Smith();
            s.Ink("#2B2230").Box(new Vector3(0, 0.032f, 0), new Vector3(0.013f, 0.09f, 0.008f), 0.003f);
            s.At(Vector3.zero, 0, 90).Ink(brass, Smith.Metal).Lathe(10, (0.018f, -0.004f), (0.016f, 0.010f), (0, 0.012f));
            s.Done("Hand", needle);

            // the funnel, wide enough for a thrown basket
            funnel = Pivot("Funnel", new Vector3(0, 0.62f, 0));
            s = new Smith();
            s.Shade(0.8f).Ink(dark, Smith.Metal).Lathe(26, (0.19f, -0.02f), (0.205f, 0), (0.205f, 0.05f), (0.18f, 0.07f));
            s.Shade(1).Ink(brass, Smith.Metal).Lathe(26, (0.17f, 0.04f), (0.18f, 0.08f), (0.27f, 0.15f), (0.46f, 0.28f), (0.60f, 0.355f));
            s.Ink(tomato).Lathe(26, (0.595f, 0.345f), (0.635f, 0.35f), (0.65f, 0.375f), (0.635f, 0.40f), (0.59f, 0.405f), (0.575f, 0.385f));
            s.Shade(0.86f).Ink(brass, Smith.Metal).Lathe(26, (0.578f, 0.39f), (0.44f, 0.30f));
            s.Shade(0.6f).Lathe(26, (0.44f, 0.30f), (0.26f, 0.18f));
            s.Shade(0.34f).Ink("#5A3D18").Lathe(26, (0.26f, 0.18f), (0.16f, 0.09f));
            s.Shade(0).Ink("#0B070E", Smith.Wood).Lathe(26, (0.16f, 0.09f), (0.14f, -0.22f), (0, -0.23f));
            s.Shade(1);
            for (int i = 0; i < 4; i++)
            {
                var a = 45 + i * 90;
                s.At(Vector3.zero, a)
                    .Ink(dark, Smith.Metal)
                    .Tube(0.022f, 6, new Vector3(0, -0.02f, 0.34f), new Vector3(0, 0.12f, 0.46f), new Vector3(0, 0.33f, 0.585f));
                s.Home();
            }
            s.Done("Cone", funnel);

            // the pipe: up out of the drum, over, and down into the ground, in short links so that a lump can run through it
            var path = Smith.Curve(
                6,
                new Vector3(0, 0.39f, -0.30f),
                new Vector3(0, 0.40f, -0.56f),
                new Vector3(0, 0.62f, -0.80f),
                new Vector3(0, 1.10f, -0.86f),
                new Vector3(0, 1.62f, -0.86f),
                new Vector3(0, 1.94f, -0.93f),
                new Vector3(0, 2.05f, -1.13f),
                new Vector3(0, 1.94f, -1.33f),
                new Vector3(0, 1.62f, Dive.z),
                new Vector3(0, 1.0f, Dive.z),
                new Vector3(0, 0.5f, Dive.z),
                new Vector3(0, 0.02f, Dive.z)
            );
            Pipe(transform, path, 12, 0.155f, 0);
            sign = Pivot("Sign", new Vector3(0, 2.14f, -1.02f));
            s = new Smith();
            s.Ink(dark, Smith.Metal).Tube(0.028f, 7, new Vector3(0, -0.06f, 0), new Vector3(0, 0.22f, 0.02f));
            s.At(new Vector3(0, 0.36f, 0.05f), 0, -4).Ink(plum).Box(Vector3.zero, new Vector3(0.92f, 0.36f, 0.06f), 0.03f);
            s.Ink("#F2B134").Box(new Vector3(0, 0, -0.012f), new Vector3(1.0f, 0.44f, 0.04f), 0.03f);
            s.Ink(cream).Write("SELL", new Vector3(0, -0.105f, 0.036f), 0.21f, 0.021f);
            for (int i = 0; i < 12; i++)
            {
                var u = (i % 6 - 2.5f) / 2.5f * 0.46f;
                s.At(new Vector3(u, 0.36f + (i < 6 ? 0.2f : -0.2f), 0.065f)).Ink("#FFD98A", Smith.Paint, 1).Ball(0.022f, 6, 4);
            }
            s.Home();
            s.Done("Board", sign);
            s = new Smith();
            s.Ink(tomato).Box(new Vector3(0, 0.02f, 0), new Vector3(0.09f, 0.18f, 0.035f), 0.012f);
            foreach (var k in new[] { -1, 1 })
            {
                s.At(new Vector3(k * 0.052f, -0.07f, 0), 0, 0, k * 45).Box(Vector3.zero, new Vector3(0.085f, 0.20f, 0.034f), 0.012f);
            }
            s.Home();
            arrow = Pivot("Arrow", Vector3.zero);
            arrow.SetParent(sign, false);
            arrow.localPosition = new Vector3(0, 0.02f, 0.10f);
            s.Done("Point", arrow);
            DayLight.AddLamp(sign, new Vector3(0, 0.5f, 0.5f), new Color(1, 0.82f, 0.52f), 2.2f, 5.5f);

            // where it comes up again, next to the barn
            if (barn)
            {
                exit = new GameObject("Chute pipe").transform;
                exit.SetParent(barn, false);
                exit.localPosition = Exit;
                var end = Smith.Curve(
                    6,
                    new Vector3(0, 0.02f, 0),
                    new Vector3(0, 0.8f, 0),
                    new Vector3(0, 1.7f, 0),
                    new Vector3(0, 2.35f, 0),
                    new Vector3(0.10f, 2.72f, 0),
                    new Vector3(0.42f, 2.86f, 0),
                    new Vector3(0.95f, 2.88f, 0)
                );
                Pipe(exit, end, 7, 0.15f, 100);
                s = new Smith(0.4f, 0.6f);
                s.Ink("#B47A4C").Lathe(11, (0.50f, -0.02f), (0.40f, 0.05f), (0.28f, 0.10f), (0.2f, 0.11f));
                s.Ink(dark, Smith.Metal).Lathe(16, (0.29f, 0.06f), (0.29f, 0.14f), (0.26f, 0.16f), (0.16f, 0.16f));
                s.At(new Vector3(0.86f, 2.88f, 0), 0, 0, -90).Ink(dark, Smith.Metal).Lathe(16, (0.24f, -0.05f), (0.24f, 0.05f), (0.2f, 0.07f), (0.14f, 0.07f));
                s.Home();
                s.Done("Foot", exit, true);
                Smith.Block(exit, new Vector3(0.05f, 1.2f, 0), new Vector3(0.36f, 2.4f, 0.36f));
            }
            Smith.Block(transform, new Vector3(0, 0.49f, 0), new Vector3(0.9f, 0.98f, 0.9f));
            Smith.Block(transform, new Vector3(0, 1.0f, -1.0f), new Vector3(0.36f, 2.0f, 1.15f));
            Interactable.On(gameObject, new Vector3(0, 0.95f, 0.1f), Label, Use, 3f).Size = 0.75f;
            Loose.I.Poured += Landed;
        }

        Transform Pivot(string n, Vector3 at)
        {
            var t = new GameObject(n).transform;
            t.SetParent(transform, false);
            t.localPosition = at;
            return t;
        }

        void Pipe(Transform parent, List<Vector3> path, int count, float r, float order)
        {
            for (int i = 0; i < count; i++)
            {
                int a = Mathf.RoundToInt(i * (path.Count - 1f) / count),
                    b = Mathf.RoundToInt((i + 1) * (path.Count - 1f) / count);
                var mid = path[(a + b) / 2];
                var t = new GameObject("Pipe " + i).transform;
                t.SetParent(parent, false);
                t.localPosition = mid;
                var seg = new List<Vector3>();
                for (int k = a; k <= b; k++)
                    seg.Add(path[k] - mid);
                seg[0] -= (seg[1] - seg[0]).normalized * 0.015f;
                seg[^1] += (seg[^1] - seg[^2]).normalized * 0.015f;
                var s = new Smith();
                s.Ink(Brass, Smith.Metal).Tube(r, 16, seg.ToArray());
                var dir = (seg[1] - seg[0]).normalized;
                s.At(Matrix4x4.TRS(seg[0], Quaternion.FromToRotation(Vector3.up, dir), Vector3.one))
                    .Ink("#A9772B", Smith.Metal)
                    .Lathe(16, (r, -0.035f), (r + 0.028f, -0.028f), (r + 0.028f, 0.028f), (r, 0.035f));
                s.Home();
                s.Done("Link", t);
                links.Add(new Link { t = t, at = order + i });
            }
        }

        // ---- selling -----------------------------------------------------------------------------------------------------------------
        string Label()
        {
            if (rise < 0.9f || tip.Busy)
                return null;
            var v = E.BasketValue;
            if (v <= 0)
                return idle < 2.5f ? null : "It wants yarn";
            if (v != seen)
            {
                seen = v;
                prompt = "Feed it the basket ($" + v.ToString("0.00") + ")";
            }
            return prompt;
        }

        static Econ E => Game.I.Econ;

        void Use()
        {
            if (E.BasketCount == 0)
            {
                Sfx.Play("deny", transform.position, 0.6f);
                squashV -= 3;
                Fx.Puff(transform.TransformPoint(Mouth), Dirt, 2, 0.2f, 1);
                return;
            }
            sale = Barn.Book(transform.TransformPoint(Mouth));
            tip.Start(sale, transform.TransformPoint(Mouth), 0.24f);
            squashV -= 2;
            idle = 0;
        }

        void Landed(Loose.Piece a)
        {
            if ((a.hold - transform.TransformPoint(Mouth)).sqrMagnitude > 0.3f)
                return;
            squashV -= 1.5f;
            squash = Mathf.Max(squash, -0.16f);
            gaugeV += 40;
            tip.Coin(a);
            if (Random.value < 0.4f)
                Fx.Strands(a.hold, Vector3.up, Loose.ColorOf(a.mat, a.tint), 2);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            if (idle >= 0 || Game.Playing)
                idle += dt;
            if (tip.Tick(dt))
                cheeks = 0;
            if (rise != 1)
                Grow(dt);
            Blow(dt);
            squashV += (-squash * 240 - squashV * 13) * dt;
            squash += squashV * dt;
            puffV += (-puff * 170 - puffV * 11) * dt;
            puff = Mathf.Min(puff + puffV * dt, 0.34f);
            var want =
                tip.Busy ? 80f
                : cheeks >= 0 ? 130f
                : 8 * Mathf.Sin(Time.time * 0.9f);
            gaugeV += ((want - gauge) * 60 - gaugeV * 7) * dt;
            gauge = Mathf.Clamp(gauge + gaugeV * dt, -10, 235);
            Pose();
        }

        /// <summary>Just bought: the ground rumbles, then it pops out like a cork.</summary>
        void Grow(float dt)
        {
            if (idle < 0)
            {
                if (Game.Playing && Random.value < dt * 12)
                {
                    Fx.Dust(transform.position + new Vector3(Random.Range(-0.8f, 0.8f), 0.1f, Random.Range(-0.8f, 0.8f)), Vector3.up, Dirt, 2);
                    Bus.Shake(0.02f);
                }
                return;
            }
            if (riseV == 0)
            {
                riseV = 5;
                Sfx.Play("armadillo_pop", transform.position, 1, 0.55f, 0, 0, 70);
                Sfx.Play("unlock", null, 0.6f);
                Fx.Puff(transform.position, Dirt, 14, 0.8f, 3.5f);
                Fx.Confetti(transform.position + Vector3.up, 26);
                Bus.Shake(0.25f);
                var p = Player.I;
                var d = p.Feet - transform.position;
                d.y = 0;
                if (d.magnitude < 1.5f)
                    p.Velocity += (d.sqrMagnitude < 0.01f ? transform.forward : d.normalized) * 6 + Vector3.up * 4;
            }
            riseV += ((1 - rise) * 210 - riseV * 11) * dt;
            rise += riseV * dt;
            if ((grown += dt) > 1.4f)
                rise = 1;
        }

        void Pose()
        {
            var r = Mathf.Max(0.001f, rise);
            var wide = idle < 0 && rise < 0.01f ? 0.001f : Mathf.Lerp(1.25f, 1, r);
            transform.localScale = new Vector3(wide, r, wide);
            funnel.localScale = new Vector3(1 - squash * 0.55f, 1 + squash, 1 - squash * 0.55f);
            pump.localScale = new Vector3(1 + puff, 1 - puff * 0.45f, 1 + puff);
            needle.localRotation = Quaternion.Euler(0, 0, -120 + gauge);
            var hop = E.BasketCount > 0 && !tip.Busy ? Mathf.Abs(Mathf.Sin(Time.time * 3.4f)) * 0.06f : 0;
            arrow.localPosition = new Vector3(0, Mathf.Lerp(arrow.localPosition.y, 0.02f + hop, 0.3f), 0.10f);
            foreach (var l in links)
            {
                float k = 0;
                for (int i = 0; blow >= 0 && i < lumps; i++)
                {
                    var t = blow - i * Gap;
                    var d = l.at < 50 ? t * 22 - l.at : (t - Under) * 18 - (l.at - 100);
                    k = Mathf.Max(k, Mathf.Exp(-d * d * 0.55f));
                }
                l.t.localScale = Vector3.one * (1 + k * 0.6f);
            }
        }

        /// <summary>The fwoomp: the drum fills its cheeks, then one to three lumps run through the pipe, under the yard and up at the barn.</summary>
        void Blow(float dt)
        {
            var here = transform.position;
            if (cheeks >= 0)
            {
                cheeks += dt;
                puffV += 190 * dt;
                if (cheeks < 0.24f)
                    return;
                cheeks = -1;
                blow = 0;
                puffed = 0;
                lumps =
                    sale.n > 70 ? 3
                    : sale.n > 24 ? 2
                    : 1;
                puffV = -9;
                squashV += 7;
                var mouth = transform.TransformPoint(Mouth);
                Sfx.Play("armadillo_pop", here, 1, 0.48f, 0.02f, 0, 70);
                Sfx.Play("moth_away", here, 0.9f, 1.5f, 0.02f, 0, 60);
                Sfx.Play("zip", here, 0.5f, 0.55f);
                Bus.Shake(0.10f + 0.05f * lumps);
                Fx.Puff(mouth, Color.Lerp(sale.color, Color.white, 0.5f), 6, 0.35f, 2.2f);
                Fx.Strands(mouth, Vector3.up, sale.color, 16);
            }
            if (blow < 0)
                return;
            blow += dt;
            var a = transform.TransformPoint(Dive);
            var b = exit ? exit.position : here - transform.forward * 8;
            a.y = b.y = 0.05f;
            while (puffed < Puffs && blow > 0.5f + puffed * 0.07f)
            {
                puffed++;
                var p = Vector3.Lerp(a, b, puffed / (Puffs + 1f)) + Vector3.Cross(Vector3.up, (b - a).normalized) * (Mathf.Sin(puffed * 2.1f) * 0.25f);
                Fx.Dust(p, Vector3.up, Dirt, 3);
                if (puffed % 3 == 0)
                    Sfx.Play("land", p, 0.35f, 1.1f + puffed * 0.03f, 0.05f, 0.04f, 35);
            }
            if (blow - dt < Under && blow >= Under)
            {
                Sfx.Play("armadillo_pop", b, 0.8f, 0.7f, 0, 0, 60);
                if (Barn.I)
                    Barn.I.Feed(sale);
            }
            if (blow > Under + lumps * Gap + 0.7f)
                blow = -1;
        }
    }

    /// <summary>
    /// Makes small models in code that look like the ones from the art scripts: vertex colour with a baked shade, metric uv, glow and material code.
    /// Set Ink, then draw; At moves the pen, Home brings it back. Front is +Z, like all models.
    /// </summary>
    public sealed class Smith
    {
        public const int Paint = 0,
            Metal = 1,
            Knit = 2,
            Wool = 3,
            Glass = 4,
            Neon = 5,
            Wood = 6,
            Rope = 7;
        readonly List<Vector3> v = new(),
            n = new();
        readonly List<Color> c = new();
        readonly List<Vector2> uv = new(),
            fx = new();
        readonly List<int> tri = new();
        Color ink = Color.white;
        Vector2 code = new(0, 0.5f / 8);
        float shade = 1;
        readonly float soil,
            dark;
        Matrix4x4 pen = Matrix4x4.identity;

        /// <summary>soil: up to this height the model is shaded towards the ground, dark = how light it is right at the bottom.</summary>
        public Smith(float soil = 0, float dark = 1)
        {
            this.soil = soil;
            this.dark = dark;
        }

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        public Smith Ink(Color color, int material = Paint, float glow = 0)
        {
            ink = color;
            code = new Vector2(glow, (material + 0.5f) / 8);
            return this;
        }

        public Smith Ink(string hex, int material = Paint, float glow = 0) => Ink(Hex(hex), material, glow);

        public Smith Shade(float s)
        {
            shade = s;
            return this;
        }

        public Smith At(Matrix4x4 m)
        {
            pen = m;
            return this;
        }

        public Smith At(Vector3 p, float yaw = 0, float pitch = 0, float roll = 0) =>
            At(Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, 0) * Quaternion.Euler(0, 0, roll), Vector3.one));

        public Smith Home() => At(Matrix4x4.identity);

        int Add(Vector3 p, Vector3 normal, float s, float t)
        {
            p = pen.MultiplyPoint3x4(p);
            v.Add(p);
            n.Add(pen.MultiplyVector(normal).normalized);
            var a = shade * (soil > 0 ? Mathf.Lerp(dark, 1, Mathf.Sqrt(Mathf.Clamp01(p.y / soil))) : 1);
            c.Add(new Color(ink.r, ink.g, ink.b, a));
            uv.Add(new Vector2(s, t));
            fx.Add(code);
            return v.Count - 1;
        }

        void Tri(int a, int b, int d)
        {
            var k = Vector3.Cross(v[b] - v[a], v[d] - v[a]);
            if (k.sqrMagnitude < 1e-14f)
                return;
            tri.Add(a);
            if (Vector3.Dot(k, n[a] + n[b] + n[d]) >= 0)
            {
                tri.Add(b);
                tri.Add(d);
            }
            else
            {
                tri.Add(d);
                tri.Add(b);
            }
        }

        void Quad(int a, int b, int d, int e)
        {
            Tri(a, b, d);
            Tri(a, d, e);
        }

        /// <summary>A block with soft edges.</summary>
        public Smith Box(Vector3 at, Vector3 size, float bevel = 0.02f)
        {
            var h = size / 2;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            var ids = new int[8, 3];
            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1);
                for (int k = 0; k < 3; k++)
                {
                    var p = Vector3.Scale(s, h - Vector3.one * bevel);
                    p[k] = s[k] * h[k];
                    var m = Vector3.zero;
                    m[k] = s[k];
                    ids[i, k] = Add(at + p, m, k == 0 ? p.z : p.x, k == 1 ? p.z : p.y);
                }
            }
            for (int k = 0; k < 3; k++)
            {
                int u = 1 << (k + 1) % 3,
                    w = 1 << (k + 2) % 3,
                    f = 1 << k;
                foreach (var o in new[] { 0, f })
                    Quad(ids[o, k], ids[o + u, k], ids[o + u + w, k], ids[o + w, k]);
            }
            for (int k = 0; k < 3; k++)
            {
                int a = (k + 1) % 3,
                    b = (k + 2) % 3,
                    f = 1 << k;
                for (int q = 0; q < 4; q++)
                {
                    int o = (q & 1) << a | (q >> 1) << b;
                    Quad(ids[o, a], ids[o + f, a], ids[o + f, b], ids[o, b]);
                }
            }
            for (int i = 0; i < 8; i++)
                Tri(ids[i, 0], ids[i, 1], ids[i, 2]);
            return this;
        }

        /// <summary>Turns a profile of (radius, height) around Y. Going up draws the outside, going down the inside.</summary>
        public Smith Lathe(int seg, params (float r, float y)[] p)
        {
            int m = p.Length - 1;
            var ns = new Vector2[m];
            for (int i = 0; i < m; i++)
                ns[i] = new Vector2(p[i + 1].y - p[i].y, p[i].r - p[i + 1].r).normalized;
            float run = 0;
            for (int i = 0; i < m; i++)
            {
                var len = new Vector2(p[i + 1].r - p[i].r, p[i + 1].y - p[i].y).magnitude;
                var a = i > 0 && Vector2.Dot(ns[i], ns[i - 1]) > 0.64f ? (ns[i] + ns[i - 1]).normalized : ns[i];
                var b = i < m - 1 && Vector2.Dot(ns[i], ns[i + 1]) > 0.64f ? (ns[i] + ns[i + 1]).normalized : ns[i];
                int first = v.Count;
                for (int k = 0; k <= seg; k++)
                {
                    var w = k / (float)seg * Mathf.PI * 2;
                    float x = Mathf.Sin(w),
                        z = Mathf.Cos(w),
                        u = w * Mathf.Max(p[i].r, p[i + 1].r);
                    Add(new Vector3(x * p[i].r, p[i].y, z * p[i].r), new Vector3(x * a.x, a.y, z * a.x), u, run);
                    Add(new Vector3(x * p[i + 1].r, p[i + 1].y, z * p[i + 1].r), new Vector3(x * b.x, b.y, z * b.x), u, run + len);
                }
                for (int k = 0; k < seg; k++)
                {
                    int o = first + k * 2;
                    Quad(o, o + 2, o + 3, o + 1);
                }
                run += len;
            }
            return this;
        }

        public Smith Ball(float r, int seg, int rows)
        {
            var p = new (float, float)[rows + 1];
            for (int i = 0; i <= rows; i++)
            {
                var a = (i / (float)rows - 0.5f) * Mathf.PI;
                p[i] = (Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return Lathe(seg, p);
        }

        /// <summary>A round bar through some points, closed at both ends.</summary>
        public Smith Tube(float r, int seg, params Vector3[] p) => Tube(_ => r, seg, p);

        public Smith Tube(System.Func<float, float> radius, int seg, params Vector3[] p)
        {
            int m = p.Length;
            var t0 = (p[1] - p[0]).normalized;
            var side = Vector3.Cross(t0, Mathf.Abs(t0.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            float run = 0;
            int first = v.Count;
            var dir = t0;
            for (int i = 0; i < m; i++)
            {
                var t = (p[Mathf.Min(i + 1, m - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                side = Quaternion.FromToRotation(dir, t) * side;
                dir = t;
                var up = Vector3.Cross(t, side);
                if (i > 0)
                    run += (p[i] - p[i - 1]).magnitude;
                var r = radius(i / (m - 1f));
                for (int k = 0; k <= seg; k++)
                {
                    var a = k / (float)seg * Mathf.PI * 2;
                    var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Add(p[i] + d * r, d, a * r, run);
                }
            }
            for (int i = 0; i < m - 1; i++)
            for (int k = 0; k < seg; k++)
            {
                int o = first + i * (seg + 1) + k;
                Quad(o, o + 1, o + seg + 2, o + seg + 1);
            }
            for (int e = 0; e < 2; e++)
            {
                int from = first + (e == 0 ? 0 : (m - 1) * (seg + 1));
                var d = e == 0 ? -t0 : dir;
                var inv = pen.inverse;
                int mid = Add(p[e == 0 ? 0 : m - 1], d, 0, 0);
                for (int k = 0; k <= seg; k++)
                {
                    var q = inv.MultiplyPoint3x4(v[from + k]);
                    Add(q, d, q.x, q.z);
                }
                for (int k = 0; k < seg; k++)
                    Tri(mid, mid + 1 + k, mid + 2 + k);
            }
            return this;
        }

        /// <summary>A smooth line through the points.</summary>
        public static List<Vector3> Curve(int steps, params Vector3[] p)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                var a = p[Mathf.Max(i - 1, 0)];
                var b = p[i];
                var d = p[i + 1];
                var e = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps,
                        t2 = t * t,
                        t3 = t2 * t;
                    o.Add(0.5f * (2 * b + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t2 + (3 * b - a - 3 * d + e) * t3));
                }
            }
            o.Add(p[^1]);
            return o;
        }

        // ---- sign writing -----------------------------------------------------------------------------------------------------------------
        static readonly Dictionary<char, string> Strokes = new() // points on a 4 x 6 grid, strokes separated by blanks
        {
            ['0'] = "103041453616050110",
            ['1'] = "052620 1030",
            ['2'] = "051636454400 0040",
            ['3'] = "05163645443313 334241301001",
            ['4'] = "30360242",
            ['5'] = "460603334241301001",
            ['6'] = "453616050110304142331302",
            ['7'] = "064610",
            ['8'] = "13040516364544331302011030414233",
            ['9'] = "011030414536160504133344",
            ['$'] = "453616050413334241301001 2620",
            ['S'] = "453616050413334241301001",
            ['E'] = "46060040 0333",
            ['L'] = "060040",
            ['.'] = "1011",
            [','] = "1100",
            ['-'] = "1333",
        };

        /// <summary>Painted letters, readable from +Z, centred on at.x, standing on at.y.</summary>
        public Smith Write(string text, Vector3 at, float height, float thick)
        {
            var old = pen;
            float u = height / 6,
                step = u * 5.4f,
                x = -(text.Length - 1) * step / 2 - u * 2;
            foreach (var ch in text)
            {
                if (Strokes.TryGetValue(ch, out var s))
                    foreach (var line in s.Split(' '))
                    {
                        var p = new List<Vector3>();
                        for (int i = 0; i + 1 < line.Length; i += 2)
                        {
                            var q = new Vector3(-(x + (line[i] - '0') * u), (line[i + 1] - '0') * u, 0);
                            if (p.Count == 0 || (p[^1] - q).sqrMagnitude > 1e-8f)
                                p.Add(q);
                        }
                        if (p.Count < 2)
                            continue;
                        pen = old * Matrix4x4.TRS(at, Quaternion.identity, new Vector3(1, 1, 0.4f));
                        Tube(thick, 6, p.ToArray());
                        foreach (var q in p)
                        {
                            pen = old * Matrix4x4.TRS(at, Quaternion.identity, new Vector3(1, 1, 0.4f)) * Matrix4x4.Translate(q);
                            Ball(thick, 6, 4);
                        }
                    }
                x += ch is '.' or ',' ? step * 0.5f : step;
            }
            pen = old;
            return this;
        }

        public Mesh Mesh(string name)
        {
            var m = new Mesh
            {
                name = name,
                indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
            };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetUVs(1, fx);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The finished piece, hung under parent. solid: people cannot walk through it.</summary>
        public GameObject Done(string name, Transform parent, bool solid = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Mesh(name);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.prop;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            g.AddComponent<Smithed>();
            if (solid)
            {
                g.layer = Layers.Solid;
                g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
            }
            return g;
        }

        /// <summary>An invisible block that people bump into.</summary>
        public static BoxCollider Block(Transform parent, Vector3 centre, Vector3 size)
        {
            var g = new GameObject("Solid") { layer = Layers.Solid };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = centre;
            var b = g.AddComponent<BoxCollider>();
            b.size = size;
            return b;
        }

        /// <summary>A small light that its owner switches (the lamps of DayLight follow the hour by themselves).</summary>
        public static Light Lamp(Transform parent, Vector3 at, Color colour, float range)
        {
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.shadows = LightShadows.None;
            l.intensity = 0;
            l.enabled = false;
            return l;
        }

        /// <summary>Takes the colliders off a part that moves.</summary>
        public static Transform Free(Transform part)
        {
            if (part)
                foreach (var k in part.GetComponentsInChildren<MeshCollider>())
                    Object.Destroy(k);
            return part;
        }
    }

    /// <summary>
    /// Leaves some triangles out of a part of a building, for good. The town puts other versions of a mesh in (dark while a place is tied up, coarse from far away), so Watch looks every frame whether there is a new one.
    /// </summary>
    public sealed class Without
    {
        readonly MeshFilter on;
        readonly System.Func<Mesh, System.Predicate<int>> pick;
        Mesh known,
            mine,
            best;
        int most;
        bool changed;

        /// <summary>pick: for a mesh, says which of its vertices belong to what has to go.</summary>
        public Without(MeshFilter on, System.Func<Mesh, System.Predicate<int>> pick)
        {
            this.on = on;
            this.pick = pick;
            Look();
        }

        /// <summary>Says true once after a full version has been trimmed: time to tell Town.Refresh.</summary>
        public bool Watch()
        {
            Look();
            var c = changed;
            changed = false;
            return c;
        }

        void Look()
        {
            if (!on)
                return;
            var m = on.sharedMesh;
            if (!m || m == known || !m.isReadable)
                return;
            var gone = pick(m);
            var tri = m.triangles;
            var keep = new List<int>(tri.Length);
            for (int i = 0; i < tri.Length; i += 3)
                if (gone == null || !(gone(tri[i]) && gone(tri[i + 1]) && gone(tri[i + 2])))
                {
                    keep.Add(tri[i]);
                    keep.Add(tri[i + 1]);
                    keep.Add(tri[i + 2]);
                }
            if (keep.Count == tri.Length)
            {
                known = m;
                return;
            }
            if (best && m.vertexCount < most)
            {
                on.sharedMesh = known = best;
                return;
            }
            most = m.vertexCount;
            if (!m.name.EndsWith("(Clone)"))
            {
                if (mine)
                    Object.Destroy(mine);
                m = on.sharedMesh = mine = Object.Instantiate(m);
            }
            m.SetTriangles(keep, 0);
            known = best = m;
            changed = true; // a copy that somebody else is still working with stays the same object
        }

        public void Dispose()
        {
            if (mine)
                Object.Destroy(mine);
        }
    }

    /// <summary>Throws a mesh made in code away together with its object.</summary>
    public sealed class Smithed : MonoBehaviour
    {
        void OnDestroy()
        {
            var f = GetComponent<MeshFilter>();
            if (f)
                Destroy(f.sharedMesh);
        }
    }
}
