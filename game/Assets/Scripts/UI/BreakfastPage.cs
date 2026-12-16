using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>The diner at seven in the morning. Three plates, one choice, and it stays with you for good.</summary>
    public sealed class BreakfastPage : Board
    {
        static readonly Dictionary<string, string> jokes = new()
        {
            ["stack"] = "Short for what it is.",
            ["coffee"] = "Dark as the middle of the ball. So I hear.",
            ["hash"] = "Crispy enough to dig with.",
            ["steak"] = "It's that kind of steak.",
            ["gravy"] = "Holds everything in place. Including you.",
            ["oatmeal"] = "Nothing has ever happened near oatmeal.",
            ["roll"] = "Also one long strand, if you think about it.",
            ["shake"] = "It has milk in it. That's the breakfast part.",
            ["corn"] = "It isn't on the menu. And yet.",
            ["pie"] = "Somebody lost a fork in here once. Finders keepers.",
            ["pickles"] = "Small, round, and worth more than they look.",
            ["toast"] = "There was a fire. It's fine. It's flavour.",
            ["grits"] = "We have looked for the bottom.",
            ["tuna"] = "The bite was there when we opened.",
            ["crickets"] = "Fresh. One of them tipped the cook.",
            ["senior"] = "You don't look it, hon. That's the trick.",
            ["chili"] = "You will be leaving the ground.",
            ["melon"] = "Nobody asks who got the other half.",
        };
        static readonly string[] hello =
        {
            "Morning, hon. What'll it be?",
            "Sit anywhere. That's the only stool.",
            "You've got lint on you. Everybody's got lint on them.",
            "Cook's in a mood. The good kind. Order quick.",
            "Coffee's hot. So is everything. It's a desert.",
            "Same as yesterday, or are we feeling brave?",
        };
        static readonly HashSet<string> hot = new()
        {
            "stack",
            "coffee",
            "hash",
            "steak",
            "gravy",
            "oatmeal",
            "roll",
            "pie",
            "toast",
            "grits",
            "tuna",
            "chili",
            "senior",
        };

        sealed class Plate
        {
            public PerkDef perk;
            public Btn card;
            public VisualElement food;
            public ModelView view;
            public float lift,
                steam;
        }

        readonly List<Plate> plates = new();
        Figure may;
        Talk talk;
        bool chosen;
        float glow,
            steam;
        VisualElement dawn,
            top,
            behind;
        readonly VisualElement[] lights = new VisualElement[3];
        const float Edge = 0.425f;
        public override bool CanLeave => false;

        public static string Joke(string id) => jokes.TryGetValue(id ?? "", out var j) ? j : "Chef's secret.";

        public BreakfastPage()
            : base(1440, 820) { }

        protected override void Build(object arg)
        {
            plates.Clear();
            chosen = false;
            glow = 0;
            may = new Figure("waitress", 22);
            Back.Add(dawn = new Drawn(Dawn) { name = "dawn" });
            Back.Add(behind = new VisualElement { pickingMode = PickingMode.Ignore, name = "behind" });
            behind.Add(may.View);
            Back.Add(top = new Drawn(Counter) { name = "counter" });
            foreach (var e in new[] { dawn, top })
            {
                e.style.position = Position.Absolute;
                e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
            }
            for (int i = 0; i < 3; i++)
                Back.Add(lights[i] = Craft.Glow(Color.white));
            talk = new Talk("dot_blip", 21, 0.80f, false, 1.28f).At(226, 6, 320, 96);
            Stage.Add(talk);
            may.Voice = talk;
            After(0.7f, () => talk.Say(hello[(S.day + S.seed) % hello.Length]));
            Go(0.1f, 0.5f, t => behind.style.translate = new Translate(0, (1 - t) * 120), OutBack);
            var menu = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(590, -18, 560, 136)
                .In(Stage);
            menu.style.transformOrigin = new TransformOrigin(280, -20);
            new Drawn(
                (p, r) =>
                {
                    Craft.Stroke(p, new(70, -40), new(70, 26), Craft.Chrome, 5);
                    Craft.Stroke(p, new(490, -40), new(490, 26), Craft.Chrome, 5);
                    Craft.Sign(p, new Rect(6, 20, 548, 108), Craft.Cream, 18, 6, Craft.Tomato, 9);
                    for (int i = 0; i < 2; i++)
                    {
                        Craft.StarPath(p, new(48 + i * 464, 62), 17, 7, 4, 0);
                        Craft.Fill(p, Craft.Mustard);
                    }
                }
            ).At(0, 0, 560, 136).In(menu);
            Craft.Say("TODAY'S SPECIALS", 'b', 38, Craft.Tomato, TextAnchor.MiddleCenter).At(70, 28, 420, 54).Fit(24).In(menu);
            Craft.Say("pick one, it stays with you", 'p', 23, Craft.TealDark, TextAnchor.MiddleCenter).At(60, 78, 440, 42).In(menu);
            Go(0.15f, 1.6f, t => menu.style.rotate = new Rotate(Mathf.Sin(t * 12) * 3 * (1 - t) * (1 - t)), Lin);
            var offer = new List<PerkDef>();
            foreach (var id in S.perkOffer)
            foreach (var k in Content.Perks)
                if (k.id == id)
                    offer.Add(k);
            if (offer.Count == 0)
            {
                After(0.1f, () =>
                {
                    S.perkOffer.Clear();
                    Leave();
                });
                return;
            }
            float step = 374,
                from = 870 - (Mathf.Min(3, offer.Count) - 1) * step / 2;
            for (int i = 0; i < offer.Count && i < 3; i++)
                Serve(offer[i], i, from + i * step);
            Sfx.Play("door", null, 0.5f);
        }

        protected override VisualElement First => plates.Count > 0 ? plates[0].card : null;

        protected override void Enter()
        {
            Stage.style.opacity = 1;
        }

        protected override void Sized(float w, float h)
        {
            if (behind == null)
                return;
            float u = Fit;
            behind.style.position = Position.Absolute;
            behind.style.width = 290 * u;
            behind.style.height = 486 * u;
            behind.style.left = w / 2 - 708 * u;
            behind.style.top = Mathf.Max(h * Edge - 262 * u, h / 2 - 330 * u);
            may.View.At(0, 0, 290 * u, 486 * u);
            for (int i = 0; i < 3; i++)
            {
                lights[i].style.width = w * 0.55f;
                lights[i].style.height = h * 0.62f;
                lights[i].style.left = w * (0.62f - i * 0.17f);
                lights[i].style.top = h * (0.34f + i * 0.10f);
            }
        }

        void Serve(PerkDef k, int i, float x)
        {
            var e = new Plate { perk = k, steam = i * 0.2f };
            int had = E.Perk(k.id);
            e.card = new Btn(
                () => Choose(e),
                (p, r, me) =>
                {
                    var on = !chosen && (me.Hot || me.Focused && Nav);
                    Craft.Oval(p, new(r.center.x, 214), 138 - e.lift * 14, 20, Craft.Fade(Craft.Ink, 0.22f));
                    Craft.Sheet(p, new Rect(0, 238, r.width, r.height - 240), on ? Craft.White : Craft.Cream, 70 + i, 9, 0, 2.2f);
                    Craft.Round(p, new Rect(10, 248, r.width - 20, r.height - 260), 8);
                    Craft.Line(p, on ? Craft.Tomato : Craft.Fade(Craft.Tomato, 0.45f), on ? 4 : 2.5f);
                }
            )
            {
                name = "plate_" + i,
                Tick = null,
                RingRound = 14,
            }.At(x - 175, 190, 350, 606);
            e.food = new VisualElement { pickingMode = PickingMode.Ignore }.At(5, 0, 340, 262);
            e.food.style.transformOrigin = new TransformOrigin(170, 230);
            e.view = new ModelView("food_" + k.id)
            {
                Spin = 14,
                Yaw = -30 + i * 20,
                Lean = k.id is "coffee" or "shake" or "senior" ? 12 : 26,
                Rim = 4,
                Zoom = k.id is "shake" ? 0.98f : 1,
            }
                .At(0, 0, 340, 262)
                .In(e.food);
            Craft.Say(k.name, 'b', 27, Craft.Ink, TextAnchor.MiddleCenter, true).At(22, 268, 306, 62).Fit(17).In(e.card);
            Craft.Say(Joke(k.id), 'i', 20, Craft.Plum, TextAnchor.MiddleCenter, true).At(24, 330, 302, 56).Fit(16).In(e.card);
            var good = new Drawn(
                (p, r) =>
                {
                    Craft.Sign(p, r, Craft.Teal, 12, 4, null, 4);
                }
            ).At(22, 394, 306, 84).In(e.card);
            Craft.Say(k.line, '9', 22, Craft.Cream, TextAnchor.MiddleCenter, true).At(10, 2, 286, 78).Fit(16).In(good);
            new Drawn(
                (p, r) =>
                {
                    for (int n = 0; n < k.max; n++)
                    {
                        var c = new Vector2(r.center.x + (n - (k.max - 1) / 2f) * 46, 20);
                        if (n < had)
                        {
                            Craft.Dot(p, c, 15, Craft.Mustard, Craft.Ink, 3.5f);
                            Craft.Dot(p, c, 8, Craft.Fade(Craft.Tomato, 0.9f));
                        }
                        else
                        {
                            Craft.Round(p, new Rect(c.x - 14, c.y - 14, 28, 28), 14);
                            Craft.Line(p, Craft.Fade(Craft.Ink, n == had ? 0.55f : 0.22f), 3);
                        }
                    }
                }
            ).At(22, 494, 306, 40).In(e.card);
            Craft
                .Say(
                    had == 0 ? "Never tried it"
                        : had == 1 ? "You've had one. It helped."
                        : "You've had " + had + ". One more, then that's it",
                    '7',
                    17,
                    Craft.Fade(Craft.Ink, 0.72f),
                    TextAnchor.MiddleCenter,
                    true
                )
                .At(22, 536, 306, 46)
                .In(e.card);
            e.card.Add(e.food);
            Stage.Add(e.card);
            plates.Add(e);
            e.card.style.opacity = 0;
            Go(
                0.3f + i * 0.17f,
                0.55f,
                t =>
                {
                    e.card.style.opacity = Mathf.Min(1, t * 3);
                    e.card.style.translate = new Translate((1 - t) * 760, 0);
                    e.card.style.rotate = new Rotate((1 - t) * 7);
                },
                t => OutBack(t),
                () => e.card.style.translate = StyleKeyword.Null
            );
            After(0.5f + i * 0.17f, () =>
            {
                Sfx.Play("plink_0" + (4 + i * 2), null, 0.5f);
                Sfx.Play("coin", null, 0.25f, 0.7f);
                Pop(e.food, 0.10f);
            });
        }

        void Choose(Plate e)
        {
            if (chosen || Clock < 0.5f)
                return;
            chosen = true;
            talk.Say("Good choice. They all are. That one, though.");
            may.Nod();
            var card = e.card;
            foreach (var o in plates)
            {
                if (o == e)
                    continue;
                var c = o.card;
                var side = o.card.layout.center.x < card.layout.center.x ? -1 : 1;
                c.SetEnabled(false);
                Go(
                    0.05f,
                    0.5f,
                    t =>
                    {
                        c.style.translate = new Translate(side * t * 60, t * 720);
                        c.style.rotate = new Rotate(side * t * 9);
                    },
                    InQuad
                );
            }
            card.MarkDirtyRepaint();
            var s = Stamp("ORDER UP!", Craft.Tomato, 37, 262, 74, -10, Craft.White);
            s.At(44, 410);
            card.Add(s);
            Slam(s, -10, 0.06f, () =>
            {
                Sfx.Play("land", null, 1, 0.8f);
                Sfx.Play("bell_morning", null, 0.3f, 1.6f);
                Go(0, 0.3f, t => card.style.translate = new Translate(Mathf.Sin(t * 32) * 6 * (1 - t), Mathf.Sin(t * 24) * 5 * (1 - t)), Lin);
                Bits.Sparks(Spot(s), 12, Craft.Mustard, 480, 11);
            });
            Game.I.Eat(e.perk.id);
            var at = Spot(e.food) + new Vector2(0, 46);
            for (int b = 0; b < 3; b++)
            {
                int n = b;
                After(0.34f + b * 0.24f, () =>
                {
                    if (n > 0)
                        Sfx.Play("eat", null, 0.5f, 1 + n * 0.12f);
                    Bits.Crumbs(at, 12, Craft.WoodLight);
                    Pop(e.food, 0.16f);
                    if (n == 2)
                        e.view.Show("food_empty");
                });
            }
            Go(0.34f, 0.46f, t => e.food.style.scale = new Scale(Vector2.one * (1 - Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2)) * 0.09f)), Lin);
            After(1.75f, () => Leave());
        }

        protected override void Frame(float dt)
        {
            talk.Tick(dt);
            glow += dt;
            dawn.MarkDirtyRepaint();
            for (int i = 0; i < 3; i++)
            {
                var c = Craft.Mix(
                    Craft.Mix(Craft.Pink, Craft.Sky, 0.5f + 0.5f * Mathf.Sin(glow * 0.9f + i * 2.1f)),
                    Craft.Mustard,
                    0.5f + 0.5f * Mathf.Sin(glow * 0.6f + i * 1.3f)
                );
                lights[i].style.unityBackgroundImageTintColor = Craft.Fade(c, 0.30f + 0.06f * Mathf.Sin(glow * 2.2f + i * 2));
                lights[i].style.translate = new Translate(Mathf.Sin(glow * 0.7f + i * 2) * 60, Mathf.Cos(glow * 0.5f + i) * 24);
            }
            foreach (var e in plates)
            {
                bool on = !chosen && (e.card.Hot || e.card.Focused && Nav);
                var to = on ? 1 : 0;
                if (Mathf.Abs(e.lift - to) > 0.004f)
                {
                    e.lift = Mathf.Lerp(e.lift, to, 1 - Mathf.Exp(-14 * dt));
                    e.card.MarkDirtyRepaint();
                }
                if (!chosen)
                {
                    e.food.style.translate = new Translate(0, e.lift * -20 + (on ? Mathf.Sin(Clock * 5) * 2.5f : 0));
                    e.view.Spin = 14 + e.lift * 40;
                }
                if (!chosen && Clock > 0.8f && hot.Contains(e.perk.id) && (e.steam -= dt) < 0)
                {
                    e.steam = 0.24f;
                    Bits.Steam(Spot(e.food) + new Vector2(0, -34), 17);
                }
            }
        }

        public void Press(int i)
        {
            if (i < plates.Count)
                Choose(plates[i]);
        }

        public int Served => plates.Count;

        // ---- the room -----------------------------------------------------------------------------------------------------------------------------------
        /// <summary>The window: a slow sunrise behind the ball.</summary>
        void Dawn(Painter2D p, Rect r)
        {
            float w = r.width,
                h = r.height,
                t = Mathf.Min(1, Clock / 26),
                edge = h * Edge;
            Craft.Box(p, r, 0, Craft.Dark(Craft.Plum, 0.15f));
            var win = new Rect(w * 0.03f, h * 0.05f, w * 0.94f, edge + 30);
            int n = 16;
            for (int i = 0; i < n; i++)
            {
                var k = i / (n - 1f);
                var c =
                    k < 0.45f ? Craft.Mix(Craft.Mix(Craft.Navy, Craft.Grape, t * 0.5f), Craft.Grape, k / 0.45f)
                    : k < 0.78f ? Craft.Mix(Craft.Grape, Craft.Coral, (k - 0.45f) / 0.33f)
                    : Craft.Mix(Craft.Coral, Craft.Mustard, (k - 0.78f) / 0.22f);
                Craft.Box(p, new Rect(win.x, win.y + win.height * i / n, win.width, win.height / n + 1), 0, Craft.Light(c, t * 0.14f));
            }
            for (int i = 0; i < 26; i++)
            {
                var a = (1 - t * 0.85f) * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(Clock * 1.3f + i * 2.1f)));
                Craft.Dot(
                    p,
                    new(win.x + win.width * Craft.Rnd(5, i), win.y + win.height * 0.45f * Craft.Rnd(6, i)),
                    1.2f + Craft.Rnd(7, i) * 1.6f,
                    Craft.Fade(Craft.Cream, a)
                );
            }
            var sun = new Vector2(w * 0.66f, edge - 4 - t * h * 0.13f);
            for (int i = 3; i >= 0; i--)
                Craft.Dot(p, sun, h * (0.075f + i * 0.045f), Craft.Fade(Craft.Bulb, i == 0 ? 1 : 0.13f));
            for (int i = 0; i < 5; i++)
            {
                float x = win.x + win.width * (i * 0.23f - 0.04f),
                    b = win.width * (0.12f + 0.06f * Craft.Rnd(9, i)),
                    top = edge - h * (0.10f + 0.09f * Craft.Rnd(10, i));
                Craft.Poly(p, stackalloc Vector2[] { new(x, edge + 8), new(x + b * 0.14f, top), new(x + b * 0.86f, top), new(x + b, edge + 8) });
                Craft.Fill(p, Craft.Mix(Craft.Plum, Craft.Coral, 0.30f));
            }
            var ball = new Vector2(w * 0.42f, edge - h * 0.13f);
            Craft.Dot(p, ball, h * 0.15f, Craft.Dark(Craft.Plum, 0.28f));
            p.BeginPath();
            p.Arc(ball, h * 0.145f, -62, 38);
            Craft.Line(p, Craft.Fade(Craft.Bulb, 0.75f), 5);
            for (int i = 0; i < 4; i++)
            {
                p.BeginPath();
                p.Arc(ball + Craft.Turn(-20 + i * 48, h * 0.05f), h * (0.085f + i * 0.010f), -70 + i * 60, 30 + i * 50);
                Craft.Line(p, Craft.Fade(Craft.Coral, 0.28f), 2.5f);
            }
            Craft.Box(p, new Rect(win.x, edge + 2, win.width, 60), 0, Craft.Mix(Craft.Plum, Craft.Coral, 0.16f));
            Craft.Round(p, win, 34);
            Craft.Line(p, Craft.Ink, 26);
            Craft.Round(p, win, 34);
            Craft.Line(p, Craft.Chrome, 16);
            Craft.Round(p, Craft.Inset(win, -4), 36);
            Craft.Line(p, Craft.White, 3);
            foreach (var k in new[] { 0.335f, 0.665f })
            {
                Craft.Stroke(p, new(win.x + win.width * k, win.y), new(win.x + win.width * k, win.yMax), Craft.Ink, 17);
                Craft.Stroke(p, new(win.x + win.width * k, win.y), new(win.x + win.width * k, win.yMax), Craft.Chrome, 10);
            }
        }

        /// <summary>The counter with its little atoms, the napkin holder, ketchup and mustard.</summary>
        static void Counter(Painter2D p, Rect r)
        {
            float w = r.width,
                h = r.height,
                y = h * Edge,
                u = h / 900;
            Craft.Box(p, new Rect(0, y, w, h - y), 0, Craft.Ink);
            Craft.Box(p, new Rect(0, y + 5, w, h * 0.50f), 0, Craft.Mint);
            Craft.Box(p, new Rect(0, y + 5, w, 26 * u), 0, Craft.Light(Craft.Mint, 0.35f));
            for (int i = 0; i < 54; i++)
            {
                var c = new Vector2(w * Craft.Rnd(21, i), y + 50 + h * 0.42f * Craft.Rnd(22, i));
                float a = 360 * Craft.Rnd(23, i),
                    s = (10 + 9 * Craft.Rnd(24, i)) * u;
                var col = (i % 3) switch
                {
                    0 => Craft.Teal,
                    1 => Craft.Coral,
                    _ => Craft.Mustard,
                };
                p.BeginPath();
                p.MoveTo(c + Craft.Turn(a, s));
                p.QuadraticCurveTo(c, c + Craft.Turn(a + 105, s));
                Craft.Line(p, Craft.Fade(col, 0.5f), 4.5f * u);
            }
            float e = y + h * 0.50f;
            Craft.Box(p, new Rect(0, e, w, 40 * u), 0, Craft.Ink);
            Craft.Box(p, new Rect(0, e + 5 * u, w, 29 * u), 0, Craft.Chrome);
            for (int i = 0; i < 3; i++)
                Craft.Box(p, new Rect(0, e + (8 + i * 9) * u, w, 3 * u), 0, i == 0 ? Craft.White : Craft.Steel);
            Craft.Box(p, new Rect(0, e + 38 * u, w, h), 0, Craft.Dark(Craft.Tomato, 0.35f));
            var n = new Vector2(w / 2 - 556 * u, y + 300 * u);
            Craft.Oval(p, n + new Vector2(6, 74) * u, 100 * u, 17 * u, Craft.Fade(Craft.Ink, 0.25f));
            for (int i = 0; i < 4; i++)
            {
                float x = n.x + (-44 + i * 22) * u,
                    up = (78 + 15 * Mathf.Sin(i * 2.4f + 1)) * u;
                Craft.Poly(
                    p,
                    stackalloc Vector2[]
                    {
                        new(x - 24 * u, n.y),
                        new(x - 20 * u, n.y - up),
                        new(x + 2 * u, n.y - up - 13 * u),
                        new(x + 26 * u, n.y - up + 4 * u),
                        new(x + 24 * u, n.y),
                    }
                );
                Craft.Fill(p, i % 2 == 0 ? Craft.White : Craft.Mix(Craft.White, Craft.Paper, 0.5f));
                Craft.Line(p, Craft.Ink, 4 * u);
            }
            Craft.Sign(p, new Rect(n.x - 80 * u, n.y - 52 * u, 160 * u, 124 * u), Craft.Chrome, 20 * u, 5 * u, null, 0);
            Craft.Box(p, new Rect(n.x - 72 * u, n.y - 44 * u, 144 * u, 30 * u), 12 * u, Craft.White);
            Craft.Box(p, new Rect(n.x - 72 * u, n.y + 26 * u, 144 * u, 22 * u), 8 * u, Craft.Steel);
            Craft.Box(p, new Rect(n.x - 58 * u, n.y - 44 * u, 16 * u, 106 * u), 8 * u, Craft.Fade(Color.white, 0.65f));
            Craft.Round(p, new Rect(n.x - 40 * u, n.y - 32 * u, 88 * u, 84 * u), 14 * u);
            Craft.Line(p, Craft.Fade(Craft.Ink, 0.35f), 3 * u);
            Craft.Oval(p, n + new Vector2(8, 2) * u, 20 * u, 27 * u, Craft.Fade(Craft.Coral, 0.28f));
            for (int i = 0; i < 2; i++)
            {
                var c = new Vector2(w / 2 - (694 - i * 56) * u, y + (150 + i * 18) * u);
                var col = i == 0 ? Craft.Tomato : Craft.Mustard;
                Craft.Oval(p, c + new Vector2(0, 66) * u, 34 * u, 10 * u, Craft.Fade(Craft.Ink, 0.22f));
                Craft.Poly(
                    p,
                    stackalloc Vector2[]
                    {
                        c + new Vector2(-5, -86) * u,
                        c + new Vector2(5, -86) * u,
                        c + new Vector2(11, -46) * u,
                        c + new Vector2(-11, -46) * u,
                    }
                );
                Craft.Fill(p, col);
                Craft.Line(p, Craft.Ink, 8 * u);
                Craft.Fill(p, col);
                Craft.Sign(p, new Rect(c.x - 25 * u, c.y - 48 * u, 50 * u, 112 * u), col, 14 * u, 4 * u, null, 0);
                Craft.Box(p, new Rect(c.x - 17 * u, c.y - 38 * u, 9 * u, 88 * u), 4 * u, Craft.Fade(Color.white, 0.35f));
            }
        }
    }
}
