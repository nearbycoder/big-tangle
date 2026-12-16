using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>The scrapbook: what is to do, and everything that was ever found, won, sold and eaten. Time stands still while it is open. Open it with "chores", "museum", "cards", "ribbons", "yarn" or "food" to start at a tab.</summary>
    public sealed class BookPage : Board
    {
        static readonly string[] keys =  { "chores", "museum", "cards", "ribbons", "yarn", "food" },
            names =  { "CHORES", "MUSEUM", "POSTCARDS", "RIBBONS", "YARN", "BREAKFAST" };
        static readonly Color[] colours = { Craft.Tomato, Craft.Teal, Craft.Mustard, Craft.Blue, Craft.Coral, Craft.Grape };
        const float PW = 648,
            PH = 700,
            Top = 84;
        static int last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => last = 0;

        int tab,
            serial,
            window;
        readonly int[] pick = new int[6];
        readonly Btn[] tabs = new Btn[6];
        readonly List<Btn> cells = new();
        VisualElement pages,
            left,
            right,
            detail;
        Action settle;
        CardView card;
        Talk talk;
        readonly MusicBox music = new();
        Label hint;
        Btn over;
        public override bool Freezes => true;
        public int Tab => tab;
        public int Sheets => pages.childCount;

        public BookPage()
            : base(1440, 820) { }

        protected override VisualElement First => tabs[tab];

        protected override void Build(object arg)
        {
            settle = null;
            card = null;
            talk = null;
            tab = Mathf.Max(0, arg is string k && Array.IndexOf(keys, k) is >= 0 and var i ? i : last);
            window = -1;
            for (int n = 1; n < 6; n++)
                pick[n] = Start(n);
            new Drawn(Cover).At(0, 0, W, H).In(Stage);
            for (int n = 0; n < 6; n++)
            {
                int m = n;
                var b = tabs[n] = new Btn(() => Turn(m), (p, r, me) => TabFace(p, r, me, m))
                {
                    name = keys[n],
                    Tick = null,
                    RingRound = 18,
                    RingGap = 4,
                }.At(78 + n * 211, 14, 202, 90);
                Craft.Say(names[n], 'b', 19, n is 2 ? Craft.Ink : Craft.Cream, TextAnchor.MiddleLeft).At(50, 2, 146, 58).Fit(13).In(b);
                Stage.Add(b);
            }
            Stage.Add(Cross(1366, 8));
            pages = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(0, Top, W, PH)
                .In(Stage);
            new Drawn(Binding).At(W / 2 - 40, Top - 6, 80, PH + 12).In(Stage);
            hint = Craft.Say("", '7', 16, Craft.Fade(Craft.Cream, 0.95f), TextAnchor.MiddleCenter).At(W / 2 - 400, 791, 800, 24).In(Stage);
            hint.text = Controls.Device switch
            {
                Device.Pad => Controls.Name("back") + " and " + Controls.Name("cycle") + " turn the page",
                Device.Touch => "",
                _ => Controls.Name("cycle") + " and " + Controls.Name("use") + " turn the page. " + Controls.Name("book") + " shuts the book",
            };
            (left, right) = (Sheet(true), Sheet(false));
            pages.Add(left);
            pages.Add(right);
            Fill();
            last = tab;
        }

        public override void Close()
        {
            base.Close();
            music.Stop();
            settle = null;
            cells.Clear();
        }

        protected override void Frame(float dt)
        {
            card?.Tick(dt);
            talk?.Tick(dt);
            music.Tick(dt);
            for (int i = 0; i < 6; i++)
                tabs[i][0].style.top =
                    (
                        tab == i ? 0
                        : tabs[i].Hot || tabs[i].Focused && Nav ? 8
                        : 14
                    ) - 1;
            if (!Leaving && Flip() is var d && d != 0)
            {
                Turn((tab + d + 6) % 6, d);
                if (Nav)
                    tabs[tab].Focus();
            }
        }

        /// <summary>Where a tab starts: at the newest thing.</summary>
        int Start(int n)
        {
            switch (n)
            {
                case 1:
                    return S.museum.Count > 0 ? Mathf.Max(0, Array.FindIndex(Content.Curios, c => c.id == S.museum[^1])) : 0;
                case 2:
                    return S.cards.Count > 0 ? Mathf.Max(0, Array.FindIndex(Content.Postcards, c => c.id == S.cards[^1])) : 0;
                case 4:
                    for (int m = 8; m > 0; m--)
                        if (Known(m))
                            return m;
                    return 0;
                case 5:
                    return S.perks.Count > 0 ? Mathf.Max(0, Array.FindIndex(Content.Perks, c => c.id == S.perks[^1].id)) : 0;
                default:
                    return 0;
            }
        }

        static bool Known(int m) => m == (int)Mat.Twine || S.soldMat[m] > 0 || S.knownMats.Contains(((Mat)m).ToString());

        // ---- turning pages ---------------------------------------------------------------------------------------------------------------------------------
        /// <summary>Goes to a tab. dir: the way the page falls, 0 finds out by itself.</summary>
        public void Turn(int to, int dir = 0)
        {
            if (to == tab || Leaving || to < 0 || to > 5)
                return;
            settle?.Invoke();
            if (dir == 0)
                dir = to > tab ? 1 : -1;
            tab = last = to;
            foreach (var b in tabs)
                b.MarkDirtyRepaint();
            Pop(tabs[to], 0.05f);
            Sfx.Play("page", null, 0.7f, dir > 0 ? 1 : 0.92f);
            music.Stop();
            card = null;
            talk = null;
            window = -1;
            VisualElement wasL = left,
                wasR = right,
                newL = Sheet(true),
                newR = Sheet(false);
            left = newL;
            right = newR;
            var (under, leaf, over_, below) = dir > 0 ? (newR, wasR, newL, wasL) : (newL, wasL, newR, wasR);
            pages.Insert(0, under);
            pages.Add(over_);
            leaf.BringToFront();
            over_.BringToFront();
            over_.style.scale = new Scale(new Vector2(0.001f, 1));
            over_.style.visibility = Visibility.Hidden;
            foreach (var old in new[] { wasL, wasR })
            {
                old.SetEnabled(false);
                old.style.opacity = 1;
            }
            Fill();
            int me = ++serial;
            void End()
            {
                if (me != serial)
                    return;
                serial++;
                settle = null;
                wasL.RemoveFromHierarchy();
                wasR.RemoveFromHierarchy();
                over_.style.scale = new Scale(Vector2.one);
                over_.style.visibility = Visibility.Visible;
                Shade(over_, 0);
                Shade(under, 0);
            }
            settle = End;
            Go(
                0,
                0.15f,
                t =>
                {
                    if (me != serial)
                        return;
                    leaf.style.scale = new Scale(new Vector2(Mathf.Max(0.001f, Mathf.Cos(t * Mathf.PI / 2)), 1 + 0.03f * t));
                    Shade(leaf, t * 0.35f);
                    Shade(under, (1 - t) * 0.22f);
                },
                InQuad,
                () =>
                {
                    if (me != serial)
                        return;
                    leaf.style.visibility = Visibility.Hidden;
                    over_.style.visibility = Visibility.Visible;
                }
            );
            Go(
                0.15f,
                0.24f,
                t =>
                {
                    if (me != serial)
                        return;
                    over_.style.scale = new Scale(new Vector2(Mathf.Max(0.001f, t), 1 + 0.03f * (1 - t)));
                    Shade(over_, Mathf.Clamp01(1 - t) * 0.3f);
                },
                OutBackSoft,
                End
            );
        }

        static float OutBackSoft(float t)
        {
            const float c = 0.5f;
            var k = t - 1;
            return 1 + (c + 1) * k * k * k + c * k * k;
        }

        static void Shade(VisualElement page, float a)
        {
            var s = page.Q("shade");
            if (s != null)
                s.style.opacity = a;
        }

        static VisualElement Sheet(bool isLeft)
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore }.At(isLeft ? W2 - PW : W2, 0, PW, PH);
            v.style.transformOrigin = new TransformOrigin(Length.Percent(isLeft ? 100 : 0), Length.Percent(50));
            new Drawn(
                (p, r) =>
                {
                    Craft.Sheet(p, r, Craft.Mix(Craft.Paper, Craft.Cream, 0.55f), isLeft ? 411 : 412, 4, 0, 1.6f);
                    for (int i = 0; i < 9; i++)
                        Craft.Box(p, new Rect(isLeft ? r.xMax - 14 - i * 8 : r.x, 0, 14 + i * 8, r.height), 0, Craft.Fade(Craft.WoodDark, 0.032f));
                    for (int i = 0; i < 26; i++)
                        Craft.Dot(
                            p,
                            new(r.width * Craft.Rnd(isLeft ? 51 : 52, i), r.height * Craft.Rnd(isLeft ? 53 : 54, i)),
                            1 + 2 * Craft.Rnd(55, i),
                            Craft.Fade(Craft.Wood, 0.13f)
                        );
                    if (!isLeft)
                    {
                        p.BeginPath();
                        p.Arc(new(r.width - 92, r.height - 78), 44, 12, 330);
                        Craft.Line(p, Craft.Fade(Craft.Wood, 0.10f), 7);
                    }
                }
            ).At(0, 0, PW, PH).In(v);
            var body = new VisualElement { name = "body", pickingMode = PickingMode.Ignore }
                .At(0, 0, PW, PH)
                .In(v);
            var shade = new VisualElement { name = "shade", pickingMode = PickingMode.Ignore }
                .At(0, 0, PW, PH)
                .In(v);
            shade.style.backgroundColor = Craft.Ink;
            shade.style.opacity = 0;
            return v;
        }

        const float W2 = 720;

        void Cover(Painter2D p, Rect r)
        {
            var c = new Rect(40, 64, W - 80, 766);
            Craft.Sign(p, c, Craft.Dark(Craft.Tomato, 0.30f), 26, 6, null, 12);
            Craft.Round(p, Craft.Inset(c, 9), 19);
            p.lineCap = LineCap.Butt;
            p.strokeColor = Craft.Fade(Craft.Mustard, 0.8f);
            p.lineWidth = 3;
            p.Stroke();
            Craft.Box(p, new Rect(W2 - 34, 67, 68, 760), 0, Craft.Dark(Craft.Tomato, 0.52f));
            for (int i = 3; i > 0; i--)
            {
                Craft.Box(p, new Rect(W2 - PW - i * 4, Top + 5 + i * 2, PW * 2 + i * 8, PH + 2), 5, Craft.Dark(Craft.Paper, 0.16f + i * 0.08f));
            }
        }

        void Binding(Painter2D p, Rect r)
        {
            float m = r.center.x;
            Craft.Stroke(p, new(m, 6), new(m, r.height - 6), Craft.Fade(Craft.Ink, 0.28f), 4);
            foreach (var y in new[] { 110f, r.height / 2, r.height - 110 })
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Craft.Dot(p, new(m + s * 24, y), 8, Craft.Brass, Craft.Ink, 3);
                    Craft.Dot(p, new(m + s * 24, y), 3.5f, Craft.Ink);
                }
                Craft.Rope(p, new(m - 24, y), new(m + 24, y), 3, 8, Craft.Twine);
            }
        }

        void TabFace(Painter2D p, Rect r, Btn me, int n)
        {
            bool on = tab == n;
            float y =
                on ? 0
                : me.Hot || me.Focused && Nav ? 8
                : 14;
            var c = on ? Craft.Light(colours[n], 0.06f) : Craft.Dark(colours[n], me.Hot ? 0.06f : 0.18f);
            Craft.Box(p, new Rect(-3, y - 3, r.width + 6, r.height + 20), 17, Craft.Ink);
            Craft.Box(p, new Rect(0, y, r.width, r.height + 10), 14, c);
            Craft.Box(p, new Rect(10, y + 6, r.width - 20, 5), 2.5f, Craft.Fade(Color.white, 0.22f));
            var o = new Vector2(28, y + 31);
            var ink = n == 2 ? Craft.Ink : Craft.Cream;
            switch (n)
            {
                case 0:
                    Craft.Round(p, new Rect(o.x - 11, o.y - 11, 22, 22), 5);
                    Craft.Line(p, ink, 3.5f);
                    Craft.Poly(p, stackalloc Vector2[] { o + new Vector2(-5, 0), o + new Vector2(-1, 6), o + new Vector2(10, -11) }, false);
                    Craft.Line(p, Craft.Mustard, 4.5f);
                    break;
                case 1:
                    Craft.Poly(p, stackalloc Vector2[] { o + new Vector2(-13, -3), o + new Vector2(0, -12), o + new Vector2(13, -3) });
                    Craft.Fill(p, ink);
                    for (int i = -1; i <= 1; i++)
                        Craft.Stroke(p, o + new Vector2(i * 8, 0), o + new Vector2(i * 8, 8), ink, 4);
                    Craft.Stroke(p, o + new Vector2(-11, 11), o + new Vector2(11, 11), ink, 3.5f);
                    break;
                case 2:
                    Craft.Round(p, new Rect(o.x - 13, o.y - 9, 26, 19), 3);
                    Craft.Line(p, ink, 3.5f);
                    Craft.Box(p, new Rect(o.x + 2, o.y - 5, 7, 7), 1, Craft.Tomato);
                    Craft.Stroke(p, o + new Vector2(-8, -1), o + new Vector2(-2, -1), ink, 2.5f);
                    Craft.Stroke(p, o + new Vector2(-8, 4), o + new Vector2(-1, 4), ink, 2.5f);
                    break;
                case 3:
                    Craft.Rosette(p, o + new Vector2(0, -4), 11, Craft.Sky, Craft.White, Craft.Mustard);
                    break;
                case 4:
                    Craft.Yarn(p, o, 12, Craft.Twine, 2.5f);
                    break;
                default:
                    Craft.Oval(p, o, 14, 11, Craft.White);
                    Craft.Dot(p, o + new Vector2(2, -1), 5.5f, Craft.Mustard);
                    break;
            }
        }

        // ---- filling them --------------------------------------------------------------------------------------------------------------------------------------
        void Fill()
        {
            cells.Clear();
            detail = null;
            var l = left.Q("body");
            var r = right.Q("body");
            l.Clear();
            r.Clear();
            switch (tab)
            {
                case 0:
                    Chores(l, r);
                    break;
                case 1:
                    Museum(l, r);
                    break;
                case 2:
                    Cards(l, r);
                    break;
                case 3:
                    Ribbons(l, r);
                    break;
                case 4:
                    Yarns(l, r);
                    break;
                default:
                    Food(l, r);
                    break;
            }
        }

        static void Head(VisualElement page, string title, string side, Color c)
        {
            Craft.Say(title, 'b', 32, c).At(40, 22, 400, 46).Fit(20).In(page);
            Craft.Say(side, 'p', 24, Craft.Plum, TextAnchor.MiddleRight).At(PW - 290, 20, 250, 50, -1.5f).Fit(15).In(page);
            int seed = title.Length;
            new Drawn((p, r) => Craft.Crayon(p, new(4, 6), new(r.width - 4, 8), c, seed, 5)).At(38, 68, PW - 76, 14).In(page);
        }

        /// <summary>One thing in a collection. Pressing it shows it big on the other page.</summary>
        Btn Cell(VisualElement page, int i, Rect at, Action<Painter2D, Rect, bool> face)
        {
            var b = new Btn(
                () => Pick(i),
                (p, r, me) =>
                {
                    bool on = pick[tab] == i,
                        hot = me.Hot || me.Focused && Nav;
                    if (face != null)
                        face(p, r, on);
                    else
                    {
                        Craft.Box(p, Craft.Move(r, 0, 3), 12, Craft.Fade(Craft.Ink, 0.18f));
                        Craft.Box(
                            p,
                            r,
                            12,
                            on ? Craft.White
                                : hot ? Craft.Light(Craft.Cream, 0.5f)
                                : Craft.Mix(Craft.Cream, Craft.Paper, 0.35f)
                        );
                    }
                    if (on)
                    {
                        Craft.Round(p, Craft.Inset(r, 1), 12);
                        Craft.Line(p, colours[tab], 5);
                    }
                }
            )
            {
                name = "cell_" + i,
                Tick = null,
                RingRound = 14,
                RingGap = 4,
            }.At(at.x, at.y, at.width, at.height);
            b.Focus_ = () =>
            {
                if (Nav)
                    Pick(i, true);
            };
            page.Add(b);
            cells.Add(b);
            return b;
        }

        public void Pick(int i, bool quiet = false)
        {
            if (Leaving || tab is 0 or 3 || i < 0 || i >= cells.Count)
                return;
            if (pick[tab] == i && detail is { childCount: > 0 })
            {
                if (!quiet)
                {
                    if (tab == 2)
                        Flip_();
                    else
                    {
                        Pop(cells[i], 0.1f);
                        Sfx.Play("ui_tick", null, 0.5f);
                    }
                }
                return;
            }
            int was = pick[tab];
            pick[tab] = i;
            if (was < cells.Count)
                Again(cells[was]);
            Again(cells[i]);
            Pop(cells[i], 0.1f);
            Sfx.Play("plink_0" + (1 + i * 4 % 9), null, 0.35f);
            Detail();
        }

        static void Again(VisualElement cell)
        {
            cell.MarkDirtyRepaint();
            cell.Q("ring")?.MarkDirtyRepaint();
        }

        void Detail()
        {
            detail.Clear();
            card = null;
            music.Stop();
            switch (tab)
            {
                case 1:
                    Lost(detail, pick[1]);
                    break;
                case 2:
                    Post(detail, pick[2]);
                    break;
                case 4:
                    Wound(detail, pick[4]);
                    break;
                case 5:
                    Eaten(detail, pick[5]);
                    break;
            }
            var d = detail;
            d.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(40));
            Go(
                0,
                0.28f,
                t =>
                {
                    d.style.scale = new Scale(Vector2.one * Mathf.LerpUnclamped(0.94f, 1, t));
                    d.style.opacity = Mathf.Clamp01(t * 1.6f);
                },
                OutBack
            );
        }

        VisualElement Big(VisualElement page)
        {
            detail = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(0, 0, PW, PH)
                .In(page);
            switch (tab)
            {
                case 1:
                    Lost(detail, pick[1]);
                    break;
                case 2:
                    Post(detail, pick[2]);
                    break;
                case 4:
                    Wound(detail, pick[4]);
                    break;
                case 5:
                    Eaten(detail, pick[5]);
                    break;
            }
            return detail;
        }

        /// <summary>A photo with white edges, held by tape, with a model in it.</summary>
        ModelView Photo(VisualElement page, Rect at, string model, bool known, Color back, float turn)
        {
            var f = new Drawn(
                (p, r) =>
                {
                    Craft.Sheet(p, r, Craft.White, 61, 7, 0, 1.4f);
                    var q = new Rect(16, 16, r.width - 32, r.height - 32);
                    Craft.Box(p, q, 4, known ? back : Craft.Mix(back, Craft.Steel, 0.6f));
                    Craft.Rays(p, q.center + new Vector2(0, 20), Mathf.Min(q.width, q.height) * 0.48f, 12, 7, Craft.Fade(Color.white, known ? 0.16f : 0.06f));
                    Craft.Oval(p, new(q.center.x, q.yMax - 40), q.width * 0.30f, 15, Craft.Fade(Craft.Ink, 0.18f));
                    Craft.Round(p, q, 4);
                    Craft.Line(p, Craft.Fade(Craft.Ink, 0.5f), 2.5f);
                    Craft.Tape(p, new(26, 8), -38);
                    Craft.Tape(p, new(r.width - 26, 8), 38);
                }
            ).At(at.x, at.y, at.width, at.height, turn).In(page);
            var v = new ModelView(model)
            {
                Dark = !known,
                Spin = 30,
                Yaw = -20,
                Rim = 4,
            }.At(34, 24, at.width - 68, at.height - 62);
            f.Add(v);
            if (!known)
                Craft.Say("?", 'b', 92, Craft.Fade(Craft.Cream, 0.9f), TextAnchor.MiddleCenter).At(0, 10, at.width, at.height - 30).In(f);
            return v;
        }

        static void Price(VisualElement page, string words, float x, float y, float w, Color c, float turn = -2)
        {
            var t = new Drawn((p, r) => Craft.Tag(p, r, c, 4)).At(x, y, w, 56, turn).In(page);
            Craft.Say(words, 'b', 24, c == Craft.Mustard ? Craft.Ink : Craft.Cream, TextAnchor.MiddleCenter).At(34, 0, w - 46, 56).Fit(14).In(t);
        }

        // ---- chores ------------------------------------------------------------------------------------------------------------------------------------------------
        const int Rows = 14;
        static readonly string[] comments =
        {
            "No hurry. It's only been a hundred and thirteen years.",
            "I'd do it myself, but then who'd sit here?",
            "I wrote that one down twice. It felt important.",
            "You're doing fine, hon. Don't look at the ball. It knows.",
            "My mother's list was longer. Hers had 'smile' on it.",
            "Take your time. The bank is.",
        };

        void Chores(VisualElement l, VisualElement r)
        {
            int done = S.chore,
                all = Content.Chores.Length;
            if (window < 0)
                window = done >= all ? 1 : done / Rows;
            Head(l, "DOT'S LIST", done >= all ? "all of it done!" : done + " of " + all + " done", Craft.Tomato);
            var list = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(40, 92, PW - 80, 560)
                .In(l);
            bool slow = Clock < 1.2f;
            for (int k = 0; k < Rows; k++)
            {
                int i = window * Rows + k;
                if (i >= all)
                    break;
                var c = Content.Chores[i];
                bool ok = i < done,
                    now = i == done;
                float drawn = ok ? 0 : 1;
                Label words = null;
                var row = new Drawn(
                    (p, q) =>
                    {
                        if (now)
                        {
                            Craft.Sheet(p, new Rect(-8, 1, q.width + 12, q.height - 2), Craft.Light(Craft.Mustard, 0.45f), 90, 3, 0, 1.5f);
                        }
                        var b = new Rect(6, 9, 21, 21);
                        Craft.Round(p, b, 4);
                        Craft.Line(p, Craft.Fade(Craft.Ink, ok || now ? 0.75f : 0.3f), 2.5f);
                        if (ok)
                        {
                            Craft.Crayon(p, new(8, 19), new(15, 28), Craft.Leaf, i, 5);
                            Craft.Crayon(p, new(15, 28), new(33, 5), Craft.Leaf, i + 4, 5);
                            float w = words.layout.width;
                            if (w > 0 && drawn > 0.02f)
                                Craft.Crayon(
                                    p,
                                    new(38, 21),
                                    new(38 + (w + 10) * drawn, 20 + 3 * (Craft.Rnd(5, i) - 0.5f)),
                                    i % 3 == 0 ? Craft.Tomato
                                        : i % 3 == 1 ? Craft.Blue
                                        : Craft.Grape,
                                    i,
                                    5
                                );
                        }
                        if (!ok && !now)
                        {
                            float w = 130 + 190 * Craft.Rnd(8, i);
                            p.BeginPath();
                            for (int x = 0; x * 6 < w; x++)
                            {
                                var v = new Vector2(92 + x * 6, 20 + Mathf.Sin(x * 1.9f + i) * 4 * (0.5f + Craft.Rnd(9, x + i * 40)));
                                if (x == 0)
                                    p.MoveTo(v);
                                else
                                    p.LineTo(v);
                            }
                            Craft.Line(p, Craft.Fade(Craft.Ink, 0.16f), 2.5f);
                        }
                    }
                ).At(0, k * 40, PW - 80, 40).In(list);
                words = Craft.Say(
                    ok || now && S.choreOpen ? c.title : "???",
                    ok || now
                        ? now
                            ? '9'
                            : '7'
                        : 'b',
                    ok || now ? 21 : 17,
                    Craft.Fade(
                        Craft.Ink,
                        now ? 1
                            : ok ? 0.62f
                            : 0.34f
                    )
                );
                words.style.position = Position.Absolute;
                words.style.left = 42;
                words.style.top = 0;
                words.style.height = 40;
                words.style.maxWidth = 520;
                row.Add(words);
                words.RegisterCallback<GeometryChangedEvent>(_ => row.MarkDirtyRepaint());
                if (ok)
                    Go(
                        (slow ? 0.45f : 0.35f) + k * 0.035f,
                        0.2f,
                        t =>
                        {
                            drawn = t;
                            row.MarkDirtyRepaint();
                        },
                        Lin
                    );
                if (now && i < all)
                    Go(0.6f, 100000, _ => row.style.translate = new Translate(Mathf.Sin(Clock * 3) * 2, 0), Lin);
            }
            for (int s = 0; s < 2; s++)
            {
                int m = s;
                var b = new Btn(
                    () =>
                    {
                        if (window == m)
                            return;
                        window = m;
                        settle?.Invoke();
                        Sfx.Play("page", null, 0.4f, 1.3f);
                        Fill();
                        (Root.Q("part_" + m) as Btn)?.Focus();
                    },
                    (p, q, me) =>
                    {
                        bool on = window == m;
                        Craft.Box(
                            p,
                            q,
                            9,
                            on ? Craft.Tomato
                                : me.Hot ? Craft.Fade(Craft.Tomato, 0.35f)
                                : Craft.Fade(Craft.Tomato, 0.18f)
                        );
                    }
                )
                {
                    name = "part_" + m,
                    Tick = null,
                    RingRound = 12,
                    RingGap = 4,
                }.At(PW / 2 - 132 + s * 136, 656, 128, 32);
                Craft
                    .Say(s == 0 ? "1 TO " + Rows : Rows + 1 + " TO " + all, 'b', 15, window == s ? Craft.Cream : Craft.Ink, TextAnchor.MiddleCenter)
                    .At(0, 0, 128, 32)
                    .In(b);
                l.Add(b);
            }
            // the one for now
            bool end = done >= all,
                open = S.choreOpen && !end;
            var note = new Drawn(
                (p, q) =>
                {
                    Craft.Sheet(p, q, Craft.Light(end ? Craft.Mint : Craft.Mustard, 0.40f), 33, 7, 0, 2);
                    for (int i = 0; i < 8; i++)
                        Craft.Stroke(p, new(26, 118 + i * 34), new(q.width - 26, 118 + i * 34), Craft.Fade(Craft.Blue, 0.10f), 2);
                    Craft.Tape(p, new(q.width / 2, 4), 2, 120, 30);
                }
            ).At(46, 44, PW - 92, 388, 0.8f).In(r);
            string head =
                end ? "THE LIST IS DONE"
                : open ? "RIGHT NOW"
                : "NEXT UP";
            Craft.Say(head, 'b', 19, Craft.Tomato, TextAnchor.MiddleCenter).At(28, 26, PW - 148, 30).In(note);
            talk = new Talk("dot_blip", 21, 0.62f).At(250, 462, 348, 128);
            r.Add(talk);
            var dot = new Figure("dot", 24);
            dot.View.At(22, 440, 214, 250).In(r);
            dot.Voice = talk;
            string line;
            if (!open)
            {
                Craft
                    .Say(end ? "Twenty-seven out of twenty-seven" : "Dot is finding her pen", 'b', 31, Craft.Ink, TextAnchor.MiddleCenter, true)
                    .At(34, 66, PW - 160, 110)
                    .Fit(22)
                    .In(note);
                Craft
                    .Say(
                        end ? "Nobody has ever finished it before. Nobody had ever started it, either." : "It's behind her ear. Give her a second.",
                        'i',
                        22,
                        Craft.Plum,
                        TextAnchor.UpperCenter,
                        true
                    )
                    .At(40, 190, PW - 172, 90)
                    .In(note);
                if (end)
                {
                    new Drawn((p, q) => Craft.Rosette(p, new(q.width / 2, 44), 38, Craft.Blue, Craft.White, Craft.Mustard))
                        .At(PW / 2 - 106, 268, 120, 120)
                        .In(note);
                }
                line = end ? "I had that list since '88. I don't know what to do with my hands." : "Hold your horses. I had it a minute ago.";
            }
            else
            {
                var c = Content.Chores[done];
                Craft.Say(c.title, 'b', 31, Craft.Ink, TextAnchor.MiddleCenter, true).At(30, 56, PW - 152, 84).Fit(20).In(note);
                Craft.Say(c.tip, 'i', 22, Craft.Plum, TextAnchor.UpperCenter, true).At(40, 146, PW - 172, 64).Fit(17).In(note);
                float part = Mathf.Clamp01(S.choreProgress / c.count),
                    grown = 0;
                var bar = new Drawn(
                    (p, q) =>
                    {
                        float a = 12,
                            b = q.width - 12,
                            x = Mathf.Lerp(a, b, grown);
                        Craft.Box(p, new Rect(a - 8, 17, b - a + 16, 20), 10, Craft.Fade(Craft.Ink, 0.16f));
                        if (x > a + 2)
                        {
                            Craft.Rope(p, new(a, 27), new(x, 27), 0, 13, Craft.Coral);
                        }
                        Craft.Yarn(p, new(x, 27), 17, Craft.Tomato, 3);
                    }
                ).At(46, 226, PW - 184, 54).In(note);
                Go(
                    0.4f,
                    0.7f,
                    t =>
                    {
                        grown = part * t;
                        bar.MarkDirtyRepaint();
                    },
                    Smooth
                );
                bool many = c.count > 1;
                bar.style.display = many ? DisplayStyle.Flex : DisplayStyle.None;
                string have = c.money
                    ? Ui.Money(S.choreProgress) + " of $" + c.count.ToString("0")
                    : Mathf.FloorToInt(S.choreProgress) + " of " + c.count.ToString("0");
                if (many)
                    Craft.Say(have, '9', 21, Craft.Ink, TextAnchor.MiddleCenter).At(40, 280, PW - 172, 28).In(note);
                string gives =
                    c.unlock != null ? "Opens " + c.unlockName
                    : c.pay > 0 ? "Pays " + Ui.Money(c.pay * E.Legacy)
                    : null;
                bool lacks = c.needs != null && !E.Has(c.needs) && E.Stock(c.needs) <= 0;
                string need = null;
                if (lacks)
                    foreach (var d in Content.Items)
                        if (d.id == c.needs)
                            need = d.name.Split(',')[0];
                if (need != null)
                    Craft.Say("You'll need: " + need, '9', 19, Craft.Tomato, TextAnchor.MiddleCenter).At(40, many ? 304 : 244, PW - 172, 26).Fit(14).In(note);
                if (gives != null)
                    Price(note, gives, PW / 2 - 46 - 200, many ? 326 : 290, 400, c.unlock != null ? Craft.Teal : Craft.Mustard, -1.2f);
                line = comments[(done * 5 + S.day) % comments.Length];
            }
            var speaker = talk;
            After(slow ? 0.8f : 0.5f, () =>
            {
                if (talk == speaker)
                    speaker.Say(line);
            });
        }

        // ---- the museum ---------------------------------------------------------------------------------------------------------------------------------------------
        static readonly string[] deep =
        {
            "Somewhere in the twine and the wool. Keep digging.",
            "Deeper than the wool. Where the hose is.",
            "Way down, in the steel. Bring something loud.",
        };

        void Museum(VisualElement l, VisualElement r)
        {
            Head(l, "LOST AND FOUND", S.museum.Count + " of " + Content.Curios.Length, Craft.Teal);
            for (int i = 0; i < Content.Curios.Length; i++)
            {
                var c = Content.Curios[i];
                bool has = S.museum.Contains(c.id);
                var b = Cell(l, i, new Rect(38 + i % 6 * 96, 98 + i / 6 * 146, 90, 134), null);
                new ModelView("curio_" + c.id)
                {
                    Dark = !has,
                    Spin = 0,
                    Yaw = -24,
                    Rim = 2,
                }
                    .At(5, 5, 80, 90)
                    .In(b);
                Craft
                    .Say(has ? c.name : "???", '7', 14, Craft.Fade(Craft.Ink, has ? 0.85f : 0.4f), TextAnchor.MiddleCenter, true)
                    .At(3, 96, 84, 34)
                    .Fit(10)
                    .In(b);
            }
            Big(r);
        }

        void Lost(VisualElement v, int i)
        {
            var c = Content.Curios[i];
            bool has = S.museum.Contains(c.id);
            Photo(v, new Rect(96, 36, 456, 392), "curio_" + c.id, has, Craft.Mix(Craft.Teal, Craft.Mint, 0.45f), -1.5f);
            Craft.Say(has ? c.name : "Still lost", 'b', 34, Craft.Ink, TextAnchor.MiddleCenter).At(50, 448, PW - 100, 52).Fit(22).In(v);
            Craft
                .Say(has ? c.line : deep[Mathf.Clamp(c.depth, 0, 2)], 'i', 25, Craft.Plum, TextAnchor.UpperCenter, true)
                .At(70, 504, PW - 140, 84)
                .Fit(18)
                .In(v);
            if (has)
                Price(v, "SELLS FOR " + Ui.Money(GiftShop.Worth(c)).Replace(".00", ""), PW / 2 - 150, 606, 300, Craft.Mustard);
            else
                Craft.Say("A Listening Can helps", '7', 20, Craft.Fade(Craft.Ink, 0.6f), TextAnchor.MiddleCenter).At(70, 606, PW - 140, 30).In(v);
        }

        // ---- postcards -------------------------------------------------------------------------------------------------------------------------------------------------
        void Cards(VisualElement l, VisualElement r)
        {
            Head(l, "POSTCARDS", S.cards.Count + " of " + Content.Postcards.Length, Craft.Dark(Craft.Brass, 0.15f));
            for (int i = 0; i < Content.Postcards.Length; i++)
            {
                var c = Content.Postcards[i];
                bool has = S.cards.Contains(c.id);
                int n = i;
                var b = Cell(l, i, new Rect(40 + i % 3 * 194, 100 + i / 3 * 146, 180, 124), (p, q, on) =>
                {
                    if (has)
                        return;
                    Craft.Box(p, q, 6, Craft.Fade(Craft.Wood, 0.10f));
                    p.BeginPath();
                    for (float x = 8; x < q.width - 8; x += 16)
                    {
                        p.MoveTo(new(x, 4));
                        p.LineTo(new(x + 8, 4));
                        p.MoveTo(new(x, q.height - 4));
                        p.LineTo(new(x + 8, q.height - 4));
                    }
                    for (float y = 8; y < q.height - 8; y += 16)
                    {
                        p.MoveTo(new(4, y));
                        p.LineTo(new(4, y + 8));
                        p.MoveTo(new(q.width - 4, y));
                        p.LineTo(new(q.width - 4, y + 8));
                    }
                    Craft.Line(p, Craft.Fade(Craft.Ink, 0.28f), 2.5f);
                });
                if (has)
                {
                    var small = new CardView(c.id).Sized(172);
                    small.At(4, 4);
                    small.style.rotate = new Rotate((Craft.Rnd(6, i) - 0.5f) * 4);
                    b.Insert(0, small);
                    var ring = new Drawn(
                        (p, q) =>
                        {
                            if (pick[2] == n)
                            {
                                Craft.Round(p, Craft.Inset(q, 1), 8);
                                Craft.Line(p, Craft.Tomato, 5);
                            }
                        }
                    )
                    {
                        name = "ring",
                    }.At(0, 0, 180, 124);
                    b.Add(ring);
                }
                else
                    Craft.Say("?", 'b', 40, Craft.Fade(Craft.Ink, 0.22f), TextAnchor.MiddleCenter).At(0, 0, 180, 124).In(b);
            }
            Big(r);
        }

        void Post(VisualElement v, int i)
        {
            var c = Content.Postcards[i];
            if (!S.cards.Contains(c.id))
            {
                new Drawn(
                    (p, r) =>
                    {
                        Craft.Round(p, Craft.Inset(r, 6), 10);
                        Craft.Box(p, Craft.Inset(r, 6), 10, Craft.Fade(Craft.Wood, 0.10f));
                        for (int s = 0; s < 4; s++)
                            Craft.Tape(p, new(s % 2 == 0 ? 20 : r.width - 20, s < 2 ? 16 : r.height - 16), s is 0 or 3 ? -42 : 42);
                    }
                ).At(50, 92, 548, 366).In(v);
                Craft.Say("?", 'b', 110, Craft.Fade(Craft.Ink, 0.20f), TextAnchor.MiddleCenter).At(50, 92, 548, 366).In(v);
                Craft.Say("This one is still out there", 'b', 25, Craft.Ink, TextAnchor.MiddleCenter).At(40, 486, PW - 80, 44).Fit(18).In(v);
                Craft
                    .Say(
                        i < 6 && i is not (1 or 2)
                            ? "Orla left them all over town. Look where nobody sweeps."
                            : "Some blew around town. Some got wound up in the ball.",
                        'i',
                        23,
                        Craft.Plum,
                        TextAnchor.UpperCenter,
                        true
                    )
                    .At(80, 536, PW - 160, 80)
                    .In(v);
                return;
            }
            card = new CardView(c.id);
            var box = card.Sized(576);
            box.pickingMode = PickingMode.Position;
            box.RegisterCallback<ClickEvent>(_ => Flip_());
            box.At(36, 76);
            box.style.rotate = new Rotate(-1.2f);
            v.Add(box);
            var mine = card;
            over = Btn.Sign("TURN IT OVER", Flip_, Craft.Teal, Craft.Cream, 22);
            over.Tick = null;
            over.name = "over";
            over.At(PW / 2 - 150, 506, 300, 66);
            v.Add(over);
            Craft.Say(c.date, 'p', 27, Craft.Plum, TextAnchor.MiddleCenter).At(60, 596, PW - 120, 46).In(v);
            mine.Turned = () =>
            {
                if (card == mine)
                    over.Words = mine.Back ? "THE PICTURE" : "TURN IT OVER";
            };
        }

        public void Flip_()
        {
            if (card == null)
                return;
            card.Turn();
            if (card.Back && !music.Playing)
                music.Start();
            else if (!card.Back)
                music.Stop();
        }

        // ---- ribbons ----------------------------------------------------------------------------------------------------------------------------------------------------
        void Ribbons(VisualElement l, VisualElement r)
        {
            int n = Content.Ribbons.Length,
                won = 0;
            foreach (var d in Content.Ribbons)
                if (S.ribbons.Contains(d.id))
                    won++;
            Head(l, "BLUE RIBBONS", won == n ? "every last one!" : won + " of " + n, Craft.Blue);
            for (int i = 0; i < n; i++)
            {
                var d = Content.Ribbons[i];
                bool has = S.ribbons.Contains(d.id),
                    hidden = d.secret && !has;
                int k = i % 12,
                    at = i;
                var page = i < 12 ? l : r;
                var c = new VisualElement { pickingMode = PickingMode.Ignore }
                    .At(36 + k % 3 * 194, (i < 12 ? 94 : 40) + k / 3 * (i < 12 ? 150 : 162), 188, 150)
                    .In(page);
                float shine = 0;
                var rose = new Drawn(
                    (p, q) =>
                    {
                        var m = new Vector2(q.width / 2, 34);
                        if (has)
                        {
                            Craft.Rosette(p, m, 29, Craft.Blue, Craft.White, Craft.Mustard, shine);
                            return;
                        }
                        var g = Craft.Mix(Craft.Paper, Craft.WoodLight, 0.28f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Craft.Poly(
                                p,
                                stackalloc Vector2[]
                                {
                                    m + new Vector2(s * 3, 12),
                                    m + new Vector2(s * 18, 13),
                                    m + new Vector2(s * 22, 50),
                                    m + new Vector2(s * 14, 43),
                                    m + new Vector2(s * 7, 48),
                                }
                            );
                            Craft.Fill(p, g);
                        }
                        Craft.StarPath(p, m, 31, 26, 16, 0);
                        Craft.Fill(p, g);
                        Craft.Dot(p, m, 18, Craft.Mix(g, Craft.Cream, 0.5f));
                    }
                ).At(44, 0, 100, 90).In(c);
                if (!has)
                    Craft.Say("?", 'b', 21, Craft.Fade(Craft.Ink, 0.30f), TextAnchor.MiddleCenter).At(44, 14, 100, 40).In(c);
                Craft
                    .Say(hidden ? "A secret" : d.name, '9', 18, Craft.Fade(Craft.Ink, has ? 1 : 0.74f), TextAnchor.MiddleCenter)
                    .At(2, 84, 184, 24)
                    .Fit(12)
                    .In(c);
                Craft
                    .Say(hidden ? "You'll know" : d.line, 'i', 15.5f, Craft.Fade(Craft.Plum, has ? 1 : 0.9f), TextAnchor.UpperCenter, true)
                    .At(8, 107, 172, 40)
                    .Fit(12)
                    .In(c);
                if (has)
                {
                    rose.style.transformOrigin = new TransformOrigin(50, 0);
                    Go(
                        0.25f + i % 12 * 0.035f,
                        0.4f,
                        t =>
                        {
                            rose.style.scale = new Scale(Vector2.one * Mathf.Max(0.01f, t));
                        },
                        OutBack
                    );
                    Go(0.7f, 100000, _ => rose.style.rotate = new Rotate(Mathf.Sin(Clock * 1.6f + at) * 3.5f), Lin);
                }
            }
        }

        // ---- yarn ----------------------------------------------------------------------------------------------------------------------------------------------------------
        static readonly string[] about =
        {
            "The outside of everything. Some of it is older than the highway.",
            "Somebody's cardigan, a thousand times over.",
            "One bulb goes out and it's the whole ball's problem.",
            "Still drips. Nobody knows from where.",
            "The opera house curtain, act two.",
            "Side A is humming. Side B is humming.",
            "Made for a bridge. Used on a ball.",
            "Tar, spite and a granny knot. The granny was Orla.",
            "It's warm. Nothing else in there is warm.",
            "Every one of them fell off something.",
        };

        void Yarns(VisualElement l, VisualElement r)
        {
            int known = 0;
            for (int i = 0; i < 10; i++)
                if (Known(i))
                    known++;
            Head(l, "WHAT IT'S MADE OF", known + " of 10", Craft.Mesa);
            for (int i = 0; i < 10; i++)
            {
                bool has = Known(i);
                var b = Cell(l, i, new Rect(40 + i % 2 * 290, 98 + i / 2 * 116, 278, 104), null);
                new ModelView("wound_" + i)
                {
                    Dark = !has,
                    Spin = 0,
                    Yaw = 20,
                    Rim = 2.5f,
                    Lean = i == 9 ? 34 : 0,
                }
                    .At(10, 8, 88, 86)
                    .In(b);
                Craft
                    .Say(has ? Content.Mats[i].name : "???", 'b', 18, Craft.Fade(Craft.Ink, has ? 1 : 0.4f), TextAnchor.LowerLeft, true)
                    .At(108, 8, 160, 46)
                    .Fit(13)
                    .In(b);
                Craft
                    .Say(has ? Ui.Money(E.Price((Mat)i)) + " each" : "not yet", '7', 17, Craft.Fade(Craft.Ink, has ? 0.75f : 0.35f), TextAnchor.UpperLeft)
                    .At(108, 56, 160, 30)
                    .In(b);
            }
            Big(r);
        }

        void Wound(VisualElement v, int i)
        {
            var d = Content.Mats[i];
            bool has = Known(i);
            Photo(
                v,
                new Rect(124, 36, 400, 322),
                "wound_" + i,
                has,
                i == 8 ? Craft.Mix(Craft.Grape, Craft.Pink, 0.4f) : Craft.Mix(d.color, Craft.Cream, 0.55f),
                1.4f
            ).Lean = i == 9 ? 34 : 0;
            Craft.Say(has ? d.name : "Something else", 'b', 34, Craft.Ink, TextAnchor.MiddleCenter).At(50, 374, PW - 100, 50).Fit(22).In(v);
            Craft
                .Say(has ? about[i] : "Nobody has dug that deep yet. Nobody who talks about it.", 'i', 24, Craft.Plum, TextAnchor.UpperCenter, true)
                .At(70, 426, PW - 140, 66)
                .Fit(17)
                .In(v);
            if (!has)
                return;
            string tool = null;
            foreach (var k in Content.Items)
                if (k.id == d.needs)
                    tool = k.name;
            tool = i switch
            {
                0 => "Any rake, or your hands",
                8 => "Bare hands. Slow",
                9 => "Break a button tin",
                _ => tool ?? "Any rake",
            };
            for (int n = 0; n < 3; n++)
            {
                float y = 506 + n * 52;
                string a = n == 0 ? "Sells for"
                    : n == 1 ? "Comes off with"
                    : "Sold so far",
                    b = n == 0 ? Ui.Money(E.Price(d.id)) + " each"
                    : n == 1 ? tool
                    : S.soldMat[i].ToString("#,0");
                new Drawn((p, r) => Craft.Stroke(p, new(0, r.height - 2), new(r.width, r.height - 1), Craft.Fade(Craft.Ink, 0.16f), 2))
                    .At(74, y, PW - 148, 48)
                    .In(v);
                Craft.Say(a, '7', 21, Craft.Fade(Craft.Ink, 0.7f)).At(78, y, 220, 46).In(v);
                Craft.Say(b, 'b', 21, n == 0 ? Craft.Tomato : Craft.Ink, TextAnchor.MiddleRight).At(250, y, PW - 328, 46).Fit(13).In(v);
            }
        }

        // ---- breakfast ----------------------------------------------------------------------------------------------------------------------------------------------------
        void Food(VisualElement l, VisualElement r)
        {
            int kinds = 0;
            foreach (var k in Content.Perks)
                if (E.Perk(k.id) > 0)
                    kinds++;
            Head(l, "BREAKFASTS", kinds + " of " + Content.Perks.Length, Craft.Grape);
            for (int i = 0; i < Content.Perks.Length; i++)
            {
                var k = Content.Perks[i];
                int n = E.Perk(k.id);
                var b = Cell(l, i, new Rect(38 + i % 5 * 116, 98 + i / 5 * 146, 108, 134), null);
                new ModelView("food_" + k.id)
                {
                    Dark = n == 0,
                    Spin = 0,
                    Yaw = -20,
                    Lean = k.id is "coffee" or "shake" or "senior" ? 10 : 24,
                    Rim = 2.5f,
                }
                    .At(5, 4, 98, 92)
                    .In(b);
                int had = n;
                new Drawn(
                    (p, q) =>
                    {
                        for (int m = 0; m < k.max; m++)
                        {
                            var c = new Vector2(q.width / 2 + (m - (k.max - 1) / 2f) * 22, 12);
                            if (m < had)
                                Craft.Dot(p, c, 7, Craft.Mustard, Craft.Ink, 2.5f);
                            else
                                Craft.Dot(p, c, 5, Craft.Fade(Craft.Ink, 0.16f));
                        }
                    }
                ).At(4, 102, 100, 24).In(b);
            }
            Big(r);
        }

        void Eaten(VisualElement v, int i)
        {
            var k = Content.Perks[i];
            int n = E.Perk(k.id);
            bool has = n > 0;
            var view = Photo(v, new Rect(112, 36, 424, 340), "food_" + k.id, has, Craft.Mix(Craft.Grape, Craft.Pink, 0.55f), -1.2f);
            view.Lean = k.id is "coffee" or "shake" or "senior" ? 10 : 24;
            Craft.Say(has ? k.name : "Never tried it", 'b', 31, Craft.Ink, TextAnchor.MiddleCenter, true).At(50, 388, PW - 100, 76).Fit(20).In(v);
            Craft
                .Say(has ? BreakfastPage.Joke(k.id) : "The diner has a new menu every morning.", 'i', 24, Craft.Plum, TextAnchor.UpperCenter, true)
                .At(70, 466, PW - 140, 64)
                .Fit(17)
                .In(v);
            if (!has)
                return;
            var sign = new Drawn((p, r) => Craft.Sign(p, r, Craft.Teal, 12, 4, null, 4)).At(94, 538, PW - 188, 74).In(v);
            Craft.Say(k.line, '9', 23, Craft.Cream, TextAnchor.MiddleCenter, true).At(14, 2, PW - 216, 68).Fit(16).In(sign);
            Craft
                .Say(
                    n == 1 ? "Had it once. Once is enough to count"
                        : n >= k.max ? "Had it " + n + " times. That's all of it"
                        : "Had it " + n + " times. It counts " + n + " times",
                    '7',
                    20,
                    Craft.Fade(Craft.Ink, 0.72f),
                    TextAnchor.MiddleCenter
                )
                .At(60, 624, PW - 120, 34)
                .In(v);
        }
    }
}
