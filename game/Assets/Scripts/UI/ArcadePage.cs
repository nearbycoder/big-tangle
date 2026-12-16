using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>
    /// The cabinet in the motel lounge, seen from very close. The game on the glass is MothPanic. This page draws the cabinet around it,
    /// reads keys, stick, mouse and finger, and looks after the high score.
    /// </summary>
    public sealed class ArcadePage : Page
    {
        static readonly Color Ink = new Color32(0x22, 0x0C, 0x24, 255),
            Plum = new Color32(0x5E, 0x2C, 0x50, 255),
            Teal = new Color32(0x1F, 0x8F, 0x8E, 255),
            TealDark = new Color32(0x14, 0x60, 0x5F, 255),
            Mustard = new Color32(0xF2, 0xB1, 0x34, 255),
            Tomato = new Color32(0xE2, 0x48, 0x2E, 255),
            Coral = new Color32(0xF4, 0x7F, 0x5C, 255),
            Cream = new Color32(0xFF, 0xF0, 0xD2, 255),
            Pink = new Color32(0xF2, 0x9B, 0xB4, 255),
            Mint = new Color32(0x9A, 0xD8, 0xBC, 255);
        const float Sw = MothPanic.W,
            Sh = MothPanic.H;

        /// <summary>The run on the glass. It waits here when somebody walks away in the middle of it.</summary>
        public MothPanic Run { get; private set; }

        /// <summary>The page itself, once it has been opened.</summary>
        public static ArcadePage Last { get; private set; }
        readonly VisualElement cab = new(),
            glass = new(),
            flash = new(),
            shell = new(),
            over = new(),
            bulbs = new(),
            stick = new(),
            note,
            card;
        readonly VisualElement[] knobs = new VisualElement[3];
        readonly Picture sky = new(),
            play = new(),
            how = new(),
            crest = new();
        readonly Label moth,
            panic,
            sticker,
            noteText,
            noteBig,
            stamp,
            l1,
            l2;
        readonly Button leave;
        float u,
            left,
            top,
            w,
            h,
            on,
            wait,
            aim = -1,
            mouseAge = 9,
            shake,
            blink,
            pressed,
            boughtTime;
        bool pointer,
            fireWas,
            owed400,
            owed1500,
            played,
            small;
        Device shown = (Device)99;
        MothPanic.Stage was;
        int bulbStep;

        public ArcadePage()
        {
            Root.Add(cab);
            cab.AddToClassList("pop");
            Full(cab);
            cab.pickingMode = PickingMode.Ignore;
            shell.generateVisualContent += Shell;
            Full(shell);
            cab.Add(shell);
            bulbs.generateVisualContent += Bulbs;
            Full(bulbs);
            cab.Add(bulbs);
            glass.style.position = Position.Absolute;
            glass.style.overflow = Overflow.Hidden;
            glass.style.backgroundColor = new Color(0.03f, 0.02f, 0.06f);
            cab.Add(glass);
            Full(sky);
            Full(play);
            glass.Add(sky);
            glass.Add(play);
            Full(flash);
            flash.style.backgroundColor = new Color(0.9f, 1, 0.95f);
            glass.Add(flash);
            Full(over);
            over.generateVisualContent += Over;
            cab.Add(over);
            moth = Sign("MOTH", Cream, new Color(1, 0.85f, 0.5f, 0.8f));
            moth.style.unityTextAlign = TextAnchor.MiddleRight;
            panic = Sign("PANIC", Coral, new Color(1, 0.35f, 0.2f, 0.9f));
            panic.style.unityTextAlign = TextAnchor.MiddleLeft;
            crest.style.position = Position.Absolute;
            cab.Add(crest);
            sticker = Ui.Text("FREE PLAY. DOT LOST THE KEY.", "t-strong");
            sticker.style.position = Position.Absolute;
            sticker.style.color = Plum;
            sticker.style.backgroundColor = Cream;
            sticker.style.unityTextAlign = TextAnchor.MiddleCenter;
            sticker.style.rotate = new Rotate(-1.5f);
            cab.Add(sticker);
            stick.style.position = Position.Absolute;
            stick.generateVisualContent += Stick;
            stick.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            cab.Add(stick);
            var colours = new[] { Mustard, Tomato, Pink };
            for (int i = 0; i < 3; i++)
            {
                var c = colours[i];
                var k = knobs[i] = new VisualElement();
                k.style.position = Position.Absolute;
                k.generateVisualContent += m => Knob(m, c);
                cab.Add(k);
            }
            note = Ui.Box("paper", "tilt-r4");
            note.style.position = Position.Absolute;
            note.style.width = 210;
            noteBig = Ui.Text("400", "t-head", "c-tomato", "ta-c");
            noteText = Ui.Text("", "t-script", "c-ink", "ta-c", "wrap-text");
            noteText.style.fontSize = 25;
            stamp = Ui.Text("DONE", "stamp");
            stamp.style.position = Position.Absolute;
            stamp.style.right = -18;
            stamp.style.bottom = -20;
            note.Add(noteBig);
            note.Add(noteText);
            note.Add(stamp);
            cab.Add(note);
            card = Ui.Box("card", "tilt-l2");
            card.style.position = Position.Absolute;
            card.style.width = 258;
            card.Add(Ui.Text("How not to be a vest", "t-small", "t-strong", "c-tomato", "ta-c"));
            how.style.height = 204;
            how.style.marginTop = 8;
            card.Add(how);
            l1 = Ui.Text("", "t-tiny", "ta-c", "wrap-text");
            l2 = Ui.Text("", "t-tiny", "ta-c", "wrap-text", "c-soft");
            card.Add(l1);
            card.Add(l2);
            cab.Add(card);
            leave = Ui.Press("Walk away", () => Ui.Close(), "btn-small", "btn-cream");
            leave.focusable = false;
            leave.style.position = Position.Absolute;
            leave.style.right = 26;
            leave.style.top = 22;
            Root.Add(leave);
            sky.Paint = MothPanic.Backdrop;
            crest.Paint = p =>
            {
                for (int i = 0; i < 4; i++)
                {
                    int f = (bulbStep + i) & 3;
                    Pix.Moth[f == 3 ? 1 : f].Draw(p, i < 2 ? 9 + i * 19 : 199 - (i - 2) * 19, 6.4f, i % 2 == 0 ? Pix.Teal : Pix.Pink);
                }
            };
            play.Paint = p =>
            {
                Run.Draw(p);
                if (wait > 0)
                {
                    p.Rect(0, 0, Sw, Sh, Pix.Fade('N', 0.55f));
                    Pix.Shout(p, "STILL YOUR TURN", Sw / 2, 52, 'c', 't');
                    Pix.Number(p, Mathf.CeilToInt(wait / 0.7f), Sw / 2, 68, Pix.Of('y'), 0.5f, 3);
                }
            };
            how.Paint = How;
            Root.RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            Root.RegisterCallback<PointerDownEvent>(Down);
            Root.RegisterCallback<PointerMoveEvent>(Moved);
            Root.RegisterCallback<PointerUpEvent>(_ => Up());
            Root.RegisterCallback<PointerCancelEvent>(_ => Up());
            Root.RegisterCallback<PointerLeaveEvent>(_ => Up());
        }

        static void Full(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
            e.pickingMode = PickingMode.Ignore;
        }

        Label Sign(string t, Color c, Color glow)
        {
            var l = Ui.Text(t);
            l.style.unityFontDefinition = new StyleFontDefinition(Resources.Load<Font>("UI/Fonts/Bungee-Regular"));
            l.style.position = Position.Absolute;
            l.style.color = c;
            l.style.textShadow = new TextShadow { blurRadius = 18, color = glow };
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginLeft = l.style.marginRight = l.style.paddingLeft = l.style.paddingRight = 0;
            cab.Add(l);
            return l;
        }

        // ---- coming and going ------------------------------------------------------------------------------------------------------------------
        public override void Open(object arg)
        {
            Run ??= new MothPanic(Environment.TickCount) { Sound = (n, v, p) => Sfx.Play(n, null, v, p, 0.02f) };
            Run.Best = Mathf.Max(Run.Best, Arcade.Best);
            if (Run.Now == MothPanic.Stage.Over)
                Run.ToTitle();
            wait = Run.Now == MothPanic.Stage.Play ? 2.1f : 0;
            was = Run.Now;
            on = 0;
            aim = -1;
            pointer = false;
            fireWas = true;
            mouseAge = 9;
            shake = 0;
            Run.Fire = false;
            Run.Move = 0;
            Run.Aim = -1;
            Last = this;
            Sfx.Music("arcade");
            Sfx.Play("coin", null, 0.6f);
            Note();
            shown = (Device)99;
            Arrange();
        }

        public override void Close()
        {
            Keep();
            Run.Fire = false;
            Game.I?.Music();
            if (owed400)
            {
                owed400 = false;
                Bus.Did(Deed.Break, "arcade");
            }
            if (owed1500)
            {
                owed1500 = false;
                Game.I?.Ribbon("panic");
            }
        }

        void Keep()
        {
            if (Run.Score > Arcade.Best)
                Arcade.Best = Run.Score;
        }

        /// <summary>The slip of paper on the cabinet: what this is good for.</summary>
        void Note()
        {
            bool ribbon = Game.I && Game.I.Save.ribbons.Contains("panic") || owed1500,
                fun = Game.I && Game.I.Chores.Now?.id == "fun",
                done = ribbon || fun && owed400;
            noteBig.text = fun && !ribbon ? "400" : "1500";
            noteText.text =
                ribbon ? "Fine. Teach me. Dot"
                : fun ? "and it counts as a break. Dot"
                : "Nobody but me has. Dot";
            stamp.style.display = done ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---- fingers and mice --------------------------------------------------------------------------------------------------------------------
        void Down(PointerDownEvent e)
        {
            if (InButton(e.target))
                return;
            pointer = true;
            mouseAge = 0;
            aim = (e.localPosition.x - left) / u;
        }

        void Moved(PointerMoveEvent e)
        {
            if (e.pointerType == UnityEngine.UIElements.PointerType.touch && !pointer || InButton(e.target))
                return;
            if (e.deltaPosition.sqrMagnitude > 0.2f)
                mouseAge = 0;
            aim = (e.localPosition.x - left) / u;
        }

        void Up()
        {
            pointer = false;
            if (Controls.Device == Device.Touch)
                aim = -1;
        }

        bool InButton(IEventHandler t) => t is VisualElement v && (v == leave || leave.Contains(v));

        public override void Tick(float dt)
        {
            if (u <= 0)
                return;
            var pad = Controls.BotOn ? null : Gamepad.current;
            var key = Controls.BotOn ? null : Keyboard.current;
            if (pad != null && pad.buttonEast.wasPressedThisFrame)
            {
                Ui.Close();
                return;
            }
            if (Controls.Device != shown)
                Words();
            float move = Controls.Move.x;
            if (pad != null && Mathf.Abs(move) < 0.2f)
                move = pad.dpad.ReadValue().x;
            if (Mathf.Abs(move) > 0.15f)
            {
                move = Mathf.Abs(move) > 0.75f ? Mathf.Sign(move) : move;
                mouseAge = 9;
                if (!pointer)
                    aim = -1;
            }
            else
                move = 0;
            mouseAge += dt;
            bool fire =
                    Controls.Jump
                    || Controls.Use
                    || Controls.Cut
                    || pointer
                    || key != null && (key.enterKey.isPressed || key.wKey.isPressed || key.upArrowKey.isPressed),
                down = fire && !fireWas;
            fireWas = fire;
            on += dt;
            float lit = Mathf.Clamp01((on - 0.18f) / 0.26f);
            glass.style.scale = new Scale(
                new Vector3(Mathf.Lerp(0.5f, 1, Mathf.Clamp01(lit * 3)), Mathf.Lerp(0.012f, 1, Ease(Mathf.Clamp01(lit * 1.6f - 0.6f))), 1)
            );
            flash.style.opacity = on < 0.16f ? 0 : Mathf.Clamp01(1.1f - (on - 0.3f) * 3.2f);
            if (on < 0.3f)
            {
                play.MarkDirtyRepaint();
                return;
            }
            if (!Application.isFocused && !Controls.BotOn && Run.Now == MothPanic.Stage.Play)
                wait = 2.1f;
            if (wait > 0)
            {
                var b = Mathf.CeilToInt(wait / 0.7f);
                wait -= dt;
                if (Mathf.CeilToInt(wait / 0.7f) != b)
                    Sfx.Play("ui_tick", null, 0.5f, wait > 0 ? 1 : 1.5f);
                Run.Fire = fire;
            }
            else
            {
                if (down && Run.CanRestart && on > 0.6f)
                {
                    Run.Best = Mathf.Max(Run.Best, Arcade.Best);
                    Run.Start();
                    played = true;
                }
                Run.Move = move;
                Run.Aim = aim;
                Run.Fire = fire;
                int sleeves = Run.Sleeves,
                    score = Run.Score;
                for (float t = dt; t > 0.0001f; t -= 0.02f)
                    Run.Tick(Mathf.Min(t, 0.02f));
                if (Run.Sleeves < sleeves && Run.Now != MothPanic.Stage.Title)
                    shake = 1;
                if (Run.Now == MothPanic.Stage.Play || was == MothPanic.Stage.Play)
                {
                    if (score < 400 && Run.Score >= 400)
                        Reached(ref owed400);
                    if (score < 1500 && Run.Score >= 1500)
                        Reached(ref owed1500);
                }
                if (Run.Now != was)
                {
                    if (Run.Now == MothPanic.Stage.Over)
                        Keep();
                    was = Run.Now;
                }
            }
            Furniture(dt, move, fire);
            play.MarkDirtyRepaint();
        }

        static float Ease(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        void Reached(ref bool owed)
        {
            owed = true;
            Note();
            Sfx.Play("chore_done", null, 0.5f);
            stamp.style.scale = new Scale(Vector3.one * 2.4f);
            boughtTime = 0.3f;
            blink = 3;
        }

        /// <summary>Stick, buttons, bulbs and knocks: the cabinet answers too.</summary>
        void Furniture(float dt, float move, bool fire)
        {
            var lean = aim >= 0 && mouseAge < 1.5f ? Mathf.Clamp((aim - 96) / 96, -1, 1) * 0.8f : move;
            var now = stick.style.rotate.value.angle.value;
            stick.style.rotate = new Rotate(Mathf.Lerp(now, lean * 16, 1 - Mathf.Exp(-18 * dt)));
            pressed = Mathf.MoveTowards(pressed, fire ? 1 : 0, dt * 14);
            knobs[1].style.translate = new Translate(0, pressed * u * 1.3f);
            shake = Mathf.MoveTowards(shake, 0, dt * 3);
            cab.style.translate = shake > 0 ? new Translate(Mathf.Sin(on * 83) * shake * 9, Mathf.Cos(on * 61) * shake * 6) : StyleKeyword.Null;
            if (boughtTime > 0)
            {
                boughtTime -= dt;
                stamp.style.scale = new Scale(Vector3.one * Mathf.Lerp(1, 2.4f, Mathf.Clamp01(boughtTime / 0.3f)));
                if (boughtTime <= 0)
                    Sfx.Play("striker_hit", null, 0.4f, 1.4f);
            }
            blink -= dt;
            var s = (int)(
                on
                * (
                    blink > 0 ? 14
                    : Run.Now == MothPanic.Stage.Play ? 5
                    : 3
                )
            );
            if (s != bulbStep)
            {
                bulbStep = s;
                bulbs.MarkDirtyRepaint();
                crest.MarkDirtyRepaint();
            }
            if (!small)
                how.MarkDirtyRepaint();
        }

        void Words()
        {
            shown = Controls.Device;
            Run.Prompt = shown switch
            {
                Device.Pad => "PRESS " + Controls.Name("jump").ToUpperInvariant(),
                Device.Touch => "TAP TO START",
                _ => "PRESS SPACE",
            };
            Run.Again = shown switch
            {
                Device.Pad => Controls.Name("jump").ToUpperInvariant() + ": ONE MORE",
                Device.Touch => "TAP: ONE MORE",
                _ => "SPACE: ONE MORE",
            };
            Run.Help = shown switch
            {
                Device.Pad => "STICK MOVES   HOLD " + Controls.Name("jump").ToUpperInvariant(),
                Device.Touch => "SLIDE A FINGER ABOUT",
                _ => "< > MOVE   HOLD SPACE",
            };
            l1.text = shown switch
            {
                Device.Pad => "Stick to move. Hold " + Controls.Name("jump") + " to throw.",
                Device.Touch => "Slide a finger. It throws by itself.",
                _ => "Arrows and Space. Or only the mouse.",
            };
            l2.text = played ? "One bite, one sleeve." : "Three sleeves. One bite each.";
        }

        // ---- the cabinet ------------------------------------------------------------------------------------------------------------------------------
        void Arrange()
        {
            w = Root.resolvedStyle.width;
            h = Root.resolvedStyle.height;
            if (float.IsNaN(w) || w < 10 || h < 10)
                return;
            var ppp = Mathf.Max(Root.panel?.scaledPixelsPerPoint ?? 1, 0.1f);
            bool tall = h > w;
            float bar = tall ? 100 : 0;
            u = Mathf.Min((h - bar) / 197f, w / 218f);
            var snapped = Mathf.Floor(u * ppp) / ppp;
            if (snapped > u * 0.8f)
                u = snapped;
            float sw = Sw * u,
                sh = Sh * u;
            left = Mathf.Round((w - sw) / 2 * ppp) / ppp;
            top =
                Mathf.Round(
                    (tall ? bar + Mathf.Clamp((h - bar - 197 * u - 360) * 0.3f, 0, 30 * u) + 26 * u : Mathf.Max((h - 197 * u) * 0.5f, 0) + 26 * u) * ppp
                ) / ppp;
            glass.style.left = left;
            glass.style.top = top;
            glass.style.width = sw;
            glass.style.height = sh;
            sky.Unit = play.Unit = u;
            sky.Points = play.Points = ppp;
            void Text(Label l, float x, float y, float wide, float high, float size)
            {
                l.style.left = x;
                l.style.top = y;
                l.style.width = wide;
                l.style.height = high;
                l.style.fontSize = size;
            }
            float mw = 100 * u;
            Text(moth, w / 2 - mw - 6.5f * u, top - 24.2f * u, mw, 17 * u, 14.5f * u);
            Text(panic, w / 2 - 1.5f * u, top - 24.2f * u, mw, 17 * u, 14.5f * u);
            crest.style.left = w / 2 - 104 * u;
            crest.style.top = top - 22.4f * u;
            crest.style.width = 208 * u;
            crest.style.height = 13.2f * u;
            crest.Unit = u;
            crest.Points = ppp;
            crest.MarkDirtyRepaint();
            Text(sticker, w / 2 - 41 * u, top + sh + 6.2f * u, 82 * u, 6.6f * u, 4.2f * u);
            sticker.style.borderTopLeftRadius = sticker.style.borderBottomRightRadius = 2 * u;
            float py = top + sh + 24 * u;
            stick.style.width = 26 * u;
            stick.style.height = 24 * u;
            stick.style.left = left + 16 * u;
            stick.style.top = py - 22 * u;
            for (int i = 0; i < 3; i++)
            {
                var k = knobs[i];
                k.style.width = k.style.height = 17 * u;
                k.style.left = left + (134 + i * 20) * u;
                k.style.top = py - (9 + i * 2.5f) * u;
            }
            float side = (w - 226 * u) / 2,
                room = h - py - 14 * u,
                z = tall ? Mathf.Clamp(w / 470, 0.5f, 1.4f) : 1;
            z = Mathf.Min(z, tall ? Mathf.Max(room / 350, 0.1f) : 1);
            small = tall ? z < 0.7f : side < 270;
            card.style.scale = note.style.scale = new Scale(Vector3.one * z);
            note.style.display = card.style.display = small ? DisplayStyle.None : DisplayStyle.Flex;
            note.style.right = tall ? w / 2 - 121 * z - 105 : side / 2 - 105;
            note.style.top = tall ? py + 14 * u + room * 0.55f - 70 : h * 0.34f;
            card.style.left = tall ? w / 2 - 93 * z - 129 : side / 2 - 129;
            card.style.top = tall ? py + 10 * u + room * 0.46f - 165 : h * 0.24f;
            how.Unit = 226 / 88f;
            how.Points = ppp;
            foreach (var e in new[] { shell, bulbs, over, stick, knobs[0], knobs[1], knobs[2], sky, play, how })
                e.MarkDirtyRepaint();
        }

        static void Box(Painter2D p, float x, float y, float a, float b, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new(x + r, y));
            p.LineTo(new(x + a - r, y));
            p.ArcTo(new(x + a, y), new(x + a, y + r), r);
            p.LineTo(new(x + a, y + b - r));
            p.ArcTo(new(x + a, y + b), new(x + a - r, y + b), r);
            p.LineTo(new(x + r, y + b));
            p.ArcTo(new(x, y + b), new(x, y + b - r), r);
            p.LineTo(new(x, y + r));
            p.ArcTo(new(x, y), new(x + r, y), r);
            p.ClosePath();
            p.Fill();
        }

        static void Poly(Painter2D p, Color c, params Vector2[] v)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(v[0]);
            for (int i = 1; i < v.Length; i++)
                p.LineTo(v[i]);
            p.ClosePath();
            p.Fill();
        }

        static void Dot(Painter2D p, float x, float y, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(new(x, y), r, 0, 360);
            p.Fill();
        }

        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>Wood, glass frame, neon and the panel with the stick. Drawn once.</summary>
        void Shell(MeshGenerationContext m)
        {
            if (u <= 0)
                return;
            var p = m.painter2D;
            float L = left,
                T = top,
                R = left + Sw * u,
                B = top + Sh * u,
                e = h + 40;
            Vector2 V(float x, float y) => new(x, y);
            Poly(p, new Color(0.08f, 0.03f, 0.09f, 0.55f), V(L - 12 * u, T - 20 * u), V(R + 22 * u, T - 20 * u), V(R + 22 * u, e), V(L - 12 * u, e));
            foreach (var s in new[] { -1, 1 })
            {
                float a = s < 0 ? L - 5 * u : R + 5 * u,
                    o = s * 11 * u;
                Poly(p, Mustard, V(a, T - 25 * u), V(a + o * 1.08f, T - 25 * u), V(a + o * 1.08f, e), V(a, e));
                Poly(p, Ink, V(a, T - 24 * u), V(a + o * 0.95f, T - 24 * u), V(a + o * 0.95f, e), V(a, e));
                Poly(p, Plum, V(a, T - 23 * u), V(a + o * 0.86f, T - 23 * u), V(a + o * 0.86f, e), V(a, e));
                Poly(p, Mix(Plum, Pink, 0.18f), V(a + o * 0.70f, T - 23 * u), V(a + o * 0.86f, T - 23 * u), V(a + o * 0.86f, e), V(a + o * 0.70f, e));
            }
            Box(p, L - 6 * u, T - 8 * u, (Sw + 12) * u, (Sh + 18) * u, 2 * u, Ink);
            Poly(p, Mix(Ink, Plum, 0.35f), V(L - 6 * u, T - 8 * u), V(R + 6 * u, T - 8 * u), V(R, T), V(L, T));
            Poly(p, Mix(Ink, Color.black, 0.3f), V(L - 6 * u, T - 8 * u), V(L, T), V(L, B), V(L - 6 * u, B + 8 * u));
            Poly(p, Mix(Ink, Plum, 0.2f), V(R + 6 * u, T - 8 * u), V(R + 6 * u, B + 8 * u), V(R, B), V(R, T));
            Poly(p, Mix(Ink, Teal, 0.45f), V(L - 6 * u, B + 8 * u), V(L, B), V(R, B), V(R + 6 * u, B + 8 * u));
            foreach (var x in new[] { L - 3.4f * u, R + 3.4f * u })
            {
                Box(p, x - 1.3f * u, T + 4 * u, 2.6f * u, (Sh - 8) * u, 1.2f * u, new Color(0.96f, 0.4f, 0.25f, 0.35f));
                Box(p, x - 0.5f * u, T + 5 * u, 1.0f * u, (Sh - 10) * u, 0.45f * u, Mix(Coral, Cream, 0.5f));
            }
            Box(p, L - 12 * u, T - 26 * u, (Sw + 24) * u, 20.5f * u, 2.4f * u, Ink);
            Box(p, L - 11 * u, T - 25.2f * u, (Sw + 22) * u, 18.8f * u, 1.9f * u, Mustard);
            Box(p, L - 7.6f * u, T - 22.4f * u, (Sw + 15.2f) * u, 13.2f * u, 1.2f * u, Plum);
            Box(p, L - 7.6f * u, T - 22.4f * u, (Sw + 15.2f) * u, 5 * u, 1.2f * u, Mix(Plum, Coral, 0.25f)); // marquee
            float q = B + 8 * u,
                f = B + 15 * u;
            Poly(p, TealDark, V(L - 6 * u, q), V(R + 6 * u, q), V(R + 6 * u, f), V(L - 6 * u, f));
            Poly(p, Teal, V(L - 6 * u, f), V(R + 6 * u, f), V(R + 18 * u, e), V(L - 18 * u, e));
            Poly(p, Mix(Teal, Mint, 0.45f), V(L - 6 * u, f), V(R + 6 * u, f), V(R + 6.4f * u, f + 1.1f * u), V(L - 6.4f * u, f + 1.1f * u));
            for (int i = 0; i < 3; i++)
            {
                var c = new[] { Coral, Mustard, Tomato }[i];
                float y = f + (3.5f + i * 3.4f) * u;
                Poly(p, c, V(L + 46 * u, y + 13 * u), V(L + 112 * u, y), V(L + 112 * u, y + 2.2f * u), V(L + 46 * u, y + 15.2f * u));
            }
            var d = B + 24 * u;
            Dot(p, L + 29 * u, d, 9.5f * u, Mix(Ink, Teal, 0.3f));
            Dot(p, L + 29 * u, d - 0.6f * u, 8 * u, Ink);
            for (int i = 0; i < 3; i++)
                Dot(p, L + (142.5f + i * 20) * u, d - (0.2f + i * 2.5f) * u, 8.6f * u, Ink);
        }

        /// <summary>The lights around the marquee, two by two.</summary>
        void Bulbs(MeshGenerationContext m)
        {
            if (u <= 0)
                return;
            var p = m.painter2D;
            void One(float x, float y, int k)
            {
                bool a = blink > 0 ? (bulbStep & 1) == 0 : (k + bulbStep) % 3 == 0;
                if (a)
                    Dot(p, x, y, 2.1f * u, new Color(1, 0.9f, 0.5f, 0.4f));
                Dot(p, x, y, 1.05f * u, a ? new Color(1, 0.98f, 0.85f) : new Color(0.72f, 0.44f, 0.16f));
            }
            const int n = 19;
            for (int i = 0; i < n; i++)
            {
                float x = left + (-8.5f + i * (Sw + 17) / (n - 1f)) * u;
                One(x, top - 23.8f * u, i);
                One(x, top - 7.7f * u, n - i);
            }
        }

        void Stick(MeshGenerationContext m)
        {
            var p = m.painter2D;
            float c = 13 * u;
            Poly(p, new Color(0.35f, 0.33f, 0.4f), new(c - 1.6f * u, 8 * u), new(c + 1.6f * u, 8 * u), new(c + 2.2f * u, 24 * u), new(c - 2.2f * u, 24 * u));
            Poly(p, new Color(0.85f, 0.86f, 0.92f), new(c - 0.9f * u, 8 * u), new(c + 0.1f * u, 8 * u), new(c + 0.2f * u, 24 * u), new(c - 1.2f * u, 24 * u));
            Dot(p, c, 7 * u, 6.9f * u, Ink);
            Dot(p, c, 7 * u, 6.1f * u, Tomato);
            Dot(p, c - 1.2f * u, 5.6f * u, 4.2f * u, Mix(Tomato, Coral, 0.6f));
            Dot(p, c - 2.2f * u, 4.4f * u, 1.5f * u, Cream);
        }

        void Knob(MeshGenerationContext m, Color c)
        {
            var p = m.painter2D;
            float r = 8.5f * u;
            Dot(p, r, r, 7.2f * u, Mix(c, Ink, 0.45f));
            Dot(p, r, r - 1.3f * u, 6.6f * u, c);
            Dot(p, r, r - 1.6f * u, 4.9f * u, Mix(c, Cream, 0.22f));
            Dot(p, r - 1.7f * u, r - 3.6f * u, 1.2f * u, Mix(c, Cream, 0.8f));
        }

        /// <summary>Old glass: scanlines, dark rims, round corners and a reflection.</summary>
        void Over(MeshGenerationContext m)
        {
            if (u <= 0)
                return;
            float L = left,
                T = top,
                a = Sw * u,
                b = Sh * u;
            int rows = MothPanic.H;
            var d = m.Allocate((rows + 6) * 4, (rows + 6) * 6);
            ushort k = 0;
            void Quad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color32 c0, Color32 c1, Color32 c2, Color32 c3)
            {
                void P(Vector2 p, Color32 c) => d.SetNextVertex(new Vertex { position = new(p.x, p.y, Vertex.nearZ), tint = c });
                P(p0, c0);
                P(p1, c1);
                P(p2, c2);
                P(p3, c3);
                d.SetNextIndex(k);
                d.SetNextIndex((ushort)(k + 1));
                d.SetNextIndex((ushort)(k + 2));
                d.SetNextIndex(k);
                d.SetNextIndex((ushort)(k + 2));
                d.SetNextIndex((ushort)(k + 3));
                k += 4;
            }
            var line = new Color32(8, 4, 20, 64);
            for (int i = 0; i < rows; i++)
            {
                float y = T + (i + 0.66f) * u;
                Quad(new(L, y), new(L + a, y), new(L + a, y + u * 0.34f), new(L, y + u * 0.34f), line, line, line, line);
            }
            var n = new Color32(6, 2, 16, 130);
            var z = new Color32(6, 2, 16, 0);
            float v = 15 * u;
            Quad(new(L, T), new(L + v, T), new(L + v, T + b), new(L, T + b), n, z, z, n);
            Quad(new(L + a - v, T), new(L + a, T), new(L + a, T + b), new(L + a - v, T + b), z, n, n, z);
            Quad(new(L, T), new(L + a, T), new(L + a, T + v), new(L, T + v), n, n, z, z);
            Quad(new(L, T + b - v), new(L + a, T + b - v), new(L + a, T + b), new(L, T + b), z, z, n, n);
            var g = new Color32(255, 255, 255, 6);
            var g0 = new Color32(255, 255, 255, 1);
            Quad(new(L + a * 0.24f, T), new(L + a * 0.42f, T), new(L + a * 0.20f, T + b), new(L + a * 0.02f, T + b), g, g, g0, g0);
            Quad(new(L + a * 0.45f, T), new(L + a * 0.48f, T), new(L + a * 0.26f, T + b), new(L + a * 0.23f, T + b), g, g, g0, g0);
            var p = m.painter2D;
            p.fillColor = Ink;
            float r = 6 * u;
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? L : L + a,
                    y = i < 2 ? T : T + b,
                    sx = i % 2 == 0 ? 1 : -1,
                    sy = i < 2 ? 1 : -1;
                p.BeginPath();
                p.MoveTo(new(x - sx, y - sy));
                p.LineTo(new(x + sx * r, y - sy));
                p.LineTo(new(x + sx * r, y));
                p.QuadraticCurveTo(new(x, y), new(x, y + sy * r));
                p.LineTo(new(x - sx, y + sy * r));
                p.ClosePath();
                p.Fill();
            }
        }

        /// <summary>The card with the pictures: who is who.</summary>
        void How(IPaint p)
        {
            var i = new Color32(0x3A, 0x1B, 0x36, 255);
            int f = (int)(on * 5) & 3;
            f = f == 3 ? 1 : f;
            void Row(int n, string a, string b)
            {
                Pix.Text(p, a, 25, n * 13 + 1, i);
                Pix.Text(p, b, 87, n * 13 + 1, new Color32(0xE2, 0x48, 0x2E, 255), 1);
            }
            Pix.Moth[f].Draw(p, 10, 6, Pix.Plum);
            Row(0, "MOTH", "5");
            Pix.Moth[f].Draw(p, 10, 19, Pix.Mustard);
            Row(1, "DIVES", "8");
            Pix.Fat[f & 1].Draw(p, 10, 32, Pix.Teal);
            Row(2, "STUFFED", "12");
            Pix.Button[0].Draw(p, 10, 45, "pkPk");
            Row(3, "IN A ROW", "+5");
            Pix.Tin.Draw(p, 10, 58);
            Row(4, "3 AT ONCE", "");
            Pix.Spool.Draw(p, 10, 71, "t");
            Row(5, "NEW SLEEVE", "");
        }

        /// <summary>A sheet of coloured pixels. Give it a Unit (size of one pixel in points) and something to Paint.</summary>
        sealed class Picture : VisualElement, IPaint
        {
            public float Unit,
                Points = 1;
            public Action<IPaint> Paint;
            Vector4[] at = new Vector4[1500];
            Color32[] tint = new Color32[1500];
            int n;

            public Picture()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Build;
            }

            public void Rect(float x, float y, float w, float h, Color32 c)
            {
                if (c.a == 0)
                    return;
                float k = Unit * Points,
                    a = Mathf.Round(x * k),
                    b = Mathf.Round(y * k),
                    d = Mathf.Round((x + w) * k),
                    e = Mathf.Round((y + h) * k);
                if (d <= a || e <= b)
                    return;
                if (n == at.Length)
                {
                    if (n >= 16000)
                        return;
                    Array.Resize(ref at, n * 2);
                    Array.Resize(ref tint, n * 2);
                }
                at[n] = new Vector4(a, b, d, e) / Points;
                tint[n++] = c;
            }

            void Build(MeshGenerationContext m)
            {
                if (Unit <= 0 || Paint == null)
                    return;
                n = 0;
                Paint(this);
                if (n == 0)
                    return;
                var d = m.Allocate(n * 4, n * 6);
                for (int i = 0; i < n; i++)
                {
                    var q = at[i];
                    var c = tint[i];
                    d.SetNextVertex(new Vertex { position = new(q.x, q.y, Vertex.nearZ), tint = c });
                    d.SetNextVertex(new Vertex { position = new(q.z, q.y, Vertex.nearZ), tint = c });
                    d.SetNextVertex(new Vertex { position = new(q.z, q.w, Vertex.nearZ), tint = c });
                    d.SetNextVertex(new Vertex { position = new(q.x, q.w, Vertex.nearZ), tint = c });
                }
                for (int i = 0; i < n; i++)
                {
                    var k = i * 4;
                    d.SetNextIndex((ushort)k);
                    d.SetNextIndex((ushort)(k + 1));
                    d.SetNextIndex((ushort)(k + 2));
                    d.SetNextIndex((ushort)k);
                    d.SetNextIndex((ushort)(k + 2));
                    d.SetNextIndex((ushort)(k + 3));
                }
            }
        }
    }
}
