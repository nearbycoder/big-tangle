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

        readonly VisualElement cross,
            prompt,
            hints;
        readonly Label promptText;
        readonly KeyCap cap;
        Look look = Look.None;
        float cut,
            shownCut,
            hold,
            swings = -1,
            reach,
            promptT,
            hintT,
            prey;
        string shownPrompt = "",
            shownHint = "";
        Spring kick,
            promptPop;
        float turn;
        bool prepared;
        readonly List<VisualElement> hintBits = new();

        public HudAim(VisualElement layer)
        {
            Root = Make(layer, "fill");
            cross = Make(Root);
            cross.style.position = Position.Absolute;
            cross.style.width = cross.style.height = 96;
            cross.generateVisualContent += Draw;
            Moves(cross);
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
            kick.x = promptPop.x = 1;
            Bus.OnDid += Did;
        }

        public override void Dispose() => Bus.OnDid -= Did;

        void Did(Deed d, string detail, float n)
        {
            if (d is Deed.Cut or Deed.Rake or Deed.Tin or Deed.Moth)
                kick.v += d == Deed.Cut ? 9 : 5;
            else if (d is Deed.Pull)
                kick.v -= 8;
        }

        public override void Fit()
        {
            cross.style.left = HudFrame.W / 2 - 48;
            cross.style.top = HudFrame.H / 2 - 48;
            prompt.style.left = HudFrame.W / 2;
            prompt.style.top = HudFrame.H / 2 + 74;
            promptText.style.fontSize = HudFrame.Type(26);
            hints.style.top = HudFrame.H / 2 + 78;
            shownHint = null;
        }

        public override Rect? Covers =>
            shownPrompt != "" ? prompt.worldBound
            : hintT > 0 && shownHint != "" ? new Rect(HudFrame.W / 2 - 150, HudFrame.H / 2 + 74, 300, 40)
            : null;

        /// <summary>The prompt can be tapped.</summary>
        public Rect? Tap => shownPrompt != "" ? prompt.worldBound : null;

        public override void Tick(float dt)
        {
            var hands = Hands.I;
            var l = Look.None;
            float damage = 0;
            if (Live)
            {
                l = Look.Dot;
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
                else if (hands.AimStrap is { cut: true } && hands.Aim.dist < E.PullReach)
                    l = Look.Pull;
                else if (hands.HasAim && hands.Aim.dist < Hands.Reach)
                {
                    if (hands.Aim.strap != null)
                    {
                        if (!hands.Aim.strap.cut)
                        {
                            l = Look.Snip;
                            damage = Mathf.Clamp01(1 - hands.Aim.strap.hp / 3);
                        }
                    }
                    else
                        l =
                            hands.Hint.StartsWith("Needs") ? Look.Missing
                            : hands.Aim.mat == Mat.Cable ? Look.Grind
                            : hands.Aim.mat == Mat.Silk ? Look.Silk
                            : Look.Rake;
                }
                if (l is Look.Dot or Look.Rake or Look.Snip && (prey -= dt) < 0)
                {
                    prey = 0.1f;
                    target = Hittables.Aim(Player.I.Eye, Player.I.Look, Hands.Reach) != null;
                }
                if (target && l is Look.Dot or Look.Rake or Look.Snip)
                    l = Look.Hit;
            }
            if (S.stats.swings != swings)
            {
                if (swings >= 0 && S.stats.swings > swings)
                    kick.v += 3.5f;
                swings = S.stats.swings;
            }
            cut = Mathf.Lerp(cut, damage, 1 - Mathf.Exp(-20 * dt));
            if (l != look)
            {
                look = l;
                kick.x = 0.72f;
                kick.v = 5;
                cut = damage;
                turn = l is Look.Missing ? 20 : 0;
                cross.MarkDirtyRepaint();
            }
            else if (Mathf.Abs(cut - shownCut) > 0.01f)
            {
                shownCut = cut;
                cross.MarkDirtyRepaint();
            }
            turn = Mathf.MoveTowards(turn, 0, dt * 80);
            var k = kick.Tick(dt, 1, 4.5f, 0.34f);
            Scale(cross, k, k);
            Turn(cross, look == Look.Missing ? Mathf.Sin(turn) * 8 : 0);
            Prompting(dt);
            Hinting(dt);
        }

        bool target;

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
            if (h != shownHint)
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
            hintT = Mathf.MoveTowards(hintT, h != "" ? 1 : 0, dt * (h != "" ? 7 : 5));
            Show(hints, hintT > 0);
            hints.style.opacity = hintT;
        }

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
                box.style.marginLeft = box.style.marginRight = 12;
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
                l.style.textShadow = new TextShadow
                {
                    offset = new Vector2(2, 2.5f),
                    color = Ink,
                    blurRadius = 0,
                };
                l.style.unityTextOutlineColor = Ink;
                l.style.unityTextOutlineWidth = 1.2f;
            }
        }

        // ---- the crosshair --------------------------------------------------------------------------------------------------------------------------------
        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, new Vector2(48, 48));
            switch (look)
            {
                case Look.Dot:
                    p.Disc(0, 0, 5.5f, Ink).Disc(0, 0, 3.2f, Cream);
                    break;
                case Look.Free:
                    p.Ring(0, 0, 8, Ink, 6).Ring(0, 0, 8, Cream, 2.6f);
                    break;
                case Look.Snip:
                    Snip(p);
                    break;
                case Look.Pull:
                    Icon.Draw(new Pen(p.P, p.On(-19, -20), 0.6f), "hand", Cream);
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

        /// <summary>Two brackets that close like shears the more of the strap is cut.</summary>
        void Snip(Pen p)
        {
            float gap = Mathf.Lerp(19, 8, cut);
            var c = Color.Lerp(Cream, Mustard, cut);
            for (int pass = 0; pass < 2; pass++)
            for (int s = -1; s <= 1; s += 2)
                p.Line(
                    $"M{s * (gap - 7):0.0} -15 L{s * gap:0.0} -15 C{s * (gap + 5):0.0} -8 {s * (gap + 5):0.0} 8 {s * gap:0.0} 15 L{s * (gap - 7):0.0} 15",
                    pass == 0 ? Ink : c,
                    pass == 0 ? 9 : 4.2f
                );
            p.Disc(0, 0, 4.5f, Ink).Disc(0, 0, 2.5f, c);
            if (cut > 0.02f)
                p.Arc(0, 0, 32, cut, Ink, 8).Arc(0, 0, 32, cut, Mustard, 4);
        }
    }
}
