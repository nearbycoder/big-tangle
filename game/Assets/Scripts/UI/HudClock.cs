using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>The day as a little painted stage: sun or moon travel over the ball, a moth marks the hour when the moths come.</summary>
    public sealed class HudClock : HudPart
    {
        readonly VisualElement dome,
            plank;
        readonly Label time,
            day;
        float hour = -1;
        int minutes = -1,
            shownDay;
        bool late;
        float beat;
        Spring pop;
        static readonly (float h, Color sky, Color low, Color land)[] Keys =
        {
            (7, new(0.56f, 0.80f, 0.88f), new(1f, 0.76f, 0.56f), new(0.88f, 0.62f, 0.38f)),
            (10, new(0.40f, 0.72f, 0.86f), new(0.72f, 0.90f, 0.90f), new(0.92f, 0.76f, 0.51f)),
            (16, new(0.44f, 0.72f, 0.82f), new(0.98f, 0.86f, 0.62f), new(0.90f, 0.70f, 0.44f)),
            (18.6f, new(0.93f, 0.56f, 0.40f), new(0.98f, 0.76f, 0.40f), new(0.70f, 0.38f, 0.30f)),
            (19.6f, new(0.48f, 0.27f, 0.52f), new(0.95f, 0.50f, 0.42f), new(0.40f, 0.20f, 0.34f)),
            (20.4f, new(0.16f, 0.14f, 0.34f), new(0.36f, 0.22f, 0.44f), new(0.22f, 0.12f, 0.26f)),
            (21, new(0.12f, 0.11f, 0.28f), new(0.27f, 0.18f, 0.40f), new(0.18f, 0.10f, 0.22f)),
        };

        public HudClock(VisualElement layer)
        {
            Root = Make(layer);
            Root.style.width = 206;
            Root.style.alignItems = Align.Center;
            dome = Make(Root);
            dome.style.width = 190;
            dome.style.height = 92;
            dome.generateVisualContent += Draw;
            plank = Make(Root, "row", "center");
            plank.style.marginTop = -9;
            plank.style.paddingLeft = 12;
            plank.style.paddingRight = 12;
            plank.style.paddingTop = 6;
            plank.style.paddingBottom = 2;
            plank.generateVisualContent += DrawPlank;
            Moves(plank);
            Turn(plank, 1.2f);
            day = Say(plank, 0, "t-price");
            day.style.color = Mustard;
            day.style.marginRight = 10;
            time = Say(plank, 0, "t-price");
            time.style.color = Cream;
            pop.x = 1;
        }

        public override void Fit()
        {
            Place(Root, null, HudFrame.T + 14, HudFrame.R + 14);
            day.style.fontSize = HudFrame.Type(19);
            time.style.fontSize = HudFrame.Type(19);
        }

        public override Rect? Covers => Root.worldBound;

        public override void Tick(float dt)
        {
            var h = Game.I.Hour;
            if (Mathf.Abs(h - hour) > 0.045f)
            {
                hour = h;
                dome.MarkDirtyRepaint();
            }
            int m = Mathf.FloorToInt(h * 4) * 15;
            if (m != minutes)
            {
                minutes = m;
                int hh = m / 60 % 24;
                time.text = (hh % 12 == 0 ? 12 : hh % 12) + ":" + (m % 60).ToString("00") + (hh < 12 ? " AM" : " PM");
            }
            if (S.day != shownDay)
            {
                if (shownDay > 0)
                    pop.v += 5;
                shownDay = S.day;
                day.text = "Day " + S.day;
            }
            bool l = h >= 20 && !Game.I.Finale && S.clock < E.DaySeconds;
            if (l != late)
            {
                late = l;
                plank.MarkDirtyRepaint();
            }
            if (late && Live && (beat -= dt) < 0)
            {
                beat = 1;
                pop.v += 1.2f;
            }
            var k = pop.Tick(dt, 1, 3.2f, 0.35f);
            Scale(plank, k, k);
        }

        void Draw(MeshGenerationContext g)
        {
            int i = 0;
            while (i < Keys.Length - 2 && hour > Keys[i + 1].h)
                i++;
            var a = Keys[i];
            var b = Keys[i + 1];
            var t = Mathf.Clamp01((hour - a.h) / (b.h - a.h));
            Color sky = Color.Lerp(a.sky, b.sky, t),
                low = Color.Lerp(a.low, b.low, t),
                land = Color.Lerp(a.land, b.land, t);
            float night = Mathf.InverseLerp(19.2f, 20.2f, hour);
            const string shell = "M3 91 V88 C3 -26 187 -26 187 88 V91 Z";
            var s = new Pen(g.painter2D, new Vector2(5, 7));
            s.Fill(shell, Shadow).Line(shell, Shadow, 10);
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Line(shell, Ink, 10).Fill(shell, sky);
            p.P.BeginPath();
            p.P.MoveTo(new Vector2(3, 91));
            p.P.LineTo(new Vector2(3, 88));
            p.P.BezierCurveTo(new Vector2(3, -26), new Vector2(187, -26), new Vector2(187, 88));
            p.P.LineTo(new Vector2(187, 91));
            p.P.ClosePath();
            p.P.PushClip();
            p.Fill("M0 62 C40 50 60 66 95 58 C130 50 150 64 190 54 V95 H0 Z", Color.Lerp(sky, low, 0.5f))
                .Fill("M0 73 C40 66 70 76 110 70 C150 64 170 74 190 68 V95 H0 Z", low);
            if (night > 0)
            {
                var c = Fade(Cream, night);
                foreach (var (x, y, r) in Stars)
                    p.Disc(x, y, r, c);
            }
            Walker(p, 7, 19.7f, false);
            Walker(p, 19.5f, 22.4f, true);
            p.Fill("M0 80 L14 76 L22 68 H34 L42 78 L70 80 L118 79 L146 76 L152 66 H168 L176 76 L190 79 V95 H0 Z", Shade(land, -0.22f))
                .Fill("M0 84 C50 79 140 79 190 84 V95 H0 Z", land);
            var ball = Color.Lerp(Twine, Shade(Plum, 0.1f), night * 0.75f);
            p.Disc(95, 72, 15, Ink)
                .Disc(95, 72, 12.5f, ball)
                .Line("M86 65 C92 66 101 73 103 80 M91 61 C98 63 105 69 107 75 M84 72 C89 74 94 79 95 84", Shade(ball, -0.3f), 2);
            p.P.PopClip();
            p.Line("M8 91 V88 C8 -18 182 -18 182 88 V91", Fade(Cream, 0.55f), 2);
        }

        static readonly (float, float, float)[] Stars =
        {
            (28, 46, 1.6f),
            (44, 28, 1.2f),
            (66, 18, 1.8f),
            (88, 30, 1.1f),
            (112, 14, 1.5f),
            (134, 34, 1.2f),
            (150, 22, 1.7f),
            (166, 48, 1.3f),
            (56, 48, 1f),
            (122, 50, 1f),
        };

        /// <summary>Sun and moon walk from left to right, the way one reads.</summary>
        void Walker(Pen p, float from, float to, bool moon)
        {
            Vector2 At(float h)
            {
                var a = Mathf.Lerp(Mathf.PI * 1.02f, -Mathf.PI * 0.02f, (h - from) / (to - from));
                return new Vector2(95 + Mathf.Cos(a) * 72, 84 - Mathf.Sin(a) * 64);
            }
            if (!moon)
            {
                for (float h = 8; h < 19.5f; h += 1)
                {
                    var d = At(h);
                    if (h > hour)
                        p.Disc(d.x, d.y, 1.5f, Fade(Cream, 0.8f));
                }
                if (hour < 18.5f)
                {
                    var d = At(18.5f);
                    Icon.Draw(new Pen(p.P, d - new Vector2(8.5f, 9), 0.27f), "moth", default);
                }
            }
            if (hour < from - 0.1f || hour > to)
                return;
            var q = At(hour);
            if (moon)
            {
                p.Disc(q.x, q.y, 14, Fade(Cream, 0.14f))
                    .Disc(q.x, q.y, 10.5f, Ink)
                    .Disc(q.x, q.y, 8, Cream)
                    .Disc(q.x - 2.5f, q.y - 1.5f, 1.7f, Paper)
                    .Disc(q.x + 2.5f, q.y + 2.5f, 1.3f, Paper);
                return;
            }
            p.Disc(q.x, q.y, 19, Fade(Bulb, 0.35f));
            for (int i = 0; i < 8; i++)
            {
                var a = i * 0.7854f + hour * 0.8f;
                p.Stroke(q.x + Mathf.Cos(a) * 13, q.y + Mathf.Sin(a) * 13, q.x + Mathf.Cos(a) * 16.5f, q.y + Mathf.Sin(a) * 16.5f, Ink, 5);
                p.Stroke(q.x + Mathf.Cos(a) * 13, q.y + Mathf.Sin(a) * 13, q.x + Mathf.Cos(a) * 16.5f, q.y + Mathf.Sin(a) * 16.5f, Mustard, 2.6f);
            }
            p.Disc(q.x, q.y, 11, Ink).Disc(q.x, q.y, 8.6f, Mustard).Disc(q.x - 2.6f, q.y - 2.6f, 2.2f, Bulb);
        }

        void DrawPlank(MeshGenerationContext g)
        {
            var r = plank.layout;
            var p = new Pen(g.painter2D, Vector2.zero);
            new Pen(g.painter2D, new Vector2(4, 5)).Board(0, 0, r.width, r.height, 8, Shadow, 0, 2, 4);
            p.Board(0, 0, r.width, r.height, 8, late ? Tomato : TealDark, 4, 2, 4);
        }
    }
}
