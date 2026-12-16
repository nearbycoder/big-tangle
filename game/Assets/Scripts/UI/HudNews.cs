using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>Good news on cards under the clock: ribbons, breakfasts, new tools, finds for the museum.</summary>
    public sealed class HudToasts : HudPart
    {
        struct News
        {
            public string art,
                title,
                line;
            public Color paint,
                ink;
            public float stay;
        }

        sealed class Card
        {
            public VisualElement box;
            public Icon icon;
            public Label title,
                line;
            public float t;
            public News news;
            public bool on;
            public Spring pop;
        }

        readonly Queue<News> queue = new();
        readonly Card[] cards = new Card[2];
        int room = 2;
        float gap;

        public HudToasts(VisualElement layer)
        {
            Root = Make(layer, "col");
            Root.style.alignItems = Align.FlexEnd;
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i] = new Card();
                var b = c.box = Make(Root, "row");
                b.style.width = 308;
                b.style.minHeight = 82;
                b.style.marginBottom = 12;
                b.style.paddingLeft = 12;
                b.style.paddingRight = 16;
                b.style.paddingTop = 8;
                b.style.paddingBottom = 6;
                Moves(b);
                b.generateVisualContent += g =>
                {
                    var r = b.layout;
                    new Pen(g.painter2D, new Vector2(6, 7)).Board(0, 0, r.width, r.height, 14, Shadow, 0, 2, 3);
                    new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 14, c.news.paint, 5, 2, 3);
                };
                c.icon = new Icon("star", 60);
                Moves(c.icon);
                b.Add(c.icon);
                var text = Make(b, "col");
                text.style.flexShrink = 1;
                text.style.marginLeft = 12;
                c.title = Say(text, 0, "t-strong", "wrap-text");
                c.line = Say(text, 0, "wrap-text");
                Show(b, false);
            }
            Bus.OnRibbon += Ribbon;
            Bus.OnPerk += Perk;
            Bus.OnBought += Bought;
            Bus.OnCurioSold += Curio;
        }

        public override void Dispose()
        {
            Bus.OnRibbon -= Ribbon;
            Bus.OnPerk -= Perk;
            Bus.OnBought -= Bought;
            Bus.OnCurioSold -= Curio;
        }

        public override void Fit()
        {
            float top = HudFrame.T + 140,
                right = HudFrame.R + 16;
            if (HudFrame.Touch)
            {
                top += 168;
                right += 160;
                room = 1;
            }
            else
            {
                float free = HudFrame.H - HudFrame.B - 244 - 304 - top;
                if (free < (HudFrame.Big ? 150 : 138))
                    right += 156;
                room = free > (HudFrame.Big ? 296 : 246) ? 2 : 1;
            }
            Place(Root, null, top, right);
            foreach (var c in cards)
            {
                c.title.style.fontSize = HudFrame.Type(21);
                c.line.style.fontSize = HudFrame.Type(17.5f);
            }
        }

        public override Rect? Covers
        {
            get
            {
                foreach (var c in cards)
                    if (c.on && c.t > 0.4f)
                        return Root.worldBound;
                return null;
            }
        }

        void Ribbon(string id)
        {
            foreach (var r in Content.Ribbons)
                if (r.id == id)
                    Add("ribbon", r.name, r.line, TealDark, Cream, 5);
        }

        void Perk(string id)
        {
            foreach (var p in Content.Perks)
                if (p.id == id)
                    Add("cup", p.name, p.line, Mustard, Ink, 5);
        }

        void Bought(ItemDef i)
        {
            if (!i.repeat)
                Add(Icon.ForItem(i.id), i.name, i.facts.Length > 0 ? i.facts[0] : "Yours now", Cream, Ink, 3);
        }

        void Curio(CurioDef c, bool first)
        {
            if (first)
                Add("museum", c.name, "New on the shelf: " + S.museum.Count + " of " + Content.Curios.Length, Pink, Ink, 4.5f);
        }

        /// <summary>Puts any card into the line.</summary>
        public void Add(string art, string title, string line, Color paint, Color ink, float stay)
        {
            if (queue.Count < 6)
                queue.Enqueue(
                    new News
                    {
                        art = art,
                        title = title,
                        line = line,
                        paint = paint,
                        ink = ink,
                        stay = stay,
                    }
                );
        }

        public override void Tick(float dt)
        {
            int up = 0;
            foreach (var c in cards)
                if (c.on)
                    up++;
            gap -= dt;
            bool hush = S.stats.straps < Hands.Lessons && (Ball.I.Winding > 0 || Hands.I.Clearing); // there is something better to see
            if (queue.Count > 0 && up < room && gap <= 0 && !hush)
            {
                gap = 0.35f;
                foreach (var c in cards)
                    if (!c.on)
                    {
                        c.on = true;
                        c.t = 0;
                        c.news = queue.Dequeue();
                        c.icon.Art = c.news.art;
                        c.title.text = c.news.title;
                        c.line.text = c.news.line;
                        c.title.style.color = c.line.style.color = c.news.ink;
                        Show(c.box, true);
                        c.box.BringToFront();
                        c.box.MarkDirtyRepaint();
                        c.pop.x = 0.2f;
                        c.pop.v = 0;
                        Sfx.Play("page", null, 0.35f, 1.1f);
                        break;
                    }
            }
            foreach (var c in cards)
            {
                if (!c.on)
                    continue;
                c.t += dt;
                if (up > room && c.t > 0.5f && c.t < c.news.stay)
                {
                    up--;
                    c.t = c.news.stay;
                }
                float stay = queue.Count > 1 ? Mathf.Min(2.4f, c.news.stay) : c.news.stay,
                    x = c.t < 0.45f ? (1 - Back(c.t / 0.45f)) * 420
                    : c.t > stay ? Mathf.Pow((c.t - stay) / 0.35f, 2) * 460
                    : 0;
                Shift(c.box, x + HudFrame.R * (x > 0 ? 1 : 0), 0);
                Turn(c.box, 1.2f + (c.t < 0.45f ? (1 - c.t / 0.45f) * 7 : 0));
                if (c.t > 0.3f)
                {
                    var k = c.pop.Tick(dt, 1, 2.6f, 0.26f);
                    Scale(c.icon, k, k);
                }
                else
                    Scale(c.icon, 0.2f, 0.2f);
                if (c.t > stay + 0.35f)
                {
                    c.on = false;
                    Show(c.box, false);
                }
            }
        }
    }

    /// <summary>The strip at the top while something is going on in town: what, what to do about it, and how long it lasts.</summary>
    public sealed class HudEvent : HudPart
    {
        readonly VisualElement strip,
            bar;
        readonly Icon icon;
        readonly Label title,
            line;
        string now = "";
        float away = 1,
            total = 1,
            part = -1,
            snapLeft,
            look;
        Spring pop;
        bool snap;
        Color paint = Teal;
        readonly HudBanner banner;

        public HudEvent(VisualElement layer, HudBanner banner)
        {
            this.banner = banner;
            Root = Make(layer);
            Place(Root, 0, 0, 0);
            Root.style.alignItems = Align.Center;
            strip = Make(Root, "row");
            strip.style.height = 72;
            strip.style.paddingLeft = 10;
            strip.style.paddingRight = 22;
            Moves(strip);
            strip.generateVisualContent += g =>
            {
                var r = strip.layout;
                new Pen(g.painter2D, new Vector2(6, 7)).Board(0, 0, r.width, r.height, 15, Shadow, 0, 2, 6);
                new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 15, paint, 5, 2, 6);
            };
            icon = new Icon("bus", 56);
            strip.Add(icon);
            Moves(icon);
            var text = Make(strip, "col");
            text.style.marginLeft = 12;
            var r = Make(text, "row");
            title = Say(r, 0, "t-price", "c-cream");
            line = Say(r, 0, "t-strong", "c-cream");
            line.style.marginLeft = 12;
            bar = Make(text);
            bar.style.height = 14;
            bar.style.marginTop = 2;
            bar.style.minWidth = 250;
            bar.generateVisualContent += Draw;
            Show(strip, false);
            pop.x = 1;
            Bus.OnSnapback += Snap;
        }

        public override void Dispose() => Bus.OnSnapback -= Snap;

        void Snap(bool start)
        {
            snap = start;
            snapLeft = Tension.SnapSeconds;
        }

        public override void Fit()
        {
            Root.style.top = HudFrame.T + 14;
            title.style.fontSize = HudFrame.Type(23);
            line.style.fontSize = HudFrame.Type(18.5f);
        }

        public override Rect? Covers => now != "" && away < 0.1f ? strip.worldBound : null;

        static (string art, string title, string line, Color paint) About(string id) =>
            id switch
            {
                "snap" => ("snap", "Snapback", "Stand back", Tomato),
                "bus" => ("bus", "Tour bus", "Everything pays 50% more", Teal),
                "devil" => ("devil", "Dust devil", "It sweeps the yarn to the barn", new Color(0.70f, 0.42f, 0.26f)),
                "weed" or "tumbleweed" => ("weed", "Golden tumbleweed", "Catch it", Grape),
                "inspector" => ("clipboard", "County inspector", "Keep it under 50", Plum),
                "moths" or "moth" or "night" => ("moth", "Moth night", "Guard your yarn", new Color(0.24f, 0.22f, 0.45f)),
                _ => ("star", char.ToUpper(id[0]) + id[1..], "", Teal),
            };

        public override void Tick(float dt)
        {
            if (snap)
            {
                if (Game.Playing)
                    snapLeft -= dt;
                if (!Tension.Snapping)
                    snap = false;
            }
            var id =
                snap ? "snap"
                : BigTangle.Events.I ? BigTangle.Events.I.Now ?? ""
                : "";
            float left =
                snap ? snapLeft
                : BigTangle.Events.I ? BigTangle.Events.I.Left
                : 0;
            if (banner.Up)
                id = "";
            if (id != now && away >= 1 && id != "")
            {
                now = id;
                var a = About(id);
                icon.Art = a.art;
                title.text = a.title;
                line.text = a.line;
                paint = a.paint;
                total = Mathf.Max(left, 1);
                Show(strip, true);
                strip.MarkDirtyRepaint();
                pop.x = 0.4f;
            }
            bool here = id == now && id != "";
            away = Mathf.MoveTowards(away, here ? 0 : 1, dt * 3);
            if (away >= 1)
            {
                if (!here)
                {
                    now = "";
                    Show(strip, false);
                }
                return;
            }
            float y = here ? 1 - Back(1 - away) : away * away;
            Shift(strip, 0, -y * (120 + HudFrame.T));
            var k = pop.Tick(dt, 1, 2.6f, 0.3f);
            Scale(icon, k, k);
            Turn(icon, Mathf.Sin(Time.unscaledTime * 5) * 5);
            Turn(strip, 0.7f);
            total = Mathf.Max(total, left);
            var p = Mathf.Clamp01(left / total);
            if (Mathf.Abs(p - part) > 0.004f)
            {
                part = p;
                bar.MarkDirtyRepaint();
            }
            if (now == "inspector" && (look -= dt) < 0)
            {
                look = 0.25f;
                bool bad = Tension.Value > 42;
                line.text = bad ? "Easy, it is at " + Mathf.RoundToInt(Tension.Value) : "Keep it under 50";
                var c = Tension.Value >= 50 ? Tomato : Plum;
                if (c != paint)
                {
                    paint = c;
                    strip.MarkDirtyRepaint();
                }
            }
        }

        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            float w = bar.layout.width;
            p.Stroke(6, 7, w - 6, 7, Ink, 12);
            if (part > 0.01f)
            {
                float e = 6 + (w - 12) * part;
                p.Stroke(6, 7, e, 7, part < 0.25f ? Coral : Mustard, 6.5f);
                for (float x = 12; x < e - 2; x += 9)
                    p.Stroke(x - 2, 10, x + 2, 4, Fade(White, 0.5f), 1.8f);
            }
        }
    }

    /// <summary>The big sign on two ropes that drops in when something opens or a day begins.</summary>
    public sealed class HudBanner : HudPart
    {
        readonly Queue<(string title, string line)> queue = new();
        readonly VisualElement swing,
            board;
        readonly Label title,
            line;
        float t = -1,
            blink;
        int phase;
        Spring turn;
        string shownTitle;
        bool opening,
            hello;

        public HudBanner(VisualElement layer)
        {
            Root = Make(layer);
            Place(Root, 0, 0, 0);
            Root.style.alignItems = Align.Center;
            swing = Make(Root);
            swing.style.transformOrigin = new TransformOrigin(Length.Percent(50), -260);
            Moves(swing);
            board = Make(swing, "col", "center");
            board.style.paddingLeft = board.style.paddingRight = 58;
            board.style.paddingTop = 30;
            board.style.paddingBottom = 24;
            board.style.minWidth = 420;
            board.generateVisualContent += Draw;
            title = Say(board, 0, "t-title", "c-cream", "t-drop", "ta-c");
            line = Say(board, 0, "t-script", "c-mustard", "ta-c");
            Show(swing, false);
            Bus.OnBanner += Add;
        }

        public override void Dispose() => Bus.OnBanner -= Add;

        public override void Fit()
        {
            Root.style.top = HudFrame.T + (HudFrame.Touch ? 108 : 74);
            title.style.fontSize = HudFrame.Type(HudFrame.Touch ? 47 : 58);
            line.style.fontSize = HudFrame.Type(HudFrame.Touch ? 27 : 33);
            line.style.marginTop = -4;
        }

        public override Rect? Covers => Up && t is > 0.5f and < 3.1f ? board.worldBound : null;

        /// <summary>Is it on the screen?</summary>
        public bool Up => t >= 0;

        /// <summary>Where its lower edge hangs, in interface units.</summary>
        public float Low => Root.resolvedStyle.top + board.layout.height * size;
        float size = 1;
        HudToasts toasts;

        /// <summary>Is it on the screen or about to come?</summary>
        public bool Coming => Up || queue.Count > 0;

        void Add(string a, string b)
        {
            foreach (var q in queue)
                if (q.title == a)
                    return;
            if (Up && shownTitle == a)
                return;
            if (queue.Count < 5)
                queue.Enqueue((a, b));
        }

        public override void Tick(float dt)
        {
            if (t < 0)
            {
                if (queue.Count == 0 || HudFrame.Touch && Hud.I.Part<HudTalk>() is { Showing: true })
                    return;
                var (a, b) = queue.Dequeue();
                shownTitle = a;
                title.text = a;
                line.text = b ?? "";
                Show(line, !string.IsNullOrEmpty(b));
                t = 0;
                turn.x = 0;
                turn.v = 0;
                hit = false;
                opening = b is "Now open" or "New things for sale";
                hello = a == Content.Hello;
                Show(swing, true);
                Shift(swing, 0, -600);
                board.MarkDirtyRepaint();
                Sfx.Play(opening ? "unlock" : "creak", null, opening ? 0.8f : 0.4f, 1.2f);
            }
            t += dt;
            const float stay = 3.1f;
            if (hello && t is > 0.5f and < stay && (Controls.CutDown || Controls.TakeDown || Hands.I.Target != null))
                t = stay; // whoever has reached the ball wants to see the ball
            float y;
            if (t < 0.34f)
            {
                var f = t / 0.34f;
                y = -420 * (1 - f * f);
            }
            else if (t < stay)
            {
                if (!hit)
                {
                    hit = true;
                    turn.v = Random.value < 0.5f ? 27 : -27;
                    Sfx.Play("land", null, 0.5f, 0.8f);
                    if (opening)
                        Hud.Confetti(new Vector2(HudFrame.W / 2, HudFrame.T + 170), 46, 760);
                }
                var f = t - 0.34f;
                y = -Mathf.Abs(Mathf.Sin(f * 11)) * Mathf.Exp(-f * 7) * 46;
            }
            else
            {
                var f = (t - stay) / 0.4f;
                y = Mathf.Sin(Mathf.Min(f, 0.25f) * Mathf.PI * 2) * 16 - Mathf.Pow(Mathf.Max(0, f - 0.25f) / 0.75f, 2) * 460;
                if (f >= 1)
                {
                    t = -1;
                    Show(swing, false);
                    return;
                }
            }
            var wide = board.layout.width;
            toasts ??= Hud.I.Part<HudToasts>();
            float side = HudFrame.L + 358; // the list on the left, the cards on the right
            if (toasts.Covers is { width: > 1 } cards)
                side = Mathf.Max(side, HudFrame.W - cards.xMin + 8);
            var fits = wide > 10 ? Mathf.Clamp((HudFrame.W - 2 * side) / (wide + 20), 0.6f, 1) : 1;
            size = t < 0.2f ? fits : Mathf.Lerp(size, fits, 1 - Mathf.Exp(-16 * dt));
            Scale(swing, size, size);
            Shift(swing, 0, y + 260 * (1 - size) - HudFrame.T * (t < 0.34f ? 1 - t / 0.34f : 0));
            Turn(swing, turn.Tick(dt, 0, 0.9f, 0.12f));
            if ((blink -= dt) < 0)
            {
                blink = 0.14f;
                phase++;
                board.MarkDirtyRepaint();
            }
        }

        bool hit;

        void Draw(MeshGenerationContext g)
        {
            float w = board.layout.width,
                h = board.layout.height;
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Rope($"M{w * 0.2f:0} 6 V-600 M{w * 0.8f:0} 6 V-600", Twine, 6, 3);
            new Pen(g.painter2D, new Vector2(9, 11)).Board(0, 0, w, h, 22, Shadow, 0, 4, 2);
            p.Board(0, 0, w, h, 22, TealDark, 7, 4, 2);
            p.Board(10, 10, w - 20, h - 20, 15, opening ? Tomato : Teal, 4, 3, 2);
            Bulbs(p, 5, 5, w - 10, h - 10, 17, 26, phase, 4.2f);
            p.Disc(w * 0.2f, 5, 6, Ink).Disc(w * 0.8f, 5, 6, Ink).Disc(w * 0.2f, 5, 3.4f, Steel).Disc(w * 0.8f, 5, 3.4f, Steel);
        }

        /// <summary>Marquee bulbs around a board; every third one is lit and they run.</summary>
        public static void Bulbs(Pen p, float x, float y, float w, float h, float r, float gap, int phase, float size)
        {
            float sw = w - 2 * r,
                sh = h - 2 * r,
                arc = r * Mathf.PI / 2,
                all = 2 * (sw + sh) + 4 * arc;
            int n = Mathf.RoundToInt(all / gap / 3) * 3;
            for (int i = 0; i < n; i++)
            {
                float s = i * all / n;
                Vector2 a;
                if (s < sw)
                    a = new(x + r + s, y);
                else if ((s -= sw) < arc)
                {
                    var k = s / r;
                    a = new(x + w - r + Mathf.Sin(k) * r, y + r - Mathf.Cos(k) * r);
                }
                else if ((s -= arc) < sh)
                    a = new(x + w, y + r + s);
                else if ((s -= sh) < arc)
                {
                    var k = s / r;
                    a = new(x + w - r + Mathf.Cos(k) * r, y + h - r + Mathf.Sin(k) * r);
                }
                else if ((s -= arc) < sw)
                    a = new(x + w - r - s, y + h);
                else if ((s -= sw) < arc)
                {
                    var k = s / r;
                    a = new(x + r - Mathf.Sin(k) * r, y + h - r + Mathf.Cos(k) * r);
                }
                else if ((s -= arc) < sh)
                    a = new(x, y + h - r - s);
                else
                {
                    var k = (s - sh) / r;
                    a = new(x + r - Mathf.Cos(k) * r, y + r - Mathf.Sin(k) * r);
                }
                bool lit = (i + phase) % 3 != 0;
                if (lit)
                    p.Disc(a.x, a.y, size * 2.3f, Fade(Mustard, 0.28f));
                p.Disc(a.x, a.y, size + 1.6f, Ink).Disc(a.x, a.y, size, lit ? Bulb : MustardDark);
                if (lit)
                    p.Disc(a.x - size * 0.25f, a.y - size * 0.25f, size * 0.45f, White);
            }
        }
    }

    /// <summary>On the dark curtain while the world is being built: a ball of twine that winds itself up. Opens the curtain when the game is ready.</summary>
    public static class HudLoader
    {
        /// <summary>The ball is still being wound: whoever opens the curtain now would spoil it.</summary>
        public static bool Busy { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Busy = false;

        static readonly string[] Lines =
        {
            "Finding the end of it",
            "Counting the strands",
            "Waking the cats",
            "Waking the cats again",
            "Putting the kettle on",
            "Opening the gate",
        };

        public static void Hang(VisualElement curtain)
        {
            if (curtain == null)
                return;
            Busy = true;
            var box = Ui.Box("fill", "center", "col");
            box.pickingMode = PickingMode.Ignore;
            curtain.Add(box);
            var ball = new VisualElement { pickingMode = PickingMode.Ignore };
            ball.style.width = ball.style.height = 260;
            box.Add(ball);
            var text = Ui.Text(Lines[0], "t-script", "c-mustard");
            text.style.fontSize = 34;
            text.style.marginTop = 8;
            box.Add(text);
            float shown = 0,
                time = 0,
                turn = 0;
            int line = 0;
            bool open = false;
            ball.generateVisualContent += g => Draw(g, shown, turn);
            IVisualElementScheduledItem job = null;
            job = box
                .schedule.Execute(s =>
                {
                    if (open)
                    {
                        job.Pause();
                        box.RemoveFromHierarchy();
                        return;
                    }
                    float dt = Mathf.Min(s.deltaTime / 1000f, 0.1f);
                    time += dt;
                    float to = Game.I
                        ? Game.I.Ready
                            ? 1
                            : Game.I.Loading
                        : 0;
                    shown = Mathf.MoveTowards(shown, to, dt * (Game.I && Game.I.Ready ? 3 : 0.9f));
                    turn += dt * 260;
                    ball.MarkDirtyRepaint();
                    int l = Mathf.Min(Lines.Length - 1, (int)(shown * Lines.Length));
                    if (l != line)
                    {
                        line = l;
                        text.text = Lines[l];
                    }
                    if (Game.I && Game.I.Ready && shown >= 0.999f)
                    {
                        if (Ui.Now is Panel.None or Panel.Title)
                            Ui.Fade(0, 0.9f);
                        box.style.opacity = 0;
                        box.style.transitionProperty = new List<StylePropertyName> { "opacity" };
                        box.style.transitionDuration = new List<TimeValue> { new(0.25f) };
                        open = true;
                        Busy = false;
                        job.ExecuteLater(500);
                    }
                })
                .Every(16);
        }

        static void Draw(MeshGenerationContext g, float f, float turn)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            float r = Mathf.Lerp(16, 88, Mathf.Pow(f, 0.6f));
            const float x = 130,
                y = 130;
            var a = turn * Mathf.Deg2Rad;
            float ex = x + Mathf.Cos(a) * r,
                ey = y + Mathf.Sin(a) * r * 0.94f;
            p.Line($"M{ex:0.0} {ey:0.0} C{ex + 60:0} {ey + 10:0} 220 190 300 236", Ink, 9)
                .Line($"M{ex:0.0} {ey:0.0} C{ex + 60:0} {ey + 10:0} 220 190 300 236", Twine, 4.5f);
            p.Disc(x, y, r + 5, Ink).Disc(x, y, r, Twine);
            int n = 3 + (int)(f * 15);
            for (int i = 0; i < n; i++)
            {
                float s = i * 2.399f,
                    q = Mathf.Repeat(i * 0.618f, 1) * 1.5f - 0.75f,
                    half = Mathf.Sqrt(1 - q * q) * r * 0.94f;
                var u = p.Turned(x, y, s * 57.3f);
                float o = q * r;
                u.Line(
                    $"M{x - half:0.0} {y + o:0.0} Q{x:0.0} {y + o + r * 0.34f:0.0} {x + half:0.0} {y + o:0.0}",
                    i % 3 == 0 ? Shade(Twine, 0.3f) : TwineDark,
                    3.2f
                );
            }
            p.Disc(x - r * 0.36f, y - r * 0.4f, r * 0.14f, Fade(White, 0.35f));
        }
    }
}
