using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Paint, paper, rope and bulbs: everything the panels are drawn with. Vector shapes only, colours as in art/kit.py.</summary>
    public static class Craft
    {
        static Color H(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        public static readonly Color Cream = H("#FFF0D2"),
            Paper = H("#F6E2B8"),
            White = H("#FFFDF6"),
            Mustard = H("#F2B134"),
            Tomato = H("#E2482E"),
            Coral = H("#F47F5C"),
            Teal = H("#1F8F8E"),
            TealDark = H("#14605F"),
            Mint = H("#9AD8BC"),
            Sky = H("#8FD0E0"),
            Pink = H("#F29BB4"),
            Plum = H("#5E2C50"),
            Grape = H("#8B4C86"),
            Navy = H("#25304F"),
            Ink = H("#3A1B36"),
            Wood = H("#A66B43"),
            WoodLight = H("#CB9360"),
            WoodDark = H("#6C4330"),
            Twine = H("#CFA468"),
            TwineDark = H("#9E7442"),
            TwineLight = H("#E8C88E"),
            Chrome = H("#CDD6DA"),
            Steel = H("#8C979E"),
            Brass = H("#D9A441"),
            Leaf = H("#6FA858"),
            Sand = H("#EBC183"),
            Mesa = H("#C95F3F"),
            Bulb = H("#FFD98A"),
            Blue = H("#3E74B8");

        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        public static Color Light(Color c, float k) => Color.Lerp(c, Color.white, k);

        public static Color Dark(Color c, float k) => Color.Lerp(c, new Color(0.11f, 0.05f, 0.14f, c.a), k);

        public static Color Fade(Color c, float a) => new(c.r, c.g, c.b, c.a * a);

        /// <summary>Always the same "random" number 0..1 for the same seed.</summary>
        public static float Rnd(int seed, int i)
        {
            var x = Mathf.Sin(seed * 12.9898f + i * 78.233f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }

        public static Vector2 Turn(float degrees, float r)
        {
            var a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        public static Rect Inset(Rect r, float by) => new(r.x + by, r.y + by, Mathf.Max(0, r.width - 2 * by), Mathf.Max(0, r.height - 2 * by));

        public static Rect Move(Rect r, float x, float y) => new(r.x + x, r.y + y, r.width, r.height);

        // ---- paths ------------------------------------------------------------------------------------------------------------------------
        public static void Round(Painter2D p, Rect r, float k)
        {
            k = Mathf.Min(k, Mathf.Min(r.width, r.height) / 2);
            p.BeginPath();
            if (k < 0.5f)
            {
                p.MoveTo(new(r.x, r.y));
                p.LineTo(new(r.xMax, r.y));
                p.LineTo(new(r.xMax, r.yMax));
                p.LineTo(new(r.x, r.yMax));
                p.ClosePath();
                return;
            }
            p.MoveTo(new(r.x + k, r.y));
            p.ArcTo(new(r.xMax, r.y), new(r.xMax, r.yMax), k);
            p.ArcTo(new(r.xMax, r.yMax), new(r.x, r.yMax), k);
            p.ArcTo(new(r.x, r.yMax), new(r.x, r.y), k);
            p.ArcTo(new(r.x, r.y), new(r.xMax, r.y), k);
            p.ClosePath();
        }

        public static void Poly(Painter2D p, ReadOnlySpan<Vector2> v, bool close = true)
        {
            p.BeginPath();
            p.MoveTo(v[0]);
            for (int i = 1; i < v.Length; i++)
                p.LineTo(v[i]);
            if (close)
                p.ClosePath();
        }

        public static void Fill(Painter2D p, Color c)
        {
            p.fillColor = c;
            p.Fill();
        }

        public static void Line(Painter2D p, Color c, float w)
        {
            p.strokeColor = c;
            p.lineWidth = w;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.Stroke();
        }

        public static void Box(Painter2D p, Rect r, float k, Color fill)
        {
            Round(p, r, k);
            Fill(p, fill);
        }

        public static void Dot(Painter2D p, Vector2 c, float r, Color fill)
        {
            p.BeginPath();
            p.Arc(c, r, 0, 360);
            p.ClosePath();
            Fill(p, fill);
        }

        public static void Dot(Painter2D p, Vector2 c, float r, Color fill, Color line, float w)
        {
            p.BeginPath();
            p.Arc(c, r, 0, 360);
            p.ClosePath();
            Fill(p, fill);
            Line(p, line, w);
        }

        public static void Oval(Painter2D p, Vector2 c, float rx, float ry, Color fill, float turn = 0)
        {
            OvalPath(p, c, rx, ry, turn);
            Fill(p, fill);
        }

        public static void OvalPath(Painter2D p, Vector2 c, float rx, float ry, float turn = 0)
        {
            p.BeginPath();
            var q = Quaternion.Euler(0, 0, turn);
            for (int i = 0; i <= 28; i++)
            {
                var a = i / 28f * Mathf.PI * 2;
                var v = c + (Vector2)(q * new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
                if (i == 0)
                    p.MoveTo(v);
                else
                    p.LineTo(v);
            }
            p.ClosePath();
        }

        public static void Stroke(Painter2D p, Vector2 a, Vector2 b, Color c, float w)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            Line(p, c, w);
        }

        public static void StarPath(Painter2D p, Vector2 c, float r, float inner, int n, float turn)
        {
            p.BeginPath();
            for (int i = 0; i < n * 2; i++)
            {
                var v = c + Turn(turn - 90 + i * 180f / n, i % 2 == 0 ? r : inner);
                if (i == 0)
                    p.MoveTo(v);
                else
                    p.LineTo(v);
            }
            p.ClosePath();
        }

        // ---- things ------------------------------------------------------------------------------------------------------------------------
        /// <summary>A painted board: hard shadow, fat ink outline, a lighter top edge and an inner trim line.</summary>
        public static void Sign(Painter2D p, Rect r, Color fill, float round = 18, float line = 5, Color? trim = null, float drop = 8)
        {
            if (drop > 0)
                Box(p, Move(Inset(r, -line / 2), 0, drop), round + 2, Fade(Ink, 0.45f));
            Box(p, Inset(r, -line / 2), round + line / 2, Ink);
            Box(p, Inset(r, line / 2), round - line / 2, fill);
            if (trim is { } t)
            {
                Round(p, Inset(r, line / 2 + 6), Mathf.Max(2, round - line / 2 - 6));
                Line(p, t, 3);
            }
        }

        /// <summary>Paper cut by hand: no edge is quite straight.</summary>
        public static void Sheet(Painter2D p, Rect r, Color fill, int seed, float drop = 6, float line = 0, float wobble = 2.2f, bool torn = false)
        {
            if (drop > 0)
            {
                SheetPath(p, Move(r, drop * 0.5f, drop), seed, wobble, torn);
                Fill(p, Fade(Ink, 0.30f));
            }
            SheetPath(p, r, seed, wobble, torn);
            Fill(p, fill);
            if (line > 0)
                Line(p, Ink, line);
        }

        static void SheetPath(Painter2D p, Rect r, int seed, float wobble, bool torn)
        {
            p.BeginPath();
            int k = 0;
            void Edge(Vector2 a, Vector2 b, bool rough)
            {
                var d = b - a;
                var n = new Vector2(-d.y, d.x).normalized;
                int steps = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / (rough ? 11 : 90)));
                for (int i = 0; i < steps; i++)
                {
                    var v = a + d * (i / (float)steps) + n * ((Rnd(seed, k) - 0.5f) * (rough ? 9 : wobble * 2));
                    if (k++ == 0)
                        p.MoveTo(v);
                    else
                        p.LineTo(v);
                }
            }
            Vector2 tl = new(r.x, r.y),
                tr = new(r.xMax, r.y),
                br = new(r.xMax, r.yMax),
                bl = new(r.x, r.yMax);
            Edge(tl, tr, false);
            Edge(tr, br, false);
            Edge(br, bl, torn);
            Edge(bl, tl, false);
            p.ClosePath();
        }

        /// <summary>A strip of see-through tape that holds paper down.</summary>
        public static void Tape(Painter2D p, Vector2 c, float turn, float w = 86, float h = 26)
        {
            var q = Quaternion.Euler(0, 0, turn);
            Span<Vector2> v = stackalloc Vector2[4];
            v[0] = c + (Vector2)(q * new Vector3(-w / 2, -h / 2));
            v[1] = c + (Vector2)(q * new Vector3(w / 2, -h / 2));
            v[2] = c + (Vector2)(q * new Vector3(w / 2 - 4, h / 2));
            v[3] = c + (Vector2)(q * new Vector3(-w / 2 + 3, h / 2));
            Poly(p, v);
            Fill(p, new Color(1, 0.96f, 0.78f, 0.72f));
            Stroke(p, v[0], v[1], new Color(1, 1, 1, 0.5f), 1.5f);
        }

        public static void Planks(Painter2D p, Rect r, Color c, int n, int seed, bool upright = false)
        {
            float step = (upright ? r.width : r.height) / n;
            for (int i = 0; i < n; i++)
            {
                var k = Rnd(seed, i);
                var b = upright ? new Rect(r.x + i * step, r.y, step + 0.5f, r.height) : new Rect(r.x, r.y + i * step, r.width, step + 0.5f);
                Box(p, b, 0, Dark(Light(c, 0.05f * k), 0.10f * Rnd(seed, i + 50)));
                for (int g = 0; g < 3; g++)
                {
                    var at = 0.2f + 0.3f * g + 0.12f * Rnd(seed, i * 7 + g);
                    var from = Rnd(seed, i * 5 + g) * 0.5f;
                    var to = from + 0.25f + 0.3f * Rnd(seed, i * 3 + g);
                    Stroke(
                        p,
                        upright ? new(b.x + at * step, b.y + from * b.height) : new(b.x + from * b.width, b.y + at * step),
                        upright ? new(b.x + at * step, b.y + Mathf.Min(1, to) * b.height) : new(b.x + Mathf.Min(1, to) * b.width, b.y + at * step),
                        Fade(Ink, 0.10f),
                        2
                    );
                }
                if (i > 0)
                    Stroke(p, new(b.x, b.y), upright ? new(b.x, b.yMax) : new(b.xMax, b.y), Fade(Ink, 0.42f), 3);
            }
        }

        /// <summary>Two strand rope between two points, hanging through by sag.</summary>
        public static void Rope(Painter2D p, Vector2 a, Vector2 b, float sag, float w, Color? color = null)
        {
            var c = color ?? Twine;
            var m = (a + b) / 2 + Vector2.up * (sag * 2);
            p.BeginPath();
            p.MoveTo(a);
            p.QuadraticCurveTo(m, b);
            Line(p, Ink, w + 5);
            p.BeginPath();
            p.MoveTo(a);
            p.QuadraticCurveTo(m, b);
            Line(p, c, w);
            int n = Mathf.Max(2, (int)(Vector2.Distance(a, b) / (w * 0.75f)));
            for (int i = 1; i < n; i++)
            {
                float t = i / (float)n,
                    s = 1 - t;
                var at = a * (s * s) + m * (2 * s * t) + b * (t * t);
                var d = ((m - a) * (2 * s) + (b - m) * (2 * t)).normalized;
                var side = new Vector2(-d.y, d.x);
                Stroke(p, at + side * (w * 0.40f) - d * (w * 0.28f), at - side * (w * 0.40f) + d * (w * 0.28f), Dark(c, 0.42f), Mathf.Max(1.5f, w * 0.14f));
            }
        }

        public static void Knot(Painter2D p, Vector2 c, float r, Color? color = null)
        {
            var k = color ?? Twine;
            Dot(p, c, r + 2.5f, Ink);
            Dot(p, c, r, k);
            for (int i = -1; i <= 1; i++)
            {
                p.BeginPath();
                p.Arc(c + new Vector2(i * r * 0.5f, -r * 0.2f), r * 0.75f, 20 + i * 10, 120 + i * 10);
                Line(p, Dark(k, 0.4f), Mathf.Max(1.5f, r * 0.14f));
            }
        }

        /// <summary>Marquee bulbs around a rectangle. Every second one is lit, they swap with phase.</summary>
        public static void Bulbs(Painter2D p, Rect r, float gap, float size, int phase)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(r.width / gap)),
                ny = Mathf.Max(1, Mathf.RoundToInt(r.height / gap)),
                k = phase;
            void B(float x, float y)
            {
                var on = (k++ & 1) == 0;
                if (on)
                    Dot(p, new(x, y), size * 1.9f, Fade(Bulb, 0.28f));
                Dot(p, new(x, y), size, on ? Light(Bulb, 0.45f) : Dark(Brass, 0.18f), Ink, 2);
            }
            for (int i = 0; i < nx; i++)
                B(r.x + r.width * i / nx, r.y);
            for (int i = 0; i < ny; i++)
                B(r.xMax, r.y + r.height * i / ny);
            for (int i = 0; i < nx; i++)
                B(r.xMax - r.width * i / nx, r.yMax);
            for (int i = 0; i < ny; i++)
                B(r.x, r.yMax - r.height * i / ny);
        }

        public static void Rays(Painter2D p, Vector2 c, float r, int n, float turn, Color col)
        {
            for (int i = 0; i < n; i++)
            {
                var a = turn + i * 360f / n;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + Turn(a, r));
                p.LineTo(c + Turn(a + 180f / n, r));
                p.ClosePath();
                Fill(p, col);
            }
        }

        /// <summary>Striped canvas with a scalloped lower edge.</summary>
        public static void Awning(Painter2D p, Rect r, int n, Color a, Color b, float lip)
        {
            float w = r.width / n;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                var o = pass == 0 ? 7f : 0;
                p.BeginPath();
                float x = r.x + i * w,
                    y = r.yMax - lip;
                p.MoveTo(new(x, r.y));
                p.LineTo(new(x + w, r.y));
                p.LineTo(new(x + w, y + o));
                p.BezierCurveTo(new(x + w, y + lip * 1.3f + o), new(x, y + lip * 1.3f + o), new(x, y + o));
                p.ClosePath();
                if (pass == 0)
                {
                    Fill(p, Fade(Ink, 0.45f));
                    continue;
                }
                var c = i % 2 == 0 ? a : b;
                Fill(p, c);
                Line(p, Ink, 4);
                Box(p, new Rect(x + 2, r.y, w - 4, (r.height - lip) * 0.42f), 0, Fade(Color.white, 0.14f));
                Box(p, new Rect(x + 2, y - 9, w - 4, 9), 0, Fade(Ink, 0.10f));
            }
            Stroke(p, new(r.x, r.y), new(r.xMax, r.y), Ink, 5);
        }

        /// <summary>A shop tag with a punched hole on its left end.</summary>
        public static void Tag(Painter2D p, Rect r, Color fill, float drop = 4)
        {
            float k = Mathf.Min(r.height * 0.42f, 20);
            void Path(float o)
            {
                p.BeginPath();
                p.MoveTo(new(r.x + k, r.y + o));
                p.LineTo(new(r.xMax - 4, r.y + o));
                p.LineTo(new(r.xMax, r.y + 4 + o));
                p.LineTo(new(r.xMax, r.yMax - 4 + o));
                p.LineTo(new(r.xMax - 4, r.yMax + o));
                p.LineTo(new(r.x + k, r.yMax + o));
                p.LineTo(new(r.x, r.yMax - k + o));
                p.LineTo(new(r.x, r.y + k + o));
                p.ClosePath();
            }
            if (drop > 0)
            {
                Path(drop);
                Fill(p, Fade(Ink, 0.35f));
            }
            Path(0);
            Fill(p, fill);
            Line(p, Ink, 3);
            var h = new Vector2(r.x + k * 0.8f + 2, r.center.y);
            Dot(p, h, k * 0.42f, Dark(fill, 0.25f), Ink, 2.5f);
        }

        /// <summary>A wax crayon stroke, scrubbed back and forth.</summary>
        public static void Crayon(Painter2D p, Vector2 a, Vector2 b, Color c, int seed, float w = 6)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                p.BeginPath();
                int n = Mathf.Max(3, (int)(Vector2.Distance(a, b) / 26));
                var side = new Vector2(-(b - a).y, (b - a).x).normalized;
                for (int i = 0; i <= n; i++)
                {
                    var v = Vector2.Lerp(a, b, i / (float)n) + side * ((Rnd(seed + pass * 31, i) - 0.5f) * w * 0.9f + (pass == 0 ? -1 : 1) * w * 0.18f);
                    if (i == 0)
                        p.MoveTo(v);
                    else
                        p.LineTo(v);
                }
                Line(p, Fade(c, pass == 0 ? 0.75f : 0.45f), w * (pass == 0 ? 0.62f : 0.9f));
            }
        }

        public static void Paw(Painter2D p, Vector2 c, float r, Color col)
        {
            Oval(p, c + new Vector2(0, r * 0.28f), r * 0.56f, r * 0.46f, col);
            for (int i = 0; i < 4; i++)
            {
                float a = -146 + i * 37.5f;
                Oval(p, c + Turn(a, r * 0.74f) + new Vector2(0, r * 0.24f), r * 0.20f, r * 0.27f, col, (i - 1.5f) * 16);
            }
        }

        /// <summary>A prize rosette.</summary>
        public static void Rosette(Painter2D p, Vector2 c, float r, Color a, Color b, Color mid, float turn = 0)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Span<Vector2> v = stackalloc Vector2[5];
                v[0] = c + new Vector2(s * r * 0.10f, r * 0.4f);
                v[1] = c + new Vector2(s * r * 0.62f, r * 0.45f);
                v[2] = c + new Vector2(s * r * 0.78f, r * 1.72f);
                v[3] = c + new Vector2(s * r * 0.50f, r * 1.50f);
                v[4] = c + new Vector2(s * r * 0.24f, r * 1.78f);
                Poly(p, v);
                Fill(p, s < 0 ? Dark(a, 0.16f) : a);
                Line(p, Ink, Mathf.Max(2, r * 0.07f));
            }
            StarPath(p, c, r * 1.06f, r * 0.88f, 16, turn);
            Fill(p, a);
            Line(p, Ink, Mathf.Max(2, r * 0.07f));
            for (int i = 0; i < 16; i++)
                Stroke(p, c + Turn(turn - 90 + i * 22.5f, r * 0.98f), c + Turn(turn - 90 + i * 22.5f, r * 0.62f), Fade(Ink, 0.25f), Mathf.Max(1, r * 0.04f));
            Dot(p, c, r * 0.64f, b, Ink, Mathf.Max(2, r * 0.06f));
            Dot(p, c, r * 0.50f, mid);
        }

        /// <summary>The ball of twine as a little emblem.</summary>
        public static void Yarn(Painter2D p, Vector2 c, float r, Color col, float line = 3)
        {
            Dot(p, c, r, col, Ink, line);
            var d = Dark(col, 0.32f);
            for (int i = -2; i <= 2; i++)
            {
                var o = Turn(35, r * 0.34f * i);
                var half = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(0.34f * i, 2))) * r * 0.82f;
                var n = Turn(125, 1);
                p.BeginPath();
                p.MoveTo(c + o - n * half);
                p.QuadraticCurveTo(c + o * 1.25f, c + o + n * half);
                Line(p, d, Mathf.Max(1.2f, r * 0.07f));
            }
            p.BeginPath();
            p.Arc(c + Turn(20, r * 0.15f), r * 0.62f, 190, 320);
            Line(p, Light(col, 0.30f), Mathf.Max(1.2f, r * 0.08f));
            p.BeginPath();
            p.Arc(c + Turn(200, r * 0.10f), r * 0.50f, 20, 130);
            Line(p, d, Mathf.Max(1.2f, r * 0.07f));
        }

        public static void Coin(Painter2D p, Vector2 c, float r, float squash = 1)
        {
            Oval(p, c, (r + 2) * squash + 1, r + 2, Ink);
            Oval(p, c, r * squash, r, Brass);
            Oval(p, c + new Vector2(-r * 0.06f * squash, -r * 0.08f), r * 0.80f * squash, r * 0.80f, Mustard);
            if (squash > 0.4f)
                Oval(p, c, r * 0.36f * squash, r * 0.36f, Dark(Brass, 0.22f));
        }

        // ---- light ---------------------------------------------------------------------------------------------------------------------------
        static Texture2D soft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => soft = null;

        /// <summary>A round spot that fades out to nothing.</summary>
        public static Texture2D Soft
        {
            get
            {
                if (soft)
                    return soft;
                const int n = 64;
                soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Soft spot", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    float x = (i % n + 0.5f) / n * 2 - 1,
                        y = (i / n + 0.5f) / n * 2 - 1,
                        k = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
                    px[i] = new Color32(255, 255, 255, (byte)(255 * k * k * (3 - 2 * k)));
                }
                soft.SetPixels32(px);
                soft.Apply(false, true);
                return soft;
            }
        }

        /// <summary>A pool of light.</summary>
        public static VisualElement Glow(Color c)
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore };
            v.style.backgroundImage = new StyleBackground(Soft);
            v.style.unityBackgroundImageTintColor = c;
            v.style.position = Position.Absolute;
            return v;
        }

        // ---- words ---------------------------------------------------------------------------------------------------------------------------
        /// <summary>b = Bungee, p = Pacifico, 5 7 9 = Overpass from light to heavy, i = Overpass leaning like handwriting.</summary>
        public static Label Say(string text, char font, float size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("k-" + font);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityTextAlign = align;
            l.style.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            return l;
        }

        /// <summary>Puts an element at a fixed place of its parent.</summary>
        public static T At<T>(this T e, float x, float y, float w = float.NaN, float h = float.NaN, float turn = 0)
            where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            if (!float.IsNaN(w))
                e.style.width = w;
            if (!float.IsNaN(h))
                e.style.height = h;
            if (turn != 0)
                e.style.rotate = new Rotate(turn);
            return e;
        }

        /// <summary>Makes a text shrink until it fits its box.</summary>
        public static Label Fit(this Label l, float smallest)
        {
            l.style.unityTextAutoSize = new TextAutoSize(TextAutoSizeMode.BestFit, smallest, l.style.fontSize.value);
            return l;
        }

        public static T In<T>(this T e, VisualElement parent)
            where T : VisualElement
        {
            parent.Add(e);
            return e;
        }

        public static void Set(this VisualElement e, float x, float y, float scale = 1, float turn = float.NaN)
        {
            e.style.translate = new Translate(x, y);
            e.style.scale = new Scale(new Vector2(scale, scale));
            if (!float.IsNaN(turn))
                e.style.rotate = new Rotate(turn);
        }
    }

    /// <summary>Something drawn with vectors.</summary>
    public sealed class Drawn : VisualElement
    {
        public Action<Painter2D, Rect> Draw;

        public Drawn(Action<Painter2D, Rect> draw)
        {
            Draw = draw;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += c =>
            {
                var r = new Rect(0, 0, layout.width, layout.height);
                if (r.width > 0 && r.height > 0)
                    Draw?.Invoke(c.painter2D, r);
            };
        }
    }

    /// <summary>A button that paints its own face and knows whether it is hovered, pressed or focused. With a mouse, a finger, keys or a pad.</summary>
    public sealed class Btn : Button
    {
        public Action<Painter2D, Rect, Btn> Face;
        public bool Hot { get; private set; }
        public bool Down { get; private set; }
        public bool Focused { get; private set; }

        /// <summary>Shape of the focus ring: its corner radius and its distance.</summary>
        public float RingRound = 18,
            RingGap = 7;
        public string Tick = "ui_tick";
        public Action Focus_;

        public Btn(Action act, Action<Painter2D, Rect, Btn> face = null)
        {
            RemoveFromClassList("unity-button");
            RemoveFromClassList("unity-text-element");
            AddToClassList("k-btn");
            text = "";
            focusable = true;
            Face = face;
            if (act != null)
                clicked += () =>
                {
                    if (Tick != null)
                        Sfx.Play(Tick, null, 0.6f);
                    act();
                };
            RegisterCallback<PointerEnterEvent>(_ =>
            {
                Hot = true;
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerLeaveEvent>(_ =>
            {
                Hot = Down = false;
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerDownEvent>(
                _ =>
                {
                    Down = true;
                    MarkDirtyRepaint();
                },
                TrickleDown.TrickleDown
            );
            RegisterCallback<PointerUpEvent>(
                _ =>
                {
                    Down = false;
                    MarkDirtyRepaint();
                },
                TrickleDown.TrickleDown
            );
            RegisterCallback<PointerCancelEvent>(_ =>
            {
                Down = Hot = false;
                MarkDirtyRepaint();
            });
            RegisterCallback<FocusEvent>(_ =>
            {
                Focused = true;
                if (Board.Nav)
                    Sfx.Play("ui_tick", null, 0.25f, 1.3f);
                Focus_?.Invoke();
                MarkDirtyRepaint();
            });
            RegisterCallback<BlurEvent>(_ =>
            {
                Focused = false;
                MarkDirtyRepaint();
            });
            generateVisualContent += c =>
            {
                var r = new Rect(0, 0, layout.width, layout.height);
                if (r.width <= 0)
                    return;
                var p = c.painter2D;
                Face?.Invoke(p, r, this);
                if (!Focused || !Board.Nav)
                    return;
                var ring = Craft.Inset(r, -RingGap);
                Craft.Round(p, ring, RingRound);
                Craft.Line(p, Craft.Ink, 9);
                Craft.Round(p, ring, RingRound);
                Craft.Line(p, Craft.Bulb, 5);
            };
        }

        /// <summary>A chunky painted sign to press, with a thick lower edge.</summary>
        public static Btn Sign(string words, Action act, Color fill, Color text, float size = 26, float round = 16)
        {
            Btn b = null;
            b = new Btn(act, (p, r, me) =>
            {
                const float deep = 8;
                var up = me.Down ? 5 : 0;
                var on = me.enabledInHierarchy;
                var f = on
                    ? me.Hot
                        ? Craft.Light(fill, 0.12f)
                        : fill
                    : Craft.Mix(fill, Craft.Steel, 0.65f);
                Craft.Box(p, Craft.Move(Craft.Inset(r, -3), 0, 5), round + 3, Craft.Fade(Craft.Ink, 0.35f));
                Craft.Box(p, Craft.Inset(r, -3), round + 3, Craft.Ink);
                Craft.Box(p, r, round, Craft.Dark(f, 0.38f));
                var top = new Rect(r.x, r.y + up, r.width, r.height - deep);
                Craft.Box(p, top, round, f);
                Craft.Round(p, Craft.Inset(top, 5), round - 4);
                Craft.Line(p, Craft.Fade(Craft.Light(f, 0.6f), 0.55f), 2);
            });
            var l = Craft.Say(words, 'b', size, text, TextAnchor.MiddleCenter);
            l.AddToClassList("k-face");
            l.name = "words";
            b.Add(l);
            b.RingRound = round + 8;
            return b;
        }

        public string Words
        {
            set
            {
                var l = this.Q<Label>("words");
                if (l != null)
                    l.text = value;
            }
        }
    }

    /// <summary>Coins, steam and scraps that fly over a panel. One element, no garbage.</summary>
    public sealed class Spray : VisualElement
    {
        public enum Kind : byte
        {
            Coin,
            Scrap,
            Steam,
            Spark,
            Crumb,
            Heart,
        }

        struct Bit
        {
            public Vector2 p,
                v;
            public float turn,
                spin,
                age,
                life,
                size,
                grow,
                pull;
            public Vector2 to;
            public Color c;
            public Kind kind;
            public bool aim;
        }

        readonly Bit[] bits = new Bit[260];
        int count;
        public Action Landed;

        public Spray()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            generateVisualContent += Draw;
        }

        public void Clean()
        {
            count = 0;
            MarkDirtyRepaint();
        }

        ref Bit New()
        {
            if (count < bits.Length)
                count++;
            else
                Array.Copy(bits, 1, bits, 0, count - 1);
            bits[count - 1] = default;
            return ref bits[count - 1];
        }

        static float R(float a, float b) => UnityEngine.Random.Range(a, b);

        /// <summary>Coins leave a, arc up and land in b.</summary>
        public void Coins(Vector2 a, Vector2 b, int n)
        {
            for (int i = 0; i < n; i++)
            {
                ref var k = ref New();
                k.kind = Kind.Coin;
                k.p = a + new Vector2(R(-18, 18), R(-10, 10));
                k.v = new Vector2(R(-260, 260), R(-520, -180));
                k.to = b;
                k.aim = true;
                k.life = 1.6f;
                k.age = -i * 0.035f;
                k.size = R(9, 13);
                k.turn = R(0, 6);
                k.spin = R(8, 16);
            }
        }

        public void Confetti(Vector2 at, int n, float power = 620)
        {
            for (int i = 0; i < n; i++)
            {
                ref var k = ref New();
                k.kind = Kind.Scrap;
                k.p = at;
                var a = R(-170, -10);
                k.v = Craft.Turn(a, R(0.35f, 1) * power);
                k.life = R(0.9f, 1.7f);
                k.size = R(7, 13);
                k.turn = R(0, 6);
                k.spin = R(-9, 9);
                k.c = Loose.ColorOf(Mat.Wool, UnityEngine.Random.Range(0, 8));
            }
        }

        public void Sparks(Vector2 at, int n, Color c, float power = 420, float size = 9)
        {
            for (int i = 0; i < n; i++)
            {
                ref var k = ref New();
                k.kind = Kind.Spark;
                k.p = at;
                k.v = Craft.Turn(i * 360f / n + R(-12, 12), R(0.5f, 1) * power);
                k.life = R(0.35f, 0.7f);
                k.size = R(0.6f, 1.2f) * size;
                k.c = c;
            }
        }

        public void Crumbs(Vector2 at, int n, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                ref var k = ref New();
                k.kind = Kind.Crumb;
                k.p = at + new Vector2(R(-40, 40), R(-20, 20));
                k.v = new Vector2(R(-260, 260), R(-380, -90));
                k.life = R(0.5f, 0.9f);
                k.size = R(3, 7);
                k.c = Craft.Dark(c, R(0, 0.25f));
            }
        }

        public void Hearts(Vector2 at, int n, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                ref var k = ref New();
                k.kind = Kind.Heart;
                k.p = at + new Vector2(R(-50, 50), R(-20, 20));
                k.v = new Vector2(R(-40, 40), R(-190, -90));
                k.age = -i * 0.07f;
                k.life = R(0.9f, 1.4f);
                k.size = R(10, 17);
                k.turn = R(-0.4f, 0.4f);
                k.c = c;
            }
        }

        public void Steam(Vector2 at, float size, float strength = 1)
        {
            ref var k = ref New();
            k.kind = Kind.Steam;
            k.p = at + new Vector2(R(-14, 14), 0);
            k.v = new Vector2(R(-12, 12), R(-64, -40));
            k.life = R(1.5f, 2.3f);
            k.size = size * R(0.7f, 1.1f);
            k.grow = size * 0.9f;
            k.spin = R(0, 6);
            k.c = new Color(1, 1, 1, 0.20f * strength);
        }

        public void Tick(float dt)
        {
            if (count == 0)
                return;
            for (int i = count - 1; i >= 0; i--)
            {
                ref var k = ref bits[i];
                k.age += dt;
                if (k.age < 0)
                    continue;
                if (k.age > k.life)
                {
                    if (k.aim)
                        Landed?.Invoke();
                    bits[i] = bits[--count];
                    continue;
                }
                k.turn += k.spin * dt;
                if (k.aim)
                {
                    k.pull += dt * 5200;
                    var d = k.to - k.p;
                    var m = d.magnitude;
                    if (m < 26 && k.age > 0.2f)
                    {
                        Landed?.Invoke();
                        bits[i] = bits[--count];
                        continue;
                    }
                    k.v += d / Mathf.Max(m, 1) * (k.pull * dt);
                    k.v *= Mathf.Exp(-3.2f * dt);
                }
                else if (k.kind is Kind.Steam)
                {
                    k.v.x += Mathf.Sin(k.age * 2.4f + k.spin) * 26 * dt;
                    k.size += k.grow * dt;
                }
                else if (k.kind is Kind.Heart)
                    k.v *= Mathf.Exp(-0.9f * dt);
                else if (k.kind is Kind.Spark)
                    k.v *= Mathf.Exp(-5f * dt);
                else
                {
                    k.v.y += 1250 * dt;
                    k.v *= Mathf.Exp(-1.1f * dt);
                }
                k.p += k.v * dt;
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D;
            int steam = 0;
            for (int i = 0; i < count; i++)
            {
                ref var k = ref bits[i];
                if (k.age < 0)
                    continue;
                var left = 1 - k.age / k.life;
                switch (k.kind)
                {
                    case Kind.Coin:
                        Craft.Coin(p, k.p, k.size, Mathf.Max(0.15f, Mathf.Abs(Mathf.Cos(k.turn))));
                        break;
                    case Kind.Scrap:
                    {
                        var s = k.size * Mathf.Min(1, left * 4);
                        var a = Craft.Turn(k.turn * Mathf.Rad2Deg, s);
                        var b = new Vector2(-a.y, a.x) * (0.55f * Mathf.Abs(Mathf.Cos(k.turn * 1.7f)) + 0.08f);
                        p.BeginPath();
                        p.MoveTo(k.p - a - b);
                        p.LineTo(k.p + a - b);
                        p.LineTo(k.p + a + b);
                        p.LineTo(k.p - a + b);
                        p.ClosePath();
                        Craft.Fill(p, k.c);
                        break;
                    }
                    case Kind.Steam:
                        steam++;
                        break;
                    case Kind.Spark:
                        Craft.StarPath(p, k.p, k.size * (0.4f + left), k.size * 0.35f * left, 4, k.age * 200);
                        Craft.Fill(p, k.c);
                        break;
                    case Kind.Crumb:
                        Craft.Dot(p, k.p, k.size * Mathf.Min(1, left * 3), k.c);
                        break;
                    case Kind.Heart:
                    {
                        var s = k.size * Mathf.Min(1, k.age * 6) * Mathf.Min(1, left * 4);
                        var w = Mathf.Sin(k.age * 5 + k.turn * 9) * 6;
                        var o = k.p + new Vector2(w, 0);
                        p.BeginPath();
                        p.MoveTo(o + new Vector2(0, s));
                        p.BezierCurveTo(o + new Vector2(-s * 1.5f, -s * 0.1f), o + new Vector2(-s * 0.7f, -s * 1.1f), o + new Vector2(0, -s * 0.35f));
                        p.BezierCurveTo(o + new Vector2(s * 0.7f, -s * 1.1f), o + new Vector2(s * 1.5f, -s * 0.1f), o + new Vector2(0, s));
                        p.ClosePath();
                        Craft.Fill(p, k.c);
                        break;
                    }
                }
            }
            if (steam == 0)
                return;
            c.AllocateTempMesh(steam * 4, steam * 6, out var v, out var t);
            int n = 0;
            for (int i = 0; i < count && n < steam; i++)
            {
                ref var k = ref bits[i];
                if (k.kind != Kind.Steam || k.age < 0)
                    continue;
                float left = 1 - k.age / k.life,
                    s = k.size * 2.1f;
                Color32 tint = Craft.Fade(k.c, Mathf.Min(1, k.age * 2.5f) * Mathf.Min(1, left * 1.6f));
                int a = n * 4,
                    b = n * 6;
                for (int q = 0; q < 4; q++)
                {
                    float x = q is 1 or 2 ? 1 : 0,
                        y = q > 1 ? 1 : 0;
                    v[a + q] = new Vertex
                    {
                        position = new Vector3(k.p.x + (x * 2 - 1) * s, k.p.y + (y * 2 - 1) * s, Vertex.nearZ),
                        tint = tint,
                        uv = new Vector2(x, 1 - y),
                    };
                }
                t[b] = (ushort)a;
                t[b + 1] = (ushort)(a + 1);
                t[b + 2] = (ushort)(a + 2);
                t[b + 3] = (ushort)a;
                t[b + 4] = (ushort)(a + 2);
                t[b + 5] = (ushort)(a + 3);
                n++;
            }
            c.DrawMesh(v, t, Craft.Soft, TextureOptions.SkipDynamicAtlas);
        }
    }

    /// <summary>
    /// A panel of fixed size in the middle of the screen, scaled down when the screen is small. Everything on it is built anew in Build each time it opens, so no state can be left over.
    /// Brings the parts all boards share: small animations (Go), flying bits, one way out for Esc, B and the cross, and the keyboard and pad focus.
    /// </summary>
    public abstract class Board : Page
    {
        /// <summary>The player steers with keys or a pad: show where the focus is.</summary>
        public static bool Nav;

        /// <summary>The board that is open now.</summary>
        public static Board Shown { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Nav = false;
            Shown = null;
        }

        protected readonly VisualElement Back = new() { pickingMode = PickingMode.Position },
            Stage = new() { pickingMode = PickingMode.Ignore };
        protected readonly Spray Bits = new();
        protected readonly float W,
            H;
        protected float Clock;
        protected bool Alive { get; private set; }
        protected static SaveData S => Game.I.Save;
        protected static Econ E => Game.I.Econ;

        sealed class Move
        {
            public float wait,
                time,
                t;
            public Func<float, float> ease;
            public Action<float> step;
            public Action done;
        }

        readonly List<Move> moves = new();
        float leave = -1;
        VisualElement last;

        protected Board(float w, float h)
        {
            W = w;
            H = h;
            Root.AddToClassList("k-board");
            var s = Resources.Load<StyleSheet>("UI/Panels");
            if (s)
                Root.styleSheets.Add(s);
            Back.AddToClassList("k-back");
            Root.Add(Back);
            Stage.AddToClassList("k-stage");
            Stage.style.width = w;
            Stage.style.height = h;
            Root.Add(Stage);
            Root.RegisterCallback<GeometryChangedEvent>(_ => FitScreen());
            Root.RegisterCallback<NavigationMoveEvent>(Steer);
        }

        readonly List<Btn> near = new();

        /// <summary>Arrow keys and the stick go to the nearest button that way. What is in line counts more than what is close, and no button can be left out on its own.</summary>
        void Steer(NavigationMoveEvent e)
        {
            if (
                e.target is not VisualElement from
                || e.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous or NavigationMoveEvent.Direction.None
            )
                return;
            var a = from.worldBound;
            bool flat = e.direction is NavigationMoveEvent.Direction.Left or NavigationMoveEvent.Direction.Right;
            float sign = e.direction is NavigationMoveEvent.Direction.Right or NavigationMoveEvent.Direction.Down ? 1 : -1;
            Btn best = null;
            float least = float.MaxValue;
            near.Clear();
            Root.Query<Btn>().ToList(near);
            foreach (var b in near)
            {
                if (b == from || !b.enabledInHierarchy || !b.canGrabFocus || b.resolvedStyle.opacity < 0.3f)
                    continue;
                var r = b.worldBound;
                float way = sign * (flat ? r.center.x - a.center.x : r.center.y - a.center.y);
                if (way < 4 * Fit)
                    continue;
                float gap = Mathf.Max(
                        0,
                        flat
                            ? sign > 0
                                ? r.xMin - a.xMax
                                : a.xMin - r.xMax
                            : sign > 0
                                ? r.yMin - a.yMax
                                : a.yMin - r.yMax
                    ),
                    off = Mathf.Max(0, flat ? Mathf.Max(r.yMin - a.yMax, a.yMin - r.yMax) : Mathf.Max(r.xMin - a.xMax, a.xMin - r.xMax)),
                    bend = Mathf.Abs(flat ? r.center.y - a.center.y : r.center.x - a.center.x);
                if (off > 0 && way < off * 0.12f)
                    continue;
                var cost = gap + off * 2.4f + bend * 0.25f;
                if (cost < least)
                {
                    least = cost;
                    best = b;
                }
            }
            near.Clear();
            Root.focusController?.IgnoreEvent(e);
            e.StopPropagation();
            best?.Focus();
        }

        /// <summary>Puts everything on Stage (and Back, for pictures that fill the screen).</summary>
        protected abstract void Build(object arg);

        /// <summary>Every frame while open.</summary>
        protected virtual void Frame(float dt) { }

        /// <summary>What the pad and the keys start on.</summary>
        protected virtual VisualElement First => null;

        /// <summary>Esc and B: close something small first, then return true.</summary>
        protected virtual bool Step() => false;

        protected virtual void Enter()
        {
            Stage.style.opacity = 0;
            Go(
                0,
                0.32f,
                t =>
                {
                    Stage.style.opacity = Mathf.Min(1, t * 1.6f);
                    Stage.style.translate = new Translate(0, (1 - t) * 70);
                },
                OutBack
            );
        }

        public sealed override void Open(object arg)
        {
            moves.Clear();
            Clock = 0;
            leave = -1;
            Back.Clear();
            Back.style.opacity = 1;
            Stage.Clear();
            Stage.style.opacity = 1;
            Stage.style.translate = new Translate(0, 0);
            Bits.Clean();
            Bits.Landed = null;
            Alive = true;
            Shown = this;
            FitScreen();
            Build(arg);
            FitScreen();
            Stage.Add(Bits);
            Enter();
            last = null;
            Root.schedule.Execute(() =>
                {
                    if (Alive)
                        First?.Focus();
                })
                .ExecuteLater(30);
        }

        public override void Close()
        {
            Alive = false;
            if (Shown == this)
                Shown = null;
            moves.Clear();
            Stage.Clear();
            Back.Clear();
            Bits.Clean();
        }

        /// <summary>Goes away with a little movement. then runs after the panel has closed.</summary>
        protected void Leave(Action then = null)
        {
            if (leave >= 0 || !Alive)
                return;
            leave = 0;
            Go(
                0,
                0.14f,
                t =>
                {
                    Stage.style.opacity = 1 - t;
                    Stage.style.translate = new Translate(0, t * 46);
                    Back.style.opacity = 1 - t * 0.6f;
                },
                InQuad,
                () =>
                {
                    Ui.Close();
                    then?.Invoke();
                }
            );
        }

        protected bool Leaving => leave >= 0;

        /// <summary>How much bigger than designed the Stage is on this screen.</summary>
        protected float Fit { get; private set; } = 1;

        /// <summary>The screen has another size (also called once after Build): place what hangs on Back.</summary>
        protected virtual void Sized(float w, float h) { }

        void FitScreen()
        {
            float w = Root.layout.width,
                h = Root.layout.height;
            if (!(w > 10) || !(h > 10))
                return;
            var safe = Screen.safeArea;
            float sw = Mathf.Max(1, Screen.width),
                sh = Mathf.Max(1, Screen.height),
                l = Mathf.Clamp01(safe.x / sw),
                r = Mathf.Clamp01(1 - safe.xMax / sw),
                t = Mathf.Clamp01(1 - safe.yMax / sh),
                b = Mathf.Clamp01(safe.y / sh);
            float fw = w * (1 - l - r),
                fh = h * (1 - t - b),
                k = Mathf.Min(1.15f, Mathf.Min((fw - 12) / (W + 20), (fh - 8) / (H + 40)));
            Stage.style.left = w * l + (fw - W) / 2;
            Stage.style.top = h * t + (fh - H) / 2;
            Stage.style.scale = new Scale(new Vector2(k, k));
            Fit = k;
            Sized(w, h);
        }

        // ---- small animations ----------------------------------------------------------------------------------------------------------------
        public static float Lin(float t) => t;

        public static float InQuad(float t) => t * t;

        public static float OutCubic(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        public static float Smooth(float t) => t * t * (3 - 2 * t);

        public static float OutBack(float t)
        {
            const float c = 1.9f;
            var k = t - 1;
            return 1 + (c + 1) * k * k * k + c * k * k;
        }

        public static float OutElastic(float t) =>
            t <= 0 ? 0
            : t >= 1 ? 1
            : Mathf.Pow(2, -9 * t) * Mathf.Sin((t * 9 - 0.75f) * 2.0944f) + 1;

        public static float OutBounce(float t)
        {
            if (t < 0.45f)
                return t * t / 0.2025f;
            if (t < 0.75f)
            {
                var k = (t - 0.6f) / 0.15f;
                return 1 - 0.16f * (1 - k * k);
            }
            var m = (t - 0.875f) / 0.125f;
            return 1 - 0.04f * (1 - m * m);
        }

        /// <summary>Calls step with 0..1 (bent by ease) over time, after wait. Everything stops when the panel closes.</summary>
        protected void Go(float wait, float time, Action<float> step, Func<float, float> ease = null, Action done = null) =>
            moves.Add(
                new Move
                {
                    wait = wait,
                    time = Mathf.Max(time, 0.001f),
                    step = step,
                    ease = ease ?? OutCubic,
                    done = done,
                }
            );

        protected void After(float wait, Action act) => Go(wait, 0.001f, null, null, act);

        /// <summary>A quick squash that settles again.</summary>
        protected void Pop(VisualElement e, float by = 0.14f, float wait = 0) =>
            Go(
                wait,
                0.45f,
                t =>
                {
                    var k = Mathf.Sin(t * Mathf.PI * 3) * (1 - t) * by;
                    e.style.scale = new Scale(new Vector2(1 + k, 1 - k * 0.7f));
                },
                Lin
            );

        /// <summary>No.</summary>
        protected void Shake(VisualElement e, float by = 10) => Go(0, 0.34f, t => e.style.translate = new Translate(Mathf.Sin(t * 26) * by * (1 - t), 0), Lin);

        /// <summary>A rubber stamp comes down hard.</summary>
        protected void Slam(VisualElement e, float turn, float wait = 0, Action hit = null)
        {
            e.style.opacity = 0;
            Go(
                wait,
                0.13f,
                t =>
                {
                    e.style.opacity = t;
                    var k = Mathf.Lerp(2.6f, 1, t);
                    e.style.scale = new Scale(new Vector2(k, k));
                    e.style.rotate = new Rotate(turn - 8 * (1 - t));
                },
                InQuad,
                hit
            );
        }

        /// <summary>Where the middle of an element is on the Stage.</summary>
        protected Vector2 Spot(VisualElement e)
        {
            var b = e.worldBound;
            return Stage.WorldToLocal(b.center);
        }

        public sealed override void Tick(float dt)
        {
            if (!Alive)
                return;
            Clock += dt;
            if (Wants() && leave < 0 && !Step() && CanLeave)
                Leave();
            for (int i = 0; i < moves.Count && Alive; i++)
            {
                var m = moves[i];
                if (m.wait > 0)
                {
                    m.wait -= dt;
                    if (m.wait > 0)
                        continue;
                }
                m.t = Mathf.Min(1, m.t + dt / m.time);
                m.step?.Invoke(m.t >= 1 ? 1 : m.ease(m.t));
                if (m.t < 1)
                    continue;
                if (!Alive)
                    return;
                moves.RemoveAt(i--);
                m.done?.Invoke();
            }
            if (!Alive)
                return;
            Bits.Tick(dt);
            Frame(dt);
        }

        /// <summary>Watches which way the player steers. True when Esc, B or Start was pressed.</summary>
        bool Wants()
        {
            bool out_ = Controls.PauseDown;
            var was = Nav;
            bool moved = false;
            if (!Controls.BotOn)
            {
                var k = Keyboard.current;
                var g = Gamepad.current;
                var m = Mouse.current;
                var t = Touchscreen.current;
                if (
                    k != null
                    && (
                        k.upArrowKey.wasPressedThisFrame
                        || k.downArrowKey.wasPressedThisFrame
                        || k.leftArrowKey.wasPressedThisFrame
                        || k.rightArrowKey.wasPressedThisFrame
                        || k.tabKey.wasPressedThisFrame
                        || k.enterKey.wasPressedThisFrame
                        || k.wKey.wasPressedThisFrame
                        || k.aKey.wasPressedThisFrame
                        || k.sKey.wasPressedThisFrame
                        || k.dKey.wasPressedThisFrame
                    )
                )
                    moved = true;
                if (g != null)
                {
                    if (g.dpad.ReadValue().sqrMagnitude > 0.2f || g.leftStick.ReadValue().sqrMagnitude > 0.2f || g.buttonSouth.wasPressedThisFrame)
                        moved = true;
                    if (g.buttonEast.wasPressedThisFrame)
                        out_ = true;
                }
                if (moved)
                    Nav = true;
                else if (m != null && m.delta.ReadValue().sqrMagnitude > 16 || t != null && t.primaryTouch.press.wasPressedThisFrame)
                    Nav = false;
            }
            var now = Root.focusController?.focusedElement as VisualElement;
            if (now != null && Root.Contains(now))
                last = now;
            else if (moved)
            {
                if (last != null && last.panel != null && last.enabledInHierarchy)
                    last.Focus();
                else
                    First?.Focus();
            }
            if (was != Nav)
                now?.MarkDirtyRepaint();
            return out_;
        }

        /// <summary>Shoulder buttons, Q and E or Page Up and Page Down: the next page or shelf.</summary>
        protected static int Flip()
        {
            if (Controls.BotOn)
                return Controls.Cycle;
            var k = Keyboard.current;
            var g = Gamepad.current;
            int d = 0;
            if (k != null)
            {
                if (k.eKey.wasPressedThisFrame || k.pageDownKey.wasPressedThisFrame)
                    d = 1;
                if (k.qKey.wasPressedThisFrame || k.pageUpKey.wasPressedThisFrame)
                    d = -1;
            }
            if (g != null)
            {
                if (g.rightShoulder.wasPressedThisFrame)
                    d = 1;
                if (g.leftShoulder.wasPressedThisFrame)
                    d = -1;
            }
            return d;
        }

        // ---- parts ----------------------------------------------------------------------------------------------------------------------------------
        /// <summary>The round cross in the corner.</summary>
        protected Btn Cross(float x, float y) =>
            new Btn(
                () =>
                {
                    if (!Step())
                        Leave();
                },
                (p, r, b) =>
                {
                    var c = r.center;
                    var m = r.width / 2;
                    Craft.Dot(p, c + new Vector2(0, 5), m + 2, Craft.Fade(Craft.Ink, 0.4f));
                    Craft.Dot(p, c, m, b.Hot ? Craft.Coral : Craft.Tomato, Craft.Ink, 5);
                    Craft.Dot(p, c, m - 7, Craft.Fade(Color.white, 0.10f));
                    var k = m * 0.36f;
                    Craft.Stroke(p, c + new Vector2(-k, -k), c + new Vector2(k, k), Craft.Cream, 8);
                    Craft.Stroke(p, c + new Vector2(k, -k), c + new Vector2(-k, k), Craft.Cream, 8);
                }
            )
            {
                RingRound = 40,
                name = "cross",
            }.At(x, y, 58, 58);

        /// <summary>Words pressed on with a rubber stamp.</summary>
        protected static VisualElement Stamp(string words, Color c, float size, float w, float h, float turn, Color? paper = null)
        {
            var s = new Drawn(
                (p, r) =>
                {
                    if (paper is { } back)
                    {
                        Craft.Box(p, Craft.Move(r, 0, 4), 12, Craft.Fade(Craft.Ink, 0.25f));
                        Craft.Box(p, r, 12, back);
                    }
                    Craft.Round(p, Craft.Inset(r, 4), 10);
                    Craft.Line(p, c, 5);
                    Craft.Round(p, Craft.Inset(r, 11), 6);
                    Craft.Line(p, Craft.Fade(c, 0.8f), 2);
                    for (int i = 0; i < 16; i++)
                        Craft.Dot(
                            p,
                            new Vector2(r.width * Craft.Rnd((int)w, i), r.height * (i % 2 == 0 ? 0.04f : 0.96f) + 6 * Craft.Rnd(3, i) - 3),
                            1 + 2.2f * Craft.Rnd(7, i),
                            new Color(1, 0.94f, 0.82f, 0.8f)
                        );
                }
            );
            s.style.width = w;
            s.style.height = h;
            s.style.rotate = new Rotate(turn);
            s.AddToClassList("k-stamp");
            s.Add(Craft.Say(words, 'b', size, c, TextAnchor.MiddleCenter).At(0, 0, w, h));
            return s;
        }
    }

    /// <summary>Somebody from town, standing in a panel: breathes, looks about, opens the mouth when a Talk speaks.</summary>
    public sealed class Figure
    {
        public readonly ModelView View;
        public Talk Voice;
        float nod,
            hop,
            shrug,
            wide;
        Transform known,
            head,
            jaw,
            left,
            right;
        Quaternion headAt,
            jawAt,
            leftAt,
            rightAt;
        Vector3 bodyAt;

        public Figure(string model, float yaw)
        {
            View = new ModelView(model)
            {
                Spin = 0,
                Yaw = yaw,
                Pose = Move,
            };
        }

        public void Nod() => nod = 1;

        public void Hop() => hop = 1;

        public void Shrug() => shrug = 1;

        static Transform P(Transform b, string n, out Quaternion q)
        {
            var p = Lib.Part(b, n);
            q = p ? p.localRotation : Quaternion.identity;
            return p;
        }

        void Move(Transform body, float age)
        {
            if (known != body)
            {
                known = body;
                bodyAt = body.localPosition;
                head = P(body, "head", out headAt);
                jaw = P(body, "jaw", out jawAt);
                left = P(body, "arm_l", out leftAt);
                right = P(body, "arm_r", out rightAt);
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            nod = Mathf.MoveTowards(nod, 0, dt * 1.6f);
            hop = Mathf.MoveTowards(hop, 0, dt * 1.7f);
            shrug = Mathf.MoveTowards(shrug, 0, dt * 0.9f);
            bool talks = Voice != null && Voice.Talking;
            wide = Mathf.Lerp(wide, talks ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(age * 17)) : 0, 1 - Mathf.Exp(-22 * dt));
            float up = Mathf.Sin(Mathf.Clamp01(shrug * 1.3f) * Mathf.PI),
                jump = Mathf.Abs(Mathf.Sin(hop * Mathf.PI * 2)) * hop;
            body.localPosition = bodyAt + Vector3.up * (jump * 0.16f);
            body.localScale = new Vector3(
                1 - Mathf.Sin(age * 2) * 0.004f,
                1 + Mathf.Sin(age * 2) * 0.008f - (hop > 0 ? Mathf.Cos(hop * Mathf.PI * 4) * 0.03f * hop : 0),
                1
            );
            if (head)
                head.localRotation =
                    headAt
                    * Quaternion.Euler(
                        Mathf.Sin(nod * Mathf.PI * 4) * 11 * nod + (talks ? Mathf.Sin(age * 7) * 3 : 0),
                        Mathf.Sin(age * 0.6f) * 7 + Mathf.Sin(age * 0.37f) * 5,
                        Mathf.Sin(age * 0.83f) * 2.5f + up * 8
                    );
            if (jaw)
                jaw.localRotation = jawAt * Quaternion.Euler(wide * 16, 0, 0);
            float swing = talks ? Mathf.Sin(age * 4.6f) * 6 : Mathf.Sin(age * 1.3f) * 1.6f;
            if (left)
                left.localRotation = leftAt * Quaternion.Euler(-up * 12, 0, swing + up * 14 + jump * 30);
            if (right)
                right.localRotation = rightAt * Quaternion.Euler(-up * 12, 0, -swing * 0.6f - up * 14 - jump * 30);
        }
    }

    /// <summary>A speech bubble that types itself, with little mumbling sounds.</summary>
    public sealed class Talk : VisualElement
    {
        readonly Label words;
        readonly string blip;
        readonly float pitch;
        string full = "";
        float at,
            pop = 1,
            from;
        int shown;
        public bool Talking => shown < full.Length;
        public string Text => full;

        /// <summary>tail: where the speaker is, from 0 (top) to 1 (bottom) on the left edge, or on the right edge with right.</summary>
        public Talk(string blip, float size, float tail = 0.7f, bool right = false, float pitch = 1, char font = 'i')
        {
            this.blip = blip;
            this.pitch = pitch;
            pickingMode = PickingMode.Ignore;
            style.scale = new Scale(Vector2.zero);
            style.transformOrigin = new TransformOrigin(Length.Percent(right ? 100 : 0), Length.Percent(tail * 100));
            generateVisualContent += c =>
            {
                var r = new Rect(0, 0, layout.width, layout.height);
                if (!(r.width > 0))
                    return;
                var p = c.painter2D;
                float y = r.height * tail,
                    x = right ? r.width : 0,
                    o = right ? 34 : -34;
                void Tail(float g)
                {
                    p.BeginPath();
                    p.MoveTo(new(x + (right ? -8 : 8), y - 16 - g));
                    p.LineTo(new(x + o + (right ? g : -g) * 1.8f, y + 14 + g * 0.4f));
                    p.LineTo(new(x + (right ? -8 : 8), y + 14 + g));
                    p.ClosePath();
                }
                Craft.Box(p, Craft.Move(Craft.Inset(r, -2), 0, 6), 22, Craft.Fade(Craft.Ink, 0.35f));
                Tail(4.5f);
                Craft.Fill(p, Craft.Ink);
                Craft.Box(p, Craft.Inset(r, -2), 22, Craft.Ink);
                Craft.Box(p, Craft.Inset(r, 2), 19, Craft.White);
                Tail(0);
                Craft.Fill(p, Craft.White);
            };
            Add(words = Craft.Say("", font, size, Craft.Ink, TextAnchor.MiddleLeft, true));
            words.style.position = Position.Absolute;
            words.style.left = 20;
            words.style.right = 18;
            words.style.top = 6;
            words.style.bottom = 6;
            words.enableRichText = true;
            words.AddToClassList("k-strong");
        }

        public void Say(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            from = full.Length == 0 ? 0 : 0.86f;
            full = text;
            at = 0;
            shown = 0;
            pop = 0;
            Write();
        }

        void Write() => words.text = shown >= full.Length ? full : full[..shown] + "<color=#00000000>" + full[shown..] + "</color>";

        public void Tick(float dt)
        {
            if (pop < 1)
            {
                pop = Mathf.Min(1, pop + dt * 3.4f);
                var k = Mathf.LerpUnclamped(from, 1, Board.OutBack(pop));
                style.scale = new Scale(new Vector2(k, k));
            }
            if (!Talking)
                return;
            at += dt * 44;
            int n = Mathf.Min(full.Length, (int)at);
            if (n == shown)
                return;
            bool blips = false;
            for (int i = shown; i < n; i++)
                if (i % 4 == 0 && char.IsLetter(full[i]))
                    blips = true;
            shown = n;
            Write();
            if (blips)
                Sfx.Play(blip, null, 0.34f, pitch, 0.09f, 0.06f);
        }
    }

    /// <summary>What the player has, on a swinging tag. Rolls to the new sum and kicks.</summary>
    public sealed class MoneyTag : VisualElement
    {
        readonly Label sum;
        float shown,
            swing,
            speed;

        public MoneyTag()
        {
            pickingMode = PickingMode.Ignore;
            style.width = 214;
            style.height = 120;
            style.transformOrigin = new TransformOrigin(Length.Percent(50), 0);
            Add(
                new Drawn(
                    (p, r) =>
                    {
                        Craft.Stroke(p, new(r.center.x - 34, -26), new(r.center.x, 42), Craft.Ink, 6);
                        Craft.Stroke(p, new(r.center.x + 34, -26), new(r.center.x, 42), Craft.Ink, 6);
                        Craft.Stroke(p, new(r.center.x - 34, -26), new(r.center.x, 42), Craft.TwineLight, 3);
                        Craft.Stroke(p, new(r.center.x + 34, -26), new(r.center.x, 42), Craft.TwineLight, 3);
                        Craft.Sign(p, new Rect(6, 34, r.width - 12, 74), Craft.Mustard, 14, 5, Craft.Light(Craft.Mustard, 0.45f), 7);
                        Craft.Dot(p, new(r.center.x, 45), 5, Craft.Plum);
                    }
                ).At(0, 0, 214, 120)
            );
            Add(sum = Craft.Say("", 'b', 34, Craft.Ink, TextAnchor.MiddleCenter).At(12, 46, 190, 58));
            sum.Fit(18);
            shown = Game.I ? Game.I.Save.money : 0;
            Write();
        }

        void Write() => sum.text = Ui.Money(Mathf.Round(shown * 100) / 100);

        public void Kick(float by) => speed += by;

        public void Tick(float dt)
        {
            var to = Game.I.Save.money;
            if (Mathf.Abs(to - shown) > 0.004f)
            {
                shown = Mathf.MoveTowards(Mathf.Lerp(shown, to, 1 - Mathf.Exp(-9 * dt)), to, dt * 4);
                Write();
            }
            speed -= (swing * 60 + speed * 3.2f) * dt;
            swing += speed * dt;
            style.rotate = new Rotate(swing);
        }
    }
}
