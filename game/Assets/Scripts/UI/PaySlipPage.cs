using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>A cut through the ball as it is now, and how much of it is left.</summary>
    public static class BallPicture
    {
        public const int Size = 224;
        static Texture2D now,
            whole;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            now = whole = null;
        }

        /// <summary>0..1. The straps count for three tenths, the rest goes by layers: the inner ones are smaller but took longer to wind.</summary>
        public static float Left
        {
            get
            {
                var b = Ball.I;
                if (!b || b.field == null)
                    return 1;
                var f = b.field;
                Span<float> all = stackalloc float[5],
                    left = stackalloc float[5];
                const int N = BallField.N;
                for (int z = 0; z < N; z += 2)
                for (int y = 0; y < N; y += 2)
                for (int x = 0; x < N; x += 2)
                {
                    int i = BallField.Index(x, y, z);
                    if (f.whole[i] <= 0)
                        continue;
                    var r = math.length(BallField.Pos(x, y, z));
                    int k =
                        r > BallShape.WoolTo ? 0
                        : r > BallShape.HoseTo ? 1
                        : r > BallShape.CableTo ? 2
                        : r > BallShape.KnotTo ? 3
                        : 4;
                    all[k]++;
                    if (f.d[i] > 0)
                        left[k]++;
                }
                float v = 0.3f * b.straps.Left / Straps.Count;
                ReadOnlySpan<float> weight = stackalloc float[] { 0.25f, 0.20f, 0.15f, 0.07f, 0.03f };
                for (int k = 0; k < 5; k++)
                    v += weight[k] * (all[k] > 0 ? left[k] / all[k] : 1);
                return Mathf.Clamp01(v);
            }
        }

        /// <summary>The cut goes through the axis, at the angle where most is missing.</summary>
        public static float Plane()
        {
            var f = Ball.I.field;
            float best = 0;
            int most = -1;
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 12;
                int gone = 0;
                for (float u = -8.2f; u <= 8.2f; u += 0.55f)
                for (float v = -8.2f; v <= 8.2f; v += 0.55f)
                {
                    var q = new float3(Mathf.Cos(a) * u, v, Mathf.Sin(a) * u);
                    var r = math.length(q);
                    if (r is > 8.3f or < 1.9f)
                        continue;
                    if (f.At(q) < 0)
                        gone++;
                }
                if (gone > most)
                {
                    most = gone;
                    best = a;
                }
            }
            return best;
        }

        public static Texture2D Make(bool full, float plane)
        {
            ref var t = ref full ? ref whole : ref now;
            var s = Game.I.Save;
            Span<bool> known = stackalloc bool[10];
            for (int i = 0; i < 10; i++)
                known[i] = i is (int)Mat.Twine or (int)Mat.Wool || s.soldMat[i] > 0 || s.knownMats.Contains(((Mat)i).ToString());
            if (!t)
                t = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    name = "Ball cut",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            var px = new Color32[Size * Size];
            var f = Ball.I.field;
            float cx = Mathf.Cos(plane),
                cz = Mathf.Sin(plane),
                px_ = 18.6f / Size;
            var ink = Craft.Ink;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x - Size / 2f + 0.5f) * px_,
                    v = (y - Size / 2f + 0.5f) * px_;
                var q = new float3(cx * u, v, cz * u);
                float r = math.length(q);
                if (r > 8.8f)
                    continue;
                float d = full ? BallShape.Whole(q) : BallField.Sample(f.d, q);
                Color c;
                if (r < BallShape.Hollow + 0.1f && d < 0.05f)
                    c =
                        !known[(int)Mat.Silk] ? Dim(u, v, r)
                        : full || r < 1.5f ? Craft.Mix(Craft.Bulb, Craft.White, Mathf.Clamp01(1 - r))
                        : ink;
                else if (d < -0.10f)
                {
                    c = Craft.Fade(ink, r > 8.55f ? 0.0f : 0.20f);
                }
                else if (d < 0.07f)
                    c = ink;
                else if (f.MatAt(q) is var m && !known[(int)m] && !known[(int)(m = BallShape.Layer(q))])
                    c = Dim(u, v, r);
                else
                {
                    c = Content.Of(m).color;
                    float a = Mathf.Atan2(v, u),
                        ring = Mathf.Sin(r * 8.5f + Mathf.Sin(a * 5 + r) * 1.4f),
                        wind = Mathf.Sin(a * 46 + r * 5);
                    c = Craft.Dark(c, Mathf.Clamp01(0.10f + 0.16f * ring + 0.05f * wind));
                    if (m == Mat.Lights)
                        c = Craft.Light(Loose.ColorOf(Mat.Lights, (int)(a * 9 + r * 5) & 7), 0.15f);
                    var edge = Mathf.Min(Mathf.Abs(r - 7), Mathf.Min(Mathf.Abs(r - 5.5f), Mathf.Min(Mathf.Abs(r - 4), Mathf.Abs(r - 3))));
                    if (edge < 0.06f)
                        c = Craft.Dark(c, 0.4f);
                    c = Craft.Light(c, 0.10f * Mathf.Clamp01((v - u) / 12));
                }
                px[y * Size + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        /// <summary>What nobody has seen yet.</summary>
        static Color Dim(float u, float v, float r) =>
            Craft.Light(Craft.Dark(Craft.Plum, 0.42f), 0.05f + 0.05f * Mathf.Sin(r * 8.5f + Mathf.Sin(Mathf.Atan2(v, u) * 5 + r) * 1.4f));

        public static bool Secret => Game.I.Save.soldMat[(int)Mat.Silk] == 0 && !Game.I.Save.knownMats.Contains("Silk");
    }

    /// <summary>Nine in the evening at the motel: the till prints what the day was worth, and how much ball is left.</summary>
    public sealed class PaySlipPage : Board
    {
        struct Line
        {
            public string a,
                b;
            public char font;
            public float size;
            public int kind;
        } // kind: 0 text, 1 rule, 2 total, 3 heading

        readonly List<Line> lines = new();
        readonly bool[] arcs = new bool[90];
        VisualElement paper,
            ballBox,
            full,
            crumble;
        Label percent;
        Btn sleep;
        Figure dot;
        Talk talk;
        Drawn till,
            room;
        VisualElement neon,
            shine;
        float left,
            shownLeft,
            feed,
            wait,
            paperH,
            rowH,
            bell;
        int printed;
        bool done,
            hurry;
        float lamp;
        public override bool CanLeave => done;
        const float SlotY = 566,
            PaperW = 430,
            PaperX = 108;

        public PaySlipPage()
            : base(1440, 820) { }

        protected override void Build(object arg)
        {
            printed = 0;
            done = hurry = false;
            feed = 0;
            wait = 0.7f;
            bell = 0;
            Write();
            Back.Add(room = new Drawn(Room));
            room.style.position = Position.Absolute;
            room.style.left = room.style.top = room.style.right = room.style.bottom = 0;
            Back.Add(neon = Craft.Glow(Craft.Pink));
            Back.Add(shine = Craft.Glow(Craft.Fade(Craft.Bulb, 0.62f)));
            Back.RegisterCallback<PointerDownEvent>(_ => hurry = true);
            var plane = BallPicture.Plane();
            left = BallPicture.Left;
            shownLeft = 1;
            rowH = Mathf.Min(31, 500f / lines.Count);
            var slot = new VisualElement { pickingMode = PickingMode.Ignore }.At(PaperX - 30, -40, PaperW + 60, SlotY + 40);
            slot.style.overflow = Overflow.Hidden;
            Stage.Add(slot);
            paperH = lines.Count * rowH + 60;
            paper = new VisualElement { pickingMode = PickingMode.Ignore }.At(30, SlotY + 40, PaperW, paperH + 60);
            slot.Add(paper);
            new Drawn(
                (p, r) =>
                {
                    p.BeginPath();
                    int n = 24;
                    p.MoveTo(new(0, 10));
                    for (int i = 0; i <= n; i++)
                        p.LineTo(new(r.width * i / n, i % 2 == 0 ? 10 : 1));
                    p.LineTo(new(r.width, r.height));
                    p.LineTo(new(0, r.height));
                    p.ClosePath();
                    Craft.Fill(p, Craft.White);
                    Craft.Box(p, new Rect(0, 10, 12, r.height), 0, Craft.Fade(Craft.Ink, 0.05f));
                    Craft.Box(p, new Rect(r.width - 12, 10, 12, r.height), 0, Craft.Fade(Craft.Ink, 0.07f));
                    for (int i = 0; i < 2; i++)
                        Craft.Box(p, new Rect(i == 0 ? 17 : r.width - 21, 14, 4, r.height), 0, Craft.Fade(Craft.Tomato, 0.20f));
                }
            ).At(0, 0, PaperW, paperH + 60).In(paper);
            for (int i = 0; i < lines.Count; i++)
                Row(lines[i], 26 + i * rowH);
            Stage.Add(till = new Drawn(Till).At(54, 548, 540, 276));
            Craft.Say("", 'b', 40, Craft.Mint, TextAnchor.MiddleRight).At(100, 48, 336, 62).In(till).name = "window";
            var sign = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(664, 12, 742, 92)
                .In(Stage);
            new Drawn((p, r) => Craft.Sign(p, r, Craft.Mustard, 20, 6, Craft.Fade(Craft.Cream, 0.85f), 9)).At(0, 0, 742, 92).In(sign);
            Craft.Say("THE BALL", 'b', 42, Craft.Ink).At(40, 0, 320, 90).In(sign);
            percent = Craft.Say("100% LEFT", 'b', 46, Craft.Tomato, TextAnchor.MiddleRight).At(330, 0, 374, 90).In(sign);
            Go(0.2f, 1.4f, t => sign.style.rotate = new Rotate(Mathf.Sin(t * 12) * 2 * (1 - t)), Lin);
            for (int i = 0; i < arcs.Length; i++)
            {
                var a = (i + 0.5f) * Mathf.PI * 2 / arcs.Length;
                arcs[i] = Ball.I.straps.At(new float3(Mathf.Cos(plane) * Mathf.Cos(a), Mathf.Sin(a), Mathf.Sin(plane) * Mathf.Cos(a))) != null;
            }
            ballBox = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(836, 124, 400, 400)
                .In(Stage);
            Craft.Glow(Craft.Fade(Craft.Bulb, 0.55f)).At(-130, -130, 660, 660).In(ballBox);
            new Drawn(
                (p, r) =>
                {
                    Craft.Oval(p, new(r.center.x, r.height + 6), 150, 14, Craft.Fade(Craft.Ink, 0.45f));
                }
            ).At(0, 0, 400, 400).In(ballBox);
            VisualElement Pic(Texture2D t)
            {
                var v = new VisualElement { pickingMode = PickingMode.Ignore };
                v.At(8, 8, 384, 384);
                v.style.backgroundImage = new StyleBackground(t);
                ballBox.Add(v);
                return v;
            }
            Pic(BallPicture.Make(false, plane));
            new Drawn((p, r) => Shell(p, r, false)).At(0, 0, 400, 400).In(ballBox);
            full = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(0, 0, 400, 400)
                .In(ballBox);
            var w = Pic(BallPicture.Make(true, plane));
            full.Add(w);
            new Drawn((p, r) => Shell(p, r, true)).At(0, 0, 400, 400).In(full);
            if (BallPicture.Secret)
                Craft.Say("?", 'b', 78, Craft.Fade(Craft.Mustard, 0.85f), TextAnchor.MiddleCenter).At(150, 148, 100, 100).In(ballBox);
            dot = new Figure("dot", -26);
            dot.View.At(1196, 468, 240, 300).In(Stage);
            talk = new Talk("dot_blip", 23, 0.55f, true).At(664, 564, 500, 104);
            Stage.Add(talk);
            dot.Voice = talk;
            sleep = new Btn(Sleep, (p, r, me) =>
            {
                var f = me.Hot ? Craft.Light(Craft.Blue, 0.10f) : Craft.Blue;
                float up = me.Down ? 5 : 0;
                Craft.Box(p, Craft.Move(Craft.Inset(r, -4), 0, 5), 24, Craft.Fade(Craft.Ink, 0.4f));
                Craft.Box(p, Craft.Inset(r, -4), 24, Craft.Ink);
                Craft.Box(p, r, 20, Craft.Dark(f, 0.4f));
                var t = new Rect(0, up, r.width, r.height - 9);
                Craft.Box(p, t, 20, f);
                var m = new Vector2(62, t.center.y);
                Craft.Dot(p, m, 24, Craft.Bulb);
                Craft.Dot(p, m + new Vector2(11, -8), 20, f);
                for (int i = 0; i < 3; i++)
                {
                    Craft.StarPath(p, new(r.width - 72 + i * 24, t.y + 22 + i % 2 * 24), 7 + 2 * Mathf.Sin(Clock * 3 + i * 2), 3, 4, 0);
                    Craft.Fill(p, Craft.Bulb);
                }
            }) { name = "sleep", RingRound = 28 }.At(664, 706, 500, 92);
            Craft.Say("SLEEP", 'b', 36, Craft.Cream, TextAnchor.MiddleCenter).At(90, 0, 320, 82).In(sleep);
            sleep.style.opacity = 0;
            sleep.SetEnabled(false);
            Stage.Add(sleep);
            Stage.RegisterCallback<PointerDownEvent>(_ => hurry = true);
            Sfx.Play("crank", null, 0.6f);
        }

        protected override VisualElement First => done ? sleep : null;

        protected override void Sized(float w, float h)
        {
            if (neon == null)
                return;
            neon.At(-w * 0.28f, -h * 0.25f, w * 0.62f, h * 1.1f);
            float u = Fit;
            shine.At(w / 2 - 1010 * u, h / 2 - 560 * u, 1220 * u, 1240 * u);
        }

        // ---- the sums --------------------------------------------------------------------------------------------------------------------------------------
        void Write()
        {
            lines.Clear();
            void Add(string a, string b = null, char f = '7', float size = 21, int kind = 0) =>
                lines.Add(
                    new Line
                    {
                        a = a,
                        b = b,
                        font = f,
                        size = size,
                        kind = kind,
                    }
                );
            Add("BIG TANGLE", null, 'b', 26, 3);
            Add("Pay slip, day " + S.day, null, '7', 19, 3);
            Add(null, kind: 1);
            float sum = 0;
            bool any = false;
            for (int i = 0; i < S.todayMat.Count && i < 10; i++)
                if (S.todayMat[i] > 0)
                {
                    Add(
                        S.todayMat[i].ToString("#,0") + " " + (S.todayMat[i] == 1 && i == (int)Mat.Button ? "button" : Content.Mats[i].plural),
                        Ui.Money(S.todayPay[i])
                    );
                    sum += S.todayPay[i];
                    any = true;
                }
            if (!any)
                Add("Yarn", "none");
            if (S.todayChores > 0.005f)
                Add("Chores for Dot", Ui.Money(S.todayChores));
            if (S.todayCurios > 0.005f)
                Add("Lost things", Ui.Money(S.todayCurios));
            sum += S.todayChores + S.todayCurios;
            if (S.earnedToday - sum > 0.05f)
                Add("Odds and ends", Ui.Money(S.earnedToday - sum));
            Add(null, kind: 1);
            Add("TOTAL", Ui.Money(S.earnedToday), 'b', 28, 2);
            bool best = S.earnedToday > 0 && S.earnedToday >= S.stats.bestDay - 0.01f;
            Add(
                best
                    ? S.day > 1
                        ? "Your best day yet"
                        : "Your best day so far. Also the only one"
                    : "Best day",
                best ? null : Ui.Money(S.stats.bestDay),
                '7',
                19
            );
            Add("In your pocket", Ui.Money(S.money), '7', 19);
        }

        void Row(Line l, float y)
        {
            if (l.kind == 1)
            {
                new Drawn(
                    (p, r) =>
                    {
                        for (float x = 0; x < r.width - 8; x += 15)
                            Craft.Stroke(p, new(x, r.center.y), new(x + 8, r.center.y), Craft.Fade(Craft.Ink, 0.55f), 2.5f);
                    }
                ).At(38, y, PaperW - 76, rowH).In(paper);
                return;
            }
            if (l.b == null)
            {
                Craft.Say(l.a, l.font, l.size, l.kind == 3 ? Craft.Ink : Craft.Tomato, TextAnchor.MiddleCenter).At(30, y, PaperW - 60, rowH).In(paper);
                return;
            }
            var c = l.kind == 2 ? Craft.Tomato : Craft.Ink;
            var row = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(38, y, PaperW - 76, rowH)
                .In(paper);
            row.style.flexDirection = FlexDirection.Row;
            var a = Craft.Say(l.a, l.font, l.size, Craft.Ink);
            row.Add(a);
            var dots = new Drawn(
                (p, r) =>
                {
                    if (l.kind != 2)
                        for (float x = r.width - 4; x > 6; x -= 9)
                            Craft.Dot(p, new(x, r.height * 0.66f), 1.5f, Craft.Fade(Craft.Ink, 0.45f));
                }
            );
            dots.style.flexGrow = 1;
            dots.style.marginLeft = dots.style.marginRight = 6;
            row.Add(dots);
            row.Add(Craft.Say(l.b, l.kind == 2 ? 'b' : '9', l.size, c, TextAnchor.MiddleRight));
        }

        string Remark()
        {
            float p = left * 100;
            var r = new List<string>();
            if (S.earnedToday <= 0.01f)
                r.AddRange(new[] { "Nothing. You earned nothing. That takes commitment.", "The ball had a quiet day. So did the till." });
            else if (S.day > 1 && S.earnedToday >= S.stats.bestDay - 0.01f)
                r.AddRange(new[] { "Best day yet. I'd frame it, but frames cost money.", "Well, look at you. I won't say it twice." });
            else if (S.earnedToday < S.stats.bestDay * 0.35f)
                r.AddRange(new[] { "Not your best. The ball's had worse days too.", "Some days you pull the string, hon." });
            r.Add(
                p > 97 ? "I can't see the difference. The ball can. It's sulking."
                : p > 88 ? "My mother never got it under ninety. She never tried. Still."
                : p > 75 ? "It leans a little to the left now. Don't we all."
                : p > 60 ? "It used to block the sun till ten. Now it's nine forty."
                : p > 45 ? "I could see the gas station today. I forgot we had a gas station."
                : p > 30 ? "The postcards don't look like it any more. I'm keeping the postcards."
                : p > 15 ? "I hear it better now. The hum. It's a nice tune."
                : "That's hardly a ball. That's a bundle with a secret."
            );
            if (S.day == 1)
                r = new List<string> { "One day down. It took a hundred and thirteen years to get this big, so pace yourself." };
            return r[(S.day * 7 + S.seed) % r.Count];
        }

        // ---- printing ----------------------------------------------------------------------------------------------------------------------------------------
        protected override void Frame(float dt)
        {
            talk.Tick(dt);
            lamp += dt;
            room.MarkDirtyRepaint();
            neon.style.unityBackgroundImageTintColor = Craft.Fade(Craft.Pink, Mathf.Sin(lamp * 37) * Mathf.Sin(lamp * 3.1f) > 0.82f ? 0.12f : 0.30f);
            if (done)
                sleep.MarkDirtyRepaint();
            if (
                !Controls.BotOn && UnityEngine.InputSystem.Keyboard.current?.anyKey.wasPressedThisFrame == true
                || UnityEngine.InputSystem.Gamepad.current?.buttonSouth.wasPressedThisFrame == true
            )
                hurry = true;
            if (printed < lines.Count)
            {
                wait -= dt * (hurry ? 7 : 1);
                int guard = 0;
                while (wait <= 0 && printed < lines.Count && guard++ < 6)
                {
                    var l = lines[printed++];
                    wait +=
                        l.kind == 2 ? 0.42f
                        : l.kind == 1 ? 0.12f
                        : 0.19f;
                    Sfx.Play("ui_tick", null, 0.5f, 1.35f + printed * 0.012f, 0.03f, 0.01f);
                    Sfx.Play("crank", null, 0.16f, 1.7f);
                    Go(0, 0.16f, t => till.style.translate = new Translate(Mathf.Sin(t * 30) * 2.5f * (1 - t), 0), Lin);
                    if (l.kind == 2)
                        Total();
                }
                if (printed >= lines.Count)
                    After(0.25f, Printed);
            }
            var to = printed >= lines.Count ? paperH + 2 : 26 + printed * rowH;
            feed = Mathf.MoveTowards(Mathf.Lerp(feed, to, 1 - Mathf.Exp(-26 * dt)), to, dt * 20);
            paper.style.top = SlotY + 40 - feed;
            paper.style.rotate = new Rotate(printed >= lines.Count ? Mathf.Sin(Clock * 1.1f) * 0.35f : 0);
            if (bell > 0)
            {
                bell = Mathf.Max(0, bell - dt * 1.4f);
                till.MarkDirtyRepaint();
            }
        }

        void Total()
        {
            till.Q<Label>("window").text = Ui.Money(S.earnedToday);
            Sfx.Play(S.earnedToday >= 1 ? "cash_big" : "coin", null, 0.8f);
            bell = 1;
            Pop(till, 0.05f);
            if (S.earnedToday > 0.01f)
                Bits.Coins(new Vector2(324, 780), new Vector2(330, 640), Mathf.Clamp((int)Mathf.Sqrt(S.earnedToday), 3, 16));
        }

        void Printed()
        {
            bool best = S.day > 1 && S.earnedToday > 0 && S.earnedToday >= S.stats.bestDay - 0.01f;
            var s = Stamp(best ? "BEST" : "PAID", best ? Craft.Teal : Craft.Tomato, 25, 106, 48, 12);
            s.At(PaperW - 128, 24);
            paper.Add(s);
            Slam(s, 12, 0.05f, () =>
            {
                Sfx.Play("land", null, 0.9f, 0.8f);
                if (best)
                {
                    Bits.Confetti(Spot(s), 60, 760);
                    Sfx.Play("chord_20", null, 0.5f);
                }
            });
            After(hurry ? 0.15f : 0.5f, () =>
            {
                Go(
                    0,
                    hurry ? 0.5f : 1.15f,
                    t =>
                    {
                        shownLeft = Mathf.Lerp(1, left, t);
                        percent.text = Percent(shownLeft);
                        full.style.opacity = 1 - t;
                        ballBox.style.translate = new Translate(Mathf.Sin(t * 50) * 4 * (1 - t), Mathf.Sin(t * 43) * 3 * (1 - t));
                        if (UnityEngine.Random.value < 0.5f)
                            Bits.Crumbs(
                                new Vector2(1036, 324) + UnityEngine.Random.insideUnitCircle * 150,
                                2,
                                UnityEngine.Random.value < 0.5f ? Craft.Twine : Craft.Coral
                            );
                    },
                    Smooth,
                    () =>
                    {
                        Pop(percent, 0.2f);
                        Sfx.Play("plink_05", null, 0.6f);
                        talk.Say(Remark());
                        Ready();
                    }
                );
                Sfx.Play("creak", null, 0.5f, 0.8f);
            });
        }

        static string Percent(float v)
        {
            var p = v * 100;
            return (
                    v >= 0.9995f ? "100"
                    : p > 90 ? (Mathf.Floor(p * 10) / 10).ToString("0.0")
                    : p < 1 && p > 0 ? "1"
                    : Mathf.FloorToInt(p).ToString()
                ) + "% LEFT";
        }

        void Ready()
        {
            done = true;
            sleep.SetEnabled(true);
            Go(
                0.15f,
                0.4f,
                t =>
                {
                    sleep.style.opacity = Mathf.Min(1, t * 2);
                    sleep.style.translate = new Translate(0, (1 - t) * 60);
                },
                OutBack,
                () => sleep.style.translate = StyleKeyword.Null
            );
            After(0.2f, () => sleep.Focus());
        }

        void Sleep()
        {
            if (!done || Leaving)
                return;
            Sfx.Play("sleep", null, 0.8f);
            var dark = new VisualElement { pickingMode = PickingMode.Ignore };
            dark.style.position = Position.Absolute;
            dark.style.left = dark.style.right = -1500;
            dark.style.top = dark.style.bottom = -900;
            dark.style.backgroundColor = new Color(0.10f, 0.06f, 0.13f);
            dark.style.opacity = 0;
            Stage.Add(dark);
            Go(0, 0.45f, t => dark.style.opacity = t, Lin, () => Leave());
        }

        protected override bool Step()
        {
            if (!done)
            {
                hurry = true;
                return true;
            }
            Sleep();
            return true;
        }

        public bool Done => done;
        public float Left => left;
        public int Lines => lines.Count;

        public void Press()
        {
            if (done)
                Sleep();
            else
                hurry = true;
        }

        // ---- pictures ------------------------------------------------------------------------------------------------------------------------------------------
        void Shell(Painter2D p, Rect r, bool all)
        {
            var c = r.center;
            float k = 384 / 18.6f;
            for (int i = 0; i < arcs.Length; i++)
            {
                if (!all && !arcs[i])
                    continue;
                float a = -i * 360f / arcs.Length,
                    b = a - 360f / arcs.Length;
                p.BeginPath();
                p.Arc(c, 8.86f * k, b - 0.6f, a + 0.6f);
                p.lineCap = LineCap.Butt;
                p.strokeColor = Craft.Ink;
                p.lineWidth = 17;
                p.Stroke();
                p.BeginPath();
                p.Arc(c, 8.86f * k, b, a);
                p.strokeColor = i % 3 == 0 ? Craft.Dark(Craft.Twine, 0.16f) : Craft.Twine;
                p.lineWidth = 10;
                p.Stroke();
            }
        }

        void Till(Painter2D p, Rect r)
        {
            Craft.Sign(p, new Rect(60, 10, 420, 120), Craft.Teal, 26, 6, null, 8);
            Craft.Box(p, new Rect(84, 2, 372, 22), 8, Craft.Ink);
            Craft.Box(p, new Rect(90, 6, 360, 12), 5, Craft.Dark(Craft.Steel, 0.3f));
            Craft.Box(p, new Rect(88, 42, 364, 72), 10, Craft.Ink);
            Craft.Box(p, new Rect(94, 48, 352, 60), 7, Craft.Mix(Craft.TealDark, Craft.Ink, 0.5f - 0.3f * bell));
            Craft.Sign(p, new Rect(16, 118, 508, 100), Craft.Dark(Craft.Teal, 0.12f), 20, 6, null, 8);
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 9; x++)
            {
                var c = new Vector2(56 + x * 40, 146 + y * 38);
                Craft.Dot(p, c + new Vector2(0, 3), 14, Craft.Ink);
                Craft.Dot(p, c, 12.5f, (x + y) % 4 == 0 ? Craft.Coral : Craft.Cream, Craft.Ink, 2.5f);
            }
            Craft.Sign(p, new Rect(414, 130, 92, 68), Craft.Tomato, 12, 4, Craft.Light(Craft.Tomato, 0.4f), 3);
            Craft.Yarn(p, new(460, 164), 20, Craft.Mustard, 3);
            Craft.Sign(p, new Rect(2, 206, 536, 62), Craft.Wood, 12, 6, Craft.Light(Craft.Wood, 0.2f), 6);
            Craft.Dot(p, new(270, 236), 10, Craft.Brass, Craft.Ink, 3);
            var b = new Vector2(500, 94);
            Craft.Oval(p, b, 26 + bell * 4, 22 - bell * 3, Craft.Ink);
            Craft.Oval(p, b, 21 + bell * 4, 17 - bell * 3, Craft.Brass);
            Craft.Dot(p, b + new Vector2(0, -22), 5, Craft.Brass, Craft.Ink, 2.5f);
        }

        void Room(Painter2D p, Rect r)
        {
            float w = r.width,
                h = r.height,
                u = h / 900;
            Craft.Box(p, r, 0, Craft.Mix(Craft.Navy, Craft.Plum, 0.45f));
            for (int i = 0; i < 40; i++)
            {
                float x = i * 58 * u;
                if (x > w)
                    break;
                Craft.Box(p, new Rect(x, 0, 27 * u, h), 0, Craft.Fade(Craft.Ink, 0.16f));
            }
            var win = new Rect(w / 2 + 372 * u, 120 * u, 330 * u, 420 * u);
            Craft.Sign(p, win, Craft.Navy, 10, 12 * u, null, 10);
            for (int i = 0; i < 22; i++)
                Craft.Dot(
                    p,
                    new(win.x + win.width * (0.06f + 0.88f * Craft.Rnd(31, i)), win.y + win.height * (0.05f + 0.6f * Craft.Rnd(32, i))),
                    1.4f + 1.4f * Craft.Rnd(33, i),
                    Craft.Fade(Craft.Cream, 0.35f + 0.6f * Mathf.Abs(Mathf.Sin(lamp * 0.9f + i)))
                );
            Craft.Dot(p, new(win.xMax - 74 * u, win.y + 84 * u), 34 * u, Craft.Bulb);
            Craft.Box(p, new Rect(0, h * 0.86f, w, h), 0, Craft.Dark(Craft.Wood, 0.35f));
            Craft.Box(p, new Rect(0, h * 0.86f, w, 7), 0, Craft.Ink);
            Craft.Box(p, new Rect(0, h * 0.86f + 7, w, 10 * u), 0, Craft.Fade(Craft.Cream, 0.16f));
        }
    }
}
