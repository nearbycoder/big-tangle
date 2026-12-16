using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;
using Cursor = UnityEngine.Cursor;

namespace BigTangle
{
    /// <summary>The roadside sign at the front of the game, with TitleShow running behind it. One click and the camera flies into town.</summary>
    public sealed class TitlePage : Page
    {
        public override bool CanLeave => false;
        const float Wide = 690,
            High = 372;
        readonly VisualElement dip,
            column,
            frame,
            sign,
            plate,
            buttons;
        readonly Label[] letters = new Label[9];
        readonly Button go,
            fresh,
            settings,
            quit;
        readonly VisualElement goRow;
        readonly Label goNote;
        PadFocus focus;
        TitleShow show;
        bool busy,
            saved;
        float t,
            blink,
            leave = -1,
            creak = 6;
        int phase;
        Spring swing;
        float w = -1,
            h = -1;
        bool big;

        public TitlePage()
        {
            Root.AddToClassList("page-clear");
            Root.style.alignItems = Align.FlexStart;
            Root.style.justifyContent = Justify.FlexStart;
            dip = Ui.Box("fill");
            dip.pickingMode = PickingMode.Ignore;
            dip.style.backgroundColor = Night;
            Root.Add(dip);
            column = Ui.Box("col", "abs");
            column.style.alignItems = Align.FlexStart;
            Root.Add(column);
            frame = new VisualElement { pickingMode = PickingMode.Ignore };
            column.Add(frame);
            sign = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            sign.style.position = Position.Absolute;
            sign.style.width = Wide;
            sign.style.height = High;
            sign.style.transformOrigin = new TransformOrigin(0, 0);
            sign.generateVisualContent += Draw;
            frame.Add(sign);
            var small = Ui.Box("row", "abs");
            small.style.left = 44;
            small.style.top = 26;
            sign.Add(small);
            var low = Ui.Box("row", "abs");
            low.style.left = 44;
            low.style.top = 130;
            sign.Add(low);
            const string name = "BIGTANGLE";
            for (int i = 0; i < 9; i++)
            {
                var l = letters[i] = Ui.Text(name[i].ToString(), "t-title", "t-drop");
                l.usageHints = UsageHints.DynamicTransform;
                l.style.fontSize = i < 3 ? 112 : 136;
                l.style.color = i < 3 ? Mustard : Cream;
                l.style.textShadow = new TextShadow
                {
                    offset = new Vector2(5, 7),
                    color = Ink,
                    blurRadius = 0,
                };
                l.style.marginRight = -4;
                (i < 3 ? small : low).Add(l);
            }
            var lines = Ui.Box("col", "abs");
            lines.style.left = 326;
            lines.style.top = 34;
            lines.style.rotate = new Rotate(Angle.Degrees(-4));
            sign.Add(lines);
            foreach (var words in new[] { "World's largest", "ball of twine" })
            {
                var line = Ui.Text(words, "t-script", "c-cream");
                line.style.fontSize = 38;
                line.style.marginBottom = -16;
                if (lines.childCount > 0)
                    line.style.marginLeft = 26;
                line.style.textShadow = new TextShadow
                {
                    offset = new Vector2(2, 3),
                    color = Ink,
                    blurRadius = 0,
                };
                lines.Add(line);
            }
            plate = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            plate.AddToClassList("center");
            plate.style.position = Position.Absolute;
            plate.style.left = 420;
            plate.style.top = 318;
            plate.style.width = 214;
            plate.style.height = 40;
            plate.style.transformOrigin = new TransformOrigin(Length.Percent(50), -40);
            plate.generateVisualContent += g =>
            {
                var p = new Pen(g.painter2D, Vector2.zero);
                p.Rope("M30 4 V-44 M184 4 V-44", Steel, 3, 2);
                new Pen(g.painter2D, new Vector2(4, 5)).Board(0, 0, 214, 40, 8, Shadow, 0);
                p.Board(0, 0, 214, 40, 8, Cream, 4.5f, 1, 5);
            };
            var pop = Ui.Text("Population 212", "t-price", "c-ink", "ta-c");
            pop.style.fontSize = 20;
            pop.style.marginTop = 3;
            plate.Add(pop);
            sign.Insert(0, plate);
            buttons = Ui.Box("col");
            buttons.style.alignItems = Align.FlexStart;
            column.Add(buttons);
            goRow = Ui.Box("row");
            buttons.Add(goRow);
            go = Ui.Press("Continue", () => Start(false), "btn-big", "btn-tomato");
            goRow.Add(go);
            var tag = Ui.Box("tag", "tilt-r4");
            tag.style.marginLeft = 10;
            goNote = Ui.Text("", "t-price");
            tag.Add(goNote);
            goRow.Add(tag);
            fresh = Ui.Press("New game", New);
            buttons.Add(fresh);
            var row = Ui.Box("row");
            buttons.Add(row);
            settings = Ui.Press(
                "Settings",
                () =>
                {
                    if (busy)
                        return;
                    SettingsPage.Back = Panel.Title;
                    Ui.Open(Panel.Settings);
                },
                "btn-teal"
            );
            row.Add(settings);
            quit = Ui.Press(
                "Quit",
                () =>
                {
                    if (busy)
                        return;
                    busy = true;
                    Ui.Fade(1, 0.5f);
                    leave = 0.6f;
                    quitting = true;
                },
                "btn-cream"
            );
            row.Add(quit);
        }

        bool quitting;
        IVisualElementScheduledItem away;
        static bool CanQuit => !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;

        public override void Open(object arg)
        {
            if (column.parent != Root)
            {
                column.RemoveFromHierarchy();
                Root.Add(column);
                column.style.translate = new Translate(0, 0);
                column
                    .Query<Button>()
                    .ForEach(b =>
                    {
                        b.pickingMode = PickingMode.Position;
                        b.focusable = true;
                    });
            }
            away?.Pause();
            away = null;
            busy = false;
            leave = -1;
            quitting = false;
            t = TitleShow.I ? 9 : 0;
            show = TitleShow.Begin();
            var s = Game.I.Save;
            saved = s.started;
            goRow.style.display = saved ? DisplayStyle.Flex : DisplayStyle.None;
            goNote.text = "Day " + s.day + ", " + Ui.Money(s.money);
            fresh.EnableInClassList("btn-big", !saved);
            fresh.EnableInClassList("btn-tomato", !saved);
            fresh.text = saved ? "New game" : "Start";
            quit.style.display = CanQuit ? DisplayStyle.Flex : DisplayStyle.None;
            w = -1;
            Fit();
            if (t < 1)
            {
                swing.x = -9;
                swing.v = 30;
            }
            focus.Start();
            if (!HudLoader.Busy)
                Ui.Fade(0, 0.6f);
            Dress(0);
        }

        public override void Close() => Ask.Drop();

        void Fit()
        {
            HudFrame.Refresh(Ui.I.Stage);
            if (w == HudFrame.W && h == HudFrame.H && big == HudFrame.Big)
                return;
            w = HudFrame.W;
            h = HudFrame.H;
            big = HudFrame.Big;
            float room = w - HudFrame.L - HudFrame.R,
                k = Mathf.Min(1.1f, (h - HudFrame.T - HudFrame.B - 350) / High, room * 0.52f / Wide);
            k = Mathf.Max(0.55f, k);
            if (room < 1000)
                k = Mathf.Min(1, (room - 60) / Wide); // a phone held upright
            frame.style.width = Wide * k;
            frame.style.height = High * k;
            sign.style.scale = new Scale(new Vector2(k, k));
            buttons.style.marginLeft = 30;
            buttons.style.marginTop = 16;
            float tall = High * k + 16 + (saved ? 290 : 210);
            column.style.left = HudFrame.L + (room < 1000 ? 30 : Mathf.Clamp(room * 0.045f, 40, 96));
            column.style.top = HudFrame.T + Mathf.Max(26, (h - HudFrame.T - HudFrame.B - tall) / 2);
            if (show)
                show.Side = room < 1000 ? 0 : Mathf.Clamp(0.30f + (w / h - 1.33f) * 0.22f, 0.30f, 0.46f);
            scale = k;
        }

        float scale = 1;

        void New()
        {
            if (busy)
                return;
            if (!saved)
            {
                Start(true);
                return;
            }
            var s = Game.I.Save;
            Ask.Show(
                "Start over?",
                "Dot will forget all of it: day "
                    + s.day
                    + ", "
                    + Ui.Money(s.money)
                    + " and "
                    + s.stats.straps.ToString("#,0")
                    + " straps. The ball goes back to full size.",
                "Start over",
                "Keep mine",
                () => Start(true)
            );
        }

        void Start(bool anew)
        {
            if (busy)
                return;
            busy = true;
            Grab();
            if (anew && saved)
            {
                Ui.Fade(1, 0.45f);
                leave = 0.55f;
                return;
            } // a whole new ball has to be wound
            // the sign steps aside while the camera is already on its way
            column.RemoveFromHierarchy();
            var stage = Ui.I.Stage;
            stage.Insert(stage.IndexOf(stage.Q("curtain")), column);
            t = 9;
            Dress(0);
            column
                .Query<Button>()
                .ForEach(b =>
                {
                    b.pickingMode = PickingMode.Ignore;
                    b.focusable = false;
                });
            float gone = 0;
            IVisualElementScheduledItem job = null;
            job = away = column
                .schedule.Execute(ts =>
                {
                    gone += Mathf.Min(ts.deltaTime / 1000f, 0.05f);
                    float k = gone / 0.5f,
                        x = Mathf.Sin(Mathf.Min(k, 0.3f) / 0.3f * Mathf.PI) * 26 - Mathf.Pow(Mathf.Max(0, k - 0.3f) / 0.7f, 2) * 1300;
                    column.style.translate = new Translate(x, 0);
                    if (k >= 1)
                    {
                        job.Pause();
                        column.RemoveFromHierarchy();
                    }
                })
                .Every(16);
            var film = show;
            Ui.Close();
            Grab();
            if (film)
                film.Fly(() => Game.I.Enter());
            else
                Game.I.Enter();
            Sfx.Play("creak", null, 0.5f, 1.2f);
        }

        /// <summary>The click that starts the game also catches the mouse: a browser only allows it here.</summary>
        static void Grab()
        {
            if (Controls.Device == Device.Keys && !Controls.BotOn)
                Cursor.lockState = CursorLockMode.Locked;
        }

        public override void Tick(float dt)
        {
            Fit();
            Ask.Tick();
            focus.Tick(Root, saved ? go : fresh);
            t += dt;
            dip.style.opacity = show ? show.Dip : 0;
            if (leave > 0 && (leave -= dt) <= 0)
            {
                leave = -1;
                if (quitting)
                {
                    Application.Quit();
                    busy = false;
                    Ui.Fade(0, 0.5f);
                }
                else
                    Game.Load(Game.Begin.New);
                return;
            }
            Dress(dt);
        }

        void Dress(float dt)
        {
            if ((blink -= dt) < 0)
            {
                blink = 0.11f;
                phase++;
                sign.MarkDirtyRepaint();
            }
            if ((creak -= dt) < 0)
            {
                creak = Random.Range(9f, 16f);
                swing.v += Random.Range(-14f, 14f);
                Sfx.Play("creak", null, 0.10f, 0.8f);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Clamp01((t - 0.25f - i * 0.06f) / 0.4f) - 1,
                    pop = 1 + a * a * (2.9f * a + 1.9f),
                    wave = Mathf.Sin(t * 1.7f - i * 0.5f) * 2.2f,
                    tilt = (i * 37 % 7 - 3) * 0.9f;
                var l = letters[i];
                if (i == 7)
                {
                    l.style.transformOrigin = new TransformOrigin(Length.Percent(18), Length.Percent(22));
                    tilt = 6 + Mathf.Sin(t * 1.3f) * 2.4f * Mathf.Sin(t * 0.31f);
                } // the L hangs by one screw
                l.style.scale = new Scale(new Vector2(pop, pop));
                l.style.translate = new Translate(0, wave);
                l.style.rotate = new Rotate(Angle.Degrees(tilt));
            }
            plate.style.rotate = new Rotate(Angle.Degrees(swing.Tick(dt, Mathf.Sin(t * 1.1f) * 1.2f, 0.55f, 0.08f)));
        }

        void Draw(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            const string arrow = "M14 250 C-6 318 40 346 120 344 L560 338 C640 336 662 318 672 270"; // the arrow starts behind the board, runs under it and points at the ball
            new Pen(g.painter2D, new Vector2(9, 12)).Board(4, 12, 640, 284, 30, Shadow, 0, 6, 3);
            p.Line(arrow, Ink, 50).Line(arrow, Mustard, 37);
            p.Shape("M626 286 L684 196 L724 296 Z", Mustard, 7).Line(arrow, Mustard, 37);
            p.Board(4, 12, 640, 284, 30, TealDark, 8, 6, 3);
            p.Board(22, 30, 604, 248, 20, Tomato, 5, 4, 3);
            p.Stroke(40, 262, 606, 259, Shade(Tomato, -0.2f), 5);
            HudBanner.Bulbs(p, 13, 21, 622, 266, 24, 29, phase, 5.2f);
            for (int i = 0; i < 17; i++)
            {
                float f = i / 16f;
                Vector2 a =
                    f < 0.82f
                        ? new Vector2(Mathf.Lerp(56, 610, f / 0.82f), 342 - 4 * f)
                        : Vector2.Lerp(new Vector2(640, 326), new Vector2(684, 222), (f - 0.82f) / 0.18f);
                bool lit = (phase - i) % 5 is 0 or 1 or -4 or -3;
                if (lit)
                    p.Disc(a.x, a.y, 12, Fade(White, 0.4f));
                p.Disc(a.x, a.y, 6.6f, Ink).Disc(a.x, a.y, 5, lit ? Bulb : MustardDark);
            }
        }
    }
}
