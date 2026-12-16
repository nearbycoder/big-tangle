using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>
    /// On-screen controls. A stick appears under the left thumb, the rest of the screen turns the camera, and the big buttons sit under the right thumb.
    /// Every finger keeps the job it started with until it leaves the glass; a finger on a button also turns the camera. Writes Controls.Touch.
    /// </summary>
    public sealed class TouchPad : HudPart
    {
        enum Job
        {
            None,
            Stick,
            Look,
            Button,
            Prompt,
            Belt,
        }

        struct Finger
        {
            public int id;
            public Job job;
            public Vector2 from,
                at;
            public Knob knob;
            public float age,
                way;
            public bool seen;
        }

        sealed class Knob
        {
            public string name,
                art;
            public VisualElement box;
            public Icon icon;
            public Label word;
            public float r,
                x,
                y,
                show,
                glow;
            public Color paint;
            public bool want = true,
                down,
                wasDown,
                small;
            public Spring squash;
            public Vector2 Mid;
        }

        const float Throw = 78;
        readonly List<Finger> fingers = new();
        readonly List<Knob> knobs = new();
        readonly VisualElement stick;
        readonly Label tipWalk,
            tipLook;
        readonly Knob snip,
            pull,
            jump,
            boots,
            use,
            pause,
            list;
        Vector2 home,
            centre,
            knob;
        bool held,
            stuck;
        float stickShow,
            walked,
            turned,
            tipT,
            time,
            unit = 1;
        int lastFrame = -9;

        public static TouchPad I { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        public TouchPad(VisualElement layer)
        {
            I = this;
            Root = Make(layer, "fill");
            stick = Make(Root, "fill");
            stick.generateVisualContent += DrawStick;
            tipWalk = Tip("Walk");
            tipLook = Tip("Drag to look around");
            snip = Add("Snip", "shears", 70, Tomato);
            pull = Add("Pull", "hand", 62, Teal);
            jump = Add("Jump", "jump", 48, Cream);
            boots = Add("Boots", "boots", 44, Cream);
            use = Add("Use", "grab", 56, Mustard);
            pause = Add("", "pause", 36, Cream);
            list = Add("", "list", 36, Cream);
            pause.small = list.small = true;
            Show(Root, false);
            Root.schedule.Execute(() =>
                {
                    if (Time.frameCount - lastFrame > 2)
                        Release();
                })
                .Every(50);
        }

        Label Tip(string s)
        {
            var l = Say(Root, 0, "t-strong", "c-cream", "ta-c");
            l.text = s;
            l.style.position = Position.Absolute;
            l.style.width = 320;
            l.style.unityTextOutlineColor = Ink;
            l.style.unityTextOutlineWidth = 1.4f;
            l.style.textShadow = new TextShadow
            {
                offset = new Vector2(2, 2.5f),
                color = Ink,
                blurRadius = 0,
            };
            l.style.opacity = 0;
            return l;
        }

        Knob Add(string word, string art, float r, Color paint)
        {
            var k = new Knob
            {
                name = word,
                art = art,
                r = r,
                paint = paint,
            };
            k.box = Make(Root, "col", "center");
            k.box.style.position = Position.Absolute;
            Moves(k.box);
            k.box.generateVisualContent += g => DrawKnob(g, k);
            k.icon = new Icon(art, 10);
            k.box.Add(k.icon);
            if (word != "")
            {
                k.word = Say(k.box, 0, "t-price", "ta-c");
                k.word.text = word;
                k.word.style.color = paint == Cream || paint == Mustard ? Ink : White;
            }
            k.squash.x = 1;
            knobs.Add(k);
            return k;
        }

        public override void Fit()
        {
            // about 11.5 mm for the big button, whatever the screen
            float perMm = Screen.dpi > 60 ? W / Mathf.Max(1, Screen.width) * Screen.dpi / 25.4f : 11;
            unit = Mathf.Clamp(perMm * 12.5f / 140, 0.86f, 1.16f);
            if (HudFrame.Big)
                unit = Mathf.Min(1.2f, unit * 1.08f);
            float right = W - HudFrame.R,
                low = H - HudFrame.B;
            Seat(snip, right - 124 * unit, low - 138 * unit);
            Seat(pull, right - 284 * unit, low - 98 * unit);
            Seat(jump, right - 80 * unit, low - 276 * unit);
            Seat(boots, right - 206 * unit, low - 262 * unit);
            Seat(use, right - 338 * unit, low - 236 * unit);
            Seat(pause, right - 268, HudFrame.T + 58);
            Seat(list, right - 360, HudFrame.T + 58);
            home = new Vector2(HudFrame.L + 168 * unit, low - 160 * unit);
            if (!held)
                centre = knob = home;
            tipWalk.style.fontSize = tipLook.style.fontSize = HudFrame.Type(21);
            tipWalk.style.left = home.x + 112 * unit;
            tipWalk.style.top = home.y - 14;
            tipWalk.style.unityTextAlign = TextAnchor.MiddleLeft;
            tipLook.style.left = W * 0.56f - 160;
            tipLook.style.top = H * 0.70f;
        }

        static float W => HudFrame.W;
        static float H => HudFrame.H;

        void Seat(Knob k, float x, float y)
        {
            float r = k.r * (k.small ? 1 : unit);
            k.Mid = new Vector2(x, y);
            k.x = r;
            k.box.style.left = x - r;
            k.box.style.top = y - r;
            k.box.style.width = k.box.style.height = r * 2;
            float s = r * (k.small ? 1.15f : 1.05f);
            k.icon.style.width = k.icon.style.height = s;
            k.icon.style.marginTop = k.small ? 0 : -r * 0.12f;
            if (k.word != null)
            {
                k.word.style.fontSize = r * 0.36f;
                k.word.style.marginTop = -r * 0.10f;
            }
            k.box.MarkDirtyRepaint();
        }

        public override Rect? Covers => null;

        /// <summary>Where the buttons are, for the pilot: name and circle.</summary>
        public IEnumerable<(string name, Vector2 at, float r)> Buttons
        {
            get
            {
                foreach (var k in knobs)
                    if (k.want)
                        yield return (k.name == "" ? k.art : k.name, k.Mid, k.x);
            }
        }
        public bool Shown { get; private set; }

        // ---- fingers --------------------------------------------------------------------------------------------------------------------------------------------
        void Release()
        {
            if (fingers.Count == 0 && !stuck)
                return;
            fingers.Clear();
            held = stuck = false;
            knob = centre = home;
            foreach (var k in knobs)
                k.down = false;
            Controls.Touch = default;
        }

        public override void Tick(float dt)
        {
            bool on = Controls.Device == Device.Touch;
            if (on != Shown)
            {
                Shown = on;
                Show(Root, on);
                if (on)
                    Fit();
                else
                    Release();
            }
            if (!on)
                return;
            if (fitted != (W, H, HudFrame.L, HudFrame.R, HudFrame.T, HudFrame.B, HudFrame.Big))
            {
                fitted = (W, H, HudFrame.L, HudFrame.R, HudFrame.T, HudFrame.B, HudFrame.Big);
                Fit();
            }
            lastFrame = Time.frameCount;
            time += dt;
            Read(dt);
            Write();
            Dress(dt);
        }

        (float, float, float, float, float, float, bool) fitted;

        void Read(float dt)
        {
            for (int i = 0; i < fingers.Count; i++)
            {
                var f = fingers[i];
                f.seen = false;
                fingers[i] = f;
            }
            var screen = Touchscreen.current;
            turn = default;
            if (screen != null)
                foreach (var t in screen.touches)
                {
                    if (!t.press.isPressed)
                        continue;
                    int id = t.touchId.ReadValue();
                    var raw = t.position.ReadValue();
                    var p = new Vector2(raw.x / Mathf.Max(1, Screen.width) * W, (1 - raw.y / Mathf.Max(1, Screen.height)) * H);
                    int i = fingers.FindIndex(f => f.id == id);
                    if (i < 0)
                    {
                        fingers.Add(Down(id, p));
                        continue;
                    }
                    var g = fingers[i];
                    g.seen = true;
                    g.age += dt;
                    var d = p - g.at;
                    g.at = p;
                    g.way += d.magnitude;
                    if (g.job is Job.Look or Job.Button)
                    {
                        turn += d;
                        turned += d.magnitude;
                    }
                    else if (g.job == Job.Stick)
                        Lean(p);
                    fingers[i] = g;
                }
            for (int i = fingers.Count - 1; i >= 0; i--)
                if (!fingers[i].seen)
                {
                    Up(fingers[i]);
                    fingers.RemoveAt(i);
                }
        }

        Vector2 turn;

        Finger Down(int id, Vector2 p)
        {
            var f = new Finger
            {
                id = id,
                at = p,
                from = p,
                seen = true,
                job = Job.Look,
            };
            Knob best = null;
            float near = 1e9f;
            foreach (var k in knobs)
            {
                if (!k.want)
                    continue;
                float d = (p - k.Mid).magnitude - k.x;
                if (d < 16 && d < near)
                {
                    near = d;
                    best = k;
                }
            }
            if (best != null)
            {
                f.job = Job.Button;
                f.knob = best;
                best.down = true;
                best.squash.v -= 5;
                if (best.small)
                    Sfx.Play("ui_tick", null, 0.5f);
                return f;
            }
            if (Hud.I?.Part<HudAim>()?.Tap is { } r && Wider(r, 18).Contains(p))
            {
                f.job = Job.Prompt;
                return f;
            }
            if (Hud.I?.Part<HudBelt>()?.Tap is { } b && Wider(b, 12).Contains(p))
            {
                f.job = Job.Belt;
                return f;
            }
            if (p.x < W * 0.42f && p.y > H * 0.30f && !held)
            {
                f.job = Job.Stick;
                held = true;
                float m = 96 * unit;
                centre = new Vector2(Mathf.Clamp(p.x, HudFrame.L + m, W), Mathf.Clamp(p.y, 0, H - HudFrame.B - m));
                Lean(p);
            }
            return f;
        }

        static Rect Wider(Rect r, float by) => new(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);

        void Up(Finger f)
        {
            if (f.job == Job.Stick)
            {
                held = false;
                knob = centre;
            }
            if (f.job == Job.Button)
                f.knob.down = false;
            if (f.job == Job.Belt && f.way < 60 && Hud.I?.Part<HudBelt>()?.Under(f.at) is { } id)
            {
                if (Game.Playing)
                {
                    if (id == Hands.I.Special)
                        tapCycle = true;
                    else
                        Hands.I.Select(id);
                }
            }
        }

        bool tapCycle;

        /// <summary>The stick follows the thumb, and its base comes along when the thumb goes too far.</summary>
        void Lean(Vector2 p)
        {
            float far = Throw * unit;
            var d = p - centre;
            if (d.magnitude > far * 1.35f)
                centre += d.normalized * (d.magnitude - far * 1.35f);
            d = p - centre;
            knob = centre + Vector2.ClampMagnitude(d, far);
        }

        void Write()
        {
            stuck = true;
            var t = new Controls.Extra { look = Controls.Touch.look };
            if (held)
            {
                var d = (knob - centre) / (Throw * unit);
                d.y = -d.y;
                float m = d.magnitude;
                t.move = m < 0.12f ? default : d.normalized * Mathf.InverseLerp(0.12f, 1, m);
                walked += m * Time.unscaledDeltaTime;
            }
            if (turn != default)
            {
                float speed = turn.magnitude / Mathf.Max(0.004f, Time.unscaledDeltaTime),
                    k = 0.145f * Game.Prefs.look * (1 + 0.5f * Mathf.InverseLerp(700, 3200, speed));
                t.look += new Vector2(turn.x, -turn.y) * k;
            }
            bool prompt = false;
            foreach (var f in fingers)
                if (f.job == Job.Prompt)
                    prompt = true;
            t.cut = snip.down;
            t.take = pull.down;
            t.jump = jump.down;
            t.boots = boots.down;
            t.use = use.down || prompt;
            t.pause = pause.down;
            t.book = list.down;
            t.cycle = tapCycle ? 1 : 0;
            tapCycle = false;
            Controls.Touch = t;
        }

        // ---- looks ----------------------------------------------------------------------------------------------------------------------------------------------
        string Tool()
        {
            var h = Hands.I;
            if (h.Carrying)
                return "hand";
            if (h.Special != "auto")
                return h.Special;
            if (h.Target == null && h.HasSeen && h.Seen.dist < Hands.Reach && h.Seen.strap == null)
                return h.Seen.mat switch
                {
                    Mat.Cable when E.Tier("grinder") > 0 => "grinder",
                    Mat.Silk => "hand",
                    _ => E.Tier("rake") > 0 ? "rake" : "shears",
                };
            return "shears";
        }

        void Dress(float dt)
        {
            var h = Hands.I;
            bool live = Live;
            use.want = Interactable.Prompt is { Length: > 0 } && live;
            boots.want = E.Tier("boots") > 0;
            bool near = boots.want && Ball.I.Depth(Player.I.Feet) > -2.6f;
            Paint(
                boots,
                Player.I.BootsOn ? Mint
                    : near ? Cream
                    : Paper
            );
            snip.icon.Art = Tool();
            var word = h.Carrying
                ? "Throw"
                : h.Special switch
                {
                    "rocket_1" or "rocket_2" or "rocket_3" or "mothballs" => "Throw",
                    "pins" => "Pin",
                    "can" => "Listen",
                    _ => snip.icon.Art switch
                    {
                        "rake" => "Rake",
                        "grinder" => "Cut",
                        _ => "Snip",
                    },
                };
            if (snip.word.text != word)
                snip.word.text = word;
            var drop = h.Carrying ? "Drop" : "Pull";
            if (pull.word.text != drop)
                pull.word.text = drop;
            Glow(snip, live && h.Special == "auto" && h.Target is { cut: false });
            Glow(pull, live && h.Target is { cut: true });
            if (h.Nudges != nudges)
            {
                nudges = h.Nudges;
                pull.squash.v += 9;
            }
            use.glow = use.want ? 1 : 0;
            list.glow = 0;
            foreach (var k in knobs)
            {
                k.show = Mathf.MoveTowards(k.show, k.want ? 1 : 0, dt * 7);
                Show(k.box, k.show > 0);
                if (k.show <= 0)
                {
                    k.down = false;
                    continue;
                }
                float to = k.down ? 0.9f : 1 + k.glow * 0.045f * Mathf.Sin(time * 8),
                    s = k.squash.Tick(dt, to, 4.2f, 0.36f) * Mathf.Lerp(0.5f, 1, k.show);
                Scale(k.box, Mathf.Lerp(s, 2 * Mathf.Lerp(0.5f, 1, k.show) - s, 0.35f), s);
                k.box.style.opacity =
                    k.show
                    * (
                        k.down || k.glow > 0 ? 1
                        : live ? 0.86f
                        : 0.5f
                    );
                if (k.down != k.wasDown)
                {
                    k.wasDown = k.down;
                    k.box.MarkDirtyRepaint();
                }
            }
            stickShow = Mathf.MoveTowards(stickShow, held ? 1 : 0, dt * 6);
            if (!held)
            {
                centre = Vector2.Lerp(centre, home, 1 - Mathf.Exp(-10 * dt));
                knob = Vector2.Lerp(knob, centre, 1 - Mathf.Exp(-24 * dt));
            }
            if (held || stickShow > 0 || (drawn - knob).sqrMagnitude > 0.2f || (drawnAt - centre).sqrMagnitude > 0.2f)
            {
                drawn = knob;
                drawnAt = centre;
                stick.MarkDirtyRepaint();
            }
            if (!Game.Prefs.touchTip)
            {
                tipT = Mathf.MoveTowards(tipT, live ? 1 : 0, dt * 2);
                tipWalk.style.opacity = tipT * Mathf.Clamp01(1.4f - walked);
                tipLook.style.opacity = tipT * Mathf.Clamp01(1.4f - turned / 500);
                if (walked > 1.4f && turned > 700)
                {
                    Game.Prefs.touchTip = true;
                    SaveFile.WritePrefs(Game.Prefs);
                }
            }
            else if (tipT >= 0)
            {
                tipT = -1;
                tipWalk.style.opacity = tipLook.style.opacity = 0;
            }
        }

        int nudges;
        Vector2 drawn,
            drawnAt;

        /// <summary>The button that does something now is lit like a bulb on a marquee.</summary>
        static void Glow(Knob k, bool on)
        {
            if (on == k.glow > 0)
                return;
            k.glow = on ? 1 : 0;
            if (on)
                k.squash.v += 5;
            k.box.MarkDirtyRepaint();
        }

        static void Paint(Knob k, Color c)
        {
            if (k.paint == c)
                return;
            k.paint = c;
            k.box.MarkDirtyRepaint();
        }

        void DrawStick(MeshGenerationContext g)
        {
            float a = Mathf.Lerp(0.55f, 1, stickShow),
                r = 92 * unit,
                s = 44 * unit;
            var p = new Pen(g.painter2D, Vector2.zero);
            p.Disc(drawnAt.x, drawnAt.y, r, Fade(Night, 0.22f * a))
                .Ring(drawnAt.x, drawnAt.y, r, Fade(Ink, 0.75f * a), 8)
                .Ring(drawnAt.x, drawnAt.y, r, Fade(Cream, 0.8f * a), 3.5f);
            for (int i = 0; i < 4; i++)
            {
                var q = p.Turned(drawnAt.x, drawnAt.y, i * 90);
                q.Fill(
                    $"M{drawnAt.x:0} {drawnAt.y - r + 12:0} L{drawnAt.x + 9:0} {drawnAt.y - r + 23:0} L{drawnAt.x - 9:0} {drawnAt.y - r + 23:0} Z",
                    Fade(Cream, 0.8f * a)
                );
            }
            // the knob is a little ball of yarn
            new Pen(g.painter2D, new Vector2(5, 6)).Disc(drawn.x, drawn.y, s + 4, Fade(Shadow, a));
            p.Disc(drawn.x, drawn.y, s + 4, Fade(Ink, a)).Disc(drawn.x, drawn.y, s, Fade(Twine, a));
            var c = Fade(TwineDark, a);
            for (int i = -2; i <= 2; i++)
            {
                float o = i * s * 0.34f,
                    w = Mathf.Sqrt(Mathf.Max(0, 1 - i * i * 0.1156f)) * s * 0.92f;
                var q = p.Turned(drawn.x, drawn.y, -28);
                q.P.BeginPath();
                q.P.MoveTo(q.On(drawn.x - w, drawn.y + o));
                q.P.QuadraticCurveTo(q.On(drawn.x, drawn.y + o + s * 0.24f), q.On(drawn.x + w, drawn.y + o));
                q.P.strokeColor = c;
                q.P.lineWidth = 3.4f * unit;
                q.P.Stroke();
            }
        }

        static void DrawKnob(MeshGenerationContext g, Knob k)
        {
            float r = k.x;
            var p = new Pen(g.painter2D, Vector2.zero);
            if (!k.down)
                new Pen(g.painter2D, new Vector2(4, 8)).Disc(r, r, r, Shadow);
            if (k.glow > 0 && k.word.text is "Snip" or "Pull")
                p.Disc(r, r, r + 17, Fade(Bulb, 0.28f)).Ring(r, r, r + 8, Ink, 13).Ring(r, r, r + 8, Bulb, 7);
            p.Disc(r, r, r, Ink).Disc(r, r, r - 5, k.down ? Shade(k.paint, -0.16f) : k.paint);
            var q = p.Turned(r, r, -58);
            q.Arc(r, r, r - 12, 0.13f, Fade(White, 0.45f), 4);
        }
    }
}
