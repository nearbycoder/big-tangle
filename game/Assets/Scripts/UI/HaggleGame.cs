using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>What has been talked down today. One try per thing and day, a deal holds until it is bought or the day is over. Lives in the save.</summary>
    public static class Deals
    {
        static SaveData S
        {
            get
            {
                var s = Game.I.Save;
                if (s.haggleDay != s.day)
                {
                    s.haggleDay = s.day;
                    s.haggled.Clear();
                    s.deals.Clear();
                }
                return s;
            }
        }
        public const float Extra = 0.08f;

        public static bool Tried(string id) => S.haggled.Contains(id);

        /// <summary>0 no deal, 1 a deal, 2 a perfect one.</summary>
        public static int Of(string id) =>
            S.deals.Contains(id + "*") ? 2
            : S.deals.Contains(id) ? 1
            : 0;

        public static void Try(string id)
        {
            if (!Tried(id))
                S.haggled.Add(id);
        }

        public static void Win(string id, bool perfect)
        {
            S.deals.Remove(id);
            S.deals.Remove(id + "*");
            S.deals.Add(perfect ? id + "*" : id);
        }

        public static void Use(string id)
        {
            S.deals.Remove(id);
            S.deals.Remove(id + "*");
        }

        public static float Price(ItemDef d)
        {
            int k = Of(d.id);
            return Game.I.Econ.PriceOf(d, k > 0, k > 1 ? Extra : 0);
        }

        public static float Price(ItemDef d, int deal) => Game.I.Econ.PriceOf(d, deal > 0, deal > 1 ? Extra : 0);
    }

    /// <summary>
    /// The haggling game. A tape measure shoots out, a darning needle swings over it, one press stops it. Green is a deal, the thin gold middle a better one, red costs nothing.
    /// Lies over the whole shop until it is done. Pointer, Space, Enter, E, A or X.
    /// </summary>
    public sealed class HaggleGame : VisualElement
    {
        public enum End
        {
            Miss,
            Win,
            Perfect,
        }

        const float Left = 196,
            Long = 1000,
            TapeY = 262,
            TapeH = 78;
        readonly Action<End> hit;
        readonly Action over;
        readonly Drawn needle,
            tape;
        readonly VisualElement board;
        readonly Label call,
            tip;
        readonly Btn press;
        readonly float centre,
            green,
            gold,
            sweep;
        float age,
            phase,
            at,
            was,
            stopped = -1,
            pulled,
            thread;
        bool closing;
        float closeAt;
        End end;
        int lastTick;
        public float Needle => at;
        public float Centre => centre;
        public float Green => green;
        public float Gold => gold;
        public bool Ready => age > 0.55f && stopped < 0;

        public HaggleGame(ItemDef item, Action<End> hit, Action over)
        {
            this.hit = hit;
            this.over = over;
            name = "haggle";
            pickingMode = PickingMode.Position;
            focusable = true;
            style.position = Position.Absolute;
            style.left = -1400;
            style.right = -1400;
            style.top = -900;
            style.bottom = -900;
            style.backgroundColor = Craft.Fade(Craft.Ink, 0.62f);
            style.opacity = 0;
            green = 0.18f + 0.03f * Game.I.Econ.Perk("senior");
            gold = 0.046f;
            centre = UnityEngine.Random.Range(0.10f + green / 2, 0.90f - green / 2);
            sweep = Mathf.Lerp(1.45f, 0.80f, Mathf.InverseLerp(Mathf.Log(9), Mathf.Log(460), Mathf.Log(item.price)));
            phase = UnityEngine.Random.value < 0.5f ? 0 : 1;
            board = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(1400 + 60, 900 + 160, 1320, 504)
                .In(this);
            new Drawn(
                (p, r) =>
                {
                    Craft.Sign(p, r, Craft.Plum, 26, 7, Craft.Fade(Craft.Mustard, 0.9f), 14);
                    Craft.Bulbs(p, Craft.Inset(r, 25), 47, 5.5f, 0);
                }
            )
            {
                name = "back",
            }
                .At(0, 0, 1320, 504)
                .In(board);
            new ModelView(ShopPage.ModelOf(item))
            {
                Spin = 40,
                Yaw = 30,
                Tilt = ShopPage.TiltOf(item),
                Rim = 3,
            }
                .At(44, 34, 170, 132)
                .In(board);
            Craft.Say("How about a little off?", 'p', 42, Craft.Mustard).At(236, 30, 700, 62).In(board);
            Craft.Say(item.name, 'b', 24, Craft.Cream).At(238, 88, 700, 34).Fit(14).In(board);
            new Drawn(
                (p, r) =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var y = 16 + i * 29;
                        Craft.Box(
                            p,
                            new Rect(0, y - 9, 34, 18),
                            5,
                            i == 0 ? Craft.Mustard
                                : i == 1 ? Craft.Leaf
                                : Craft.Tomato
                        );
                        Craft.Round(p, new Rect(0, y - 9, 34, 18), 5);
                        Craft.Line(p, Craft.Ink, 3);
                    }
                }
            ).At(974, 34, 40, 92).In(board);
            string Off(int k) => Mathf.RoundToInt((Game.I.Econ.HaggleOff + (k > 1 ? Deals.Extra : 0)) * 100) + "% off: " + Ui.Money(Deals.Price(item, k));
            for (int i = 0; i < 3; i++)
                Craft
                    .Say(
                        i == 0 ? Off(2)
                            : i == 1 ? Off(1)
                            : "Full price: " + Ui.Money(item.price),
                        '7',
                        21,
                        Craft.Cream
                    )
                    .At(1020, 34 + i * 29, 270, 32)
                    .In(board);
            tape = new Drawn(Tape).At(Left, TapeY - 8, Long + 60, TapeH + 24);
            board.Add(tape);
            new Drawn(Case).At(34, TapeY - 50, 196, 176).In(board);
            needle = new Drawn(Needle_).At(0, 0, 60, 136);
            needle.style.transformOrigin = new TransformOrigin(30, 122);
            board.Add(needle);
            tip = Craft.Say("", '7', 23, Craft.Cream, TextAnchor.MiddleLeft).At(64, 410, 800, 46);
            board.Add(tip);
            press = Btn.Sign("NOW!", Press, Craft.Tomato, Craft.Cream, 34);
            press.Tick = null;
            press.focusable = false;
            press.At(938, 388, 320, 84);
            board.Add(press);
            call = Craft.Say("", 'b', 62, Craft.Cream, TextAnchor.MiddleCenter).At(160, 364, 1000, 120);
            call.style.opacity = 0;
            board.Add(call);
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == this)
                    Press();
            });
            RegisterCallback<NavigationMoveEvent>(e => e.StopPropagation());
            RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation());
            Place();
            Sfx.Play("zip", null, 0.7f, 0.8f);
        }

        void Case(Painter2D p, Rect r)
        {
            var b = new Rect(8, 8, 164, 148);
            Craft.Sign(p, b, Craft.Tomato, 34, 6, null, 8);
            Craft.Dot(p, b.center, 52, Craft.Dark(Craft.Tomato, 0.22f), Craft.Ink, 4);
            Craft.Yarn(p, b.center, 38, Craft.Twine, 4);
            Craft.Box(p, new Rect(20, 14, 96, 12), 6, Craft.Fade(Color.white, 0.22f));
            Craft.Sign(p, new Rect(150, 34, 34, 112), Craft.Steel, 8, 4, null, 0);
        }

        void Tape(Painter2D p, Rect r)
        {
            float w = Long * pulled;
            if (w < 8)
                return;
            var b = new Rect(0, 8, w, TapeH);
            Craft.Box(p, Craft.Move(b, 0, 9), 4, Craft.Fade(Craft.Ink, 0.5f));
            Craft.Box(p, Craft.Inset(b, -4), 5, Craft.Ink);
            void Band(float a, float z, Color c)
            {
                a = Mathf.Min(a * Long, w);
                z = Mathf.Min(z * Long, w);
                if (z - a > 0.5f)
                    Craft.Box(p, new Rect(a, 8, z - a, TapeH), 0, c);
            }
            Band(0, 1, Craft.Mix(Craft.Tomato, Craft.Coral, 0.35f));
            Band(centre - green / 2, centre + green / 2, Craft.Leaf);
            var glow = 0.5f + 0.5f * Mathf.Sin(age * 9);
            Band(centre - gold / 2, centre + gold / 2, Craft.Mix(Craft.Mustard, Craft.White, glow * 0.45f));
            Craft.Box(p, new Rect(0, 8, w, 13), 0, Craft.Fade(Color.white, 0.20f));
            Craft.Box(p, new Rect(0, 8 + TapeH - 12, w, 12), 0, Craft.Fade(Craft.Ink, 0.13f));
            for (int i = 0; i <= 50; i++)
            {
                var x = i * Long / 50;
                if (x > w)
                    break;
                Craft.Stroke(p, new(x, 8), new(x, 8 + (i % 5 == 0 ? 32 : 16)), Craft.Fade(Craft.Ink, 0.85f), i % 5 == 0 ? 4 : 2.5f);
            }
            foreach (var e in new[] { centre - green / 2, centre + green / 2 })
                if (e * Long < w)
                    Craft.Stroke(p, new(e * Long, 8), new(e * Long, 8 + TapeH), Craft.Ink, 4);
            Craft.Sign(p, new Rect(w - 8, 0, 18, TapeH + 18), Craft.Chrome, 4, 4, null, 0);
            if (stopped >= 0)
            {
                var x = at * Long;
                for (int i = -2; i <= 2; i++)
                    if (i != 0)
                        Craft.Stroke(p, new(x + i * 5, 14 + Mathf.Abs(i) * 5), new(x + i * 11, 4 - 6 * (3 - Mathf.Abs(i))), Craft.Ink, 3);
            }
        }

        void Needle_(Painter2D p, Rect r)
        {
            var c = new Vector2(30, 0);
            p.BeginPath();
            p.MoveTo(new(30, 20));
            p.BezierCurveTo(new(30 - thread * 0.4f, -14), new(30 - thread, 22), new(30 - thread * 1.5f, -30 + Mathf.Abs(thread) * 0.25f));
            Craft.Line(p, Craft.Ink, 9);
            p.BeginPath();
            p.MoveTo(new(30, 20));
            p.BezierCurveTo(new(30 - thread * 0.4f, -14), new(30 - thread, 22), new(30 - thread * 1.5f, -30 + Mathf.Abs(thread) * 0.25f));
            Craft.Line(p, Craft.Pink, 5);
            void Body(float o)
            {
                p.BeginPath();
                p.MoveTo(new(30, 124 + o * 1.6f));
                p.LineTo(new(21 - o, 46));
                p.BezierCurveTo(new(18 - o, 24), new(20 - o, 6 - o), new(30, 6 - o));
                p.BezierCurveTo(new(40 + o, 6 - o), new(42 + o, 24), new(39 + o, 46));
                p.ClosePath();
            }
            Body(5);
            Craft.Fill(p, Craft.Ink);
            Body(0);
            Craft.Fill(p, Craft.Chrome);
            Craft.Stroke(p, new(26, 42), new(29, 100), Craft.White, 3);
            Craft.Oval(p, c + new Vector2(0, 23), 4, 10, Craft.Ink);
        }

        /// <summary>Stops the needle. Does nothing while the tape is still coming out.</summary>
        public void Press()
        {
            if (stopped >= 0)
            {
                if (age - stopped > 0.6f)
                    Finish();
                return;
            }
            if (!Ready)
                return;
            stopped = age;
            float off = Mathf.Abs(at - centre);
            end =
                off <= gold / 2 ? End.Perfect
                : off <= green / 2 ? End.Win
                : End.Miss;
            press.style.display = DisplayStyle.None;
            tip.style.display = DisplayStyle.None;
            call.text = end switch
            {
                End.Perfect => "PERFECT!",
                End.Win => "DEAL!",
                _ => off < green * 0.5f + 0.06f ? "SO CLOSE" : "NO DEAL",
            };
            call.style.color = end switch
            {
                End.Perfect => Craft.Mustard,
                End.Win => Craft.Mint,
                _ => Craft.Coral,
            };
            Sfx.Play(
                end == End.Miss ? "haggle_miss"
                    : end == End.Win ? "haggle_hit"
                    : "haggle_win",
                null,
                0.9f
            );
            if (end != End.Miss)
                Sfx.Play("coin", null, 0.7f);
            tape.MarkDirtyRepaint();
            hit(end);
        }

        /// <summary>Where the needle sits on the tape, in the space of other.</summary>
        public Vector2 Point(VisualElement other) => other.WorldToLocal(board.LocalToWorld(new Vector2(Left + at * Long, TapeY + 20)));

        public void Finish()
        {
            if (!closing)
            {
                closing = true;
                closeAt = age;
            }
        }

        void Place()
        {
            float v = at - was;
            float plunge =
                stopped < 0
                    ? 0
                    : Mathf.Min(1, (age - stopped) / 0.07f) * 26
                        - (
                            age - stopped > 0.07f
                                ? Mathf.Sin(Mathf.Min(1, (age - stopped - 0.07f) / 0.4f) * Mathf.PI * 4)
                                    * 4
                                    * (1 - Mathf.Min(1, (age - stopped - 0.07f) / 0.4f))
                                : 0
                        );
            needle.style.left = Left + at * Long - 30;
            needle.style.top = TapeY - 124 + 4 + plunge;
            needle.style.rotate = new Rotate(
                stopped >= 0 ? Mathf.Sin((age - stopped) * 42) * 7 * Mathf.Exp(-(age - stopped) * 7) : Mathf.Clamp(v * 620, -16, 16)
            );
            needle.style.opacity = Mathf.Clamp01((age - 0.25f) * 6);
        }

        public void Tick(float dt)
        {
            if (parent == null)
                return;
            age += dt;
            if (closing)
            {
                var k = (age - closeAt) / 0.16f;
                if (k >= 1)
                {
                    over();
                    return;
                }
                style.opacity = 1 - k;
                board.style.translate = new Translate(0, k * 40);
                return;
            }
            style.opacity = Mathf.Min(1, age * 7);
            var b = Mathf.Min(1, age / 0.3f);
            var s = Mathf.Lerp(0.84f, 1, Board.OutBack(b));
            board.style.scale = new Scale(new Vector2(s, s));
            if (pulled < 1)
            {
                pulled = Mathf.Min(1, Board.OutCubic(Mathf.Clamp01((age - 0.12f) / 0.34f)));
                tape.MarkDirtyRepaint();
            }
            var text = Controls.Device switch
            {
                Device.Touch => "Tap when the needle is over the green.",
                Device.Pad => "Press " + Controls.Name("jump") + " when the needle is over the green.",
                _ => "Space or click when the needle is over the green.",
            };
            if (tip.text != text)
                tip.text = text;
            if (stopped < 0)
            {
                if (age > 0.3f)
                    phase += dt / sweep;
                float tri = Mathf.PingPong(phase, 1),
                    wave = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI);
                was = at;
                at = Mathf.Lerp(tri, wave, 0.6f) * 0.97f + 0.015f;
                if (age < 0.32f)
                    was = at;
                thread = Mathf.Lerp(thread, Mathf.Clamp((at - was) / Mathf.Max(dt, 0.001f) * 34, -46, 46), 1 - Mathf.Exp(-9 * dt));
                int t = (int)(at * 20);
                if (t != lastTick && age > 0.35f)
                {
                    lastTick = t;
                    Sfx.Play("ui_tick", null, 0.16f, 0.8f + at * 0.9f, 0);
                }
                needle.MarkDirtyRepaint();
                tape.MarkDirtyRepaint();
                bool go = Controls.BotOn && Controls.JumpDown;
                if (!Controls.BotOn)
                {
                    var k = Keyboard.current;
                    var g = Gamepad.current;
                    go =
                        k != null
                            && (
                                k.spaceKey.wasPressedThisFrame
                                || k.enterKey.wasPressedThisFrame
                                || k.numpadEnterKey.wasPressedThisFrame
                                || k.eKey.wasPressedThisFrame
                            )
                        || g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame);
                }
                if (go)
                    Press();
            }
            else
            {
                float t = age - stopped;
                var k = Mathf.Clamp01((t - 0.16f) / 0.14f);
                call.style.opacity = k;
                var z = Mathf.Lerp(2.3f, 1, k) + (k >= 1 ? Mathf.Sin((t - 0.3f) * 22) * 0.06f * Mathf.Exp(-(t - 0.3f) * 6) : 0);
                call.style.scale = new Scale(new Vector2(z, z));
                call.style.rotate = new Rotate(end == End.Miss ? 3 : -4);
                thread = Mathf.Lerp(thread, 10, 1 - Mathf.Exp(-5 * dt));
                needle.MarkDirtyRepaint();
                if (t > (end == End.Perfect ? 1.7f : 1.25f))
                    Finish();
            }
            Place();
        }
    }
}
