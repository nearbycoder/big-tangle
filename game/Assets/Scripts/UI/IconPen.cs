using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>The paint pots of the town, the same as in art/kit.py and Style.uss.</summary>
    public static class Tone
    {
        static Color H(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        public static readonly Color Ink = H("#3A1B36"),
            Plum = H("#5E2C50"),
            Grape = H("#8B4C86"),
            Cream = H("#FFF0D2"),
            Paper = H("#F6E2B8"),
            White = H("#FFFDF6"),
            Tomato = H("#E2482E"),
            TomatoDark = H("#B2321C"),
            Teal = H("#1F8F8E"),
            TealDark = H("#14605F"),
            Mustard = H("#F2B134"),
            MustardDark = H("#C9831C"),
            Coral = H("#F47F5C"),
            Pink = H("#F29BB4"),
            Mint = H("#9AD8BC"),
            Sky = H("#8FD0E0"),
            Wood = H("#A66B43"),
            WoodLight = H("#CB9360"),
            WoodDark = H("#6C4330"),
            Twine = H("#CFA468"),
            TwineDark = H("#9E7442"),
            Steel = H("#AEB9BF"),
            SteelDark = H("#7C8990"),
            Bulb = H("#FFE9A8"),
            Sand = H("#EBC183"),
            Night = H("#2B102A"),
            Shadow = new(0.17f, 0.06f, 0.165f, 0.42f);

        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>k above 0 lightens, below 0 darkens towards plum.</summary>
        public static Color Shade(Color c, float k) => k > 0 ? Color.Lerp(c, White, k) : Color.Lerp(c, Night, -k);

        public static Color Fade(Color c, float a)
        {
            c.a *= a;
            return c;
        }
    }

    /// <summary>
    /// Draws little pictures into a UI element. Paths are written like SVG (M L H V C Q Z, small letters are relative) in the picture's own coordinates;
    /// O cx cy r adds a circle, E cx cy rx ry an ellipse. Parsed once, then kept.
    /// </summary>
    public readonly struct Pen
    {
        struct Step
        {
            public char op;
            public Vector2 a,
                b,
                c;
        }

        static readonly Dictionary<string, Step[]> known = new();

        /// <summary>Numbers are written the American way everywhere, also on computers that use a decimal comma: prices look right, and paths with numbers in them stay paths.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Numbers() => CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        public readonly Painter2D P;
        readonly Vector2 at;
        readonly float size,
            cos,
            sin;

        /// <summary>at: where the picture's (0, 0) goes. size: how many pixels one unit of the picture has.</summary>
        public Pen(Painter2D p, Vector2 at, float size = 1, float degrees = 0)
        {
            P = p;
            this.at = at;
            this.size = size;
            cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
        }

        /// <summary>A pen for a square picture of `units`, fitted into the element.</summary>
        public static Pen Fit(MeshGenerationContext g, float units, float pad = 0)
        {
            var r = g.visualElement.contentRect;
            var s = (Mathf.Min(r.width, r.height) - pad * 2) / units;
            return new Pen(g.painter2D, new Vector2(r.center.x - units * s / 2, r.center.y - units * s / 2), s);
        }

        /// <summary>The same pen, moved, scaled and turned around a point of the picture.</summary>
        public Pen Turned(float x, float y, float degrees, float scale = 1)
        {
            var o = On(x, y);
            var a = Mathf.Atan2(sin, cos) * Mathf.Rad2Deg + degrees;
            float c = Mathf.Cos(a * Mathf.Deg2Rad) * size * scale,
                s = Mathf.Sin(a * Mathf.Deg2Rad) * size * scale;
            return new Pen(P, o - new Vector2(x * c - y * s, x * s + y * c), size * scale, a);
        }

        public Vector2 On(float x, float y) => On(new Vector2(x, y));

        public Vector2 On(Vector2 v) => at + new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos) * size;

        /// <summary>Fills a path.</summary>
        public Pen Fill(string path, Color c)
        {
            Trace(path);
            P.fillColor = c;
            P.Fill(FillRule.NonZero);
            return this;
        }

        /// <summary>Strokes a path.</summary>
        public Pen Line(string path, Color c, float width)
        {
            Trace(path);
            P.strokeColor = c;
            P.lineWidth = width * size;
            P.Stroke();
            return this;
        }

        /// <summary>A filled shape with the plum outline everything in town has.</summary>
        public Pen Shape(string path, Color c, float outline = 4)
        {
            Line(path, Tone.Ink, outline * 2);
            return Fill(path, c);
        }

        /// <summary>A thick line with a plum outline.</summary>
        public Pen Rope(string path, Color c, float width, float outline = 3)
        {
            Line(path, Tone.Ink, width + outline * 2);
            return Line(path, c, width);
        }

        void Trace(string path)
        {
            if (!known.TryGetValue(path, out var steps))
            {
                if (known.Count > 1500)
                    known.Clear();
                known[path] = steps = Parse(path);
            }
            P.BeginPath();
            foreach (var s in steps)
                switch (s.op)
                {
                    case 'M':
                        P.MoveTo(On(s.a));
                        break;
                    case 'L':
                        P.LineTo(On(s.a));
                        break;
                    case 'Z':
                        P.ClosePath();
                        break;
                    case 'Q':
                        P.QuadraticCurveTo(On(s.a), On(s.b));
                        break;
                    case 'C':
                        P.BezierCurveTo(On(s.a), On(s.b), On(s.c));
                        break;
                }
        }

        static Step[] Parse(string t)
        {
            var list = new List<Step>();
            int i = 0;
            char op = 'M';
            Vector2 at = default,
                first = default;
            void Skip()
            {
                while (i < t.Length && (t[i] is ' ' or ',' or '\n'))
                    i++;
            }
            float Num()
            {
                Skip();
                int s = i;
                if (i < t.Length && t[i] is '-' or '+')
                    i++;
                while (i < t.Length && (char.IsDigit(t[i]) || t[i] == '.'))
                    i++;
                return float.Parse(t.AsSpan(s, i - s), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            while (true)
            {
                Skip();
                if (i >= t.Length)
                    break;
                if (char.IsLetter(t[i]))
                    op = t[i++];
                bool rel = char.IsLower(op);
                Vector2 Pt()
                {
                    var v = new Vector2(Num(), Num());
                    return rel ? at + v : v;
                }
                switch (char.ToUpperInvariant(op))
                {
                    case 'M':
                        at = first = Pt();
                        list.Add(new Step { op = 'M', a = at });
                        op = rel ? 'l' : 'L';
                        break;
                    case 'L':
                        at = Pt();
                        list.Add(new Step { op = 'L', a = at });
                        break;
                    case 'H':
                        at.x = Num() + (rel ? at.x : 0);
                        list.Add(new Step { op = 'L', a = at });
                        break;
                    case 'V':
                        at.y = Num() + (rel ? at.y : 0);
                        list.Add(new Step { op = 'L', a = at });
                        break;
                    case 'Q':
                    {
                        var a = Pt();
                        var b = Pt();
                        at = b;
                        list.Add(
                            new Step
                            {
                                op = 'Q',
                                a = a,
                                b = b,
                            }
                        );
                        break;
                    }
                    case 'C':
                    {
                        var a = Pt();
                        var b = Pt();
                        var c = Pt();
                        at = c;
                        list.Add(
                            new Step
                            {
                                op = 'C',
                                a = a,
                                b = b,
                                c = c,
                            }
                        );
                        break;
                    }
                    case 'Z':
                        at = first;
                        list.Add(new Step { op = 'Z' });
                        break;
                    case 'O':
                    {
                        var c = new Vector2(Num(), Num());
                        var r = Num();
                        Ring(list, c, r, r);
                        break;
                    }
                    case 'E':
                    {
                        var c = new Vector2(Num(), Num());
                        Ring(list, c, Num(), Num());
                        break;
                    }
                    default:
                        throw new FormatException("Path: " + t);
                }
            }
            return list.ToArray();
        }

        static void Ring(List<Step> l, Vector2 c, float rx, float ry)
        {
            const float k = 0.5523f;
            Vector2 V(float x, float y) => c + new Vector2(x * rx, y * ry);
            l.Add(new Step { op = 'M', a = V(1, 0) });
            l.Add(
                new Step
                {
                    op = 'C',
                    a = V(1, k),
                    b = V(k, 1),
                    c = V(0, 1),
                }
            );
            l.Add(
                new Step
                {
                    op = 'C',
                    a = V(-k, 1),
                    b = V(-1, k),
                    c = V(-1, 0),
                }
            );
            l.Add(
                new Step
                {
                    op = 'C',
                    a = V(-1, -k),
                    b = V(-k, -1),
                    c = V(0, -1),
                }
            );
            l.Add(
                new Step
                {
                    op = 'C',
                    a = V(k, -1),
                    b = V(1, -k),
                    c = V(1, 0),
                }
            );
            l.Add(new Step { op = 'Z' });
        }

        // ---- shapes that depend on numbers ------------------------------------------------------------------------------------------------
        public Pen Disc(float x, float y, float r, Color c)
        {
            P.BeginPath();
            P.Arc(On(x, y), r * size, Angle.Degrees(0), Angle.Degrees(360));
            P.fillColor = c;
            P.Fill();
            return this;
        }

        public Pen Ring(float x, float y, float r, Color c, float width)
        {
            P.BeginPath();
            P.Arc(On(x, y), r * size, Angle.Degrees(0), Angle.Degrees(360));
            P.ClosePath();
            P.strokeColor = c;
            P.lineWidth = width * size;
            P.Stroke();
            return this;
        }

        /// <summary>Part of a ring, clockwise from the top. part 0..1.</summary>
        public Pen Arc(float x, float y, float r, float part, Color c, float width)
        {
            if (part <= 0.002f)
                return this;
            if (part >= 0.998f)
                return Ring(x, y, r, c, width);
            P.BeginPath();
            P.Arc(On(x, y), r * size, Angle.Degrees(-90), Angle.Degrees(-90 + 360 * part));
            P.strokeColor = c;
            P.lineWidth = width * size;
            P.Stroke();
            return this;
        }

        public Pen Stroke(float x0, float y0, float x1, float y1, Color c, float width)
        {
            P.BeginPath();
            P.MoveTo(On(x0, y0));
            P.LineTo(On(x1, y1));
            P.strokeColor = c;
            P.lineWidth = width * size;
            P.Stroke();
            return this;
        }

        /// <summary>A closed shape through points, for things that change size.</summary>
        public Pen Poly(ReadOnlySpan<Vector2> v, Color fill, Color line, float width)
        {
            P.BeginPath();
            for (int i = 0; i < v.Length; i++)
                if (i == 0)
                    P.MoveTo(On(v[i]));
                else
                    P.LineTo(On(v[i]));
            P.ClosePath();
            if (width > 0)
            {
                P.strokeColor = line;
                P.lineWidth = width * size;
                P.Stroke();
            }
            P.fillColor = fill;
            P.Fill();
            return this;
        }

        /// <summary>A board cut by hand: a rectangle whose corners are round and a little off. wonk is how far off, in units.</summary>
        public Pen Board(float x, float y, float w, float h, float r, Color fill, float outline, float wonk = 0, int seed = 0)
        {
            float J(int k) => (Mathf.Repeat(Mathf.Sin((seed * 13 + k) * 78.233f) * 43758.5453f, 1) - 0.5f) * 2 * wonk;
            Vector2 a = new(x + J(0), y + J(1)),
                b = new(x + w + J(2), y + J(3)),
                c = new(x + w + J(4), y + h + J(5)),
                d = new(x + J(6), y + h + J(7));
            r = Mathf.Min(r, Mathf.Min(w, h) / 2);
            void Path(in Pen q)
            {
                var p = q.P;
                p.BeginPath();
                Vector2 To(Vector2 u, Vector2 v) => Vector2.MoveTowards(u, v, r);
                p.MoveTo(q.On(To(a, b)));
                p.LineTo(q.On(To(b, a)));
                p.QuadraticCurveTo(q.On(b), q.On(To(b, c)));
                p.LineTo(q.On(To(c, b)));
                p.QuadraticCurveTo(q.On(c), q.On(To(c, d)));
                p.LineTo(q.On(To(d, c)));
                p.QuadraticCurveTo(q.On(d), q.On(To(d, a)));
                p.LineTo(q.On(To(a, d)));
                p.QuadraticCurveTo(q.On(a), q.On(To(a, b)));
                p.ClosePath();
            }
            if (outline > 0)
            {
                Path(this);
                P.strokeColor = Tone.Ink;
                P.lineWidth = outline * 2 * size;
                P.Stroke();
            }
            Path(this);
            P.fillColor = fill;
            P.Fill();
            return this;
        }
    }

    /// <summary>A number that follows another one like a weight on a rubber band.</summary>
    public struct Spring
    {
        public float x,
            v;

        public Spring(float x)
        {
            this.x = x;
            v = 0;
        }

        /// <summary>speed: swings per second, about. damp: 1 = no overshoot, 0.3 = wobbly.</summary>
        public float Tick(float dt, float to, float speed, float damp)
        {
            float w = speed * 6.2832f;
            for (int n = Mathf.CeilToInt(dt / 0.012f), i = 0; i < n; i++)
            {
                float h = dt / n;
                v += ((to - x) * w * w - v * 2 * damp * w) * h;
                x += v * h;
            }
            return x;
        }

        public bool Still(float to) => Mathf.Abs(x - to) < 0.002f && Mathf.Abs(v) < 0.01f;
    }
}
