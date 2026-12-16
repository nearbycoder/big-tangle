using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>The middle of the view: a crosshair that says what the hands would do, the prompt of whatever can be used, and a line about the buttons.</summary>
    public sealed class HudAim : HudPart
    {
        enum Look
        {
            None,
            Dot,
            Snip,
            Pull,
            Rake,
            Grind,
            Missing,
            Hit,
            Silk,
            Plant,
            Throw,
            Ear,
            Free,
        }

        const float Half = 80;
        readonly VisualElement cross,
            sign,
            arrow,
            thread,
            prompt,
            hints;
        readonly Label promptText;
        readonly KeyCap cap;
        Look look = Look.None;
        float swings = -1,
            promptT,
            hintT,
            since,
            popped = 9,
            signT,
            veil = 1, // 0: a ball of twine hangs before the sign
            busy, // above 0: the last press was only just now
            proud; // above 0: a strap has just come off, not the moment to speak of missing tools
        int bites,
            allBites = 3,
            pulled = -1;
        Vector2 at;
        Strap shownStrap;
        string shownPrompt = "",
            shownHint = "";
        Spring kick,
            promptPop,
            signPop;
        float turn;
        readonly List<VisualElement> hintBits = new();

        public HudAim(VisualElement layer)
        {
            Root = Make(layer, "fill");
            thread = Make(Root);
            thread.style.position = Position.Absolute;
            thread.style.height = 9;
            thread.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            thread.generateVisualContent += DrawThread;
            Show(thread, false);
            sign = Square(DrawSign);
            arrow = Square(DrawArrow);
            cross = Square(Draw);
            Show(sign, false);
            Show(arrow, false);
            prompt = Make(Root, "row", "center");
            prompt.style.position = Position.Absolute;
            prompt.style.paddingLeft = 14;
            prompt.style.paddingRight = 20;
            prompt.style.paddingTop = 8;
            prompt.style.paddingBottom = 7;
            prompt.generateVisualContent += g =>
            {
                var r = prompt.layout;
                new Pen(g.painter2D, new Vector2(5, 6)).Board(0, 0, r.width, r.height, 13, Shadow, 0, 2, 7);
                new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 13, Cream, 4.5f, 2, 7);
            };
            prompt.style.translate = new Translate(Length.Percent(-50), 0);
            cap = new KeyCap("use", 42);
            cap.style.marginRight = 14;
            prompt.Add(cap);
            promptText = Say(prompt, 0, "t-strong");
            Show(prompt, false);
            hints = Make(Root, "row", "center");
            hints.style.position = Position.Absolute;
            hints.style.left = 0;
            hints.style.right = 0;
            Show(hints, false);
            kick.x = promptPop.x = signPop.x = wordPop.x = 1;
            Bus.OnDid += Did;
        }

        VisualElement Square(System.Action<MeshGenerationContext> draw)
        {
            var v = Make(Root);
            v.style.position = Position.Absolute;
            v.style.width = v.style.height = Half * 2;
            v.generateVisualContent += draw;
            Moves(v);
            return v;
        }

        public override void Dispose() => Bus.OnDid -= Did;

        void Did(Deed d, string detail, float n)
        {
            if (d is Deed.Rake or Deed.Tin or Deed.Moth)
                kick.v += 5;
            else if (d is Deed.Pull)
                signPop.v -= 8;
        }

        public override void Fit()
        {
            foreach (var v in new[] { cross, sign, arrow })
            {
                v.style.left = HudFrame.W / 2 - Half;
                v.style.top = HudFrame.H / 2 - Half;
            }
            thread.style.left = HudFrame.W / 2;
            thread.style.top = HudFrame.H / 2 - 4.5f;
            prompt.style.left = HudFrame.W / 2;
            prompt.style.top = HudFrame.H / 2 + 74;
            promptText.style.fontSize = HudFrame.Type(26);
            hints.style.top = HudFrame.H / 2 + 82;
            shownHint = null;
        }

        public override Rect? Covers =>
            shownPrompt != "" ? prompt.worldBound
            : hintT > 0 && shownHint != "" ? new Rect(HudFrame.W / 2 - 150 + at.x, HudFrame.H / 2 + (above ? -130 : 78) + at.y, 300, 40)
            : null;

        /// <summary>The prompt can be tapped.</summary>
        public Rect? Tap => shownPrompt != "" ? prompt.worldBound : null;

        public override void Tick(float dt)
        {
            var hands = Hands.I;
            var l = Look.None;
            if (Live)
            {
                l = Look.Dot;
                bool near = hands.HasSeen && hands.Seen.dist < Hands.Reach && hands.Seen.strap == null;
                if (hands.Carrying)
                    l = Look.Free;
                else if (hands.Special != "auto")
                    l = hands.Special switch
                    {
                        "can" => Look.Ear,
                        "pins" or "rocket_1" or "rocket_2" or "rocket_3" => hands.HasAim && hands.Aim.dist < 4 && hands.Aim.strap == null
                            ? Look.Plant
                            : Look.Throw,
                        _ => Look.Throw,
                    };
                else if (hands.AtPrey && hands.Says != Hands.Sign.Pull)
                    l = Look.Hit;
                else if (hands.Says != Hands.Sign.None)
                    l = hands.Says == Hands.Sign.Pull ? Look.Pull : Look.Snip;
                else if (near)
                    l =
                        !hands.Digging ? Look.Missing
                        : hands.Seen.mat == Mat.Cable ? Look.Grind
                        : hands.Seen.mat == Mat.Silk ? Look.Silk
                        : Look.Rake;
            }
            if (S.stats.straps != pulled)
            {
                proud = pulled >= 0 && S.stats.straps > pulled ? 1.6f : 0;
                pulled = S.stats.straps;
            }
            proud -= dt;
            if (proud > 0 && l == Look.Missing)
                l = Look.Dot;
            if (S.stats.swings != swings)
            {
                if (swings >= 0 && S.stats.swings > swings)
                {
                    kick.v += 3.5f;
                    signPop.v -= 3;
                    busy = 1.4f;
                }
                swings = S.stats.swings;
            }
            if (l != look)
            {
                look = l;
                kick.x = 0.72f;
                kick.v = 5;
                turn = l is Look.Missing ? 20 : 0;
                cross.MarkDirtyRepaint();
            }
            turn = Mathf.MoveTowards(turn, 0, dt * 80);
            var k = kick.Tick(dt, 1, 4.5f, 0.34f);
            Scale(cross, k, k);
            Turn(cross, look == Look.Missing ? Mathf.Sin(turn) * 8 : 0);
            Signing(dt);
            Prompting(dt);
            Hinting(dt);
        }

        // ---- the sign on the strap ------------------------------------------------------------------------------------------------------------------------
        /// <summary>The ring of bites, or the hand, hangs over the strap that the next press works on. That is the middle of the view, most of the time.</summary>
        void Signing(float dt)
        {
            bool on = look is Look.Snip or Look.Pull;
            since += dt;
            signT = Mathf.MoveTowards(signT, on ? 1 : 0, dt * (on ? 12 : 20));
            bool visible = signT > 0;
            Show(sign, visible);
            Show(arrow, visible && shownPull);
            if (!visible)
            {
                at = default;
                shownStrap = null;
                above = false;
                nudges = Hands.I.Nudges;
                Show(thread, false);
                hints.style.translate = new Translate(0, 0);
                return;
            }
            if (on)
            {
                var hands = Hands.I;
                var s = hands.Target;
                bool pull = look == Look.Pull;
                int left = pull ? 0 : Hands.Bites(s),
                    all = Mathf.Max(left, Hands.AllBites);
                if (pull != shownPull)
                {
                    shownPull = pull;
                    since = 0;
                    signPop.x = pull ? 0.35f : 0.7f;
                    signPop.v = pull ? 11 : 5;
                    Show(arrow, pull);
                    sign.MarkDirtyRepaint();
                }
                else if (s != shownStrap)
                {
                    signPop.x = 0.8f;
                    signPop.v = 4;
                    since = 1;
                }
                else if (left < bites)
                {
                    popped = 0;
                    signPop.v += 7;
                }
                if (left != bites || all != allBites)
                {
                    bites = left;
                    allBites = all;
                    sign.MarkDirtyRepaint();
                }
                if (hands.Nudges != nudges)
                { // the wrong button: this one, and that way
                    nudges = hands.Nudges;
                    since = 0;
                    signPop.x = 1.3f;
                    signPop.v = 10;
                    wordPop.v = 13;
                }
                var to = Vector2.zero;
                var mid = new Vector2(HudFrame.W, HudFrame.H) / 2;
                if (hands.TargetAway > 1 && HudFrame.Project(hands.TargetAt, out var p))
                {
                    // on the rope, also when the head turns. Never behind a panel, and never out of the picture
                    to = p - mid;
                    to.x = Mathf.Clamp(to.x, -HudFrame.W * 0.4f, HudFrame.W * 0.4f);
                    to.y = Mathf.Clamp(to.y, -HudFrame.H * 0.4f, HudFrame.H * 0.32f);
                    float over = above ? 120 : 54;
                    to = Hud.Beside(new Rect(mid.x + to.x - 56, mid.y + to.y - over, 112, 174)) - mid + new Vector2(56, over);
                    float m = to.magnitude;
                    to *= Mathf.InverseLerp(14, 46, m); // close by it stays in the crosshair
                }
                var push = pull ? Vector2.zero : Inwards(mid + to, s != shownStrap);
                shove = s != shownStrap ? push : Vector2.Lerp(shove, push, 1 - Mathf.Exp(-14 * dt));
                to += shove;
                if (pull && above)
                    Flip();
                if (s != shownStrap)
                    late = default;
                else if ((hands.TargetAt - rope).sqrMagnitude > 0.1f)
                    late += aimed - to; // to the other half of the strap it runs, it does not jump
                aimed = to;
                rope = hands.TargetAt;
                late *= Mathf.Exp(-15 * dt);
                at = aimed + late;
                shownStrap = s;
            }
            if (popped < 0.4f || since < 0.5f)
            {
                popped += dt;
                sign.MarkDirtyRepaint();
            }
            var k = signPop.Tick(dt, 1, 3.8f, 0.34f);
            Scale(sign, k, k);
            Scale(arrow, k, k);
            Shift(sign, at.x, at.y);
            Shift(arrow, at.x, at.y + 5 + 5 * Mathf.Sin(Time.unscaledTime * 8));
            bool hidden = shownStrap != null && Ball.I.Winds(Player.I.Eye, rope); // the ball of twine is nothing to snip
            veil = signT < 0.2f ? (hidden ? 0 : 1) : Mathf.MoveTowards(veil, hidden ? 0 : 1, dt * 12);
            sign.style.opacity = arrow.style.opacity = signT * veil;
            hints.style.translate = new Translate(at.x, at.y - (above ? 208 : 0));
            var w = wordPop.Tick(dt, 1, 3.8f, 0.34f);
            Scale(hints, w, w);
            var far = at.magnitude;
            if (far > 50 != aside)
            {
                aside = !aside;
                cross.MarkDirtyRepaint();
            }
            Show(thread, far > 62);
            if (far > 62)
            {
                thread.style.width = Mathf.Round(far) - 46;
                thread.style.rotate = new Rotate(Angle.Radians(Mathf.Atan2(at.y, at.x)));
                thread.style.opacity = signT * veil;
            }
        }

        /// <summary>How far the sign has to move so that it lies on the strap it speaks of and not on the one beside it. Near the lower edge the shears and the word go above the ring.</summary>
        Vector2 Inwards(Vector2 p, bool anew)
        {
            Hands.I.Edges(out var one, out var other);
            if (!HudFrame.Project(one, out var a) || !HudFrame.Project(other, out var b))
                return default;
            var d = b - a;
            float wide = d.magnitude;
            if (wide < 20)
                return default;
            d /= wide;
            float at = Vector2.Dot(p - a, d),
                below = Fits(d, at, wide, 1),
                over = Fits(d, at, wide, -1);
            if (p.y < 150)
                over = 999; // no room above in the picture
            else if (p.y > HudFrame.H - 170)
                below = 999;
            if (above ? Mathf.Abs(below) + (anew ? 0 : 30) < Mathf.Abs(over) : Mathf.Abs(over) + (anew ? 0 : 30) < Mathf.Abs(below))
                Flip();
            return d * Mathf.Clamp(above ? over : below, -96, 96);
        }

        /// <summary>How far along d the sign has to go to lie between the edges, with its word below (1) or above (-1). If there is no room for all of it: to the middle.</summary>
        static float Fits(Vector2 d, float at, float wide, int way)
        {
            const float ring = 50,
                word = 118;
            float side = Mathf.Abs(d.x) * 58,
                down = d.y * word * way, // the far end of the word
                ahead = Mathf.Max(ring, side + Mathf.Max(0, down)),
                behind = Mathf.Max(ring, side + Mathf.Max(0, -down)),
                room = wide - ahead - behind;
            return (room < 0 ? behind + room / 2 : Mathf.Clamp(at, behind, wide - ahead)) - at;
        }

        void Flip()
        {
            above = !above;
            sign.MarkDirtyRepaint();
        }

        bool above; // the shears and the word
        Vector2 shove;
        bool shownPull,
            aside;
        Vector2 aimed,
            late;
        Vector3 rope;
        int nudges;
        Spring wordPop;

        void Prompting(float dt)
        {
            var text = Live ? Interactable.Prompt ?? "" : "";
            if (text != shownPrompt)
            {
                bool was = shownPrompt != "";
                shownPrompt = text;
                if (text != "")
                {
                    promptText.text = text;
                    if (!was)
                    {
                        prompt.style.top = HudFrame.H / 2 + (Hands.I && Hands.I.Carrying ? -150 : 74);
                        promptPop.x = 0.7f;
                        promptPop.v = 4;
                    }
                    else
                        promptPop.v += 1.5f;
                    Show(prompt, true);
                    cap.Tick();
                }
            }
            promptT = Mathf.MoveTowards(promptT, text != "" ? 1 : 0, dt * 9);
            if (text == "" && promptT <= 0)
            {
                Show(prompt, false);
                return;
            }
            prompt.style.opacity = promptT;
            var k = promptPop.Tick(dt, 1, 3.8f, 0.36f);
            Scale(prompt, k, k);
            cap.Tick();
            var held = Interactable.Current && Interactable.Current.Hold > 0 ? Interactable.Progress : 0;
            cap.Ring = held;
            if (held > 0)
                Turn(cap, Mathf.Sin(Time.unscaledTime * 40) * held * 4);
            else
                Turn(cap, 0);
            if (!Touching && Controls.UseDown && text != "")
                promptPop.v -= 6;
        }

        static bool Touching => Controls.Device == Device.Touch;

        // ---- "Left click: snip" becomes a painted mouse and a word -------------------------------------------------------------------------------------
        void Hinting(float dt)
        {
            var h = Live && shownPrompt == "" ? Hands.I.Hint : "";
            if (Device != Controls.Device)
            {
                Device = Controls.Device;
                shownHint = null;
            }
            bool quiet = proud > 0 && look == Look.Dot;
            if (h != shownHint && !quiet) // the old words fade as they are
            {
                var first = string.IsNullOrEmpty(shownHint);
                if (h != "")
                {
                    Build(h);
                    if (first)
                        hintT = 0;
                }
                shownHint = h;
            }
            // whoever is cutting knows the button by now, and wants to see the cut. After a few straps the words only come when somebody hesitates
            busy -= dt;
            bool sign = look is Look.Snip or Look.Pull;
            pause = look == paused && busy <= 0 ? pause + dt : 0;
            paused = look;
            bool show = h != "" && !quiet && !(busy > 0 && look == Look.Snip && S.stats.straps > 0) && (!sign || S.stats.straps < Known || pause > 3);
            hintT = Mathf.MoveTowards(hintT, show ? 1 : 0, dt * (show ? 8 : 20)); // gone together with the picture
            Show(hints, hintT > 0);
            hints.style.opacity = hintT * (sign ? veil : 1);
        }

        /// <summary>After this many straps both buttons have been pressed often enough.</summary>
        const int Known = 5;
        float pause;
        Look paused;

        /// <summary>For the pilot: the picture and the word on the screen at the moment, "" while there is none.</summary>
        public string Picture =>
            signT <= 0 ? ""
            : shownPull ? "pull"
            : "snip";
        public string Word => hintT > 0 ? shownHint ?? "" : "";

        Device Device = (Device)(-1);
        static readonly (string word, string action)[] Words = { ("cut", "cut"), ("take", "take"), ("use", "use") };

        void Build(string h)
        {
            hints.Clear();
            foreach (var part in h.Split("    "))
            {
                var i = part.IndexOf(": ", System.StringComparison.Ordinal);
                string key = i > 0 ? part[..i] : null,
                    word = i > 0 ? part[(i + 2)..] : part,
                    action = null;
                if (key != null)
                    foreach (var (_, a) in Words)
                        if (Controls.Name(a) == key)
                            action = a;
                if (Touching && word is "snip" or "pull" or "rake" or "cut" && action != null && Touching)
                    continue;
                var box = Make(hints, "row");
                box.style.marginLeft = box.style.marginRight = 6;
                // a dark ground: rope is as pale as the letters
                box.style.backgroundColor = new Color(Ink.r, Ink.g, Ink.b, 0.8f);
                box.style.borderTopLeftRadius = box.style.borderBottomRightRadius = 15;
                box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = 11;
                box.style.paddingLeft = 8;
                box.style.paddingRight = 13;
                box.style.paddingTop = box.style.paddingBottom = 3;
                if (action != null && !Touching)
                {
                    var c = new KeyCap(action, 34);
                    c.style.marginRight = 8;
                    box.Add(c);
                }
                else if (key == null)
                {
                    var x = new Icon("cross", 26);
                    x.style.marginRight = 6;
                    box.Add(x);
                }
                var l = Say(box, 23, "t-strong", "c-cream");
                l.text = word;
            }
        }

        // ---- the crosshair --------------------------------------------------------------------------------------------------------------------------------
        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, new Vector2(Half, Half));
            switch (look)
            {
                case Look.Dot:
                    p.Disc(0, 0, 5.5f, Ink).Disc(0, 0, 3.2f, Cream);
                    break;
                case Look.Free:
                    p.Ring(0, 0, 8, Ink, 6).Ring(0, 0, 8, Cream, 2.6f);
                    break;
                case Look.Pull when !aside:
                    break;
                case Look.Snip:
                case Look.Pull:
                    p.Disc(0, 0, 5.5f, Ink).Disc(0, 0, 3.2f, Cream);
                    break;
                case Look.Silk:
                    p.Disc(0, 0, 24, Fade(Bulb, 0.35f));
                    Icon.Draw(new Pen(p.P, p.On(-19, -20), 0.6f), "hand", Cream);
                    break;
                case Look.Rake:
                    for (int i = -1; i <= 1; i++)
                    {
                        p.Line($"M{i * 9} -8 C{i * 9} 2 {i * 12} 6 {i * 12} 11", Ink, 7.5f);
                    }
                    p.Line("M-13 -9 H13", Ink, 7.5f);
                    for (int i = -1; i <= 1; i++)
                        p.Line($"M{i * 9} -8 C{i * 9} 2 {i * 12} 6 {i * 12} 11", Cream, 3.4f);
                    p.Line("M-13 -9 H13", Cream, 3.4f);
                    break;
                case Look.Grind:
                    p.Ring(0, 0, 15, Ink, 8).Ring(0, 0, 15, Cream, 3.6f);
                    for (int i = 0; i < 8; i++)
                    {
                        var a = i * 0.785f;
                        p.Stroke(Mathf.Cos(a) * 18, Mathf.Sin(a) * 18, Mathf.Cos(a + 0.22f) * 22, Mathf.Sin(a + 0.22f) * 22, Ink, 6);
                        p.Stroke(Mathf.Cos(a) * 18, Mathf.Sin(a) * 18, Mathf.Cos(a + 0.22f) * 22, Mathf.Sin(a + 0.22f) * 22, Cream, 2.6f);
                    }
                    p.Disc(0, 0, 4, Ink).Disc(0, 0, 2.2f, Cream);
                    break;
                case Look.Missing:
                    p.Rope("M-10 -10 L10 10 M10 -10 L-10 10", Tomato, 5.5f, 3);
                    break;
                case Look.Hit:
                    for (int i = 0; i < 4; i++)
                    {
                        var q = p.Turned(0, 0, 45 + i * 90);
                        q.Line("M0 -13 V-23", Ink, 9);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        var q = p.Turned(0, 0, 45 + i * 90);
                        q.Line("M0 -13 V-23", Mustard, 4.6f);
                    }
                    p.Disc(0, 0, 4.5f, Ink).Disc(0, 0, 2.6f, Mustard);
                    break;
                case Look.Plant:
                    p.Ring(0, 0, 17, Ink, 7.5f).Ring(0, 0, 17, Mustard, 3.6f);
                    p.Disc(0, 0, 5, Ink).Disc(0, 0, 2.8f, Cream);
                    for (int i = 0; i < 4; i++)
                    {
                        var q = p.Turned(0, 0, i * 90);
                        q.Line("M0 -24 V-28", Ink, 7).Line("M0 -24 V-28", Mustard, 3.2f);
                    }
                    break;
                case Look.Throw:
                    p.Line("M-16 6 C-8 -10 8 -10 16 4 M16 4 L16 -6 M16 4 L6 3", Ink, 8).Line("M-16 6 C-8 -10 8 -10 16 4 M16 4 L16 -6 M16 4 L6 3", Cream, 3.6f);
                    break;
                case Look.Ear:
                    for (int i = 0; i < 3; i++)
                        p.Ring(0, 0, 6 + i * 8, Ink, 6);
                    for (int i = 0; i < 3; i++)
                        p.Ring(0, 0, 6 + i * 8, Fade(i == 0 ? Mustard : Cream, 1 - i * 0.22f), 2.6f);
                    break;
            }
        }

        /// <summary>Whole: a ring with a piece for every bite it still takes, and the shears. Loose: the hand, with a little burst when it comes.</summary>
        void DrawSign(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, new Vector2(Half, Half));
            if (shownPull)
            {
                if (since < 0.45f)
                {
                    float f = Out(since / 0.45f),
                        w = 1 - f;
                    for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < 10; i++)
                    {
                        var a = i * 0.6283f + 0.3f;
                        float c = Mathf.Cos(a),
                            s = Mathf.Sin(a),
                            r0 = 34 + 24 * f,
                            r1 = r0 + 14 * w + 2;
                        p.Stroke(c * r0, s * r0, c * r1, s * r1, pass == 0 ? Ink : Mustard, pass == 0 ? 12 * w + 1 : 6 * w);
                    }
                }
                Icon.Draw(new Pen(p.P, p.On(-31, -36), 0.96f), "hand", Cream);
                return;
            }
            const float r = 43,
                open = 74; // degrees at the bottom, for the shears
            float part = (360 - open) / allBites,
                gap = Mathf.Min(part * 0.4f, 21);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < allBites; i++)
            {
                bool left = i >= allBites - bites;
                float a = (above ? 270 : 90) + open / 2 + i * part + gap / 2,
                    b = a + part - gap;
                if (pass == 0)
                    Piece(p, r, a, b, Ink, 15);
                else
                    Piece(p, r, a, b, left ? Cream : Tomato, 7.5f); // what is done stays red until the strap is loose
                if (!left && i == allBites - bites - 1 && popped < 0.35f)
                {
                    var f = popped / 0.35f;
                    Piece(p, r + 26 * Out(f), a, b, Fade(pass == 0 ? Ink : Tomato, 1 - f), (pass == 0 ? 15 : 8) * (1 - f * 0.6f));
                }
            }
            Icon.Draw(new Pen(p.P, p.On(-20, above ? -r - 18 : r - 22), 0.62f), "shears", Cream);
        }

        static void Piece(Pen p, float r, float from, float to, Color c, float width)
        {
            p.P.BeginPath();
            p.P.Arc(p.On(0, 0), r, Angle.Degrees(from), Angle.Degrees(to));
            p.P.strokeColor = c;
            p.P.lineWidth = width;
            p.P.Stroke();
        }

        /// <summary>Two arrowheads under the hand: towards you.</summary>
        static void DrawArrow(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, new Vector2(Half, Half));
            p.Line("M-17 36 L0 48 L17 36 M-12 51 L0 60 L12 51", Ink, 14).Line("M-17 36 L0 48 L17 36 M-12 51 L0 60 L12 51", Mustard, 6.5f);
        }

        /// <summary>From the middle of the view to the strap.</summary>
        static void DrawThread(MeshGenerationContext g)
        {
            var w = g.visualElement.layout.width;
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Stroke(16, 4.5f, w, 4.5f, Ink, 7).Stroke(16, 4.5f, w, 4.5f, Cream, 3);
        }
    }
}
