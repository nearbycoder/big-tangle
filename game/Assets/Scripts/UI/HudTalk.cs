using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>Somebody talks: a painted face, a name plate and the words, typed at the speed of speech. Lines wait for each other; long ones are cut where a person would breathe.</summary>
    public sealed class HudTalk : HudPart
    {
        struct Line
        {
            public Speaker who;
            public string text;
            public float born;
            public bool more;
        }

        readonly List<Line> queue = new();
        readonly VisualElement strip,
            plate;
        readonly Label name,
            words;
        readonly Portrait face;
        readonly StringBuilder text = new();
        Line now;
        bool on,
            dropped;
        float t,
            typed,
            wait,
            slide = 1,
            hop,
            mouth,
            clock,
            lift;
        int letters,
            shown = -1;
        Spring bounce;

        /// <summary>Letters in a second. In the first minutes there is more to look at than to read.</summary>
        static float Speed => S.stats.straps < Hands.Lessons ? 80 : 50;

        /// <summary>So long a line stays at most after the last letter.</summary>
        const float Stay = 4;

        public HudTalk(VisualElement layer)
        {
            Root = Make(layer);
            strip = Make(Root, "row");
            strip.style.paddingLeft = 118;
            strip.style.paddingRight = 26;
            strip.style.paddingTop = 20;
            strip.style.paddingBottom = 12;
            strip.generateVisualContent += Draw;
            Moves(strip);
            words = Say(strip, 0, "wrap-text", "c-ink");
            words.style.flexShrink = 1;
            words.style.flexGrow = 1;
            words.style.unityTextAlign = TextAnchor.UpperLeft;
            words.enableRichText = true;
            face = new Portrait(Speaker.Dot, 122);
            strip.Add(face);
            face.style.position = Position.Absolute;
            face.style.left = -16;
            face.style.bottom = -6;
            Moves(face);
            plate = Make(strip, "row", "center");
            Place(plate, 112, -20);
            plate.style.paddingLeft = plate.style.paddingRight = 14;
            plate.style.paddingTop = 5;
            plate.style.paddingBottom = 1;
            plate.generateVisualContent += g =>
            {
                var r = plate.layout;
                new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 8, Portrait.ColorOf(now.who), 4, 2, 5);
            };
            Turn(plate, -2);
            name = Say(plate, 0, "t-price", "c-cream");
            Show(strip, false);
            bounce.x = 1;
            Bus.OnSay += Hear;
        }

        public override void Dispose() => Bus.OnSay -= Hear;

        float Free => HudFrame.W - HudFrame.L - HudFrame.R;

        /// <summary>On a wide screen she sits in the lower left corner, away from the ball. On a phone the stick is there, so she hangs at the top.</summary>
        float Wide =>
            HudFrame.Touch ? Mathf.Min(680, Free < 1200 ? Free - 40 : Free - 760) : Mathf.Clamp(HudFrame.W * 0.31f, 410, 496) * (HudFrame.Big ? 1.08f : 1);
        static float Size => HudFrame.Type(HudFrame.Touch ? 25 : 23);

        public override void Fit()
        {
            float w = Wide;
            strip.style.width = w;
            strip.style.minHeight = 104;
            words.style.fontSize = Size;
            name.style.fontSize = HudFrame.Type(20);
            if (HudFrame.Touch)
                Place(Root, (HudFrame.W - w) / 2, HudFrame.T + 112);
            else
                Place(Root, HudFrame.L + 34, null, null, HudFrame.B + 20);
        }

        public override Rect? Covers
        {
            get
            {
                if (!on || slide > 0)
                    return null;
                var r = strip.worldBound;
                if (!HudFrame.Touch)
                    r.yMin -= 24; // the plate with the name
                return r;
            }
        }

        /// <summary>True while somebody talks or is about to.</summary>
        public bool Busy => on || queue.Count > 0;
        public bool Showing => on;

        /// <summary>The line on the screen, and for how long it has been there since its last letter.</summary>
        public string Words => on ? now.text : "";
        public float Read { get; private set; }
        HudBanner banner;
        HudBelt belt;

        /// <summary>Whoever is talking stops, and nobody else starts. For the beginning of a film.</summary>
        public void Hush()
        {
            queue.Clear();
            on = false;
            typed = wait = letters = 0;
            slide = 1;
            Show(strip, false);
        }

        /// <summary>Whoever is talking has said enough, because it is out of date: one line and everything that belongs to it, or all of them.</summary>
        public void Drop(string line = null)
        {
            queue.RemoveAll(q => line == null || line.Contains(q.text));
            if (!on || line != null && !line.Contains(now.text))
                return;
            typed = letters;
            wait = 0;
            now.more = false;
            dropped = true;
        }

        /// <summary>Lines that may follow now. On touch screens the speech hangs where the banner comes down, so they take turns.</summary>
        int Next => HudFrame.Touch && !(on && now.more) && (banner ??= Hud.I.Part<HudBanner>()).Coming ? 0 : queue.Count;

        void Hear(Speaker who, string said)
        {
            if (on && now.text == said || queue.Exists(q => q.text == said))
                return;
            if (Tension.Snapping && Tension.Value > 90)
            {
                queue.Clear();
                if (on)
                    wait = 0;
                typed = 1e6f;
            }
            int room = Mathf.Max(24, Mathf.FloorToInt((Wide - 160) / (Size * 0.5f) * (HudFrame.Touch ? 1.75f : 2.7f)));
            var rest = said;
            while (rest.Length > room)
            {
                int cut = -1;
                for (int i = 12; i < Mathf.Min(rest.Length - 1, room); i++)
                    if (rest[i] is '.' or '!' or '?' && rest[i + 1] == ' ')
                        cut = i + 1;
                if (cut < 0)
                    cut = rest.LastIndexOf(' ', room);
                if (cut < 1)
                    break;
                queue.Add(
                    new Line
                    {
                        who = who,
                        text = rest[..cut],
                        born = clock,
                        more = true,
                    }
                );
                rest = rest[(cut + 1)..];
            }
            queue.Add(
                new Line
                {
                    who = who,
                    text = rest,
                    born = clock,
                }
            );
            while (queue.Count > 5)
                queue.RemoveAt(0);
        }

        public override void Tick(float dt)
        {
            clock += dt;
            if (!on)
            {
                while (queue.Count > 0 && clock - queue[0].born > 14)
                    queue.RemoveAt(0);
                if (Next == 0)
                    return;
                bool same = slide < 0.5f;
                Begin();
                if (!same)
                {
                    slide = 1;
                }
            }
            else if (typed >= letters && wait <= 0 && Next > 0)
                Begin(); // the old line is over or on its way out: then the panel turns round and comes back
            t += dt;
            Read = typed >= letters ? Read + dt : 0;
            slide = Mathf.MoveTowards(slide, typed >= letters && wait <= 0 && Next == 0 ? 1.2f : 0, dt * (dropped ? 7 : 3.4f)); // out of date: out of the way
            float far = slide > 1 ? 1 : 1 - (typed >= letters && wait <= 0 ? 1 - slide * slide : Back(1 - slide));
            belt ??= Hud.I.Part<HudBelt>();
            float over = !HudFrame.Touch && belt.Covers is { } row ? HudFrame.H - HudFrame.B - row.yMin + 8 : 0; // the things in the belt lie under it
            lift = slide >= 1 ? over : Mathf.Lerp(lift, over, 1 - Mathf.Exp(-10 * dt));
            Shift(strip, 0, far * (HudFrame.Touch ? -190 : 230 + lift) - lift);
            strip.style.opacity = Mathf.Clamp01((1 - slide) * 4);
            if (slide >= 1 && typed >= letters && wait <= 0)
            {
                on = false;
                slide = 1;
                Show(strip, false);
                return;
            }
            if (typed < letters)
            {
                int was = (int)typed;
                typed = Mathf.Min(letters, typed + dt * Speed * (was > 0 && was < letters && now.text[was - 1] is '.' or '?' or '!' or ',' ? 0.16f : 1));
                int n = (int)typed;
                if (n != shown)
                {
                    Write(n);
                    if (n > 0 && char.IsLetterOrDigit(now.text[n - 1]))
                    {
                        if (n % 3 == 1)
                            Blip();
                        if (n % 2 == 0)
                        {
                            mouth = 0.35f + 0.65f * Mathf.Repeat(n * 0.618f, 1);
                            hop = 1;
                        }
                    }
                }
                if (typed >= letters)
                    wait = now.more ? 0.9f : Mathf.Min(Stay, 1.5f + letters * 0.036f);
            }
            else if (wait > 0)
            {
                wait -= dt;
                if (queue.Count > 0 && !now.more)
                    wait -= dt * 0.5f;
                if (wait <= 0 && Next > 0)
                    Begin();
            }
            mouth = Mathf.MoveTowards(mouth, 0, dt * 7);
            face.Mouth = mouth;
            face.Tick(dt);
            hop = Mathf.MoveTowards(hop, 0, dt * 6);
            var k = bounce.Tick(dt, 1, 3, 0.35f) + hop * 0.025f;
            Scale(face, 2 - k + hop * 0.02f, k);
            Turn(face, -3 + Mathf.Sin(t * 2.1f) * 2);
        }

        void Begin()
        {
            now = queue[0];
            queue.RemoveAt(0);
            bool newFace = !on || face.Who != now.who;
            on = true;
            dropped = false;
            t = typed = 0;
            wait = 0;
            letters = now.text.Length;
            shown = -1;
            Write(0);
            Show(strip, true);
            if (newFace)
            {
                face.Who = now.who;
                name.text = Portrait.NameOf(now.who);
                Show(plate, now.who != Speaker.None);
                plate.MarkDirtyRepaint();
                bounce.x = 0.7f;
                bounce.v = 4;
            }
        }

        /// <summary>The whole line is always laid out, the part nobody has said yet is invisible. So the words never jump.</summary>
        void Write(int n)
        {
            shown = n;
            text.Clear().Append(now.text, 0, n);
            if (n < letters)
                text.Append("<color=#00000000>").Append(now.text, n, letters - n).Append("</color>");
            words.text = text.ToString();
        }

        void Blip()
        {
            switch (now.who)
            {
                case Speaker.Hank:
                    Sfx.Play("hank_blip", null, 0.42f, 1, 0.07f);
                    break;
                case Speaker.Worsted:
                    Sfx.Play("worsted_blip", null, 0.42f, 1, 0.05f);
                    break;
                case Speaker.Waitress:
                    Sfx.Play("dot_blip", null, 0.36f, 1.3f, 0.08f);
                    break;
                case Speaker.Dot:
                    Sfx.Play("dot_blip", null, 0.42f, 1, 0.08f);
                    break;
            }
        }

        void Draw(MeshGenerationContext g)
        {
            var r = strip.layout;
            new Pen(g.painter2D, new Vector2(7, 8)).Board(0, 0, r.width, r.height, 18, Shadow, 0, 3, 8);
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Board(0, 0, r.width, r.height, 18, Cream, 5.5f, 3, 8);
            p.Board(6, 6, r.width - 12, r.height - 12, 13, Fade(White, 0.45f), 0, 2, 8);
        }
    }
}
