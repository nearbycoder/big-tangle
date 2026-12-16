using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>Signposts over the world: the big one for the next step, small ones for what the Listening Can heard. Out of view they wait at the edge and point.</summary>
    public sealed class HudMarks : HudPart
    {
        sealed class Chip
        {
            public VisualElement box;
            public Icon icon;
            public Label far;
            public float age;
            public int metres = -1;
            public Vector3 at;
        }

        readonly VisualElement sign;
        readonly Icon icon;
        readonly Label far,
            job;
        readonly Chip[] chips = new Chip[8];
        Vector3 at;
        bool on,
            clamped;
        float alpha,
            age,
            angle = 90,
            shownAngle = -999;
        int metres = -1;
        Spring pop;
        string step = null;
        float wide = 112;
        Strap strap;
        const float Near = 7;

        public HudMarks(VisualElement layer)
        {
            Root = Make(layer, "fill");
            for (int i = 0; i < chips.Length; i++)
            {
                var b = Make(Root, "col", "center");
                b.style.position = Position.Absolute;
                b.style.width = 64;
                b.style.height = 66;
                b.style.left = -32;
                b.style.top = -28;
                Moves(b);
                var plate = Make(b, "center");
                plate.style.width = plate.style.height = 46;
                plate.generateVisualContent += g => new Pen(g.painter2D, Vector2.zero).Disc(26, 27, 22, Shadow).Disc(23, 23, 23, Ink).Disc(23, 23, 19, Cream);
                var ic = new Icon("curio", 32);
                plate.Add(ic);
                var l = Say(b, 0, "t-strong", "c-cream");
                Outline(l);
                Show(b, false);
                chips[i] = new Chip
                {
                    box = b,
                    icon = ic,
                    far = l,
                };
            }
            sign = Make(Root, "row", "center");
            sign.style.position = Position.Absolute;
            sign.style.justifyContent = Justify.FlexStart;
            sign.style.paddingLeft = 9;
            sign.style.height = 46;
            sign.style.top = -23;
            sign.style.paddingRight = 4;
            Moves(sign);
            sign.generateVisualContent += Draw;
            icon = new Icon("star", 32);
            sign.Add(icon);
            job = Say(sign, 0, "t-price");
            far = Say(sign, 0, "t-price");
            job.style.marginLeft = far.style.marginLeft = 7;
            job.style.marginTop = far.style.marginTop = 3;
            far.style.opacity = 0.72f;
            Show(sign, false);
            pop.x = 1;
        }

        static void Outline(Label l)
        {
            l.style.unityTextOutlineColor = Ink;
            l.style.unityTextOutlineWidth = 1.2f;
            l.style.textShadow = new TextShadow
            {
                offset = new Vector2(1.5f, 2),
                color = Ink,
                blurRadius = 0,
            };
        }

        public override void Fit()
        {
            far.style.fontSize = job.style.fontSize = HudFrame.Type(20);
            sign.schedule.Execute(Measure);
            foreach (var c in chips)
                c.far.style.fontSize = HudFrame.Type(16);
        }

        /// <summary>The board is as wide as its words.</summary>
        void Measure()
        {
            var w = Mathf.Round(far.layout.xMax + 14);
            if (!(w > 60) || Mathf.Abs(w - wide) < 1)
                return;
            wide = w;
            sign.style.width = w;
            sign.style.left = -w / 2;
            sign.MarkDirtyRepaint();
        }

        /// <summary>What there is to do there, in one word.</summary>
        static string Job(string art, Strap s) =>
            s != null
                ? (s.cut ? "Pull" : "Snip")
                : art switch
                {
                    "barn" => "Sell",
                    "truck" => "Buy",
                    "museum" => "Show",
                    _ => "",
                };

        /// <summary>The part of the screen where nothing else lives: signs stay inside it.</summary>
        public static Rect Free
        {
            get
            {
                float mid = HudFrame.W / 2,
                    l = Mathf.Min(HudFrame.L + 408, mid - 120),
                    r = Mathf.Max(HudFrame.W - HudFrame.R - (HudFrame.Touch ? 300 : 230), mid + 120),
                    t = HudFrame.T + 130,
                    b = HudFrame.H - HudFrame.B - (HudFrame.Touch ? 170 : 190);
                return Rect.MinMaxRect(l, t, r, b);
            }
        }

        static string Picture(string step, ChoreDef c)
        {
            if (step.Contains("Curio Counter"))
                return "museum";
            if (step.Contains("Yarn Barn") || step.Contains("chute"))
                return "barn";
            if (step.Contains("Hank"))
                return "truck";
            return c?.marker switch
            {
                "ball" => c.deed == Deed.Snapback ? "snap"
                : c.deed == Deed.Blast ? "rocket_1"
                : c.deed == Deed.Pin ? "pins"
                : "shears",
                "barn" => "barn",
                "curio" => "curio",
                "tin" => "tin",
                "lift" => "lift",
                "lights" => "bulb",
                "cattery" => "cat",
                "ranch" => "dillo",
                "hose" or "cable" or "knot" => "yarn",
                "braid" => "braid",
                "tape" => "tape",
                "moth" => "moth",
                "striker" => "striker",
                "top" => "boots",
                "middle" => "sparkle",
                "choice" => "tower",
                _ => "star",
            };
        }

        public override void Tick(float dt)
        {
            var to = Live ? Guide.I.Target : null;
            var s = Live ? Guide.I.Strap : null;
            if (to.HasValue)
            {
                if (!on || (to.Value - at).sqrMagnitude > 36)
                {
                    if (!on || (to.Value - at).sqrMagnitude > 100)
                    {
                        pop.x = 0.2f;
                        pop.v = 6;
                        age = 0;
                    }
                    at = to.Value;
                }
                else
                    at = Vector3.Lerp(at, to.Value, 1 - Mathf.Exp(-7 * dt));
                on = true;
                if (step != Guide.I.Step || s != strap)
                {
                    step = Guide.I.Step;
                    strap = s;
                    var c = Game.I.Chores.Now;
                    icon.Art =
                        s == null ? Picture(step, c)
                        : s.cut ? "hand"
                        : "shears";
                    job.text = Job(icon.Art, s);
                    Show(job, job.text != "");
                    icon.Tint = c?.marker switch
                    {
                        "hose" => Content.Of(Mat.Hose).color,
                        "cable" => Content.Of(Mat.Cable).color,
                        "knot" => Plum,
                        _ => Tomato,
                    };
                }
            }
            else
                on = false;
            age += dt;
            float want = 0;
            if (on)
            {
                var d = (at - Player.I.Eye).magnitude;
                var seen = Put(sign, at, s != null ? Around : 9999, out var p, out angle);
                clamped = !seen;
                want = d < 3 ? 0 : 1;
                if (s != null) // its own mark shows the way as soon as it can be seen
                    want = Hands.I.Target != null || d < Near && InView(at) ? 0 : 1;
                else if (seen)
                    want *= Mathf.Lerp(0, 1, Mathf.InverseLerp(70, 130, (p - new Vector2(HudFrame.W, HudFrame.H) / 2).magnitude));
                if (Behind(p))
                    want = 0;
                int m = Mathf.RoundToInt(d);
                if (m != metres)
                {
                    metres = m;
                    far.text = m + " m";
                }
                Measure();
                var k = pop.Tick(dt, 1, 2.8f, 0.38f) * (1 + Mathf.Max(0, 0.12f * Mathf.Sin(age * 9) * Mathf.Max(0, 1 - age * 0.5f)));
                Scale(sign, k, k);
                if (Mathf.Abs(Mathf.DeltaAngle(angle, shownAngle)) > 1.5f)
                {
                    shownAngle = angle;
                    sign.MarkDirtyRepaint();
                }
            }
            alpha = s != null && Hands.I.Target != null ? 0 : Mathf.MoveTowards(alpha, want, dt * 5); // the mark on the strap takes over in the same frame
            Show(sign, alpha > 0.01f);
            sign.style.opacity = alpha;
            Echoes(dt);
        }

        /// <summary>On the screen, and not behind the furniture along its edges.</summary>
        static bool InView(Vector3 world) =>
            HudFrame.Project(world, out var p) && p.x > HudFrame.W * 0.14f && p.x < HudFrame.W * 0.86f && p.y > HudFrame.H * 0.08f && p.y < HudFrame.H * 0.86f;

        HudRun run;
        HudBanner banner;

        /// <summary>Something more important hangs there.</summary>
        bool Behind(Vector2 p)
        {
            run ??= Hud.I.Part<HudRun>();
            banner ??= Hud.I.Part<HudBanner>();
            var r = new Rect(p.x - wide / 2, p.y - 20, wide, 46);
            return run?.Covers is { } a && a.Overlaps(r) || banner?.Covers is { } b && b.Overlaps(r);
        }

        /// <summary>A strap that is not in the picture is pointed at from here, close to the crosshair: that is where everybody looks.</summary>
        const float Around = 200;

        /// <summary>Moves an element over a point of the world, or to the edge of the free area, but not farther from the middle than far. angle: where it points, 90 = down.</summary>
        static bool Put(VisualElement v, Vector3 world, float far, out Vector2 p, out float angle)
        {
            var front = HudFrame.Project(world, out p);
            var f = Free;
            var mid = new Vector2(HudFrame.W, HudFrame.H) / 2;
            float bob = Mathf.Sin(Time.unscaledTime * 3.1f);
            p.y -= 42;
            if (front && f.Contains(p))
            {
                angle = 90;
                v.style.translate = new Translate(p.x, p.y + bob * 5);
                return true;
            }
            var dir = front ? p - mid : new Vector2(p.x - mid.x, Mathf.Max(60, Mathf.Abs(p.y - mid.y)));
            if (!front)
                dir = new Vector2(dir.x == 0 ? 1 : dir.x, dir.y).normalized;
            else
                dir = dir.normalized;
            float tx = dir.x > 0 ? (f.xMax - mid.x) / dir.x
                : dir.x < 0 ? (f.xMin - mid.x) / dir.x
                : 1e9f,
                ty = dir.y > 0 ? (f.yMax - mid.y) / dir.y
                : dir.y < 0 ? (f.yMin - mid.y) / dir.y
                : 1e9f;
            p = mid + dir * Mathf.Min(far, Mathf.Min(tx, ty));
            angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var q = p + dir * (bob * 5);
            v.style.translate = new Translate(q.x, q.y);
            return false;
        }

        void Echoes(float dt)
        {
            var list = Spots.I.Echoes;
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i];
                if (!Live || i >= list.Count)
                {
                    c.age = 0;
                    Show(c.box, false);
                    continue;
                }
                var e = list[i];
                if ((c.at - e.at).sqrMagnitude > 0.01f)
                {
                    c.at = e.at;
                    c.age = -i * 0.12f;
                    c.icon.Art = e.kind;
                    c.metres = -1;
                }
                c.age += dt;
                var front = HudFrame.Project(e.at, out var p);
                bool see = c.age > 0 && front && p.x > 40 && p.x < HudFrame.W - 40 && p.y > 40 && p.y < HudFrame.H - 40;
                Show(c.box, see);
                if (!see)
                    continue;
                float left = e.until - Time.time,
                    d = (e.at - Player.I.Eye).magnitude;
                c.box.style.translate = new Translate(p.x, p.y + Mathf.Sin(Time.unscaledTime * 2.4f + i) * 3);
                c.box.style.opacity = Mathf.Clamp01(left / 3) * Mathf.Lerp(0.95f, 0.45f, Mathf.InverseLerp(8, 26, d));
                var k = Back(c.age / 0.3f) * Mathf.Lerp(1.1f, 0.7f, Mathf.InverseLerp(3, 22, d)) * (left < 5 ? 1 + 0.05f * Mathf.Sin(left * 12) : 1);
                Scale(c.box, k, k);
                int m = Mathf.RoundToInt(d);
                if (m != c.metres)
                {
                    c.metres = m;
                    c.far.text = m + " m";
                }
            }
        }

        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            float w = wide;
            const float h = 46;
            var mid = new Vector2(w / 2, h / 2);
            var a = shownAngle * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float reach = Mathf.Min(Mathf.Abs(d.x) < 0.001f ? 1e9f : w / 2 / Mathf.Abs(d.x), Mathf.Abs(d.y) < 0.001f ? 1e9f : h / 2 / Mathf.Abs(d.y));
            var n = new Vector2(-d.y, d.x);
            var tip = mid + d * (reach + 19);
            var back = mid + d * (reach - 8);
            System.Span<Vector2> v = stackalloc Vector2[] { back + n * 15, tip, back - n * 15 };
            new Pen(g.painter2D, new Vector2(4, 5)).Poly(v, Shadow, Shadow, 6).Board(0, 0, w, h, 13, Shadow, 2);
            p.Poly(v, Ink, Ink, 9);
            p.Board(0, 0, w, h, 13, Mustard, 4.5f, 1.5f, 3);
            System.Span<Vector2> u = stackalloc Vector2[] { back + n * 13, tip, back - n * 13 };
            p.Poly(u, Mustard, Mustard, 0);
        }
    }
}
