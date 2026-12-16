using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Cards with somebody on them who wants a job: the cattery and the ranch. Hiring and treats, levels one to six.</summary>
    public abstract class HirePage : Board
    {
        protected sealed class Card
        {
            public int i;
            public VisualElement root,
                face;
            public ModelView view;
            public Helper who;
            public Vector2 size;
        }

        protected readonly List<Card> cards = new();
        MoneyTag purse;
        Label sum;
        int coins;
        static readonly string[] Steps = { "pluck_04", "pluck_05", "pluck_06", "pluck_08", "pluck_09", "pluck_11" };

        protected HirePage()
            : base(1440, 820) { }

        protected abstract int[] Levels { get; }
        protected abstract int Most { get; }
        protected abstract string NameOf(int i);
        protected abstract string LineOf(int i);
        protected abstract float PriceOf(int i);
        protected abstract float TreatPrice(int level);
        protected abstract string Treats { get; }
        protected abstract string TopRank { get; }
        protected abstract Deed Hired { get; }

        /// <summary>What somebody does at a level, in words: now, and what the next treat adds.</summary>
        protected abstract string Work(int level);
        protected abstract string Next(int level);
        protected abstract string Sum();
        protected abstract Color Accent(int i);
        protected abstract void Backdrop(Painter2D p, Rect r);
        protected abstract VisualElement Title();
        protected abstract void Pip(Painter2D p, Vector2 at, float r, bool on);
        protected abstract Helper Make(int i, int level);
        protected abstract void Cheer(int i, bool hired, int level);

        protected virtual void Trained(int i, int level) { }

        protected abstract Rect Place(int i);
        protected virtual bool Tall => false;

        protected override void Build(object arg)
        {
            cards.Clear();
            Stage.Add(new Drawn(Backdrop) { name = "wall" }.At(0, 0, W, H));
            var t = Title();
            Stage.Add(t);
            t.style.transformOrigin = new TransformOrigin(Length.Percent(50), -40);
            Go(0.1f, 1.5f, k => t.style.rotate = new Rotate(Mathf.Sin(k * 13) * 3 * (1 - k) * (1 - k)), Lin);
            purse = new MoneyTag().At(1108, -14);
            Stage.Add(purse);
            Stage.Add(Cross(1362, 20));
            var pill = new Drawn((p, r) => Craft.Sign(p, r, Craft.Navy, 20, 5, null, 5)).At(40, 44, 372, 50).In(Stage);
            sum = Craft.Say("", '7', 20, Craft.Cream, TextAnchor.MiddleCenter).At(8, 0, 356, 48).Fit(13).In(pill);
            sum.text = Sum();
            Bits.Landed = () =>
            {
                coins++;
                Sfx.Play("coin", null, 0.24f, 1 + Mathf.Min(coins, 12) * 0.05f, 0.02f, 0.03f);
            };
            for (int i = 0; i < Levels.Length; i++)
            {
                var r = Place(i);
                var c = new Card
                {
                    i = i,
                    size = r.size,
                    root = new VisualElement { pickingMode = PickingMode.Ignore }.At(r.x, r.y, r.width, r.height),
                };
                Stage.Add(c.root);
                cards.Add(c);
                Frame_(c);
                Fill(c);
                c.root.style.opacity = 0;
                float turn = (i * 37 % 5 - 2) * 0.35f;
                Go(
                    0.08f + i * 0.055f,
                    0.4f,
                    k =>
                    {
                        c.root.style.opacity = Mathf.Min(1, k * 2);
                        c.root.style.translate = new Translate(0, (1 - k) * 90);
                        c.root.style.rotate = new Rotate(turn + (1 - k) * (i % 2 == 0 ? -5 : 5));
                    },
                    OutBack
                );
            }
        }

        protected override VisualElement First
        {
            get
            {
                foreach (var c in cards)
                    if (c.root.Q("act_" + c.i) is { } b && Price(c.i) <= S.money + 0.001f)
                        return b;
                foreach (var c in cards)
                    if (c.root.Q("act_" + c.i) is { } b)
                        return b;
                return null;
            }
        }

        float Price(int i) => Levels[i] == 0 ? PriceOf(i) : TreatPrice(Levels[i]);

        /// <summary>The parts of a card that stay: paper, window, plate, and who lives there.</summary>
        void Frame_(Card c)
        {
            var i = c.i;
            float w = c.size.x,
                h = c.size.y;
            new Drawn(
                (p, r) =>
                {
                    Craft.Sheet(p, r, Craft.Cream, 30 + i, 8, 0, 2);
                    Craft.Round(p, Craft.Inset(r, 9), 6);
                    Craft.Line(p, Craft.Fade(Accent(i), 0.65f), 3);
                }
            ).At(0, 0, w, h).In(c.root);
            var win = Tall ? new Rect(22, 22, w - 44, 284) : new Rect(20, 20, 196, 196);
            new Drawn(
                (p, r) =>
                {
                    bool on = Levels[i] > 0;
                    Craft.Sign(
                        p,
                        r,
                        on ? Craft.Mix(Accent(i), Craft.White, 0.42f) : Craft.Mix(Craft.Mix(Accent(i), Craft.White, 0.42f), Craft.Steel, 0.38f),
                        16,
                        5,
                        null,
                        0
                    );
                    Craft.Box(p, new Rect(3, r.height * 0.70f, r.width - 6, r.height * 0.30f - 3), 13, Craft.Fade(Accent(i), 0.55f));
                    Craft.Oval(p, new(r.center.x, r.height * 0.80f), r.width * 0.36f, 17, Craft.Fade(Craft.Ink, 0.16f));
                }
            )
            {
                name = "window",
            }
                .At(win.x, win.y, win.width, win.height)
                .In(c.root);
            c.who = Make(i, Levels[i]);
            c.view = c.who.View;
            c.view.At(win.x + 6, win.y - 14, win.width - 12, win.height + 4).In(c.root);
            var plate = new Drawn(
                (p, r) =>
                {
                    Craft.Sign(p, r, Craft.Brass, 8, 4, null, 4);
                    Craft.Box(p, new Rect(6, 5, r.width - 12, 7), 3, Craft.Fade(Color.white, 0.28f));
                    foreach (var x in new[] { 13f, r.width - 13 })
                    {
                        Craft.Dot(p, new(x, r.center.y), 5, Craft.Steel, Craft.Ink, 2);
                        Craft.Stroke(p, new(x - 3, r.center.y + 2), new(x + 3, r.center.y - 2), Craft.Ink, 2);
                    }
                }
            )
            {
                name = "plate",
            }
                .At(win.x + (win.width - 186) / 2, win.yMax - 17, 186, 42, i % 2 == 0 ? -1.5f : 1.5f)
                .In(c.root);
            Craft.Say(NameOf(i), 'b', 24, Craft.Ink, TextAnchor.MiddleCenter).At(22, 0, 142, 42).Fit(14).In(plate);
            c.face = new VisualElement { pickingMode = PickingMode.Ignore }.At(0, 0, w, h);
            c.root.Add(c.face);
        }

        /// <summary>The parts that change: words, pips, button.</summary>
        void Fill(Card c)
        {
            int i = c.i,
                level = Levels[i];
            float w = c.size.x,
                h = c.size.y;
            string id = "act_" + i;
            bool had = (Root.focusController?.focusedElement as VisualElement)?.name == id;
            c.face.Clear();
            float x = Tall ? 24 : 232,
                y = Tall ? 336 : 18,
                tw = Tall ? w - 48 : w - 252;
            Craft
                .Say(LineOf(i), 'i', 20, Craft.Plum, Tall ? TextAnchor.UpperCenter : TextAnchor.UpperLeft, true)
                .At(x, y, tw, Tall ? 54 : 56)
                .Fit(16)
                .In(c.face);
            y += Tall ? 58 : 60;
            new Drawn(
                (p, r) =>
                {
                    float step = Mathf.Min(34, r.width / Most),
                        from = Tall ? (r.width - step * Most) / 2 + step / 2 : step / 2;
                    for (int k = 0; k < Most; k++)
                        Pip(p, new(from + k * step, r.center.y), 13, k < level);
                }
            )
            {
                name = "pips",
            }
                .At(x, y, tw, 36)
                .In(c.face);
            y += 42;
            Craft
                .Say(
                    level > 0 ? Work(level) : Work(1).Replace("Digs", "Would dig").Replace("Carries", "Would carry"),
                    '9',
                    21,
                    level > 0 ? Craft.Ink : Craft.Fade(Craft.Ink, 0.62f),
                    Tall ? TextAnchor.UpperCenter : TextAnchor.UpperLeft,
                    true
                )
                .At(x, y, tw, Tall ? 58 : 32)
                .Fit(15)
                .In(c.face);
            y += Tall ? 62 : 32;
            if (level < Most)
                Craft
                    .Say(
                        level == 0 ? "Out of work" : Next(level),
                        '7',
                        18,
                        level == 0 ? Craft.Fade(Craft.Ink, 0.6f) : Craft.TealDark,
                        Tall ? TextAnchor.UpperCenter : TextAnchor.UpperLeft,
                        true
                    )
                    .At(x, y, tw, Tall ? 54 : 50)
                    .Fit(14)
                    .In(c.face);
            if (level >= Most)
            {
                var s = Stamp(TopRank, Craft.Tomato, 27, Tall ? 256 : 300, 62, -4);
                s.name = "top";
                s.At((w - (Tall ? 256 : 300)) / 2, h - 88);
                c.face.Add(s);
                return;
            }
            var price = Price(i);
            bool can = S.money + 0.001f >= price,
                hire = level == 0;
            var b = Btn.Sign(
                "",
                () => Act(c),
                can
                    ? hire
                        ? Craft.Tomato
                        : Craft.Teal
                    : Craft.Mix(Craft.Steel, Craft.Cream, 0.35f),
                can ? Craft.Cream : Craft.Ink,
                22
            );
            b.Tick = null;
            b.name = id;
            b.At(20, h - 88, w - 40, 68);
            c.face.Add(b);
            b.Q("words").RemoveFromHierarchy();
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("k-face");
            b.Add(row);
            var ink = can ? Craft.Cream : Craft.Ink;
            Craft
                .Say(
                    hire ? "HIRE"
                        : Tall ? Treats.ToUpperInvariant().Replace(' ', '\n')
                        : Treats.ToUpperInvariant(),
                    'b',
                    hire ? 27
                        : Tall ? 18
                        : 23,
                    ink,
                    TextAnchor.MiddleLeft
                )
                .At(20, 0, w - 206, 60)
                .In(row);
            var tag = new Drawn((p, r) => Craft.Tag(p, r, can ? Craft.Mustard : Craft.Cream, 3)).At(w - 182, 11, 126, 38, -2).In(row);
            Craft.Say(Ui.Money(price), 'b', 20, can ? Craft.Ink : Craft.Tomato, TextAnchor.MiddleCenter).At(26, 0, 96, 38).Fit(12).In(tag);
            if (had)
                b.Focus();
        }

        void Act(Card c)
        {
            int i = c.i,
                level = Levels[i];
            if (level >= Most)
                return;
            var price = Price(i);
            if (!E.Spend(price, level == 0 ? NameOf(i) : Treats))
            {
                Sfx.Play("deny", null, 0.8f);
                Shake(c.face.Q("act_" + i));
                purse.Kick(90);
                c.who.No();
                return;
            }
            Levels[i] = ++level;
            coins = 0;
            purse.Kick(-170);
            Sfx.Play("buy", null, 0.8f);
            var spot = Spot(c.view);
            Bits.Coins(Spot(purse) + new Vector2(0, 14), spot + new Vector2(0, 40), Mathf.Clamp(Mathf.RoundToInt(2 + Mathf.Sqrt(price)), 4, 16));
            bool hired = level == 1;
            Fill(c);
            foreach (var o in cards)
                if (o != c)
                    Fill(o);
            sum.text = Sum();
            Pop(sum.parent, 0.07f);
            c.root.Q("window").MarkDirtyRepaint();
            Sfx.Play(Steps[Mathf.Clamp(level - 1, 0, 5)], null, 0.8f, 1, 0);
            var pips = c.face.Q("pips");
            Pop(pips, 0.22f, 0.08f);
            Go(0, 0.5f, t => c.root.style.translate = new Translate(0, -Mathf.Sin(t * Mathf.PI) * 12 * (1 - t)), Lin);
            Cheer(i, hired, level);
            c.who.Joy(level);
            if (hired)
            {
                Bits.Hearts(spot - new Vector2(0, 40), 9, Craft.Coral);
                var s = Stamp("HIRED!", Craft.Tomato, 31, 174, 58, -9, Craft.White);
                s.At(Tall ? (c.size.x - 174) / 2 : 31, Tall ? 206 : 132);
                c.root.Add(s);
                Slam(s, -9, 0.1f, () =>
                {
                    Sfx.Play("land", null, 0.9f, 0.8f);
                    Bits.Crumbs(Spot(s), 8, Craft.Tomato);
                });
                Go(1.6f, 0.3f, t => s.style.opacity = 1 - t, Lin, () => s.RemoveFromHierarchy());
                Bus.Did(Hired, NameOf(i));
            }
            else
            {
                Bits.Crumbs(spot + new Vector2(0, 46), 12, Craft.WoodLight);
                if (c.who.NewHat)
                {
                    After(0.42f, () =>
                    {
                        Sfx.Play("unlock", null, 0.6f);
                        Bits.Confetti(Spot(c.view) - new Vector2(0, 60), 46, 560);
                    });
                }
                if (level >= Most && c.face.Q("top") is { } top)
                    Slam(top, -4, 0.25f, () => Sfx.Play("land", null, 0.9f, 0.75f));
            }
            Trained(i, level);
            Game.I.Store();
        }

        protected override void Frame(float dt)
        {
            purse.Tick(dt);
            foreach (var c in cards)
                c.who.Tick(dt);
        }

        public override void Close()
        {
            base.Close();
            cards.Clear();
        }

        public void Press(int i)
        {
            if (i < cards.Count)
                Act(cards[i]);
        }
    }

    /// <summary>Somebody on a card: the model and how it feels.</summary>
    public abstract class Helper
    {
        public ModelView View { get; protected set; }
        public bool NewHat { get; protected set; }
        protected float joy,
            no,
            chew;
        protected Transform known;

        public virtual void Joy(int level)
        {
            joy = 1;
            chew = 1;
        }

        public virtual void No() => no = 1;

        public virtual void Tick(float dt)
        {
            joy = Mathf.MoveTowards(joy, 0, dt * 0.7f);
            no = Mathf.MoveTowards(no, 0, dt * 2f);
            chew = Mathf.MoveTowards(chew, 0, dt * 0.6f);
        }
    }

    /// <summary>Six cats, each with a name, a line and a hat to look forward to.</summary>
    public sealed class CatteryPage : HirePage
    {
        protected override int[] Levels => S.cats;
        protected override int Most => Content.CatMaxLevel;

        protected override string NameOf(int i) => Content.CatNames[i];

        protected override string LineOf(int i) => Content.CatLines[i];

        protected override float PriceOf(int i) => Content.CatPrice[i];

        protected override float TreatPrice(int level) => Content.CatUpgrade(level);

        protected override string Treats => "Fish treats";
        protected override string TopRank => "MANAGEMENT";
        protected override Deed Hired => Deed.BuyCat;

        static int Rate(int level) => Mathf.RoundToInt(Content.CatRate(level) * 60 * E.CatSpeed);

        protected override string Work(int level) => "Digs " + Rate(level) + " a minute";

        protected override string Next(int level) =>
            "Next: +"
            + (Rate(level + 1) - Rate(level))
            + (
                level is 2 ? ", and a hat"
                : level is 3 or 4 or 5 ? ", and a better hat"
                : ""
            );

        protected override string Sum()
        {
            int n = 0,
                all = 0;
            foreach (var l in S.cats)
                if (l > 0)
                {
                    n++;
                    all += Rate(l);
                }
            return n == 0 ? "Nobody works here yet" : (n == 1 ? "1 cat digs " : n + " cats dig ") + all + " balls a minute";
        }

        static readonly Color[] accents = { Craft.Coral, Craft.Sky, Craft.Teal, Craft.Mustard, Craft.Pink, Craft.Mint };

        protected override Color Accent(int i) => accents[i];

        protected override Rect Place(int i) => new(30 + i % 3 * 466, 124 + i / 3 * 342, 448, 326);

        protected override void Pip(Painter2D p, Vector2 at, float r, bool on)
        {
            if (on)
            {
                Craft.Paw(p, at + new Vector2(0, 1), r * 1.12f, Craft.Ink);
                Craft.Paw(p, at, r * 0.88f, Craft.Tomato);
            }
            else
                Craft.Paw(p, at, r * 0.9f, Craft.Fade(Craft.Ink, 0.16f));
        }

        protected override Helper Make(int i, int level) => new Cat(i, level);

        protected override void Trained(int i, int level)
        {
            if (level > 1)
                Bus.Did(Deed.CatLevel, NameOf(i), level);
        }

        protected override void Cheer(int i, bool hired, int level)
        {
            Sfx.Play("cat_meow", null, hired ? 0.9f : 0.55f, 1.12f - i * 0.05f);
            if (!hired)
            {
                Sfx.Play("eat", null, 0.45f, 1.3f);
                After(0.5f, () => Sfx.Play("cat_purr", null, 0.6f));
            }
        }

        protected override void Backdrop(Painter2D p, Rect r)
        {
            Craft.Sign(p, new Rect(6, 64, 1428, 752), Craft.Grape, 34, 7, null, 12);
            var b = new Rect(16, 74, 1408, 732);
            Craft.Round(p, b, 26);
            p.PushClip();
            for (int i = 0; i < 24; i++)
                if (i % 2 == 0)
                    Craft.Box(p, new Rect(b.x + i * 59, b.y, 59, b.height), 0, Craft.Fade(Craft.Pink, 0.10f));
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 13; x++)
            {
                var c = new Vector2(60 + x * 118 + (y % 2) * 59, 110 + y * 98);
                if ((x + y) % 3 == 0)
                {
                    Craft.Oval(p, c, 15, 8, Craft.Fade(Craft.Cream, 0.10f), -18);
                    Craft.Poly(p, stackalloc Vector2[] { c + new Vector2(12, -4), c + new Vector2(26, -14), c + new Vector2(24, 4) });
                    Craft.Fill(p, Craft.Fade(Craft.Cream, 0.10f));
                }
                else
                    Craft.Paw(p, c, 11, Craft.Fade(Craft.Cream, 0.08f));
            }
            p.PopClip();
        }

        protected override VisualElement Title()
        {
            var t = new VisualElement { pickingMode = PickingMode.Ignore }.At(440, -10, 560, 120);
            new Drawn(
                (p, r) =>
                {
                    for (int s = 0; s < 2; s++)
                        Craft.Rope(p, new(110 + s * 340, -12), new(110 + s * 340, 30), 0, 7);
                    foreach (var m in new[] { 1, -1 })
                    {
                        float o = m > 0 ? 34 : 526;
                        Craft.Poly(p, stackalloc Vector2[] { new(o, 52), new(o + m * 6, -12), new(o + m * 72, 24) });
                        Craft.Fill(p, Craft.Teal);
                        Craft.Line(p, Craft.Ink, 7);
                        Craft.Poly(p, stackalloc Vector2[] { new(o + m * 12, 36), new(o + m * 14, 6), new(o + m * 46, 26) });
                        Craft.Fill(p, Craft.Pink);
                    }
                    Craft.Sign(p, new Rect(6, 22, 548, 88), Craft.Teal, 44, 6, Craft.Fade(Craft.Cream, 0.8f), 9);
                    Craft.Paw(p, new(58, 64), 19, Craft.Mustard);
                    Craft.Paw(p, new(502, 64), 19, Craft.Mustard);
                }
            ).At(0, 0, 560, 120).In(t);
            Craft.Say("THE CATTERY", 'b', 43, Craft.Cream, TextAnchor.MiddleCenter).At(80, 22, 400, 62).In(t);
            Craft.Say("idle paws, gainfully employed", 'p', 19, Craft.Mustard, TextAnchor.MiddleCenter).At(80, 70, 400, 34).In(t);
            return t;
        }

        /// <summary>The cat as it walks on the ball, in the same coat.</summary>
        sealed class Cat : Helper
        {
            readonly int i;
            Transform head,
                tail1,
                tail2,
                tail3,
                earL,
                earR,
                open,
                shut;
            Quaternion headAt,
                t1,
                t2,
                t3,
                eL,
                eR;
            Vector3 bodyAt;
            float blink = 2;

            public Cat(int i, int level)
            {
                this.i = i;
                worn = level;
                View = new ModelView("cat")
                {
                    Yaw = 24 - i % 2 * 48,
                    Spin = 0,
                    Pose = Move,
                    Rim = 3,
                    Zoom = fat[i],
                    Maker = on =>
                    {
                        var rig = new CatRig(i, on);
                        rig.Wear(worn, false);
                        return rig.root.gameObject;
                    },
                };
            }

            int worn;
            static readonly float[] fat = { 0.94f, 0.90f, 0.97f, 0.92f, 0.91f, 1 };

            public override void Joy(int level)
            {
                base.Joy(level);
                NewHat = level is >= 3 and <= 6;
                worn = level;
                if (NewHat)
                    View.Refresh();
            }

            void Move(Transform b, float age)
            {
                if (known != b)
                {
                    known = b;
                    bodyAt = b.localPosition;
                    Transform P(string n, out Quaternion q)
                    {
                        var p = Lib.Part(b, n);
                        q = p ? p.localRotation : Quaternion.identity;
                        return p;
                    }
                    head = P("head", out headAt);
                    tail1 = P("tail_1", out t1);
                    tail2 = P("tail_2", out t2);
                    tail3 = P("tail_3", out t3);
                    earL = P("ear_l", out eL);
                    earR = P("ear_r", out eR);
                    open = P("eyes", out _);
                    shut = P("eyes_shut", out _);
                }
                var c = age + i * 3.7f;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float jump = Mathf.Abs(Mathf.Sin(joy * Mathf.PI * 2.5f)) * Mathf.Clamp01(joy * 1.4f);
                b.localPosition = bodyAt + Vector3.up * (jump * 0.11f);
                b.localScale = new Vector3(1, 1 + Mathf.Sin(c * 2.4f) * 0.012f - (1 - jump) * joy * 0.06f, 1);
                b.localRotation = Quaternion.Euler(0, Mathf.Sin(no * 26) * 7 * no, 0);
                if (head)
                    head.localRotation =
                        headAt
                        * Quaternion.Euler(
                            Mathf.Sin(c * 0.7f) * 4 + (chew > 0.25f && joy < 0.75f ? Mathf.Sin(c * 18) * 5 : 0),
                            Mathf.Sin(c * 0.43f) * 14 + Mathf.Sin(no * 30) * 22 * no,
                            Mathf.Sin(c * 0.61f) * 6
                        );
                if (tail1)
                    tail1.localRotation = t1 * Quaternion.Euler(0, 0, Mathf.Sin(c * 1.5f) * 12 + joy * Mathf.Sin(c * 9) * 14);
                if (tail2)
                    tail2.localRotation = t2 * Quaternion.Euler(0, 0, Mathf.Sin(c * 1.5f - 0.6f) * 14);
                if (tail3)
                    tail3.localRotation = t3 * Quaternion.Euler(0, 0, Mathf.Sin(c * 1.5f - 1.2f) * 16);
                float tw = Mathf.Max(0, Mathf.Sin(c * 1.9f) - 0.93f) * 200;
                if (earL)
                    earL.localRotation = eL * Quaternion.Euler(i % 2 == 0 ? -tw : 0, 0, 0);
                if (earR)
                    earR.localRotation = eR * Quaternion.Euler(i % 2 == 1 ? -tw : 0, 0, 0);
                if ((blink -= dt) < -0.13f)
                    blink = 1.5f + 3 * Craft.Rnd(i, (int)(age * 10));
                bool closed = blink < 0 || joy is > 0.1f and < 0.55f;
                if (open && shut && open.gameObject.activeSelf == closed)
                {
                    open.gameObject.SetActive(!closed);
                    shut.gameObject.SetActive(closed);
                }
            }
        }
    }
}
