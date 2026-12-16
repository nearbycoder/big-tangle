using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>How tight the ball is: a rope between two hooks in front of a yardstick. It thins, reddens and trembles. The two flags say what a tight ball pays on top.</summary>
    public sealed class HudTension : HudPart
    {
        const float Top = 34,
            Long = 224,
            W = 84;
        readonly VisualElement canvas,
            plaque,
            bead;
        readonly Label word,
            number;
        readonly VisualElement[] flags = new VisualElement[2];
        readonly Label[] flagText = new Label[2];
        readonly Spring[] flagPop = new Spring[2];
        readonly bool[] flagOn = new bool[2];
        float value,
            shownValue = -1,
            time,
            slide = 1,
            snapFor;
        bool wanted,
            snapping;
        string said = "";
        Spring jolt;
        int shownNumber = -1;

        public HudTension(VisualElement layer)
        {
            Root = Make(layer);
            Root.style.width = W;
            Root.style.height = Top + Long + 46;
            Moves(Root);
            canvas = Make(Root, "fill");
            canvas.generateVisualContent += Draw;
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                var f = flags[i] = Make(Root, "row", "center");
                Place(f, null, Y(i == 0 ? 60 : 85) - 17, W - 6);
                f.style.height = 34;
                f.style.paddingLeft = 10;
                f.style.paddingRight = 20;
                f.style.paddingTop = 3;
                f.generateVisualContent += g =>
                    DrawFlag(
                        g,
                        flags[k],
                        flagOn[k]
                            ? k == 0
                                ? Mustard
                                : Tomato
                            : Paper
                    );
                f.style.transformOrigin = new TransformOrigin(Length.Percent(100), Length.Percent(50));
                Moves(f);
                flagText[i] = Say(f, 0, "t-price", "ta-c");
                flagText[i].text = i == 0 ? "+15%" : "+35%";
                flagPop[i].x = 1;
            }
            bead = Make(Root, "row", "center");
            Place(bead, 30, 0);
            bead.style.width = 56;
            bead.style.height = 34;
            bead.style.paddingTop = 3;
            bead.generateVisualContent += DrawBead;
            Moves(bead);
            number = Say(bead, 0, "t-price", "ta-c");
            plaque = Make(Root, "row", "center");
            plaque.style.position = Position.Absolute;
            plaque.style.left = -22;
            plaque.style.right = -6;
            plaque.style.bottom = 0;
            plaque.style.height = 34;
            plaque.style.paddingTop = 4;
            plaque.generateVisualContent += g => DrawPlaque(g);
            Moves(plaque);
            word = Say(plaque, 0, "t-price", "ta-c");
            Show(Root, false);
            Bus.OnSnapback += Snap;
        }

        public override void Dispose() => Bus.OnSnapback -= Snap;

        static float Y(float v) => Top + Long * (1 - v / 100);

        void Snap(bool start)
        {
            snapping = start;
            snapFor = 0;
            jolt.v += 900;
        }

        public override void Fit()
        {
            word.style.fontSize = HudFrame.Type(16);
            number.style.fontSize = HudFrame.Type(19);
            foreach (var l in flagText)
                l.style.fontSize = HudFrame.Type(17);
            if (HudFrame.Touch)
                Place(Root, null, HudFrame.T + 136, HudFrame.R + 20);
            else
                Place(Root, null, null, HudFrame.R + 24, HudFrame.B + 244);
        }

        public override Rect? Covers
        {
            get
            {
                if (!wanted)
                    return null;
                var r = Root.worldBound;
                r.xMin -= flags[0].layout.width - 24;
                return r;
            }
        }

        public override void Tick(float dt)
        {
            float v = Tension.Value;
            bool want = Tension.Snapping || v >= 8 || wanted && v > 4 || S.day > 1 && v > 2;
            wanted = want;
            slide = Mathf.MoveTowards(slide, want ? 0 : 1, dt * 3.2f);
            Show(Root, slide < 1);
            if (slide >= 1)
                return;
            if (!Tension.Snapping)
                snapping = false;
            time += dt;
            value = Mathf.Lerp(value, v, 1 - Mathf.Exp(-7 * dt));
            float far = slide * slide * 190,
                j = jolt.Tick(dt, 0, 7, 0.10f);
            Shift(Root, far + j * 0.4f, 0);
            int n = Mathf.RoundToInt(v);
            if (n != shownNumber)
            {
                shownNumber = n;
                number.text = n.ToString();
            }
            float buzz = v > 85 || snapping ? Mathf.Sin(time * 70) * 1.6f : 0;
            Shift(bead, buzz, Y(Mathf.Clamp(value, 0, 100)) - 17);
            if (snapping)
            {
                snapFor += dt;
                var f = Mathf.Repeat(time * 3.2f, 1) < 0.5f;
                Set("Snapback", f ? Tomato : Mustard, f ? Cream : Ink);
                var s = 1.12f + 0.08f * Mathf.Sin(time * 20);
                Scale(plaque, s, s);
            }
            else
            {
                if (v >= 85)
                    Set("Singing", Tomato, Cream);
                else if (v >= 60)
                    Set("Tight", Mustard, Ink);
                else if (v >= 30)
                    Set("Snug", TealDark, Cream);
                else
                    Set("Slack", TealDark, Cream);
                var s = v >= 85 ? 1 + 0.05f * Mathf.Sin(time * 12) : 1;
                Scale(plaque, s, s);
            }
            for (int i = 0; i < 2; i++)
            {
                bool on = !snapping && v >= (i == 0 ? 60 : 85) && (i == 1 || v < 85);
                if (on != flagOn[i])
                {
                    flagOn[i] = on;
                    if (on)
                    {
                        flagPop[i].v += 9;
                        Sfx.Play("plink_" + (i == 0 ? "09" : "14"), null, 0.35f);
                    }
                    flagText[i].style.color = on && i == 1 ? Cream : Ink;
                    flags[i].style.opacity = on ? 1 : 0.62f;
                    flags[i].MarkDirtyRepaint();
                }
                var s = flagPop[i].Tick(dt, on ? 1.12f : 0.92f, 3, 0.3f);
                Scale(flags[i], s, s);
            }
            if ((v > 45 || snapping) && (beat -= dt) <= 0 || Mathf.Abs(shownValue - value) > 0.3f)
            {
                beat = Game.Light ? 0.06f : 0.033f;
                shownValue = value;
                canvas.MarkDirtyRepaint();
            }
        }

        float beat;
        Color back = TealDark;

        void Set(string w, Color c, Color t)
        {
            if (said != w)
            {
                said = w;
                word.text = w;
            }
            if (back != c)
            {
                back = c;
                word.style.color = t;
                plaque.MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            float x = 46,
                w = 26,
                b = Top + Long;
            new Pen(g.painter2D, new Vector2(5, 6)).Board(x, Top - 8, w, Long + 16, 6, Shadow, 0);
            p.Board(x, Top - 8, w, Long + 16, 6, White, 4.5f);
            Zone(p, x, w, 0, 60, Mint);
            Zone(p, x, w, 60, 85, Mustard);
            Zone(p, x, w, 85, 100, Tomato);
            for (int i = 1; i < 20; i++)
            {
                var y = Y(i * 5);
                p.Stroke(x + w - 1, y, x + w - (i % 2 == 0 ? 11 : 6), y, Ink, 2);
            }
            float t = Mathf.Clamp01(value / 100),
                thick = Mathf.Lerp(15, 5.5f, t),
                red = Mathf.InverseLerp(45, 95, value),
                shake = snapping ? 0 : Mathf.Pow(Mathf.InverseLerp(25, 100, value), 1.6f) * 7;
            var c = Color.Lerp(Twine, Tomato, red * 0.9f);
            var d = Color.Lerp(TwineDark, TomatoDark, red);
            const float rx = 22;
            p.Rope("M22 6 V16", SteelDark, 4, 2.6f).Rope("O 22 24 6", Steel, 4, 2.6f).Rope($"O 22 {b + 4:0} 6", Steel, 4, 2.6f);
            if (snapping)
            {
                for (int e = 0; e < 2; e++)
                {
                    var q = p.P;
                    float y0 = e == 0 ? Top : b - 8,
                        dir = e == 0 ? 1 : -1,
                        sw = Mathf.Sin(time * 9 + e * 2) * 16;
                    for (int k = 0; k < 2; k++)
                    {
                        q.BeginPath();
                        q.MoveTo(new Vector2(rx, y0));
                        q.BezierCurveTo(
                            new Vector2(rx - sw * 0.2f, y0 + 24 * dir),
                            new Vector2(rx + sw, y0 + 46 * dir),
                            new Vector2(rx + sw * 1.5f, y0 + 70 * dir)
                        );
                        q.strokeColor = k == 0 ? Ink : Tomato;
                        q.lineWidth = k == 0 ? 13 : 7;
                        q.Stroke();
                    }
                    for (int k = -1; k <= 1; k++)
                        p.Stroke(rx + sw * 1.5f, y0 + 70 * dir, rx + sw * 1.7f + k * 8, y0 + 84 * dir, Ink, 3);
                }
                return;
            }
            const int n = 28;
            System.Span<Vector2> mid = stackalloc Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n;
                mid[i] = new Vector2(
                    rx
                        + Mathf.Sin(f * Mathf.PI) * shake * Mathf.Sin(time * 46)
                        + Mathf.Sin(f * Mathf.PI * 2) * shake * 0.4f * Mathf.Sin(time * 71)
                        + Mathf.Sin(f * Mathf.PI) * (1 - t) * 6,
                    Mathf.Lerp(Top - 2, b - 4, f)
                );
            }
            Run(p, mid, Ink, thick + 6);
            Run(p, mid, c, thick);
            for (int i = 1; i < n; i++)
            {
                var m = mid[i];
                p.Stroke(m.x - thick * 0.36f, m.y + 2.6f, m.x + thick * 0.36f, m.y - 2.6f, d, 2);
            }
            if (value > 70)
            {
                int hairs = (int)((value - 60) / 8);
                for (int i = 0; i < hairs; i++)
                {
                    var m = mid[4 + i * 5 % (n - 6)];
                    float s = i % 2 == 0 ? 1 : -1;
                    var q = p.P;
                    q.BeginPath();
                    q.MoveTo(m);
                    q.QuadraticCurveTo(m + new Vector2(s * 8, 2), m + new Vector2(s * 11, -5));
                    q.strokeColor = d;
                    q.lineWidth = 2;
                    q.Stroke();
                }
            }
        }

        static void Run(Pen p, System.Span<Vector2> v, Color c, float w)
        {
            p.P.BeginPath();
            for (int i = 0; i < v.Length; i++)
                if (i == 0)
                    p.P.MoveTo(v[i]);
                else
                    p.P.LineTo(v[i]);
            p.P.strokeColor = c;
            p.P.lineWidth = w;
            p.P.Stroke();
        }

        void Zone(Pen p, float x, float w, float a, float b, Color c)
        {
            float lit = Mathf.Clamp(value, a, b);
            Box(p, x, Y(b), w, Y(a) - Y(b), Tone.Mix(c, White, 0.62f));
            if (lit > a)
                Box(p, x, Y(lit), w, Y(a) - Y(lit), c);
            p.Stroke(x, Y(b), x + w, Y(b), Ink, 2);
        }

        static void Box(Pen p, float x, float y, float w, float h, Color c)
        {
            var q = p.P;
            q.BeginPath();
            q.MoveTo(new Vector2(x, y));
            q.LineTo(new Vector2(x + w, y));
            q.LineTo(new Vector2(x + w, y + h));
            q.LineTo(new Vector2(x, y + h));
            q.ClosePath();
            q.fillColor = c;
            q.Fill();
        }

        void DrawFlag(MeshGenerationContext g, VisualElement v, Color c)
        {
            float w = v.layout.width,
                h = v.layout.height;
            System.Span<Vector2> s = stackalloc Vector2[] { new(2, 1), new(w - 14, 2), new(w, h / 2), new(w - 14, h - 1), new(0, h - 2) };
            new Pen(g.painter2D, new Vector2(3, 4)).Poly(s, Shadow, Shadow, 6);
            new Pen(g.painter2D, Vector2.zero).Poly(s, c, Ink, 8);
        }

        void DrawBead(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            new Pen(g.painter2D, new Vector2(3, 4)).Board(0, 0, 56, 34, 10, Shadow, 0, 1, 2);
            p.Board(0, 0, 56, 34, 10, White, 4, 1, 2);
        }

        void DrawPlaque(MeshGenerationContext g)
        {
            var r = plaque.layout;
            var p = new Pen(g.painter2D, Vector2.zero);
            new Pen(g.painter2D, new Vector2(3, 4)).Board(0, 0, r.width, r.height, 7, Shadow, 0, 1.6f, 11);
            p.Board(0, 0, r.width, r.height, 7, back, 4, 1.6f, 11);
        }
    }
}
