using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>What is in the basket, as a jar with one layer per material in real proportion, the count and what it would fetch at the barn.</summary>
    public sealed class HudBasket : HudPart
    {
        readonly VisualElement body,
            jar,
            plate,
            price,
            stamp;
        readonly Label count,
            worth;
        readonly float[] level = new float[10];
        Spring pop,
            shake;
        int refusals,
            shownCount = -1,
            shownSize;
        float shownWorth = -1,
            look,
            full,
            stampT = -1;
        bool boosted;
        static readonly Mat[] Bottom = { Mat.Knot, Mat.Cable, Mat.Tape, Mat.Hose, Mat.Twine, Mat.Wool, Mat.Lights, Mat.Silk, Mat.Braid, Mat.Button }; // heavy things sink

        public HudBasket(VisualElement layer)
        {
            Root = Make(layer);
            Root.style.width = 138;
            Root.style.alignItems = Align.Center;
            body = Make(Root);
            body.style.alignItems = Align.Center;
            body.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            Moves(body);
            jar = Make(body);
            jar.style.width = 120;
            jar.style.height = 140;
            jar.generateVisualContent += Draw;
            plate = Make(body, "row", "center");
            plate.style.marginTop = -16;
            plate.style.paddingLeft = plate.style.paddingRight = 14;
            plate.style.paddingTop = 5;
            plate.style.paddingBottom = 1;
            plate.style.minWidth = 104;
            plate.generateVisualContent += g => Plank(g, plate, Cream, 5);
            count = Say(plate, 0, "t-price", "ta-c");
            count.enableRichText = true;
            price = Make(body, "row", "center");
            price.style.marginTop = 4;
            price.style.paddingLeft = price.style.paddingRight = 12;
            price.style.paddingTop = 4;
            price.style.minWidth = 78;
            price.generateVisualContent += g => Plank(g, price, boosted ? Tomato : Mustard, 9);
            Turn(price, -2.5f);
            worth = Say(price, 0, "t-price", "ta-c");
            stamp = Ui.Text("Full", "stamp");
            body.Add(stamp);
            Place(stamp, 12, 54);
            stamp.style.backgroundColor = Cream;
            Show(stamp, false);
            Moves(stamp);
            pop.x = 1;
            Bus.OnBasket += Changed;
        }

        public override void Dispose() => Bus.OnBasket -= Changed;

        static void Plank(MeshGenerationContext g, VisualElement v, Color c, int seed)
        {
            var r = v.layout;
            new Pen(g.painter2D, new Vector2(3, 4)).Board(0, 0, r.width, r.height, 8, Shadow, 0, 1.5f, seed);
            new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 8, c, 4, 1.5f, seed);
        }

        void Changed(int n)
        {
            if (n > 0)
                pop.v -= Mathf.Min(3.2f, 1.6f + n * 0.5f);
            else
            {
                pop.v += 4;
                shake.v += 120;
            }
        }

        public override void Fit()
        {
            count.style.fontSize = HudFrame.Type(23);
            worth.style.fontSize = HudFrame.Type(20);
            if (HudFrame.Touch)
            {
                Place(Root, null, HudFrame.T + 136, HudFrame.R + 174);
                Root.style.transformOrigin = new TransformOrigin(Length.Percent(100), 0);
                Scale(Root, 0.8f, 0.8f);
            }
            else
            {
                Place(Root, null, null, HudFrame.R + 16, HudFrame.B + 16);
                Scale(Root, 1, 1);
            }
        }

        public override Rect? Covers => Root.worldBound;

        public override void Tick(float dt)
        {
            int size = E.BasketSize,
                n = E.BasketCount;
            if (n != shownCount || size != shownSize)
            {
                shownCount = n;
                shownSize = size;
                count.text = n + "<size=72%>/" + size + "</size>";
            }
            bool moving = false;
            for (int i = 0; i < 10; i++)
            {
                float to = S.basket[i] / (float)Mathf.Max(1, size);
                if (Mathf.Abs(level[i] - to) < 0.0015f)
                {
                    if (level[i] != to)
                    {
                        level[i] = to;
                        moving = true;
                    }
                    continue;
                }
                level[i] = Mathf.Lerp(level[i], to, 1 - Mathf.Exp(-13 * dt));
                moving = true;
            }
            if (moving)
                jar.MarkDirtyRepaint();
            if ((look -= dt) < 0)
            {
                look = 0.2f;
                var v = E.BasketValue;
                if (Mathf.Abs(v - shownWorth) > 0.004f)
                {
                    shownWorth = v;
                    worth.text = Ui.Money(v);
                    price.style.opacity = v > 0 ? 1 : 0.55f;
                }
                bool b = E.priceBoost > 1.01f;
                if (b != boosted)
                {
                    boosted = b;
                    worth.style.color = b ? Cream : Ink;
                    price.MarkDirtyRepaint();
                }
            }
            bool isFull = n >= size;
            if (isFull)
            {
                if (stampT < 0)
                {
                    stampT = 0;
                    Show(stamp, true);
                    shake.v += 260;
                }
                stampT += dt;
                full += dt;
                if (Hands.I.Refusals != refusals)
                { // nothing more goes in
                    refusals = Hands.I.Refusals;
                    stampT = 0.02f;
                    full = 9;
                }
                if (full > 2.6f)
                {
                    full = 0;
                    shake.v += 150;
                }
                var s = stampT < 0.15f ? Mathf.Lerp(2.4f, 1, stampT / 0.15f) : 1;
                Scale(stamp, s, s);
                stamp.style.opacity = Mathf.Clamp01(stampT / 0.1f);
            }
            else if (stampT >= 0)
            {
                stampT = -1;
                full = 0;
                Show(stamp, false);
            }
            var k = pop.Tick(dt, 1, 4.2f, 0.3f);
            Scale(body, 2 - Mathf.Clamp(k, 0.6f, 1.4f), k);
            Turn(body, shake.Tick(dt, 0, 3.6f, 0.14f));
        }

        const string Glass =
            "M20 22 C20 14 26 12 32 12 H88 C94 12 100 14 100 22 V30 C108 36 112 42 112 52 V116 C112 130 104 136 92 136 H28 C16 136 8 130 8 116 V52 C8 42 12 36 20 30 Z";

        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            new Pen(g.painter2D, new Vector2(5, 6)).Fill(Glass, Shadow);
            p.Line(Glass, Ink, 9).Fill(Glass, new Color(0.93f, 0.95f, 0.90f, 0.62f));
            float total = 0;
            foreach (var l in level)
                total += l;
            if (total > 0.002f)
            {
                Clip(p);
                float y = 135;
                const float room = 96;
                float wave = 0;
                foreach (var m in Bottom)
                {
                    float h = level[(int)m] * room;
                    if (h < 0.25f)
                        continue;
                    Layer(p, m, y, h, wave += 1.7f);
                    y -= h;
                }
                p.P.PopClip();
            }
            p.Line("M20 46 V104", Fade(White, 0.75f), 5).Line("M20 114 V118", Fade(White, 0.75f), 5).Line(Glass, Ink, 4);
            p.Line("M18 22 C40 29 80 29 102 22", Ink, 12)
                .Line("M18 22 C40 29 80 29 102 22", Twine, 6)
                .Line("M18 18 C40 25 80 25 102 18", Shade(Twine, 0.35f), 2.4f);
            p.Shape("E 60 12 33 5.5", Fade(White, 1), 3.5f).Fill("E 60 13 28 3.4", new Color(0.80f, 0.82f, 0.80f));
        }

        static void Clip(Pen p)
        {
            var q = p.P;
            q.BeginPath();
            Vector2 V(float x, float y) => p.On(x, y);
            q.MoveTo(V(20, 22));
            q.LineTo(V(100, 22));
            q.LineTo(V(100, 30));
            q.BezierCurveTo(V(108, 36), V(112, 42), V(112, 52));
            q.LineTo(V(112, 116));
            q.BezierCurveTo(V(112, 130), V(104, 136), V(92, 136));
            q.LineTo(V(28, 136));
            q.BezierCurveTo(V(16, 136), V(8, 130), V(8, 116));
            q.LineTo(V(8, 52));
            q.BezierCurveTo(V(8, 42), V(12, 36), V(20, 30));
            q.ClosePath();
            q.PushClip();
        }

        /// <summary>One material: a wavy band with a few strokes that tell what it is.</summary>
        static void Layer(Pen p, Mat m, float y, float h, float seed)
        {
            var c = Content.Of(m).color;
            var d = Shade(c, m is Mat.Tape or Mat.Knot ? 0.35f : -0.28f);
            float top = y - h,
                bump = Mathf.Min(3.5f, h * 0.35f);
            System.Span<Vector2> v = stackalloc Vector2[17];
            for (int i = 0; i < 15; i++)
            {
                float x = 6 + i * 108f / 14;
                v[i] = new Vector2(x, top + Mathf.Sin(i * 1.35f + seed * 3) * bump - bump * 0.4f);
            }
            v[15] = new Vector2(114, y + 5);
            v[16] = new Vector2(6, y + 5);
            p.Poly(v, c, Ink, 0);
            if (h > 5)
                switch (m)
                {
                    case Mat.Lights:
                        for (int i = 0; i < 7; i++)
                            p.Disc(
                                16 + i * 14.5f,
                                top + h * (0.35f + 0.4f * Mathf.Repeat(i * 0.618f + seed, 1)),
                                Mathf.Min(3.6f, h * 0.22f),
                                (i % 3) switch
                                {
                                    0 => Bulb,
                                    1 => Tomato,
                                    _ => Sky,
                                }
                            );
                        break;
                    case Mat.Button:
                        for (int i = 0; i < 6; i++)
                        {
                            float x = 18 + i * 17f,
                                q = top + h * (0.4f + 0.3f * Mathf.Repeat(i * 0.618f + seed, 1)),
                                r = Mathf.Min(5, h * 0.28f);
                            p.Disc(x, q, r, i % 2 == 0 ? Cream : Teal).Disc(x - r * 0.3f, q, r * 0.2f, Ink).Disc(x + r * 0.3f, q, r * 0.2f, Ink);
                        }
                        break;
                    default:
                        int rows = Mathf.Clamp(Mathf.RoundToInt(h / 8), 1, 9);
                        var path = p.P;
                        for (int k = 0; k < rows; k++)
                        {
                            float q = top + (k + 0.6f) * h / rows;
                            path.BeginPath();
                            path.MoveTo(p.On(4, q + 2));
                            path.BezierCurveTo(p.On(36, q - 5), p.On(70, q + 6), p.On(116, q - 2));
                            path.strokeColor = Fade(d, 0.75f);
                            path.lineWidth = 2;
                            path.Stroke();
                        }
                        break;
                }
            System.Span<Vector2> edge = v[..15];
            p.P.BeginPath();
            for (int i = 0; i < edge.Length; i++)
                if (i == 0)
                    p.P.MoveTo(p.On(edge[i]));
                else
                    p.P.LineTo(p.On(edge[i]));
            p.P.strokeColor = Fade(Ink, 0.75f);
            p.P.lineWidth = 2.4f;
            p.P.Stroke();
        }
    }
}
