using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>One postcard, 900 by 600: a painted front and a written back. Turns over when pressed. Used full size when it is found, smaller in the scrapbook.</summary>
    public sealed class CardView : VisualElement
    {
        public const float Wide = 900,
            High = 600;
        readonly VisualElement front,
            back;
        readonly int index;
        bool turned;
        float t = 1;
        public bool Back => turned;
        public Action Turned;
        static readonly string[] caption =
        {
            "Snow! In the desert!",
            "Season's greetings",
            "Worsted & Sons Silk Mill",
            "Our town's biggest hobby",
            "See it! Five cents!",
            "by ruth",
            "Now with steel",
            "Best wishes, hold on tight",
            "The last knot",
            "Twine Time Motel, colour TV",
            "Worsted & Sons",
            "Somewhere high",
        };
        static readonly string[] to =
        {
            "Miss Ida Loomis\nRural Route 2\nSomewhere greener",
            "Miss Ida Loomis\nRural Route 2\nSomewhere greener",
            "Miss Ida Loomis\nRural Route 2\n(please hurry)",
            "Mrs. Ida Pruitt\n4 Orchard Lane\nSomewhere greener",
            "Whom it may concern\nAnywhere\nU.S.A.",
            "Mama\nThe kitchen\nOur house",
            "Ruth Loomis\nRoom 4\nAway at school",
            "The whole town\nBig Tangle",
            "Ruth Loomis\nDownstairs\nBig Tangle",
            "Dot Loomis\nThe ticket booth\nBig Tangle",
            "Ms. D. Loomis\nThe ball\nBig Tangle",
            "Whoever you are\nThe middle",
        };

        public CardView(string id)
        {
            index = Mathf.Max(0, Array.FindIndex(Content.Postcards, c => c.id == id));
            var d = Content.Postcards[index];
            pickingMode = PickingMode.Ignore;
            style.width = Wide;
            style.height = High;
            style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            front = new VisualElement { pickingMode = PickingMode.Ignore }.At(0, 0, Wide, High);
            back = new VisualElement { pickingMode = PickingMode.Ignore }.At(0, 0, Wide, High);
            Add(back);
            Add(front);
            back.style.display = DisplayStyle.None;
            new Drawn(
                (p, r) =>
                {
                    Craft.Box(p, Craft.Move(r, 6, 12), 8, Craft.Fade(Craft.Ink, 0.4f));
                    Craft.Box(p, r, 8, Craft.White);
                    var pic = Craft.Inset(r, 26);
                    Craft.Round(p, pic, 3);
                    p.PushClip();
                    Scene(p, index);
                    p.PopClip();
                    Craft.Round(p, pic, 3);
                    Craft.Line(p, Craft.Fade(Craft.Ink, 0.75f), 3);
                    Age(p, r);
                }
            ).At(0, 0, Wide, High).In(front);
            if (index == 5)
                Craft.Say("The Ball, by Ruth", 'p', 42, Craft.Tomato, TextAnchor.MiddleLeft).At(60, 486, 500, 76, -2).In(front);
            else
            {
                bool low = index is 3 or 4 or 7 or 9;
                var c =
                    index is 10 ? Craft.Brass
                    : index is 2 or 8 or 11 ? Craft.Cream
                    : Craft.White;
                var shade = Craft
                    .Say(caption[index], 'p', 58, Craft.Fade(Craft.Ink, index == 10 ? 0.0f : 0.85f), TextAnchor.MiddleCenter)
                    .At(
                        34,
                        low ? 466
                            : index == 10 ? 80
                            : 40,
                        832,
                        104
                    );
                shade.style.translate = new Translate(4, 5);
                shade.Fit(34);
                front.Add(shade);
                Craft
                    .Say(caption[index], 'p', 58, c, TextAnchor.MiddleCenter)
                    .At(
                        34,
                        low ? 466
                            : index == 10 ? 80
                            : 40,
                        832,
                        104
                    )
                    .Fit(34)
                    .In(front);
            }
            new Drawn(
                (p, r) =>
                {
                    Craft.Box(p, Craft.Move(r, 6, 12), 8, Craft.Fade(Craft.Ink, 0.4f));
                    Craft.Box(p, r, 8, Craft.Mix(Craft.Paper, Craft.White, 0.35f));
                    Craft.Stroke(p, new(560, 56), new(560, 548), Craft.Fade(Craft.Ink, 0.35f), 3);
                    for (int i = 0; i < 4; i++)
                        Craft.Stroke(p, new(594, 372 + i * 52), new(860, 372 + i * 52), Craft.Fade(Craft.Ink, 0.28f), 2);
                    Stamp(p, new Rect(722, 46, 136, 166), index);
                    Mark(p, new(676, 132), index);
                    Age(p, r);
                }
            ).At(0, 0, Wide, High).In(back);
            var lines = new List<string>(d.text.Split('\n'));
            string hello = lines.Count > 1 && lines[0].EndsWith(",") ? lines[0] : null,
                name = lines.Count > 1 ? lines[^1] : null;
            if (hello != null)
                lines.RemoveAt(0);
            if (name != null)
                lines.RemoveAt(lines.Count - 1);
            float y = 44;
            if (hello != null)
            {
                Craft.Say(hello, 'p', 36, Craft.Plum).At(48, y, 490, 60).Fit(22).In(back);
                y += 70;
            }
            var body = Craft
                .Say(string.Join(" ", lines), 'i', 33, Craft.Navy, TextAnchor.UpperLeft, true)
                .At(48, y, 486, (name != null ? 470 : 540) - y, -0.6f);
            body.Fit(20);
            back.Add(body);
            if (name != null)
                Craft.Say(name, 'p', 36, Craft.Plum, TextAnchor.MiddleRight).At(120, 484, 410, 64, -2).Fit(20).In(back);
            Craft.Say(d.date.ToUpperInvariant(), 'b', 13, Craft.Fade(Craft.Tomato, 0.85f), TextAnchor.MiddleCenter, true).At(630, 102, 92, 60, -14).In(back);
            var a = to[index].Split('\n');
            for (int i = 0; i < a.Length; i++)
                Craft.Say(a[i], 'i', 25, Craft.Navy).At(600, 334 + i * 52, 266, 40).Fit(16).In(back);
        }

        /// <summary>Puts the card into a box of another width.</summary>
        public VisualElement Sized(float width)
        {
            float k = width / Wide;
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.width = width;
            box.style.height = High * k;
            style.position = Position.Absolute;
            style.left = (width - Wide) / 2;
            style.top = (High * k - High) / 2;
            style.scale = new Scale(new Vector2(k, k));
            size = k;
            box.Add(this);
            return box;
        }

        float size = 1;

        public void Turn()
        {
            if (t < 0.5f)
                return;
            turned = !turned;
            t = 0;
            Sfx.Play("page", null, 0.8f, turned ? 1 : 1.1f);
        }

        /// <summary>Shows a side without turning.</summary>
        public void Lay(bool onBack)
        {
            turned = onBack;
            t = 1;
            front.style.display = onBack ? DisplayStyle.None : DisplayStyle.Flex;
            back.style.display = onBack ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Tick(float dt)
        {
            if (t >= 1)
                return;
            float was = t;
            t = Mathf.Min(1, t + dt * 2.5f);
            if (was < 0.4f && t >= 0.4f)
            {
                front.style.display = turned ? DisplayStyle.None : DisplayStyle.Flex;
                back.style.display = turned ? DisplayStyle.Flex : DisplayStyle.None;
                Turned?.Invoke();
            }
            float x = t < 0.4f ? Mathf.Cos(t / 0.4f * Mathf.PI / 2) : Board.OutBack((t - 0.4f) / 0.6f),
                lift = Mathf.Sin(t * Mathf.PI);
            style.scale = new Scale(new Vector2(Mathf.Max(0.01f, x) * size * (1 + lift * 0.05f), size * (1 + lift * 0.07f)));
            style.rotate = new Rotate(lift * (turned ? -3 : 3));
        }

        // ---- printing --------------------------------------------------------------------------------------------------------------------------------------
        void Age(Painter2D p, Rect r)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? r.x : r.xMax,
                    y = i < 2 ? r.y : r.yMax,
                    s = 12 + 16 * Craft.Rnd(index + 80, i),
                    sx = i % 2 == 0 ? 1 : -1,
                    sy = i < 2 ? 1 : -1;
                Craft.Poly(p, stackalloc Vector2[] { new(x, y), new(x + sx * s, y), new(x, y + sy * s * 0.8f) });
                Craft.Fill(p, Craft.Fade(Craft.WoodLight, 0.35f));
            }
            if (index < 9)
                for (int i = 0; i < 9; i++)
                    Craft.Dot(
                        p,
                        new(r.width * Craft.Rnd(index + 40, i), r.height * Craft.Rnd(index + 41, i)),
                        2 + 3 * Craft.Rnd(index + 42, i),
                        Craft.Fade(Craft.WoodDark, 0.16f)
                    );
        }

        static void Stamp(Painter2D p, Rect r, int i)
        {
            p.BeginPath();
            const int nx = 9,
                ny = 11;
            void To(float x, float y, bool first = false)
            {
                if (first)
                    p.MoveTo(new(x, y));
                else
                    p.LineTo(new(x, y));
            }
            for (int k = 0; k <= nx * 2; k++)
                To(r.x + r.width * k / (nx * 2), r.y + (k % 2 == 0 ? 0 : 5), k == 0);
            for (int k = 1; k <= ny * 2; k++)
                To(r.xMax - (k % 2 == 0 ? 0 : 5), r.y + r.height * k / (ny * 2));
            for (int k = 1; k <= nx * 2; k++)
                To(r.xMax - r.width * k / (nx * 2), r.yMax - (k % 2 == 0 ? 0 : 5));
            for (int k = 1; k <= ny * 2; k++)
                To(r.x + (k % 2 == 0 ? 0 : 5), r.yMax - r.height * k / (ny * 2));
            p.ClosePath();
            Craft.Fill(p, Craft.White);
            Craft.Line(p, Craft.Fade(Craft.Ink, 0.35f), 2);
            var b = Craft.Inset(r, 13);
            var c = (i % 4) switch
            {
                0 => Craft.Teal,
                1 => Craft.Tomato,
                2 => Craft.Grape,
                _ => Craft.Blue,
            };
            Craft.Box(p, b, 2, c);
            Craft.Rays(p, b.center + new Vector2(0, -6), 50, 9, i * 11, Craft.Fade(Color.white, 0.18f));
            if (i >= 10)
                Moth(p, b.center + new Vector2(0, -6), 34, Craft.Cream, Craft.Mustard);
            else
                Craft.Yarn(p, b.center + new Vector2(0, -8), 34, Craft.Twine, 3);
            Craft.Box(p, new Rect(b.x, b.yMax - 25, b.width, 25), 0, Craft.Dark(c, 0.3f));
            for (int k = 0; k < 3 + i % 3; k++)
                Craft.Dot(p, new(b.x + 18 + k * 17, b.yMax - 12.5f), 5, Craft.Cream);
        }

        static void Mark(Painter2D p, Vector2 c, int i)
        {
            var ink = Craft.Fade(Craft.Tomato, 0.55f);
            Craft.OvalPath(p, c, 60, 60);
            Craft.Line(p, ink, 4);
            Craft.OvalPath(p, c, 47, 47);
            Craft.Line(p, ink, 2);
            for (int k = 0; k < 4; k++)
            {
                p.BeginPath();
                for (int x = 0; x <= 12; x++)
                {
                    var v = c + new Vector2(62 + x * 10, -28 + k * 18 + Mathf.Sin(x * 1.25f + i) * 5);
                    if (x == 0)
                        p.MoveTo(v);
                    else
                        p.LineTo(v);
                }
                Craft.Line(p, ink, 3);
            }
        }

        /// <summary>Pearl, or somebody very like her.</summary>
        public static void Moth(Painter2D p, Vector2 c, float r, Color wing, Color spot)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                p.BeginPath();
                p.MoveTo(c + new Vector2(0, -r * 0.15f));
                p.BezierCurveTo(c + new Vector2(s * r * 0.5f, -r * 1.1f), c + new Vector2(s * r * 1.6f, -r * 1.0f), c + new Vector2(s * r * 1.35f, -r * 0.05f));
                p.BezierCurveTo(c + new Vector2(s * r * 1.2f, r * 0.25f), c + new Vector2(s * r * 0.5f, r * 0.3f), c + new Vector2(0, r * 0.2f));
                p.ClosePath();
                Craft.Fill(p, wing);
                Craft.Line(p, Craft.Fade(Craft.Ink, 0.6f), r * 0.06f);
                p.BeginPath();
                p.MoveTo(c + new Vector2(0, r * 0.1f));
                p.BezierCurveTo(c + new Vector2(s * r * 0.7f, r * 0.1f), c + new Vector2(s * r * 1.1f, r * 0.7f), c + new Vector2(s * r * 0.5f, r * 0.95f));
                p.BezierCurveTo(c + new Vector2(s * r * 0.2f, r * 1.0f), c + new Vector2(0, r * 0.6f), c + new Vector2(0, r * 0.4f));
                p.ClosePath();
                Craft.Fill(p, Craft.Dark(wing, 0.10f));
                Craft.Line(p, Craft.Fade(Craft.Ink, 0.6f), r * 0.06f);
                Craft.Dot(p, c + new Vector2(s * r * 0.86f, -r * 0.42f), r * 0.17f, spot);
                Craft.Dot(p, c + new Vector2(s * r * 0.86f, -r * 0.42f), r * 0.08f, Craft.Ink);
                p.BeginPath();
                p.MoveTo(c + new Vector2(s * r * 0.05f, -r * 0.35f));
                p.QuadraticCurveTo(c + new Vector2(s * r * 0.15f, -r * 0.8f), c + new Vector2(s * r * 0.45f, -r * 0.95f));
                Craft.Line(p, wing, r * 0.07f);
            }
            Craft.Oval(p, c + new Vector2(0, r * 0.12f), r * 0.17f, r * 0.50f, Craft.White);
            Craft.Dot(p, c + new Vector2(0, -r * 0.32f), r * 0.17f, Craft.White);
            for (int s = -1; s <= 1; s += 2)
                Craft.Dot(p, c + new Vector2(s * r * 0.07f, -r * 0.34f), r * 0.035f, Craft.Ink);
        }

        static void Sky(Painter2D p, Color a, Color b, float to = 574, int n = 8)
        {
            for (int i = 0; i < n; i++)
                Craft.Box(p, new Rect(20, 20 + (to - 20) * i / n, 860, (to - 20) / n + 1), 0, Craft.Mix(a, b, i / (n - 1f)));
        }

        static void Ground(Painter2D p, float y, Color c, float bump = 12)
        {
            p.BeginPath();
            p.MoveTo(new(0, 620));
            for (int i = 0; i <= 12; i++)
                p.LineTo(new(i * 76, y + Mathf.Sin(i * 1.3f) * bump));
            p.LineTo(new(912, 620));
            p.ClosePath();
            Craft.Fill(p, c);
        }

        static void Mesa(Painter2D p, float x, float w, float top, float foot, Color c)
        {
            Craft.Poly(p, stackalloc Vector2[] { new(x, foot), new(x + w * 0.15f, top), new(x + w * 0.85f, top), new(x + w, foot) });
            Craft.Fill(p, c);
            Craft.Box(p, new Rect(x + w * 0.15f, top, w * 0.70f, 7), 0, Craft.Light(c, 0.25f));
        }

        static void Cactus(Painter2D p, Vector2 at, float s, Color c, bool snow = false)
        {
            var d = Craft.Dark(c, 0.3f);
            Craft.Stroke(p, at, at + new Vector2(0, -130) * s, d, 44 * s);
            Craft.Stroke(p, at, at + new Vector2(0, -130) * s, c, 34 * s);
            foreach (var k in new[] { -1, 1 })
            {
                var y = k < 0 ? -50 : -72;
                p.BeginPath();
                p.MoveTo(at + new Vector2(0, y) * s);
                p.LineTo(at + new Vector2(k * 46, y) * s);
                p.LineTo(at + new Vector2(k * 46, y - 44) * s);
                Craft.Line(p, d, 32 * s);
                p.BeginPath();
                p.MoveTo(at + new Vector2(0, y) * s);
                p.LineTo(at + new Vector2(k * 46, y) * s);
                p.LineTo(at + new Vector2(k * 46, y - 44) * s);
                Craft.Line(p, c, 23 * s);
                if (snow)
                    Craft.Oval(p, at + new Vector2(k * 46, y - 56) * s, 17 * s, 9 * s, Craft.White);
            }
            if (snow)
                Craft.Oval(p, at + new Vector2(0, -146) * s, 25 * s, 13 * s, Craft.White);
        }

        static void House(Painter2D p, Rect r, Color wall, Color roof)
        {
            Craft.Box(p, r, 0, wall);
            Craft.Round(p, r, 0);
            Craft.Line(p, Craft.Ink, 5);
            Craft.Poly(p, stackalloc Vector2[] { new(r.x - 22, r.y + 4), new(r.center.x, r.y - r.width * 0.42f), new(r.xMax + 22, r.y + 4) });
            Craft.Fill(p, roof);
            Craft.Line(p, Craft.Ink, 5);
            Craft.Box(p, new Rect(r.center.x - 20, r.yMax - 66, 40, 66), 3, Craft.WoodDark);
            foreach (var x in new[] { r.x + 18, r.xMax - 54 })
            {
                Craft.Box(p, new Rect(x, r.y + 28, 36, 36), 2, Craft.Bulb);
                Craft.Round(p, new Rect(x, r.y + 28, 36, 36), 2);
                Craft.Line(p, Craft.Ink, 4);
            }
        }

        /// <summary>Windings on a ball.</summary>
        static void Ball(Painter2D p, Vector2 c, float r, Color col, float line = 6)
        {
            Craft.Oval(p, c + new Vector2(0, r * 0.98f), r * 0.8f, r * 0.10f, Craft.Fade(Craft.Ink, 0.3f));
            Craft.Dot(p, c, r, col, Craft.Ink, line);
            var d = Craft.Dark(col, 0.3f);
            for (int k = 0; k < 3; k++)
            {
                float a = 25 + k * 60;
                for (int i = -3; i <= 3; i++)
                {
                    var n = Craft.Turn(a + 90, 1);
                    var o = Craft.Turn(a, r * 0.11f * i + (k - 1) * r * 0.36f);
                    var half = Mathf.Sqrt(Mathf.Max(0, r * r * 0.9f - o.sqrMagnitude)) * (0.55f + 0.1f * k);
                    p.BeginPath();
                    p.MoveTo(c + o - n * half);
                    p.QuadraticCurveTo(c + o * 1.35f, c + o + n * half);
                    Craft.Line(p, i % 2 == 0 ? d : Craft.Light(col, 0.22f), Mathf.Max(2, r * 0.022f));
                }
            }
        }

        static void Scene(Painter2D p, int i)
        {
            switch (i)
            {
                case 0: // snow in the desert, and something small by the well
                    Sky(p, Craft.Navy, Craft.Mix(Craft.Grape, Craft.Sky, 0.5f));
                    Craft.Dot(p, new(720, 170), 46, Craft.Cream);
                    Mesa(p, 40, 330, 290, 460, Craft.Mix(Craft.Plum, Craft.Sky, 0.25f));
                    Mesa(p, 520, 300, 320, 460, Craft.Mix(Craft.Plum, Craft.Sky, 0.35f));
                    Ground(p, 430, Craft.White);
                    Ground(p, 492, Craft.Mix(Craft.White, Craft.Sky, 0.35f));
                    Cactus(p, new(170, 480), 1.2f, Craft.Leaf, true);
                    Cactus(p, new(756, 470), 0.8f, Craft.Leaf, true);
                    Craft.Sign(p, new Rect(400, 420, 130, 74), Craft.Steel, 10, 5, null, 0);
                    for (int k = 0; k < 6; k++)
                        Craft.Stroke(p, new(408 + k % 3 * 42, 444 + k / 3 * 26), new(436 + k % 3 * 42, 444 + k / 3 * 26), Craft.Fade(Craft.Ink, 0.5f), 4);
                    foreach (var x in new[] { 410f, 520f })
                        Craft.Stroke(p, new(x, 420), new(x, 330), Craft.WoodDark, 10);
                    Craft.Poly(p, stackalloc Vector2[] { new(384, 340), new(465, 290), new(546, 340) });
                    Craft.Fill(p, Craft.Tomato);
                    Craft.Line(p, Craft.Ink, 5);
                    Craft.Oval(p, new(465, 298), 60, 12, Craft.White);
                    for (int k = 4; k >= 0; k--)
                        Craft.Dot(p, new(596, 500), 12 + k * 9, Craft.Fade(Craft.Bulb, 0.16f));
                    Craft.Oval(p, new(596, 504), 20, 13, Craft.White);
                    Craft.Dot(p, new(590, 500), 2.5f, Craft.Ink);
                    Craft.Dot(p, new(600, 500), 2.5f, Craft.Ink);
                    for (int k = 0; k < 70; k++)
                        Craft.Dot(p, new(30 + 840 * Craft.Rnd(1, k), 30 + 540 * Craft.Rnd(2, k)), 2 + 4 * Craft.Rnd(3, k), Craft.Fade(Craft.White, 0.85f));
                    break;
                case 1: // the stove
                    Craft.Box(p, new Rect(0, 0, 900, 600), 0, Craft.Dark(Craft.Tomato, 0.45f));
                    for (int k = 0; k < 16; k++)
                        Craft.Box(p, new Rect(k * 60, 0, 28, 600), 0, Craft.Fade(Craft.Ink, 0.12f));
                    Craft.Box(p, new Rect(0, 470, 900, 130), 0, Craft.WoodDark);
                    Craft.Sign(p, new Rect(590, 160, 200, 170), Craft.Navy, 6, 10, null, 0);
                    Craft.Stroke(p, new(690, 162), new(690, 328), Craft.WoodLight, 8);
                    Craft.Stroke(p, new(592, 244), new(788, 244), Craft.WoodLight, 8);
                    for (int k = 0; k < 20; k++)
                        Craft.Dot(p, new(600 + 180 * Craft.Rnd(4, k), 170 + 150 * Craft.Rnd(5, k)), 3, Craft.White);
                    for (int k = 5; k >= 0; k--)
                        Craft.Dot(p, new(300, 400), 110 + k * 38, Craft.Fade(Craft.Mustard, 0.07f));
                    Craft.Box(p, new Rect(258, 0, 54, 250), 0, Craft.Steel);
                    Craft.Sign(p, new Rect(170, 230, 240, 270), Craft.Dark(Craft.Steel, 0.45f), 26, 7, null, 0);
                    Craft.Sign(p, new Rect(212, 320, 156, 100), Craft.Tomato, 12, 6, null, 0);
                    for (int k = 0; k < 4; k++)
                    {
                        float x = 236 + k * 34;
                        p.BeginPath();
                        float tip = 340 + k % 2 * 14;
                        p.MoveTo(new(x - 15, 412));
                        p.BezierCurveTo(new(x - 20, 384), new(x - 4, 372), new(x + 2, tip));
                        p.BezierCurveTo(new(x + 8, 372), new(x + 22, 386), new(x + 16, 412));
                        p.ClosePath();
                        Craft.Fill(p, k % 2 == 0 ? Craft.Mustard : Craft.Bulb);
                    }
                    Craft.Box(p, new Rect(160, 222, 260, 22), 8, Craft.Ink);
                    Ball(p, new(570, 478), 66, Craft.Twine, 5);
                    Craft.Oval(p, new(570, 420), 30, 20, Craft.White);
                    Craft.Dot(p, new(561, 416), 3.5f, Craft.Ink);
                    Craft.Dot(p, new(577, 416), 3.5f, Craft.Ink);
                    p.BeginPath();
                    p.Arc(new(569, 420), 6, 20, 160);
                    Craft.Line(p, Craft.Ink, 3);
                    break;
                case 2: // the mill
                    Sky(p, Craft.Dark(Craft.Navy, 0.2f), Craft.Mix(Craft.Plum, Craft.Steel, 0.4f));
                    for (int k = 0; k < 3; k++)
                    {
                        float x = 220 + k * 150;
                        Craft.Box(p, new Rect(x, 170 + k * 24, 46, 270), 0, Craft.Dark(Craft.Mesa, 0.4f));
                        for (int s = 0; s < 6; s++)
                            Craft.Dot(p, new(x + 26 + s * 24, 150 + k * 24 - s * 15), 20 + s * 7, Craft.Fade(Craft.Steel, 0.30f - s * 0.03f));
                    }
                    Craft.Sign(p, new Rect(130, 340, 560, 180), Craft.Dark(Craft.Mesa, 0.25f), 4, 7, null, 0);
                    for (int k = 0; k < 7; k++)
                    {
                        Craft.Poly(p, stackalloc Vector2[] { new(130 + k * 80, 342), new(130 + k * 80, 296), new(210 + k * 80, 342) });
                        Craft.Fill(p, Craft.Dark(Craft.Steel, 0.4f));
                        Craft.Line(p, Craft.Ink, 5);
                    }
                    for (int k = 0; k < 14; k++)
                        Craft.Box(p, new Rect(158 + k % 7 * 74, 372 + k / 7 * 62, 40, 42), 2, (k * 5 % 3) == 0 ? Craft.Bulb : Craft.Dark(Craft.Navy, 0.2f));
                    Craft.Box(p, new Rect(0, 516, 900, 90), 0, Craft.Dark(Craft.Wood, 0.55f));
                    Craft.Stroke(p, new(780, 520), new(780, 420), Craft.Ink, 16);
                    Craft.Dot(p, new(780, 396), 15, Craft.Paper);
                    Craft.Box(p, new Rect(756, 374, 48, 9), 3, Craft.Ink);
                    Craft.Box(p, new Rect(765, 340, 30, 38), 3, Craft.Ink);
                    break;
                case 3: // as tall as the house
                    Sky(p, Craft.Sky, Craft.Cream);
                    Craft.Dot(p, new(130, 130), 50, Craft.Mustard);
                    Mesa(p, 560, 300, 270, 430, Craft.Mix(Craft.Mesa, Craft.Cream, 0.4f));
                    Ground(p, 410, Craft.Sand);
                    House(p, new Rect(130, 250, 210, 190), Craft.Cream, Craft.Teal);
                    Ball(p, new(540, 320), 130, Craft.Twine);
                    for (int k = 0; k < 4; k++)
                    {
                        float x = 410 + k * 78 + (k > 1 ? 70 : 0),
                            y = 456;
                        Craft.Stroke(p, new(x, y), new(x, y - 40), k % 2 == 0 ? Craft.Tomato : Craft.Plum, 24);
                        Craft.Dot(p, new(x, y - 64), 13, Craft.Mix(Craft.Sand, Craft.Wood, 0.3f + 0.15f * k));
                        p.BeginPath();
                        p.MoveTo(new(x, y - 36));
                        p.QuadraticCurveTo(new(x + (k < 2 ? 34 : -34), y - 30), new(540 + (k - 1.5f) * 50, 400));
                        Craft.Line(p, Craft.TwineDark, 4);
                    }
                    break;
                case 4: // a nickel
                    Sky(p, Craft.Mustard, Craft.Cream, 420);
                    Craft.Rays(p, new(450, 270), 700, 14, 6, Craft.Fade(Craft.Tomato, 0.22f));
                    Ground(p, 440, Craft.Mix(Craft.Sand, Craft.Wood, 0.2f), 6);
                    Ball(p, new(450, 262), 188, Craft.Twine, 7);
                    for (int k = 0; k < 10; k++)
                    {
                        float x = 20 + k * 94;
                        Craft.Box(p, new Rect(x, 396, 18, 92), 3, Craft.White);
                        Craft.Round(p, new Rect(x, 396, 18, 92), 3);
                        Craft.Line(p, Craft.Ink, 4);
                    }
                    Craft.Box(p, new Rect(0, 416, 900, 14), 0, Craft.White);
                    Craft.Box(p, new Rect(0, 450, 900, 14), 0, Craft.White);
                    Craft.Dot(p, new(760, 150), 72, Craft.Tomato, Craft.Ink, 6);
                    Craft.Stroke(p, new(738, 116), new(764, 116), Craft.Cream, 11);
                    Craft.Stroke(p, new(738, 116), new(735, 146), Craft.Cream, 11);
                    p.BeginPath();
                    p.Arc(new(748, 162), 21, -110, 120);
                    Craft.Line(p, Craft.Cream, 11);
                    Craft.Stroke(p, new(798, 126), new(798, 178), Craft.Cream, 6);
                    p.BeginPath();
                    p.Arc(new(800, 152), 17, 50, 310);
                    Craft.Line(p, Craft.Cream, 8);
                    break;
                case 5: // Ruth, age 9
                    Craft.Box(p, new Rect(0, 0, 900, 600), 0, Craft.White);
                    Craft.Dot(p, new(120, 120), 40, Craft.Mustard);
                    for (int k = 0; k < 9; k++)
                        Craft.Crayon(p, new Vector2(120, 120) + Craft.Turn(k * 40, 54), new Vector2(120, 120) + Craft.Turn(k * 40, 92), Craft.Mustard, k, 9);
                    Craft.Crayon(p, new(30, 452), new(870, 462), Craft.Leaf, 2, 22);
                    Craft.Crayon(p, new(30, 470), new(870, 474), Craft.Leaf, 4, 22);
                    for (int k = 0; k < 26; k++)
                    {
                        var a = k * 47f;
                        Craft.Crayon(
                            p,
                            new Vector2(590, 280) + Craft.Turn(a, 168),
                            new Vector2(590, 280) + Craft.Turn(a + 130 + k * 7 % 60, 168),
                            k % 4 == 0 ? Craft.Mustard : Craft.Twine,
                            k,
                            11
                        );
                    }
                    Craft.OvalPath(p, new(590, 280), 176, 170);
                    Craft.Line(p, Craft.Wood, 9);
                    Craft.Dot(p, new(540, 250), 11, Craft.Ink);
                    Craft.Dot(p, new(640, 250), 11, Craft.Ink);
                    p.BeginPath();
                    p.Arc(new(590, 280), 62, 25, 155);
                    Craft.Line(p, Craft.Ink, 9);
                    Craft.Crayon(p, new(300, 452), new(300, 350), Craft.Tomato, 8, 34);
                    Craft.Dot(p, new(300, 316), 30, Craft.Pink);
                    Craft.Crayon(p, new(266, 300), new(334, 296), Craft.Wood, 5, 15);
                    Craft.Crayon(p, new(300, 372), new(404, 330), Craft.Pink, 3, 11);
                    Craft.Dot(p, new(290, 314), 4, Craft.Ink);
                    Craft.Dot(p, new(310, 314), 4, Craft.Ink);
                    p.BeginPath();
                    p.Arc(new(300, 320), 11, 20, 160);
                    Craft.Line(p, Craft.Ink, 4);
                    break;
                case 6: // steel
                    Sky(p, Craft.Dark(Craft.Navy, 0.1f), Craft.Steel);
                    for (int k = 0; k < 40; k++)
                    {
                        float x = 20 + 860 * Craft.Rnd(11, k),
                            y = 20 + 500 * Craft.Rnd(12, k);
                        Craft.Stroke(p, new(x, y), new(x - 12, y + 36), Craft.Fade(Craft.White, 0.22f), 3);
                    }
                    Ground(p, 470, Craft.Dark(Craft.Sand, 0.4f));
                    Ball(p, new(470, 320), 175, Craft.Twine, 7);
                    for (int k = 0; k < 7; k++)
                    {
                        float a = -60 + k * 27;
                        var n = Craft.Turn(a, 178);
                        p.BeginPath();
                        p.MoveTo(new Vector2(470, 320) - n);
                        p.QuadraticCurveTo(new Vector2(470, 320) + Craft.Turn(a + 90, 60 - k * 18), new Vector2(470, 320) + n);
                        Craft.Line(p, Craft.Ink, 17);
                        p.BeginPath();
                        p.MoveTo(new Vector2(470, 320) - n);
                        p.QuadraticCurveTo(new Vector2(470, 320) + Craft.Turn(a + 90, 60 - k * 18), new Vector2(470, 320) + n);
                        Craft.Line(p, Craft.Chrome, 10);
                    }
                    Craft.Stroke(p, new(120, 500), new(220, 130), Craft.Ink, 16);
                    Craft.Stroke(p, new(220, 130), new(450, 120), Craft.Ink, 16);
                    Craft.Stroke(p, new(120, 500), new(220, 130), Craft.Mustard, 9);
                    Craft.Stroke(p, new(220, 130), new(450, 120), Craft.Mustard, 9);
                    Craft.Stroke(p, new(448, 122), new(470, 152), Craft.Ink, 5);
                    break;
                case 7: // the cake
                    Sky(p, Craft.Pink, Craft.Cream);
                    for (int k = 0; k < 5; k++)
                    {
                        p.BeginPath();
                        float y = 130 + k * 72;
                        p.MoveTo(new(0, y));
                        p.BezierCurveTo(new(260, y - 70), new(480, y + 80), new(740, y - 14));
                        p.BezierCurveTo(new(810, y - 40), new(790, y - 86), new(742, y - 64));
                        Craft.Line(p, Craft.Fade(Craft.White, 0.85f), 10);
                    }
                    Ground(p, 450, Craft.Mix(Craft.Sand, Craft.Coral, 0.25f));
                    Craft.Rope(p, new(30, 60), new(870, 90), 40, 5);
                    for (int k = 0; k < 11; k++)
                    {
                        float t = (k + 0.5f) / 11,
                            x = 30 + 840 * t,
                            y = 60 + 30 * t + 160 * t * (1 - t);
                        Craft.Poly(p, stackalloc Vector2[] { new(x - 24, y), new(x + 24, y), new(x + 26, y + 44) });
                        Craft.Fill(
                            p,
                            (k % 3) switch
                            {
                                0 => Craft.Teal,
                                1 => Craft.Mustard,
                                _ => Craft.Tomato,
                            }
                        );
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        var c = new Vector2(440 + k * 24, 400 - k * 74);
                        float w = 130 - k * 34;
                        Craft.Sign(p, new Rect(c.x - w, c.y - 36, w * 2, 78), Craft.White, 16, 5, null, 0);
                        int n = 6 - k * 2;
                        for (int q = 0; q < n; q++)
                            Craft.Dot(p, new(c.x - w + w * 2 * (q + 0.5f) / n, c.y - 14), 10, Craft.Pink);
                    }
                    Craft.Dot(p, new(474, 186), 11, Craft.Mix(Craft.Sand, Craft.Wood, 0.3f));
                    Craft.Stroke(p, new(474, 212), new(474, 202), Craft.Ink, 17);
                    Craft.Dot(p, new(504, 180), 11, Craft.Mix(Craft.Sand, Craft.Wood, 0.2f));
                    Craft.Stroke(p, new(504, 210), new(504, 198), Craft.White, 19);
                    break;
                case 8: // tar
                    Sky(p, Craft.Dark(Craft.Navy, 0.35f), Craft.Dark(Craft.Plum, 0.1f));
                    Craft.Dot(p, new(690, 190), 58, Craft.Bulb);
                    Craft.Dot(p, new(668, 178), 52, Craft.Dark(Craft.Navy, 0.18f));
                    for (int k = 0; k < 30; k++)
                        Craft.Dot(p, new(30 + 840 * Craft.Rnd(14, k), 30 + 360 * Craft.Rnd(15, k)), 2.5f, Craft.Fade(Craft.Cream, 0.8f));
                    Ground(p, 490, Craft.Dark(Craft.WoodDark, 0.4f));
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * 48 + 12;
                        p.BeginPath();
                        p.Arc(new Vector2(420, 350) + Craft.Turn(a, 54), 112, a + 20, a + 300);
                        Craft.Line(p, Craft.Ink, 66);
                        p.BeginPath();
                        p.Arc(new Vector2(420, 350) + Craft.Turn(a, 54), 112, a + 20, a + 300);
                        Craft.Line(p, Craft.Mix(Craft.Ink, Craft.Steel, 0.22f + 0.05f * k), 48);
                        p.BeginPath();
                        p.Arc(new Vector2(420, 350) + Craft.Turn(a, 54), 122, a + 40, a + 120);
                        Craft.Line(p, Craft.Fade(Craft.White, 0.22f), 7);
                    }
                    Craft.Sign(p, new Rect(690, 420, 110, 96), Craft.Dark(Craft.Steel, 0.4f), 10, 5, null, 0);
                    Craft.Oval(p, new(745, 424), 54, 13, Craft.Ink);
                    Craft.Stroke(p, new(752, 420), new(800, 320), Craft.WoodLight, 10);
                    for (int k = 0; k < 4; k++)
                        Moth(p, new(140 + k * 60, 170 + k % 2 * 60 + k * 14), 17, Craft.Paper, Craft.Coral);
                    break;
                case 9: // the motel
                    Sky(p, Craft.Grape, Craft.Coral, 440);
                    Craft.Dot(p, new(650, 400), 96, Craft.Mustard);
                    Ball(p, new(250, 300), 170, Craft.Twine, 7);
                    Ground(p, 430, Craft.Mix(Craft.Mesa, Craft.Plum, 0.4f), 5);
                    Craft.Sign(p, new Rect(400, 300, 440, 140), Craft.Cream, 4, 6, null, 0);
                    Craft.Box(p, new Rect(384, 284, 472, 24), 4, Craft.Teal);
                    for (int k = 0; k < 4; k++)
                    {
                        Craft.Box(p, new Rect(424 + k * 104, 340, 40, 98), 2, k % 2 == 0 ? Craft.Tomato : Craft.Teal);
                        Craft.Box(p, new Rect(472 + k * 104, 346, 38, 44), 2, Craft.Bulb);
                    }
                    Craft.Stroke(p, new(770, 284), new(770, 130), Craft.Ink, 12);
                    Craft.Sign(p, new Rect(690, 110, 160, 96), Craft.Tomato, 16, 6, Craft.Bulb, 0);
                    Craft.Yarn(p, new(732, 158), 26, Craft.Mustard, 3);
                    for (int k = 0; k < 3; k++)
                    {
                        Craft.StarPath(p, new(780 + k * 22, 158), 10, 4, 5, 0);
                        Craft.Fill(p, Craft.Cream);
                    }
                    break;
                case 10: // the letterhead
                    Craft.Box(p, new Rect(0, 0, 900, 600), 0, Craft.Dark(Craft.Navy, 0.25f));
                    for (int k = 0; k < 2; k++)
                    {
                        Craft.Round(p, new Rect(52 + k * 12, 52 + k * 12, 796 - k * 24, 496 - k * 24), 4);
                        Craft.Line(p, Craft.Brass, k == 0 ? 6 : 2);
                    }
                    Craft.Dot(p, new(450, 320), 112, Craft.Dark(Craft.Navy, 0.45f));
                    Craft.OvalPath(p, new(450, 320), 112, 112);
                    Craft.Line(p, Craft.Brass, 7);
                    for (int k = 0; k < 2; k++)
                    {
                        p.BeginPath();
                        p.MoveTo(new(386, 276));
                        p.LineTo(new(418, 368));
                        p.LineTo(new(450, 300));
                        p.LineTo(new(482, 368));
                        p.LineTo(new(514, 276));
                        Craft.Line(p, k == 0 ? Craft.Ink : Craft.Brass, k == 0 ? 26 : 14);
                    }
                    Craft.Stroke(p, new(250, 486), new(650, 486), Craft.Brass, 3);
                    Craft.Oval(p, new(450, 486), 34, 15, Craft.Cream);
                    break;
                default: // the tower
                    Sky(p, Craft.Dark(Craft.Navy, 0.3f), Craft.Grape);
                    for (int k = 0; k < 60; k++)
                        Craft.Dot(
                            p,
                            new(30 + 840 * Craft.Rnd(17, k), 30 + 420 * Craft.Rnd(18, k)),
                            1.5f + 2.5f * Craft.Rnd(19, k),
                            Craft.Fade(Craft.Cream, 0.9f)
                        );
                    Craft.Dot(p, new(620, 230), 120, Craft.Bulb);
                    for (int k = 4; k >= 0; k--)
                        Craft.Dot(p, new(620, 230), 130 + k * 20, Craft.Fade(Craft.Bulb, 0.06f));
                    Moth(p, new(612, 236), 88, Craft.Cream, Craft.Mustard);
                    Ground(p, 500, Craft.Dark(Craft.Plum, 0.4f));
                    foreach (var x in new[] { 170f, 230f, 290f })
                    {
                        Craft.Stroke(p, new(x, 520), new(230 + (x - 230) * 0.7f, 330), Craft.Ink, 11);
                    }
                    Craft.Stroke(p, new(180, 440), new(286, 400), Craft.Ink, 6);
                    Craft.Stroke(p, new(176, 400), new(280, 440), Craft.Ink, 6);
                    Craft.Sign(p, new Rect(156, 210, 148, 126), Craft.Dark(Craft.Teal, 0.3f), 16, 6, null, 0);
                    Craft.Poly(p, stackalloc Vector2[] { new(144, 216), new(230, 150), new(316, 216) });
                    Craft.Fill(p, Craft.Dark(Craft.Tomato, 0.35f));
                    Craft.Line(p, Craft.Ink, 6);
                    break;
            }
        }
    }

    /// <summary>The first bars of Pearl's Tune, on a music box. It slows down at the end, as they do.</summary>
    public sealed class MusicBox
    {
        static readonly (float beat, string note, float pitch)[] tune =
        {
            (0, "pluck_06", 1),
            (1, "pluck_09", 1),
            (3, "pluck_08", 1.0595f),
            (4, "pluck_08", 1),
            (6, "pluck_07", 1),
            (7, "pluck_10", 1),
            (9, "pluck_09", 1),
            (12, "pluck_06", 1),
            (13, "pluck_09", 1),
            (15, "pluck_10", 1),
            (16, "pluck_11", 1),
            (18, "pluck_08", 1),
            (19, "pluck_07", 1),
            (21, "pluck_06", 1),
        };
        float at;
        int next = int.MaxValue;

        public void Start()
        {
            at = -0.6f;
            next = 0;
        }

        public void Stop() => next = int.MaxValue;

        public bool Playing => next < tune.Length;

        public void Tick(float dt)
        {
            if (next >= tune.Length)
                return;
            at += dt * Mathf.Lerp(2.7f, 1.75f, Mathf.Clamp01((at - 12) / 9));
            while (next < tune.Length && at >= tune[next].beat)
            {
                var n = tune[next++];
                Sfx.Play(n.note, null, 0.30f, 2 * n.pitch, 0.002f);
                if (n.beat % 3 == 0)
                    Sfx.Play(n.beat % 6 == 0 ? "pluck_01" : "pluck_04", null, 0.14f, 2, 0.002f);
            }
        }
    }

    /// <summary>A postcard was found: it lands in front of the player, can be turned over and read, and goes into the scrapbook.</summary>
    public sealed class PostcardPage : Board
    {
        CardView card;
        VisualElement holder;
        readonly MusicBox box = new();
        Btn turn;
        Label hint;
        float idle;
        int turns;

        public PostcardPage()
            : base(1200, 800) { }

        protected override void Build(object arg)
        {
            turns = 0;
            idle = 0;
            var id = arg as string ?? Content.Postcards[0].id;
            holder = new VisualElement { pickingMode = PickingMode.Position }
                .At(150, 30, CardView.Wide, CardView.High)
                .In(Stage);
            card = new CardView(id);
            holder.Add(card);
            holder.RegisterCallback<ClickEvent>(_ => Turn());
            card.Turned = () =>
            {
                turn.Words = card.Back ? "THE PICTURE" : "TURN IT OVER";
                hint.text = card.Back ? "Kept in your scrapbook, " + Controls.Name("book") : "";
            };
            turn = Btn.Sign("TURN IT OVER", Turn, Craft.Teal, Craft.Cream, 26);
            turn.Tick = null;
            turn.name = "turn";
            turn.At(232, 676, 350, 78);
            Stage.Add(turn);
            var keep = Btn.Sign("KEEP IT", () => Leave(), Craft.Tomato, Craft.Cream, 26);
            keep.name = "keep";
            keep.At(618, 676, 350, 78);
            Stage.Add(keep);
            hint = Craft.Say("", '7', 19, Craft.Fade(Craft.Cream, 0.85f), TextAnchor.MiddleCenter).At(200, 758, 800, 34);
            Stage.Add(hint);
            int n = S.cards.Count;
            hint.text = n > 0 ? "Postcard " + n + " of " + Content.Postcards.Length : "";
            holder.style.opacity = 0;
            Go(
                0.05f,
                0.62f,
                t =>
                {
                    holder.style.opacity = Mathf.Min(1, t * 3);
                    holder.style.translate = new Translate((1 - t) * 420, (1 - t) * 520);
                    holder.style.rotate = new Rotate(-2 + (1 - t) * 34);
                },
                OutBack
            );
            After(0.35f, () => Sfx.Play("land", null, 0.4f, 1.5f));
            foreach (var b in new VisualElement[] { turn, keep })
            {
                b.style.opacity = 0;
                float w = b == turn ? 0.55f : 0.65f;
                Go(
                    w,
                    0.4f,
                    t =>
                    {
                        b.style.opacity = Mathf.Min(1, t * 2);
                        b.style.translate = new Translate(0, (1 - t) * 70);
                    },
                    OutBack,
                    () => b.style.translate = StyleKeyword.Null
                );
            }
            box.Start();
            Sfx.Duck(0.35f);
        }

        protected override VisualElement First => turn;

        void Turn()
        {
            if (Clock < 0.4f || Leaving)
                return;
            turns++;
            card.Turn();
        }

        protected override void Frame(float dt)
        {
            card.Tick(dt);
            box.Tick(dt);
            idle += dt;
            if (turns == 0 && idle > 2.2f)
            {
                idle = 0;
                Pop(turn, 0.05f);
            }
        }

        public override void Close()
        {
            base.Close();
            box.Stop();
            Sfx.Duck(1);
        }

        public CardView Card => card;

        public void Press() => Turn();
    }
}
