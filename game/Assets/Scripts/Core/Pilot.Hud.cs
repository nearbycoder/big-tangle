#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod]
        static void HudScenarios()
        {
            All["ui_kit"] = p => p.UiKit();
            All["ui_icons"] = p => p.UiIcons();
            All["hud"] = p => p.HudTour();
            All["hud_sizes"] = p => p.HudSizes();
            All["hud_crowd"] = p => p.HudCrowd();
            All["title"] = p => p.TitleTour();
            All["title_sizes"] = p => p.TitleSizes();
            All["pad"] = p => p.PadTour();
            All["loader"] = p => p.LoaderTour();
            All["fly"] = p => p.FlyCheck();
            All["pause"] = p => p.PauseTour();
            All["touch"] = p => p.TouchTour();
        }

        /// <summary>Another screen: new picture size, the interface follows.</summary>
        IEnumerator Resize(int w, int h)
        {
            Width = w;
            Height = h;
            view = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            panel = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Hook();
            yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>Puts something on every part of the HUD at once.</summary>
        static void Busy()
        {
            var g = Game.I;
            var s = g.Save;
            s.items.AddRange(new[] { "rake_1", "rake_2", "boots_1", "can_1" });
            g.Econ.AddStock("rocket_1", 2);
            g.Econ.AddStock("pins", 3);
            s.basket = new[] { 3, 5, 2, 3, 1, 1, 2, 0, 0, 1 };
            s.tension = 88;
            s.money = 1234.5f;
            s.day = 4;
            Events.I.Now = "bus";
            Events.I.Left = 40;
            Bus.Say(Speaker.Dot, "Dust devil. Let it work. It's tidier than you are. And mind the hose, will you, it's older than me.");
            Bus.Note("You hear a lost thing and 2 button tins");
            Bus.Note("The basket is full. Sell it at the Yarn Barn");
            Bus.Ribbon("run20");
            Bus.Perk("pie");
            Bus.Run(14, 1.7f);
            Hour(14.3f);
        }

        /// <summary>Do two parts of the HUD touch? Then who and where.</summary>
        static string Touching(out bool any)
        {
            any = false;
            var parts = Hud.I.Parts;
            for (int i = 0; i < parts.Count; i++)
            for (int k = i + 1; k < parts.Count; k++)
                if (parts[i].Covers is { width: > 1 } a && parts[k].Covers is { width: > 1 } b)
                    if (Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 3 && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 3)
                    {
                        any = true;
                        return parts[i].GetType().Name + " on " + parts[k].GetType().Name;
                    }
            return "";
        }

        /// <summary>Two parts may pass each other on their way. What still touches after most of a second rests there.</summary>
        static IEnumerator Settled()
        {
            for (float t = 0; t < 0.7f; t += Time.deltaTime)
            {
                Touching(out var any);
                if (!any)
                    yield break;
                yield return null;
            }
        }

        /// <summary>No two parts of the HUD may touch.</summary>
        static void Apart(string where)
        {
            int bad = 0;
            var list = new System.Collections.Generic.List<(string n, Rect r)>();
            foreach (var p in Hud.I.Parts)
                if (p.Covers is { } r && r.width > 1)
                    list.Add((p.GetType().Name, r));
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (!(a.r.xMin >= -6 && a.r.yMin >= -6 && a.r.xMax <= HudFrame.W + 6 && a.r.yMax <= HudFrame.H + 6))
                {
                    bad++;
                    Fail(where + ": off the screen: " + a.n + " " + a.r);
                }
                for (int k = i + 1; k < list.Count; k++)
                {
                    var b = list[k];
                    var w = Mathf.Min(a.r.xMax, b.r.xMax) - Mathf.Max(a.r.xMin, b.r.xMin);
                    var h = Mathf.Min(a.r.yMax, b.r.yMax) - Mathf.Max(a.r.yMin, b.r.yMin);
                    if (w > 3 && h > 3)
                    {
                        bad++;
                        Fail(where + ": " + a.n + " over " + b.n + " " + a.r + " " + b.r);
                    }
                }
            }
            Check(bad == 0, where + ": " + list.Count + " parts side by side");
        }

        /// <summary>Everything that can happen does, at random moments, on every size of screen. Two parts may pass each other, but none may rest on another.</summary>
        IEnumerator HudCrowd()
        {
            yield return Fresh();
            Player.I.Place(new Vector3(-3, 0, -12.4f), 10);
            Player.I.Pitch = -14;
            yield return Wait(2.5f);
            Busy();
            var rng = new System.Random(7);
            var took = new System.Collections.Generic.Dictionary<string, float>();
            var ribbons = new[] { "calm", "free" };
            foreach (
                var (w, h, big) in new[]
                {
                    (1600, 900, false),
                    (1280, 720, true),
                    (2560, 1080, false),
                    (2340, 1080, false),
                    (2048, 1536, false),
                    (2048, 1536, true),
                }
            )
            {
                Game.Prefs.bigText = big;
                yield return Resize(w, h);
                yield return Wait(0.5f);
                took.Clear();
                float next = 0;
                for (float t = 0; t < 22; t += Time.deltaTime)
                {
                    if ((next -= Time.deltaTime) < 0)
                    {
                        next = 0.25f + (float)rng.NextDouble() * 0.9f;
                        switch (rng.Next(7))
                        {
                            case 0:
                                Bus.Run(rng.Next(3, 40), 1.7f);
                                break;
                            case 1:
                                Bus.Say(Speaker.Hank, "Everything's for sale but the truck. Make an offer on the truck, go on, I dare you.");
                                break;
                            case 2:
                                Bus.Say(Speaker.Dot, "Basket's full. Barn's the big red one.");
                                break;
                            case 3:
                                Bus.Note("The basket is full. Sell it at the Yarn Barn");
                                break;
                            case 4:
                                S.ribbons.Clear();
                                Bus.Ribbon(ribbons[rng.Next(2)]);
                                break;
                            case 5:
                                Bus.Banner("The Slack Shack", "Now open");
                                break;
                            case 6:
                                Hands.I.Select(rng.Next(2) == 0 ? "pins" : "auto");
                                break;
                        }
                    }
                    yield return null;
                    if (Touching(out var any) is var pair && any)
                        took[pair] = took.TryGetValue(pair, out var o) ? o + Time.deltaTime : Time.deltaTime;
                }
                float worst = 0;
                foreach (var (who, sum) in took)
                {
                    worst = Mathf.Max(worst, sum);
                    Log($"    {who}: {sum:0.00} s");
                }
                Check(worst < 0.7f, $"{w}x{h}{(big ? " big" : "")}: in 22 crowded seconds nothing lies on anything for longer than {worst:0.00} s");
                yield return Shot($"hud_crowd_{w}x{h}{(big ? "_big" : "")}");
            }
            Game.Prefs.bigText = false;
            yield return Resize(1600, 900);
        }

        /// <summary>The HUD on five screens, with everything on it.</summary>
        IEnumerator HudSizes()
        {
            yield return Fresh();
            Player.I.Place(new Vector3(-3, 0, -12.4f), 10);
            Player.I.Pitch = -14;
            yield return Wait(2.5f);
            Busy();
            Hands.I.Select("pins");
            foreach (var (w, h) in new[] { (1600, 900), (1280, 720), (2560, 1080), (2340, 1080), (2048, 1536) })
            {
                yield return Resize(w, h);
                Bus.Run(14, 1.7f);
                if (w > 1600)
                {
                    Bus.Say(Speaker.Hank, "Everything's for sale but the truck. Make an offer on the truck, go on, I dare you.");
                    Bus.Note("The basket is full. Sell it at the Yarn Barn");
                    Bus.Ribbon("calm");
                }
                yield return Wait(2.2f);
                Log(w + "x" + h + " stage " + HudFrame.W + " x " + HudFrame.H);
                yield return Settled();
                Apart(w + "x" + h);
                yield return Shot("hud_" + w + "x" + h);
            }
            Game.Prefs.bigText = true;
            yield return Resize(1280, 720);
            Bus.Say(Speaker.Worsted, "Ms. Loomis. And this must be the help. My family has waited a long time. Shall we say one million dollars?");
            Bus.Ribbon("free");
            yield return Wait(2f);
            yield return Settled();
            Apart("big text");
            yield return Shot("hud_big");
            yield return Resize(2048, 1536);
            yield return Wait(1f);
            yield return Settled();
            Apart("big text 4:3");
            yield return Shot("hud_big_43");
            Game.Prefs.bigText = false;
            yield return Resize(1600, 900);
        }

        /// <summary>The first minutes as the HUD tells them.</summary>
        IEnumerator HudTour()
        {
            yield return Fresh();
            Log(
                "system culture "
                    + System.Globalization.CultureInfo.InstalledUICulture.Name
                    + ", in use ["
                    + System.Globalization.CultureInfo.CurrentCulture.Name
                    + "]"
            );
            Check($"{1.5f:0.0}" == "1.5" && Ui.Money(4.2f) == "$4.20", "numbers with a point");
            Hour(8.2f);
            yield return Wait(1.9f);
            yield return Shot("hud_hello");
            yield return Wait(4.2f);
            yield return Shot("hud_start");
            Player.I.Place(new Vector3(0, 0, -8.6f), 0);
            Player.I.Pitch = -24;
            yield return Wait(0.7f);
            yield return Shot("hud_snip");
            if (Hands.I.AimStrap != null)
            {
                Ball.I.Snip(Hands.I.AimStrap, 1.6f, Hands.I.Aim.point);
                yield return Wait(0.3f);
                yield return Shot("hud_half");
                if (Hands.I.AimStrap != null)
                    Ball.I.Cut(Hands.I.AimStrap);
                yield return Wait(0.4f);
                yield return Shot("hud_pull");
            }
            foreach (var s in Ball.I.straps.All)
                if ((Vector3.Dot((Vector3)s.at, (Player.I.Eye - Ball.Centre).normalized) > 0.9f))
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            yield return Wait(0.4f);
            yield return Shot("hud_missing");
            Game.I.Save.items.Add("rake_1");
            yield return Wait(0.4f);
            yield return Shot("hud_rake");
            Game.I.Econ.Earn(4.2f, "Wool", Ball.Centre + new Vector3(3, -5, -9));
            Game.I.Econ.Earn(1.75f, "Twine", null);
            yield return Wait(0.45f);
            yield return Shot("hud_money_1");
            yield return Wait(0.62f);
            yield return Shot("hud_money_2");
            yield return Wait(1);
            Game.I.Econ.Spend(3, "Hand Rake");
            yield return Wait(0.5f);
            yield return Shot("hud_spend");
            for (int i = 1; i <= 12; i++)
            {
                Bus.Run(i, 1 + i * 0.05f);
                Game.I.Save.stats.straps++;
                Bus.Did(Deed.Pull);
                if (i == 7)
                    yield return Shot("hud_run_7");
                yield return Wait(i == 12 ? 0.12f : 0.15f);
            }
            yield return Shot("hud_stamp");
            yield return Wait(0.6f);
            yield return Shot("hud_stamp2");
            Bus.Run(0, 1);
            yield return Wait(0.3f);
            yield return Shot("hud_unlock");
            yield return Wait(3.5f);
            yield return Shot("hud_next");
            Game.I.Save.basket = new[] { 8, 12, 0, 0, 0, 0, 0, 0, 0, 0 };
            Bus.Basket(5);
            yield return Wait(0.6f);
            yield return Shot("hud_full");
            foreach (var v in new[] { 35f, 64f, 90f })
            {
                Game.I.Save.tension = v;
                yield return Wait(1.2f);
                yield return Shot("hud_tension_" + (int)v);
            }
            Tension.I.Begin();
            yield return Wait(1f);
            yield return Shot("hud_snapback");
            yield return Wait(3f);
            yield return Shot("hud_snapback2");
        }

        // ---- pressing painted buttons ------------------------------------------------------------------------------------------------------------------
        static Button Find(string text)
        {
            Button hit = null;
            Ui.I.Stage.Query<Button>()
                .ForEach(b =>
                {
                    if (b.text == text && b.resolvedStyle.display != DisplayStyle.None && b.worldBound.width > 1)
                        hit = b;
                });
            return hit;
        }

        static void Submit(string text)
        {
            var b = Find(text);
            Check(b != null, "there is a button called " + text);
            if (b == null)
                return;
            using var e = NavigationSubmitEvent.GetPooled();
            e.target = b;
            b.SendEvent(e);
        }

        IEnumerator Loaded()
        {
            yield return null;
            yield return null;
            while (!Game.I || !Game.I.Ready)
                yield return null;
            Hook();
            Controls.BotOn = true;
            Controls.Bot = default;
            yield return null;
        }

        static void Inside(string where)
        {
            int bad = 0;
            Ui.I.Stage.Query<Button>()
                .ForEach(b =>
                {
                    if (b.resolvedStyle.display == DisplayStyle.None || b.panel == null)
                        return;
                    var r = b.worldBound;
                    if (r.width > 1 && !(r.xMin > 2 && r.yMin > 2 && r.xMax < HudFrame.W - 2 && r.yMax < HudFrame.H - 2))
                    {
                        bad++;
                        Fail(where + ": button outside the screen: " + b.text + " " + r);
                    }
                });
            Check(bad == 0, where + ": all buttons on the screen");
        }

        /// <summary>The front of the game: the film, the sign, a new game, going on with an old one, starting over.</summary>
        IEnumerator TitleTour()
        {
            yield return Fresh(false);
            Check(Ui.Now == Panel.Title && TitleShow.I && Player.I.Frozen, "the title is up");
            yield return Wait(1.6f);
            yield return Shot("title_new");
            Check(Find("Continue") == null && Find("Start") != null, "nothing to continue yet");
            Inside("title");
            for (int i = 1; i < 5; i++)
            {
                TitleShow.I.Skip();
                yield return Wait(2.6f);
                yield return Shot("title_shot_" + i);
            }
            Submit("Settings");
            yield return Wait(0.7f);
            Check(Ui.Now == Panel.Settings && Time.timeScale == 1 && TitleShow.I, "settings from the title");
            yield return Shot("title_settings");
            Submit("Done");
            yield return Wait(0.5f);
            Check(Ui.Now == Panel.Title && TitleShow.I, "back on the title");
            Controls.Bot.pause = true;
            yield return Wait(0.1f);
            Controls.Bot.pause = false;
            yield return Wait(0.1f);
            Check(Ui.Now == Panel.Title, "Esc does not close the title");
            Submit("Start");
            Check(Ui.Now == Panel.None && TitleShow.I.Flying, "flying");
            for (int i = 0; i < 5; i++)
            {
                yield return Wait(i == 0 ? 0.35f : 0.5f);
                yield return Shot("title_fly_" + i);
            }
            for (float w = 0; w < 4 && !Game.Playing; w += Time.unscaledDeltaTime)
                yield return null;
            Check(Game.Playing && !Player.I.Frozen && !Game.HideHands && DayLight.Hold < 0 && !TitleShow.I, "landed in the game");
            Check((Player.I.Cam.transform.position - Player.I.Eye).magnitude < 0.2f, "behind the player's eyes");
            yield return Wait(0.3f);
            yield return Shot("title_landed");
            yield return Wait(2.5f);
            // again, with something to lose
            Game.Load(Game.Begin.Title);
            yield return Loaded();
            var s = Game.I.Save;
            s.started = true;
            s.day = 4;
            s.money = 213;
            s.stats.straps = 187;
            s.playerAt = new Vector3(14, 0, 9);
            s.clock = 200;
            Player.I.Place(s.playerAt, -120);
            Ui.Open(Panel.Title);
            yield return Wait(1.6f);
            yield return Shot("title_saved");
            Inside("title with a save");
            Submit("New game");
            yield return Wait(0.6f);
            Check(Ask.Up, "asks before overwriting");
            yield return Shot("title_ask");
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return null;
            Check(!Ask.Up && Ui.Now == Panel.Title, "Esc means no");
            Submit("New game");
            yield return Wait(0.2f);
            Submit("Keep mine");
            yield return Wait(0.1f);
            Check(!Ask.Up && Game.I.Save.day == 4, "kept");
            Submit("Continue");
            Submit2("Continue");
            yield return Wait(1.4f);
            yield return Shot("title_fly_saved");
            for (float w = 0; w < 12 && !Game.Playing; w += Time.unscaledDeltaTime)
                yield return null;
            Check(Game.Playing && Game.I.Save.day == 4 && (Player.I.Feet - s.playerAt).magnitude < 1.5f, "day 4 goes on where it stopped");
            yield return Wait(0.4f);
            yield return Shot("title_saved_landed");
            Game.Load(Game.Begin.Title);
            yield return Loaded();
            Game.I.Save.started = true;
            Game.I.Save.day = 4;
            Ui.Open(Panel.Title);
            yield return Wait(0.8f);
            var old = Game.I;
            Submit("New game");
            yield return Wait(0.3f);
            Submit("Start over");
            yield return Wait(0.3f);
            Check(!Ask.Up, "question gone");
            for (float w = 0; w < 3 && Game.I == old; w += Time.unscaledDeltaTime)
                yield return null;
            yield return Loaded();
            yield return Wait(0.2f);
            Check(Game.I != old && Game.I.Save.day == 1 && Ui.Now == Panel.None, "a new ball, day 1");
            yield return Wait(1.2f);
            Check(Game.Playing, "and off we go");
            yield return Shot("title_anew");
        }

        /// <summary>The flight into the game, measured: no jumps, never through the ball or the ground.</summary>
        IEnumerator FlyCheck()
        {
            yield return Fresh(false);
            var s = Game.I.Save;
            foreach (
                var (shot, feet, yaw) in new[]
                {
                    (0, Town.Gate, 0f),
                    (1, new Vector3(14, 0, 9), -120f),
                    (2, new Vector3(1, 0, 20), 180f),
                    (3, Town.DinerDoor, Town.DinerYaw),
                    (4, new Vector3(17, 0, -6), 20f),
                    (4, Town.Gate, 0f),
                    (0, new Vector3(-9, 0, 9), 130f),
                }
            )
            {
                s.started = true;
                Player.I.Place(feet, yaw);
                Ui.Open(Panel.Title);
                yield return Wait(0.3f);
                while (TitleShow.I.Shot != shot)
                {
                    TitleShow.I.Skip();
                    yield return Wait(0.8f);
                }
                yield return Wait(0.7f);
                Submit("Continue");
                yield return null;
                var cam = Player.I.Cam.transform;
                var p = cam.position;
                var q = cam.rotation;
                float far = 0,
                    turn = 0,
                    near = 99,
                    low = 99,
                    v = 0,
                    jerk = 0,
                    dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.05f);
                int blocked = 0;
                for (float w = 0; w < 6 && !Game.Playing; w += Time.unscaledDeltaTime)
                {
                    yield return null;
                    float step = (cam.position - p).magnitude / dt,
                        was = dt;
                    dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.05f);
                    far = Mathf.Max(far, step);
                    turn = Mathf.Max(turn, Quaternion.Angle(q, cam.rotation) / was);
                    near = Mathf.Min(near, (cam.position - Ball.Centre).magnitude);
                    low = Mathf.Min(low, cam.position.y);
                    if (Physics.CheckSphere(cam.position, 0.2f, 1 << Layers.Solid))
                        blocked++;
                    jerk = Mathf.Max(jerk, Mathf.Abs(step - v));
                    v = step;
                    p = cam.position;
                    q = cam.rotation;
                }
                Log(
                    $"flight from shot {shot} to {feet}: fastest {far:0} m/s, {turn:0} deg/s, nearest {near:0.0}, lowest {low:0.0}, change {jerk:0}, inside walls {blocked}"
                );
                Check(
                    Game.Playing && far < 60 && turn < 170 && near > Mathf.Min(10, (Player.I.Eye - Ball.Centre).magnitude - 0.3f) && low > 0.6f && blocked == 0,
                    "a calm flight from shot " + shot + " to " + feet
                );
                yield return Wait(0.3f);
                Game.HideHands = true;
                Player.I.Frozen = true;
                Game.I.Scene = true;
            }
        }

        static void Submit2(string text)
        {
            var b = Find(text);
            if (b == null)
                return;
            using var e = NavigationSubmitEvent.GetPooled();
            e.target = b;
            b.SendEvent(e);
        }

        IEnumerator TitleSizes()
        {
            yield return Fresh(false);
            var s = Game.I.Save;
            s.started = true;
            s.day = 12;
            s.money = 48213;
            Ui.Open(Panel.Title);
            foreach (var (w, h) in new[] { (1280, 720), (2560, 1080), (2340, 1080), (2048, 1536), (1080, 1920) })
            {
                yield return Resize(w, h);
                yield return Wait(1.3f);
                Inside(w + "x" + h + " title");
                yield return Shot("title_" + w + "x" + h);
                SettingsPage.Back = Panel.Title;
                Ui.Open(Panel.Settings);
                yield return Wait(0.5f);
                Inside(w + "x" + h + " settings");
                yield return Shot("settings_" + w + "x" + h);
                Ui.Open(Panel.Title);
                yield return null;
            }
            Game.Prefs.bigText = true;
            yield return Resize(1280, 720);
            Ui.Open(Panel.Settings);
            yield return Wait(0.5f);
            Inside("settings, big text");
            yield return Shot("settings_big");
            Game.Prefs.bigText = false;
            yield return Resize(1600, 900);
        }

        /// <summary>Pausing in the middle of things, settings from there, and the way out.</summary>
        IEnumerator PauseTour()
        {
            yield return Fresh();
            Player.I.Place(new Vector3(-6, 0, -11), 25);
            Hour(16.6f);
            var s = Game.I.Save;
            s.day = 3;
            s.earnedToday = 43.2f;
            s.stats.bestRun = 17;
            foreach (var k in Ball.I.straps.All)
                if (k.id % 3 == 0)
                {
                    k.on = false;
                    Ball.I.straps.Touch(k);
                }
            for (int i = 0; i < 12; i++)
                Ball.I.Dig(Ball.Centre + Quaternion.Euler(i * 9 - 30, 200 + i * 11, 0) * Vector3.forward * 8.4f, 2.2f, 9, 4, Player.I.Eye, 1, 1);
            yield return Wait(1.5f);
            Controls.Bot.cut = true;
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return null;
            Check(Ui.Now == Panel.Pause && Time.timeScale == 0, "paused");
            Controls.Bot.cut = false;
            yield return Wait(0.9f);
            yield return Shot("pause");
            Inside("pause");
            var hands = Player.I.Cam.transform.Find("Hands");
            Check(hands && hands.gameObject.activeSelf, "the hands are back after the photograph");
            Submit("Settings");
            yield return Wait(0.5f);
            Check(Ui.Now == Panel.Settings && Time.timeScale == 0 && SettingsPage.Back == Panel.Pause, "settings from the pause, time stands still");
            Ui.I.Stage.Query<Slider>()
                .ForEach(x =>
                {
                    if (Mathf.Approximately(x.highValue, 100))
                        x.value = 92;
                });
            yield return null;
            Check(Mathf.Approximately(Game.Prefs.fov, 92), "the slider sets the field of view");
            yield return Wait(0.2f);
            yield return Shot("pause_settings");
            Game.Prefs.fov = 67;
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return Wait(0.3f);
            Check(Ui.Now == Panel.Pause && Time.timeScale == 0, "Esc goes back to the pause");
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return Wait(0.2f);
            Check(Game.Playing, "Esc goes on");
            for (int i = 0; i < 12; i++)
            {
                Ui.Open(i % 2 == 0 ? Panel.Pause : Panel.Settings);
                yield return null;
                Ui.Close();
            }
            Check(Time.timeScale == 1 && Game.Playing, "opening and closing fast");
            foreach (var (w, h) in new[] { (1280, 720), (2340, 1080), (2048, 1536) })
            {
                yield return Resize(w, h);
                Ui.Open(Panel.Pause);
                yield return Wait(0.8f);
                Inside(w + "x" + h + " pause");
                yield return Shot("pause_" + w + "x" + h);
                Ui.Close();
            }
            yield return Resize(1600, 900);
            Ui.Open(Panel.Pause);
            yield return Wait(0.3f);
            var old = Game.I;
            Submit("Save and quit");
            Submit2("Save and quit");
            for (float w = 0; w < 4 && Game.I == old; w += Time.unscaledDeltaTime)
                yield return null;
            yield return Loaded();
            yield return Wait(1.6f);
            Check(Ui.Now == Panel.Title && Time.timeScale == 1 && TitleShow.I, "back at the title");
            yield return Shot("pause_quit");
        }

        // ---- fingers --------------------------------------------------------------------------------------------------------------------------------------------
        UnityEngine.InputSystem.Touchscreen glass;
        readonly System.Collections.Generic.Dictionary<int, Vector2> tips = new();

        void Finger(int id, UnityEngine.InputSystem.TouchPhase phase, Vector2 stage)
        {
            var p = new Vector2(stage.x / HudFrame.W * Screen.width, (1 - stage.y / HudFrame.H) * Screen.height);
            var d = tips.TryGetValue(id, out var was) ? p - was : default;
            tips[id] = p;
            if (phase is UnityEngine.InputSystem.TouchPhase.Ended or UnityEngine.InputSystem.TouchPhase.Canceled)
                tips.Remove(id);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(
                glass,
                new UnityEngine.InputSystem.LowLevel.TouchState
                {
                    touchId = id,
                    phase = phase,
                    position = p,
                    delta = d,
                    pressure = 1,
                }
            );
        }

        static Vector2 Knob(string name)
        {
            foreach (var (n, at, _) in TouchPad.I.Buttons)
                if (n == name)
                    return at;
            Fail("no touch button " + name);
            return new Vector2(HudFrame.W - 100, HudFrame.H - 100);
        }

        static void Clear(string where)
        {
            int bad = 0,
                n = 0;
            foreach (var (name, at, r) in TouchPad.I.Buttons)
            {
                n++;
                if (at.x - r < 0 || at.y - r < 0 || at.x + r > HudFrame.W || at.y + r > HudFrame.H)
                {
                    bad++;
                    Fail(where + ": touch button off the screen: " + name);
                }
                foreach (var (name2, at2, r2) in TouchPad.I.Buttons)
                    if (string.CompareOrdinal(name, name2) < 0 && (at - at2).magnitude < r + r2 + 2)
                    {
                        bad++;
                        Fail(where + ": touch buttons " + name + " and " + name2 + " touch");
                    }
                foreach (var p in Hud.I.Parts)
                    if (p.Covers is { } c && c.width > 1)
                    {
                        var near = new Vector2(Mathf.Clamp(at.x, c.xMin, c.xMax), Mathf.Clamp(at.y, c.yMin, c.yMax));
                        if ((near - at).magnitude < r - 3)
                        {
                            bad++;
                            Fail(where + ": " + p.GetType().Name + " under touch button " + name + " " + c);
                        }
                    }
            }
            Check(bad == 0, where + ": " + n + " touch buttons free");
        }

        IEnumerator TouchTour()
        {
            yield return Fresh();
            var set = UnityEngine.InputSystem.InputSystem.settings;
            var back = set.backgroundBehavior;
            var inEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            glass = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            const UnityEngine.InputSystem.TouchPhase on = UnityEngine.InputSystem.TouchPhase.Began,
                move = UnityEngine.InputSystem.TouchPhase.Moved,
                off = UnityEngine.InputSystem.TouchPhase.Ended;
            yield return Resize(2340, 1080);
            Player.I.Place(new Vector3(0, 0, -16), 0);
            Controls.BotOn = false;
            Game.Prefs.touchTip = false;
            yield return Wait(0.3f);
            var mid = new Vector2(300, HudFrame.H - 250);
            Finger(1, on, mid);
            yield return Wait(0.2f);
            Check(Controls.Device == Device.Touch && TouchPad.I.Shown, "a finger brings the touch controls");
            yield return Wait(0.5f);
            yield return Shot("touch_tips");
            Finger(1, off, mid);
            yield return Wait(0.2f);
            Clear("phone");
            yield return Settled();
            Apart("phone");
            var from = Player.I.Feet;
            Finger(2, on, mid);
            yield return null;
            Finger(2, move, mid + new Vector2(0, -90));
            yield return Wait(0.6f);
            Check((Player.I.Feet - from).magnitude > 1.2f, "the stick walks: " + (Player.I.Feet - from).magnitude);
            float yaw = Player.I.Yaw;
            var r = new Vector2(HudFrame.W * 0.62f, HudFrame.H * 0.4f);
            Finger(3, on, r);
            yield return null;
            for (int i = 1; i <= 10; i++)
            {
                Finger(3, move, r + new Vector2(20 * i, 0));
                yield return null;
            }
            yield return null;
            Check(Mathf.DeltaAngle(yaw, Player.I.Yaw) is > 15 and < 60, "the other thumb looks around while walking: " + Mathf.DeltaAngle(yaw, Player.I.Yaw));
            Check(Controls.Move.y > 0.8f, "still walking");
            yield return Shot("touch_two");
            Finger(2, off, mid);
            Finger(3, off, r);
            yield return Wait(0.2f);
            Check(Controls.Move == Vector2.zero, "let go, stand still");
            Player.I.Place(new Vector3(0, 0, -8.6f), 0);
            Player.I.Pitch = -24;
            yield return Wait(0.4f);
            var snip = Knob("Snip");
            int swings = Game.I.Save.stats.swings;
            yaw = Player.I.Yaw;
            Finger(4, on, snip);
            yield return null;
            for (int i = 1; i <= 6; i++)
            {
                Finger(4, move, snip + new Vector2(-9 * i, 0));
                yield return null;
            }
            yield return Wait(0.5f);
            Check(Game.I.Save.stats.swings > swings, "Snip snips");
            Check(Mathf.DeltaAngle(yaw, Player.I.Yaw) < -3, "and turns the camera on the way: " + Mathf.DeltaAngle(yaw, Player.I.Yaw));
            yield return Shot("touch_snip");
            Ui.Open(Panel.Pause);
            yield return new WaitForSecondsRealtime(0.4f); // the pad looks by the real clock whether it is still there
            yield return null;
            Check(!Controls.Touch.cut, "a panel takes the fingers off the buttons");
            yield return Shot("touch_pause");
            Inside("touch pause");
            Finger(4, off, snip);
            Ui.Close();
            yield return Wait(0.2f);
            Check(!Controls.Cut, "nothing is stuck afterwards");
            Finger(5, on, Knob("pause"));
            yield return Wait(0.1f);
            Finger(5, off, Knob("pause"));
            yield return Wait(0.2f);
            Check(Ui.Now == Panel.Pause, "the pause button pauses");
            Ui.Close();
            yield return Wait(0.3f);
            Busy();
            Ui.I.Stage.schedule.Execute(() => { });
            yield return Wait(2.4f);
            Clear("phone, busy");
            yield return Settled();
            Apart("phone, busy");
            yield return Shot("touch_busy");
            if (Hud.I.Part<HudBelt>().Tap is { } belt)
            {
                var was = Hands.I.Special;
                Finger(6, on, new Vector2(belt.xMax - 30, belt.center.y));
                yield return Wait(0.1f);
                Finger(6, off, new Vector2(belt.xMax - 30, belt.center.y));
                yield return Wait(0.15f);
                Check(Hands.I.Special != was, "a tap on the belt takes the thing: " + Hands.I.Special);
            }
            else
                Fail("no belt to tap");
            HudFrame.Notch = new Vector4(0.045f, 0, 0.045f, 0.03f);
            yield return Wait(0.5f);
            Clear("phone with a notch");
            yield return Settled();
            Apart("phone with a notch");
            yield return Shot("touch_notch");
            HudFrame.Notch = default;
            yield return Resize(2048, 1536);
            yield return Wait(0.8f);
            Bus.Say(Speaker.Hank, "Everything's for sale but the truck. Make an offer on the truck, go on, I dare you.");
            yield return Wait(1.6f);
            Clear("tablet");
            yield return Settled();
            Apart("tablet");
            yield return Shot("touch_tablet");
            UnityEngine.InputSystem.InputSystem.RemoveDevice(glass);
            set.backgroundBehavior = back;
            set.editorInputBehaviorInPlayMode = inEditor;
            Controls.BotOn = true;
            yield return Resize(1600, 900);
        }

        /// <summary>A gamepad and nothing else: the painted buttons change, and every panel works with stick and A.</summary>
        IEnumerator PadTour()
        {
            yield return Fresh();
#if ENABLE_INPUT_SYSTEM
            Log("the new Input System is switched on");
#else
            Fail("Active Input Handling is set to the old Input Manager: real keys, mice, pads and fingers never arrive");
#endif
            var set = UnityEngine.InputSystem.InputSystem.settings;
            var back = set.backgroundBehavior;
            var inEditor = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            yield return null;
            void State(params UnityEngine.InputSystem.LowLevel.GamepadButton[] b)
            {
                var g = new UnityEngine.InputSystem.LowLevel.GamepadState();
                foreach (var x in b)
                    g = g.WithButton(x);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, g);
            }
            IEnumerator Tap(UnityEngine.InputSystem.LowLevel.GamepadButton b)
            {
                State(b);
                yield return Wait(0.12f);
                State();
                yield return Wait(0.25f);
            }
            Player.I.Place(new Vector3(0, 0, -8.6f), 0);
            Player.I.Pitch = -24;
            Controls.BotOn = false;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new Vector2(0, 0.5f) });
            yield return Wait(0.2f);
            State();
            yield return Wait(0.3f);
            Check(Controls.Device == Device.Pad, "a pad is in use");
            Game.I.Save.items.Add("boots_1");
            Game.I.Econ.AddStock("pins", 3);
            yield return Wait(0.6f);
            yield return Shot("pad_hud");
            string Focused() => (Ui.I.Stage.focusController?.focusedElement as Button)?.text ?? "nothing";
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            Check(Ui.Now == Panel.Pause, "Menu pauses");
            Check(Focused() == "Back to work", "the first button is ready: " + Focused());
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            Check(Focused() == "Settings", "down, down: " + Focused());
            yield return Shot("pad_pause");
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            Check(Ui.Now == Panel.Settings, "A opens it");
            yield return Shot("pad_settings");
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            Check(Ui.Now == Panel.Pause, "and back");
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            Check(Ui.Now == Panel.None, "back to work: " + Ui.Now);
            State();
            yield return null;
            UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
            set.backgroundBehavior = back;
            set.editorInputBehaviorInPlayMode = inEditor;
            Controls.BotOn = true;
        }

        /// <summary>The curtain while the world is being built.</summary>
        IEnumerator LoaderTour()
        {
            yield return Fresh();
            var old = Game.I;
            Game.Load(Game.Begin.New);
            while (Game.I == old || !Game.I || !Ui.I || !Camera.main)
                yield return null;
            Hook();
            int n = 0;
            for (int i = 0; i < 900 && HudLoader.Busy; i++)
            {
                yield return null;
                if (i % 3 == 1 && n < 6)
                    yield return Shot("loader_" + n++);
            }
            Check(n >= 2 && !HudLoader.Busy && Game.I.Ready, "wound up in " + n + " pictures");
            for (
                float w = 0;
                w < 5 && Ui.I.Stage.Q("curtain").resolvedStyle.opacity > 0.01f && Ui.I.Stage.Q("curtain").resolvedStyle.display != DisplayStyle.None;
                w += Time.unscaledDeltaTime
            )
                yield return null;
            yield return Shot("loader_open");
            Check(
                Ui.I.Stage.Q("curtain").resolvedStyle.display == DisplayStyle.None || Ui.I.Stage.Q("curtain").resolvedStyle.opacity < 0.05f,
                "the curtain is open"
            );
            Check(Game.Playing, "playing");
        }

        /// <summary>All little pictures and faces.</summary>
        IEnumerator UiIcons()
        {
            yield return Fresh();
            var page = Ui.Box("fill", "row", "wrap");
            page.style.backgroundColor = Tone.Sand;
            page.style.alignContent = Align.FlexStart;
            Ui.I.Stage.Add(page);
            foreach (var n in Icon.Names)
            {
                var b = Ui.Box("col", "center");
                b.style.width = 112;
                b.style.height = 118;
                b.Add(new Icon(n, 78));
                b.Add(Ui.Text(n, "t-tiny"));
                page.Add(b);
            }
            yield return Wait(0.2f);
            yield return Shot("ui_icons");
            page.Clear();
            foreach (var w in new[] { Speaker.Dot, Speaker.Hank, Speaker.Worsted, Speaker.Waitress, Speaker.None })
            foreach (var m in new[] { 0f, 0.5f, 1f })
            {
                var f = new Portrait(w, m == 0 ? 280 : 200) { Mouth = m };
                page.Add(f);
            }
            yield return Wait(0.2f);
            yield return Shot("ui_faces");
            page.RemoveFromHierarchy();
        }

        /// <summary>Every class of Style.uss on one page.</summary>
        IEnumerator UiKit()
        {
            yield return Fresh();
            Hour(10);
            var page = Ui.Box("page", "shown");
            Ui.I.Stage.Add(page);
            page.style.position = Position.Absolute;
            page.style.left = page.style.right = page.style.top = page.style.bottom = 0;
            var s = Ui.Box("sign", "tilt-l1");
            page.Add(s);
            var head = Ui.Box("sign-head");
            head.Add(Ui.Text("Hank's Tailgate", "t-title", "c-cream", "t-drop"));
            head.Add(Ui.Text("yes, like the yarn", "t-script", "c-mustard"));
            s.Add(head);
            var r = Ui.Box("row", "gap");
            s.Add(r);
            foreach (var c in new[] { "", "btn-tomato", "btn-teal", "btn-plum", "btn-cream", "btn-pink", "btn-ghost" })
            {
                var b = Ui.Press(c == "" ? "Buy" : c[4..], () => { });
                if (c != "")
                    b.AddToClassList(c);
                r.Add(b);
            }
            r = Ui.Box("row", "gap");
            s.Add(r);
            r.Add(Ui.Press("Continue", () => { }, "btn-big", "btn-tomato"));
            r.Add(Ui.Press("Small", () => { }, "btn-small"));
            r.Add(Ui.Press("Tiny", () => { }, "btn-tiny", "btn-teal"));
            r.Add(Ui.Press("X", () => { }, "btn-round", "btn-tomato"));
            var off = Ui.Press("Too dear", () => { });
            off.SetEnabled(false);
            r.Add(off);
            var foc = Ui.Press("Focused", () => { });
            r.Add(foc);
            foc.Focus();
            r = Ui.Box("row", "gap", "pad-s");
            s.Add(r);
            foreach (var c in new[] { "tag", "tag tag-tomato", "tag tag-teal", "tag tag-cream", "tag tag-off" })
            {
                var t = Ui.Box(c.Split(' '));
                t.Add(Ui.Text("$24.00", "t-price"));
                r.Add(t);
            }
            foreach (var c in new[] { "pill", "pill pill-tomato", "pill pill-teal", "pill pill-plum", "pill pill-mustard" })
                r.Add(Ui.Text("Holds 35", c.Split(' ')));
            r.Add(Ui.Text("SOLD", "stamp"));
            r = Ui.Box("row", "gap");
            s.Add(r);
            foreach (var c in new[] { "card", "card card-on", "card card-off", "card card-press", "paper tilt-r2", "well" })
            {
                var k = Ui.Box(c.Split(' '));
                k.Add(Ui.Text(c, "t-sub"));
                k.Add(Ui.Text("Body text, 23 pixels", "t-body"));
                k.Add(Ui.Text("Small text, 19", "t-small", "c-soft"));
                k.Add(Ui.Text("Strong", "t-small", "t-strong", "c-tomato"));
                r.Add(k);
            }
            r = Ui.Box("row", "gap", "pad-s");
            s.Add(r);
            var sl = new Slider(0, 1) { value = 0.6f };
            sl.style.width = 320;
            r.Add(sl);
            r.Add(new Toggle { value = true });
            r.Add(new Toggle());
            var bar = Ui.Box("bar");
            bar.style.width = 260;
            var f = Ui.Box("bar-fill");
            f.style.width = Length.Percent(60);
            bar.Add(f);
            r.Add(bar);
            var sc = new ScrollView();
            sc.style.height = 90;
            sc.style.width = 260;
            for (int i = 0; i < 9; i++)
                sc.Add(Ui.Text("Line " + i, "t-body"));
            r.Add(sc);
            s.Add(Ui.Box("line"));
            s.Add(Ui.Box("shelf"));
            yield return Wait(0.6f);
            yield return Shot("ui_kit");
        }
    }
}
#endif
