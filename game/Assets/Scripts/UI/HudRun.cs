using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>The run: a big number on a swinging tag, the multiplier, and a thread that burns down until the next pull. Hotter at 10, 20 and 30.</summary>
    public sealed class HudRun : HudPart
    {
        readonly VisualElement swing,
            tag,
            thread;
        readonly Label number,
            mult;
        int steps,
            best;
        float left = -1,
            fall = -1,
            heat,
            rays,
            spinRays;
        Spring pop,
            turn,
            rise;
        bool on;
        Color paint = Cream;

        public HudRun(VisualElement layer)
        {
            Root = Make(layer);
            Place(Root, 0, 0);
            swing = Make(Root);
            Place(swing, 0, 0);
            swing.style.width = 0;
            swing.style.transformOrigin = new TransformOrigin(0, 0);
            Moves(swing);
            tag = Make(swing, "col", "center");
            Place(tag, 0, 44);
            tag.style.translate = new Translate(Length.Percent(-50), 0);
            tag.style.width = 158;
            tag.style.paddingTop = 24;
            tag.style.paddingBottom = 8;
            tag.generateVisualContent += Draw;
            number = Say(tag, 0, "t-num", "ta-c");
            Moves(number);
            mult = Say(tag, 0, "t-price", "ta-c");
            thread = Make(tag);
            thread.style.width = 118;
            thread.style.height = 14;
            thread.style.marginTop = 2;
            thread.generateVisualContent += DrawThread;
            Show(Root, false);
            pop.x = 1;
            Bus.OnRun += Run;
        }

        public override void Dispose() => Bus.OnRun -= Run;

        /// <summary>Right of the crosshair; on touch screens left of it, because the thumb and the news are on the right.</summary>
        static float Mid =>
            HudFrame.W / 2
            + (
                HudFrame.W < 1500
                    ? Game.Prefs.bigText
                        ? 206
                        : 236
                    : 286
            ) * (HudFrame.Touch ? -1 : 1)
            + (HudFrame.Touch && HudFrame.W < 1400 ? 22 : 0);
        float below;
        HudBanner banner;

        public override void Fit()
        {
            Root.style.left = Mid;
            Root.style.top = HudFrame.H / 2 - 212;
            number.style.fontSize = HudFrame.Type(66);
            number.style.marginTop = -8;
            number.style.marginBottom = -12;
            mult.style.fontSize = HudFrame.Type(24);
        }

        public override Rect? Covers => on && fall < 0 ? tag.worldBound : null;

        void Run(int n, float m)
        {
            if (n < 2)
            {
                if (n == 0 && on && fall < 0)
                {
                    fall = 0;
                    turn.v += 120;
                }
                if (n == 1)
                {
                    steps = 1;
                }
                return;
            }
            bool first = !on || fall >= 0;
            if (first)
            {
                on = true;
                fall = -1;
                Show(Root, true);
                rise.x = 0;
                rise.v = 3;
                pop.x = 0.4f;
                Root.style.opacity = 1;
            }
            steps = n;
            number.text = n.ToString();
            mult.text = "x" + m.ToString("0.00");
            pop.v += 8 + Mathf.Min(n, 30) * 0.15f;
            turn.v += (n % 2 == 0 ? 1 : -1) * (90 + Mathf.Min(n, 30) * 4);
            if (n is 10 or 20 or 30 or 40)
            {
                rays = 1;
                Hud.Confetti(new Vector2(Mid, HudFrame.H / 2 - 106), 20 + n);
            }
            paint =
                n >= 30 ? Pink
                : n >= 20 ? Coral
                : n >= 10 ? Mustard
                : Cream;
            number.style.color = n >= 20 ? White : Ink;
            number.style.textShadow = new TextShadow
            {
                offset = new Vector2(3, 4),
                color = n >= 20 ? Ink : Color.clear,
                blurRadius = 0,
            };
            tag.MarkDirtyRepaint();
        }

        public override void Tick(float dt)
        {
            if (!on)
                return;
            if (fall >= 0)
            {
                fall += dt;
                Shift(swing, fall * 60, fall * fall * 900 - fall * 120);
                Turn(swing, turn.x + fall * 80);
                Root.style.opacity = Mathf.Clamp01(1.5f - fall * 2);
                if (fall > 0.8f)
                {
                    on = false;
                    fall = -1;
                    Show(Root, false);
                }
                return;
            }
            banner ??= Hud.I.Part<HudBanner>();
            float clear = banner.Up ? Mathf.Max(0, banner.Low + 40 - (HudFrame.H / 2 - 212 + 44)) : 0;
            below = Mathf.Lerp(below, clear, 1 - Mathf.Exp(-12 * dt)); // the banner gets the room it needs
            var s = rise.Tick(dt, 1, 2.6f, 0.45f);
            heat = Mathf.InverseLerp(5, 30, steps);
            Shift(swing, Random.Range(-1f, 1f) * heat * 1.4f, (1 - s) * -60 + below);
            Turn(swing, turn.Tick(dt, Mathf.Sin(Time.unscaledTime * 2.2f) * 2.5f, 1.1f, 0.14f));
            var k = pop.Tick(dt, 1, 4, 0.28f);
            Scale(number, k, k);
            Scale(swing, 1 + heat * 0.16f, 1 + heat * 0.16f);
            var l = Mathf.Clamp01(Hands.I.RunLeft / Mathf.Max(0.1f, E.RunTime));
            if (Mathf.Abs(l - left) > 0.008f)
            {
                left = l;
                thread.MarkDirtyRepaint();
            }
            if (rays > 0 || heat > 0.2f)
            {
                rays = Mathf.MoveTowards(rays, heat > 0.2f ? 0.3f : 0, dt);
                spinRays += dt * (30 + heat * 60);
                if ((beat -= dt) <= 0)
                {
                    beat = 0.033f;
                    tag.MarkDirtyRepaint();
                }
            }
        }

        float beat;

        void Draw(MeshGenerationContext g)
        {
            float w = tag.layout.width,
                h = tag.layout.height,
                c = 28;
            var p = new Pen(g.painter2D, Vector2.zero);
            if (rays > 0.02f)
                for (int i = 0; i < 12; i++)
                {
                    var q = p.Turned(w / 2, h / 2, i * 30 + spinRays);
                    q.Fill(
                        $"M{w / 2:0} {h / 2:0} L{w / 2 - 15:0} {h / 2 - 74 - rays * 40:0} L{w / 2 + 15:0} {h / 2 - 74 - rays * 40:0} Z",
                        Fade(Mustard, 0.35f + rays * 0.45f)
                    );
                }
            p.Rope($"M{w / 2:0} 14 C{w / 2 - 14:0} -8 {w / 2 + 12:0} -22 {w / 2:0} -44", Twine, 3.4f, 2.4f).Rope($"O {w / 2:0} -47 5", Steel, 3, 2.2f);
            System.Span<Vector2> v = stackalloc Vector2[] { new(c, 0), new(w - c, 0), new(w, c), new(w - 2, h), new(2, h + 1), new(0, c) };
            new Pen(g.painter2D, new Vector2(6, 8)).Poly(v, Shadow, Shadow, 10);
            p.Poly(v, paint, Ink, 11);
            p.Disc(w / 2, 14, 10, Ink).Disc(w / 2, 14, 7, White).Disc(w / 2, 14, 4, Ink);
        }

        void DrawThread(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Stroke(4, 7, 114, 7, Ink, 12);
            p.Stroke(4, 7, 114, 7, Tone.Mix(Plum, Ink, 0.3f), 7);
            if (left <= 0.01f)
                return;
            float e = 4 + 110 * left;
            p.Stroke(4, 7, e, 7, left < 0.35f ? Tomato : Teal, 6.5f);
            for (float x = 9; x < e - 2; x += 8)
                p.Stroke(x - 2, 10, x + 2, 4, Fade(White, 0.55f), 1.8f);
            p.Disc(e, 7, 5, Bulb).Disc(e, 7, 2.6f, White);
        }
    }

    /// <summary>The belt: what is in hand, what else there is, how many are left, and the boots.</summary>
    public sealed class HudBelt : HudPart
    {
        static readonly string[] Order = { "auto", "rocket_1", "rocket_2", "rocket_3", "can", "pins", "mothballs" };

        sealed class Slot
        {
            public VisualElement box;
            public Icon icon;
            public Label count;
            public int n = -1;
            public bool shown,
                here;
            public Spring size;
        }

        readonly Slot[] slots = new Slot[7];
        readonly VisualElement row,
            bootBox,
            nameBox;
        readonly KeyCap swap,
            bootKey;
        readonly Label name;
        readonly Icon boot;
        string now = "";
        float nameFor,
            look;
        Spring bootPop;
        bool bootsOn,
            bootsShown,
            near;
        int owned;

        public HudBelt(VisualElement layer)
        {
            Root = Make(layer, "col");
            row = Make(Root, "row");
            row.style.alignItems = Align.FlexEnd;
            swap = new KeyCap("cycle", 34);
            swap.style.marginRight = 8;
            swap.style.marginBottom = 8;
            row.Add(swap);
            for (int i = 0; i < 7; i++)
            {
                var s = slots[i] = new Slot();
                var b = s.box = Make(row, "center");
                b.style.width = b.style.height = 58;
                b.style.marginRight = 7;
                b.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
                Moves(b);
                int seed = i;
                b.generateVisualContent += g =>
                {
                    var p = new Pen(g.painter2D, Vector2.zero);
                    new Pen(g.painter2D, new Vector2(4, 5)).Board(0, 0, 58, 58, 13, Shadow, 0, 2, seed);
                    p.Board(0, 0, 58, 58, 13, s.here ? Mustard : Cream, 4.5f, 2, seed);
                };
                s.icon = new Icon(Order[i], 42);
                b.Add(s.icon);
                s.count = Say(b, 0, "t-price");
                Place(s.count, null, null, -5, -7);
                s.count.style.color = White;
                s.count.style.unityTextOutlineColor = Ink;
                s.count.style.unityTextOutlineWidth = 1.6f;
                s.size.x = 0.8f;
                Show(b, false);
            }
            bootBox = Make(row, "center");
            bootBox.style.width = bootBox.style.height = 58;
            bootBox.style.marginLeft = 10;
            Moves(bootBox);
            bootBox.generateVisualContent += g =>
            {
                var p = new Pen(g.painter2D, Vector2.zero);
                new Pen(g.painter2D, new Vector2(4, 5)).Disc(29, 29, 31, Shadow);
                p.Disc(29, 29, 33, Ink)
                    .Disc(
                        29,
                        29,
                        28.5f,
                        bootsOn ? Mint
                            : near ? Cream
                            : Paper
                    );
            };
            boot = new Icon("boots", 42);
            bootBox.Add(boot);
            bootKey = new KeyCap("boots", 30);
            bootBox.Add(bootKey);
            Place(bootKey, null, null, -14, -8);
            Show(bootBox, false);
            bootPop.x = 1;
            nameBox = Make(Root, "row", "center");
            Place(nameBox, 42, null, null, 72);
            nameBox.style.paddingLeft = nameBox.style.paddingRight = 14;
            nameBox.style.paddingTop = 6;
            nameBox.style.paddingBottom = 1;
            nameBox.generateVisualContent += g =>
            {
                var r = nameBox.layout;
                new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 8, TealDark, 4, 2, 3);
            };
            name = Say(nameBox, 0, "t-price", "c-cream");
            Turn(nameBox, -1.5f);
            Show(nameBox, false);
        }

        public override void Fit()
        {
            if (HudFrame.Touch)
            {
                Place(Root, 0, null, 0, HudFrame.B + 14);
                Root.style.alignItems = Align.Center;
                nameBox.style.left = HudFrame.W / 2 - 70;
            }
            else
            {
                Place(Root, HudFrame.L + 18, null, null, HudFrame.B + 18);
                Root.style.alignItems = Align.FlexStart;
                nameBox.style.left = 42;
            }
            foreach (var s in slots)
                s.count.style.fontSize = HudFrame.Type(22);
            name.style.fontSize = HudFrame.Type(19);
            look = 0;
        }

        public override Rect? Covers => owned > 1 || bootsShown ? row.worldBound : null;

        /// <summary>Tapping the belt takes the next thing.</summary>
        public Rect? Tap => owned > 1 ? row.worldBound : null;

        /// <summary>The thing at a place of the screen, or null.</summary>
        public string Under(Vector2 p)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].shown && slots[i].box.worldBound is var r && p.x > r.xMin - 5 && p.x < r.xMax + 5)
                    return Order[i];
            return null;
        }

        public override void Tick(float dt)
        {
            var h = Hands.I;
            if ((look -= dt) < 0 || h.Special != now)
            {
                look = 0.15f;
                bool changed = h.Special != now;
                bool start = now == "";
                now = h.Special;
                owned = 0;
                for (int i = 0; i < 7; i++)
                    if (h.Owns(Order[i]))
                        owned++;
                for (int i = 0; i < 7; i++)
                {
                    var s = slots[i];
                    var id = Order[i];
                    bool has = owned > 1 && h.Owns(id),
                        here = id == now;
                    if (has != s.shown)
                    {
                        s.shown = has;
                        Show(s.box, has);
                        s.size.x = 0.2f;
                        s.size.v = 5;
                    }
                    if (here != s.here)
                    {
                        s.here = here;
                        s.box.MarkDirtyRepaint();
                        if (here)
                            s.size.v += 4;
                    }
                    if (i == 0)
                        s.icon.Art = E.Tier("rake") > 0 ? "rake" : "shears";
                    int n = i == 0 || id == "can" ? 0 : E.Stock(id);
                    if (n != s.n)
                    {
                        if (s.n >= 0)
                            s.size.v += 4;
                        s.n = n;
                        s.count.text = n > 0 ? n.ToString() : "";
                    }
                    s.icon.style.opacity = here ? 1 : 0.8f;
                }
                if (changed && !start)
                {
                    name.text =
                        now == "auto" ? "Tools"
                        : now == "can" ? Content.Item("can_" + E.Tier("can")).name
                        : Content.Item(now).name.Split(',')[0];
                    nameFor = 1.8f;
                }
                Show(swap, owned > 1 && !HudFrame.Touch);
                bool b = E.Tier("boots") > 0 && !HudFrame.Touch;
                if (b != bootsShown)
                {
                    bootsShown = b;
                    Show(bootBox, b);
                    bootPop.x = 0.2f;
                }
                if (b)
                {
                    bool n = Ball.I.Depth(Player.I.Feet) > -2.6f;
                    if (n != near || Player.I.BootsOn != bootsOn)
                    {
                        if (n && !near || bootsOn != Player.I.BootsOn)
                            bootPop.v += 6;
                        near = n;
                        bootsOn = Player.I.BootsOn;
                        boot.style.opacity = near || bootsOn ? 1 : 0.45f;
                        bootBox.MarkDirtyRepaint();
                    }
                }
                swap.Tick();
                bootKey.Tick();
            }
            foreach (var s in slots)
                if (s.shown)
                {
                    var k = s.size.Tick(dt, s.here ? 1.1f : 0.82f, 3.4f, 0.36f);
                    Scale(s.box, k, k);
                }
            if (bootsShown)
            {
                var k = bootPop.Tick(dt, 1, 3.4f, 0.32f);
                Scale(bootBox, k, k);
            }
            nameFor = Mathf.Max(0, nameFor - dt);
            Show(nameBox, nameFor > 0);
            nameBox.style.opacity = Mathf.Clamp01(nameFor * 4);
        }
    }
}
