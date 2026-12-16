using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>The money, on a price tag that hangs into the picture. Every payment is a slip of paper that pops up where the money was made and flies into the tag.</summary>
    public sealed class HudTag : HudPart
    {
        sealed class Slip
        {
            public VisualElement box;
            public Label text;
            public float amount,
                t,
                side;
            public string reason;
            public Vector2 from;
            public bool world;
            public Vector3 at;
            public bool used,
                spent;
        }

        const float Rope = 30;
        readonly VisualElement swing,
            tag,
            rope,
            slips;
        readonly Label text;
        readonly List<Slip> pool = new();
        Spring turn,
            pop;
        float shown = -1,
            pending,
            mood,
            hang = 130,
            lastWidth;
        int cents = -1,
            coins;
        float coinWait;

        public HudTag(VisualElement layer)
        {
            slips = Make(layer, "fill");
            Root = Make(layer);
            Place(Root, 0, 0);
            swing = Make(Root);
            Place(swing, 0, 0);
            swing.style.width = 0;
            swing.style.transformOrigin = new TransformOrigin(0, -20);
            Moves(swing);
            rope = Make(swing);
            rope.generateVisualContent += DrawRope;
            tag = Make(swing);
            Place(tag, 0, Rope);
            tag.style.translate = new Translate(Length.Percent(-50), 0);
            tag.style.paddingLeft = tag.style.paddingRight = 24;
            tag.style.paddingTop = 22;
            tag.style.paddingBottom = 4;
            tag.style.alignItems = Align.Center;
            tag.generateVisualContent += DrawTag;
            text = Ui.Text("$0.00", "t-num", "ta-c");
            text.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(60));
            Moves(text);
            tag.Add(text);
            pop.x = 1;
            Bus.OnMoney += Money;
            for (int i = 0; i < 9; i++)
            {
                var b = Make(slips, "paper");
                b.style.position = Position.Absolute;
                b.style.flexDirection = FlexDirection.Row;
                b.style.alignItems = Align.Center;
                b.style.paddingTop = 4;
                b.style.paddingBottom = 1;
                b.style.paddingLeft = b.style.paddingRight = 10;
                Moves(b);
                var l = Ui.Text("", "t-price");
                b.Add(l);
                Show(b, false);
                pool.Add(new Slip { box = b, text = l });
            }
        }

        public override void Dispose() => Bus.OnMoney -= Money;

        public override void Fit()
        {
            text.style.fontSize = HudFrame.Type(38);
            tag.style.minWidth = 176;
            foreach (var s in pool)
                s.text.style.fontSize = HudFrame.Type(21);
            rope.MarkDirtyRepaint();
        }

        public override Rect? Covers => tag.worldBound;

        // ---- payments --------------------------------------------------------------------------------------------------------------------------
        void Money(float amount, string reason, Vector3? at)
        {
            Slip s = null;
            foreach (var k in pool)
                if (k.used && k.reason == reason && k.spent == amount < 0 && k.t < 0.75f)
                {
                    s = k;
                    break;
                }
            if (s == null)
            {
                foreach (var k in pool)
                    if (!k.used)
                    {
                        s = k;
                        break;
                    }
                if (s == null)
                {
                    Bump(amount);
                    return;
                }
                s.used = true;
                s.amount = 0;
                s.reason = reason;
                s.t = 0;
                s.spent = amount < 0;
                s.world = at.HasValue;
                s.at = at ?? default;
                s.side = Random.Range(-3f, 3f);
                s.from = Vector2.zero;
            }
            else
                s.t = Mathf.Min(s.t, 0.10f);
            s.amount += amount;
            if (amount > 0)
                pending += amount;
            var label = Content.Item(null) == null && System.Enum.TryParse<Mat>(reason, out var m) && m != Mat.None ? Content.Of(m).name : reason;
            s.text.text = (s.amount < 0 ? "-" : "+") + Ui.Money(Mathf.Abs(s.amount)) + "  <size=80%>" + label + "</size>";
            s.text.style.color = s.spent ? TomatoDark : TealDark;
        }

        void Bump(float amount)
        {
            turn.v += Mathf.Clamp(amount * 4, 40, 130) * (Random.value < 0.5f ? -1 : 1);
            pop.v += 4.5f;
            mood = amount < 0 ? -1 : 1;
        }

        public override void Tick(float dt)
        {
            float w = tag.layout.width;
            if (w > 10 && Mathf.Abs(w - lastWidth) > 1)
                lastWidth = w;
            var goal = HudFrame.L + 24 + Mathf.Max(lastWidth, 176) / 2;
            hang = Mathf.Lerp(hang, goal, 1 - Mathf.Exp(-12 * dt));
            if (shown < 0)
                hang = goal;
            Root.style.left = hang;
            Root.style.top = HudFrame.T;
            float sway = Mathf.Sin(Time.unscaledTime * 1.1f) * 0.9f + (Live ? Mathf.Clamp(Controls.Look.x * -0.35f, -4, 4) : 0);
            Turn(swing, -2 + turn.Tick(dt, sway, 0.95f, 0.16f));
            var k = pop.Tick(dt, 1, 3.4f, 0.32f);
            Scale(text, k, 2 - Mathf.Clamp(k, 0.6f, 1.4f));
            coinWait -= dt;
            Fly(dt);
            float to = Mathf.Max(0, S.money - Mathf.Max(0, pending));
            if (shown < 0)
                shown = to;
            float gap = to - shown;
            shown = Mathf.Abs(gap) < 0.006f ? to : shown + gap * (1 - Mathf.Exp(-11 * dt)) + Mathf.Sign(gap) * Mathf.Min(Mathf.Abs(gap), dt * 1.5f);
            int c = shown >= 100 ? Mathf.RoundToInt(shown) * 100 : Mathf.RoundToInt(shown * 100);
            if (c != cents)
            {
                cents = c;
                text.text = Ui.Money(shown);
            }
            if (mood != 0)
            {
                mood = Mathf.MoveTowards(mood, 0, dt * 1.6f);
                text.style.color = mood > 0 ? Color.Lerp(Ink, White, Mathf.Clamp01(mood * 1.4f)) : Color.Lerp(Ink, Tomato, Mathf.Clamp01(-mood * 1.6f));
            }
        }

        void Fly(float dt)
        {
            int row = 0;
            bool any = false;
            var goal = new Vector2(hang, HudFrame.T + 74);
            foreach (var s in pool)
            {
                if (!s.used)
                    continue;
                any = true;
                s.t += dt;
                float w = s.box.layout.width,
                    h = s.box.layout.height;
                if (float.IsNaN(w) || w < 5)
                {
                    w = 150;
                    h = 34;
                }
                if (s.from == Vector2.zero)
                {
                    s.from =
                        s.world && HudFrame.Project(s.at, out var q) && q.x > 60 && q.x < HudFrame.W - 60 && q.y > 120 && q.y < HudFrame.H - 160 ? q
                        : s.spent ? new Vector2(hang, HudFrame.T + 130)
                        : new Vector2(hang + Mathf.Max(lastWidth, 176) / 2 + w / 2 + 26, HudFrame.T + 50 + row * 38);
                    Show(s.box, true);
                }
                if (!s.world && !s.spent)
                    row++;
                float a = 1,
                    scale = Back(s.t / 0.22f);
                Vector2 p = s.from;
                if (s.spent)
                {
                    var f = Mathf.Max(0, s.t - 0.35f);
                    p.y += f * f * 620;
                    p.x += f * 40 * s.side;
                    a = Mathf.Clamp01(1.7f - s.t * 1.5f);
                    Turn(s.box, s.side + f * s.side * 30);
                    if (s.t > 1.2f)
                    {
                        Free(s);
                        Bump(-1);
                        continue;
                    }
                }
                else
                {
                    p.y -= Out(s.t / 0.5f) * 14;
                    float f = Mathf.Clamp01((s.t - 0.85f) / 0.42f);
                    f *= f;
                    if (f > 0)
                    {
                        p = Vector2.Lerp(p, goal, f) + Vector2.down * (Mathf.Sin(f * Mathf.PI) * 46);
                        scale *= 1 - 0.55f * f;
                    }
                    Turn(s.box, s.side);
                    if (s.t >= 1.27f)
                    {
                        pending = Mathf.Max(0, pending - s.amount);
                        Bump(s.amount);
                        if (coinWait <= 0)
                        {
                            Sfx.Play("coin", null, 0.28f, 0.95f + 0.04f * (coins++ % 6), 0.01f);
                            coinWait = 0.07f;
                        }
                        Free(s);
                        continue;
                    }
                }
                s.box.style.left = p.x - w / 2;
                s.box.style.top = p.y - h / 2;
                s.box.style.opacity = a;
                Scale(s.box, scale, scale);
            }
            if (!any)
                pending = 0;
        }

        void Free(Slip s)
        {
            s.used = false;
            s.reason = null;
            Show(s.box, false);
        }

        // ---- how it looks ------------------------------------------------------------------------------------------------------------------------
        void DrawRope(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Rope("M0 -400 V24 M0 24 C-9 31 -9 46 0 48 C9 46 9 31 0 24", Twine, 4, 2.5f);
        }

        void DrawTag(MeshGenerationContext g)
        {
            var r = tag.layout;
            float w = r.width,
                h = r.height,
                c = 26;
            var p = new Pen(g.painter2D, Vector2.zero);
            System.Span<Vector2> v = stackalloc Vector2[] { new(c, 0), new(w - c, -1), new(w, c * 0.8f), new(w - 1, h), new(1, h + 2), new(0, c * 0.8f) };
            var q = new Pen(g.painter2D, new Vector2(6, 8));
            q.Poly(v, Shadow, Shadow, 10);
            p.Poly(v, Mustard, Ink, 10);
            System.Span<Vector2> inner = stackalloc Vector2[]
            {
                new(c + 4, 8),
                new(w - c - 4, 7),
                new(w - 8, c * 0.8f + 3),
                new(w - 9, h - 8),
                new(9, h - 6),
                new(8, c * 0.8f + 3),
            };
            p.Poly(inner, new Color(1, 1, 1, 0.10f), Fade(Cream, 0.75f), 2.2f);
            p.Disc(w / 2, 14, 11.5f, Ink).Disc(w / 2, 14, 8.5f, Cream).Disc(w / 2, 14, 5, Ink);
            p.Line($"M{w / 2 - 3:0} 14 C{w / 2 - 6:0} 4 {w / 2 - 2:0} -4 {w / 2:0} -8", Twine, 3);
        }
    }
}
