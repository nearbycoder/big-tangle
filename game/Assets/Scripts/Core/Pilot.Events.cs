#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Test flights for the things that happen in town: bus, dust devil, tumbleweed, inspector, high striker, arcade.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterEvents()
        {
            All["ev_bus"] = p => p.EvBus();
            All["ev_devil"] = p => p.EvDevil();
            All["ev_weed"] = p => p.EvWeed();
            All["ev_inspector"] = p => p.EvInspector();
            All["ev_striker"] = p => p.EvStriker();
            All["ev_arcade"] = p => p.EvArcade();
            All["ev_finger"] = p => p.EvFinger();
            All["ev_rules"] = p => p.EvRules();
        }

        static void Unlock(string id)
        {
            var s = Game.I.Save;
            if (!s.unlocked.Contains(id))
            {
                s.unlocked.Add(id);
                Bus.Unlock(id);
            }
        }

        /// <summary>A normal second day, the tutorial long behind.</summary>
        IEnumerator DayTwo(float hour = 11)
        {
            yield return Fresh();
            var s = Game.I.Save;
            s.day = 2;
            Hour(hour);
            Unlock("barn");
            Unlock("hank");
            Unlock("striker");
            Player.I.Place(new Vector3(0, 0, -22), 180);
            yield return Wait(0.3f);
        }

        static IEnumerator Until(System.Func<bool> done, float most)
        {
            for (float t = 0; t < most && !done(); t += Time.deltaTime)
                yield return null;
        }

        IEnumerator EvBus()
        {
            yield return DayTwo();
            var e = Events.I;
            Check(e.Begin("bus"), "the bus comes when asked");
            var before = Game.I.Econ.Price(Mat.Twine);
            Check(e.Now == "bus" && e.Title != "", "the strip says bus");
            yield return Wait(4.2f);
            Film(new Vector3(-9, 2.6f, -36.5f), new Vector3(14, 1.5f, -47));
            yield return Shot("ev_bus_1", false);
            yield return Until(() => Game.I.Econ.priceBoost > 1, 20);
            Check(Mathf.Approximately(Game.I.Econ.Price(Mat.Twine), before * 1.5f), "everything pays half as much again");
            Film(new Vector3(-6.5f, 1.9f, -38.6f), new Vector3(0.5f, 1.1f, -42));
            yield return Wait(1.2f);
            yield return Shot("ev_bus_2", false);
            yield return Wait(1.6f);
            yield return Shot("ev_bus_3", false);
            Film(new Vector3(-9, 2.4f, -24), new Vector3(3, 1.3f, -38));
            yield return Wait(4);
            yield return Shot("ev_bus_4", false);
            Give();
            Player.I.Place(new Vector3(-3, 0, -24), 0);
            yield return Wait(10);
            yield return Shot("ev_bus_5");
            Film(new Vector3(4, 1.7f, -9.5f), new Vector3(0, 1.2f, -16), 55);
            yield return Wait(3);
            yield return Shot("ev_bus_6", false);
            Bus.Run(10, 1.5f);
            yield return Wait(0.55f);
            yield return Shot("ev_bus_7", false);
            Film(new Vector3(-12, 2.2f, -20), new Vector3(0, 1.2f, -14.5f), 50);
            yield return Wait(2);
            yield return Shot("ev_bus_8", false);
            Give();
            Player.I.Place(new Vector3(0.4f, 0, -17.6f), 0);
            yield return Wait(0.3f);
            Controls.Bot.use = true;
            yield return Wait(0.1f);
            Controls.Bot.use = false;
            yield return Wait(0.2f);
            yield return Shot("ev_bus_pose");
            yield return Until(() => Game.I.Econ.priceBoost <= 1, 80);
            Check(Mathf.Approximately(Game.I.Econ.Price(Mat.Twine), before), "prices are back");
            Check(e.Now == "", "the strip is gone");
            Film(new Vector3(-8, 2.2f, -33), new Vector3(0, 1, -40));
            yield return Wait(7);
            yield return Shot("ev_bus_9", false);
            yield return Until(() => !e.Busy, 70);
            Check(!e.Busy, "the bus left");
            Give();
            e.Begin("bus");
            yield return Until(() => Game.I.Econ.priceBoost > 1, 20);
            Player.I.Place(new Vector3(0, 0, -30), 180);
            yield return Wait(3);
            Ui.Open(Panel.Pause);
            var left = e.Left;
            yield return Wait(1.5f);
            Check(Mathf.Approximately(left, e.Left), "the bus waits while the game is paused");
            Ui.Close();
            e.Stop();
            Check(Mathf.Approximately(Game.I.Econ.priceBoost, 1) && !e.Busy, "stopping puts the price back");
            yield return Wait(0.3f);
            e.Begin("bus");
            Player.I.Place(new Vector3(20, 0, -47.6f), 90);
            yield return Wait(9);
            yield return Shot("ev_bus_stop");
            Check(((TourBus)HappeningNow).At.x > 22, "the bus does not run people over");
            Player.I.Place(new Vector3(0, 0, -20), 0);
            yield return Until(() => Game.I.Econ.priceBoost > 1, 20);
            Check(Game.I.Econ.priceBoost > 1, "and parks when the road is free");
            e.Stop();
        }

        static Happening HappeningNow => Events.I.Current;

        IEnumerator EvDevil()
        {
            yield return DayTwo();
            for (int i = 0; i < 90; i++)
            {
                var a = Random.value * 6.283f;
                Loose.I.Spawn((Mat)Random.Range(0, 5), new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * Random.Range(9.5f, 15f), Vector3.zero, 1);
            }
            Player.I.Place(new Vector3(16, 0, -14), 300);
            yield return Wait(2);
            int count = Loose.I.All.Count;
            Events.I.Begin("devil");
            var d = (DustDevil)HappeningNow;
            yield return Wait(1.2f);
            void Cam(float away, float high, float fov)
            {
                var side = (Player.I.Feet - d.At).normalized;
                Film(d.At + new Vector3(Mathf.Cos(0.7f), 0, Mathf.Sin(-0.9f)) * away + Vector3.up * high, d.At + Vector3.up * 4, fov);
            }
            Cam(14, 2, 55);
            yield return Shot("ev_devil_1", false);
            yield return Wait(4);
            Cam(13, 2, 55);
            yield return Shot("ev_devil_2", false);
            yield return Wait(5);
            Film(d.At + Quaternion.Euler(0, 50, 0) * d.At.normalized * 8 + Vector3.up * 1.7f, d.At + Vector3.up * 3.6f, 70);
            yield return Shot("ev_devil_3", false);
            Give();
            Player.I.Place(d.At * ((d.At.magnitude + 7) / d.At.magnitude), 0);
            Player.I.Forward = -d.At.normalized;
            Player.I.Pitch = -12;
            yield return Wait(0.4f);
            yield return Shot("ev_devil_4");
            float moved = 0;
            Player.I.Place(d.At + (Player.I.Feet - d.At).normalized * 1.4f, 0);
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                var at = Player.I.Feet;
                yield return null;
                moved += (Player.I.Feet - at).magnitude;
            }
            Check(moved is > 0.3f and < 4, "it leans on the player, gently: " + moved);
            yield return Until(() => d.Laid > 6 || d.Over, 25);
            var m = Vector3.back * 7 + Vector3.left * 5 + Vector3.up * 3.4f;
            Film(d.Pile + m, d.Pile + Vector3.up * 1.6f, 60);
            yield return Wait(0.6f);
            yield return Shot("ev_devil_5", false);
            yield return Until(() => !Events.I.Busy, 20);
            yield return Wait(1);
            yield return Shot("ev_devil_6", false);
            int near = 0,
                all = 0;
            foreach (var p in Loose.I.All)
            {
                all++;
                if (new Vector2(p.p.x - d.Pile.x, p.p.z - d.Pile.z).magnitude < 4)
                    near++;
            }
            Log("pile " + near + " of " + all + ", before " + count);
            Check(near >= 25, "a pile in front of the barn: " + near);
            Check(all >= count, "nothing is lost");
            Give();
            Loose.I.All.Clear();
            Events.I.Begin("devil");
            d = (DustDevil)HappeningNow;
            yield return Until(() => !Events.I.Busy, 45);
            Check(Loose.I.All.Count > 3, "an empty yard gets a present: " + Loose.I.All.Count);
            Events.I.Begin("devil");
            yield return Wait(8);
            Events.I.Stop();
            yield return Wait(2);
            foreach (var p in Loose.I.All)
                if (p.p.y > 6 && new Vector2(p.p.x, p.p.z).magnitude > 12)
                    Fail("yarn hangs in the air");
            Check(!Events.I.Busy, "stopped in the middle");
        }

        IEnumerator EvWeed()
        {
            yield return DayTwo();
            int won = 0;
            float slowest = 0;
            var money = Game.I.Save.money;
            Events.I.Begin("weed");
            var w = (GoldenWeed)HappeningNow;
            yield return Wait(1.5f);
            Player.I.Pitch = 0;
            var f = w.At - Player.I.Feet;
            f.y = 0;
            Player.I.Forward = f.normalized;
            yield return Shot("ev_weed_1");
            yield return Wait(1.2f);
            Film(w.At + new Vector3(3.2f, 0.9f, 2.4f), w.At + Vector3.up * 0.2f, 50);
            yield return Shot("ev_weed_2", false);
            Give();
            for (int round = 0; round < 6; round++) // somebody who just runs after it
            {
                if (round > 0)
                {
                    Player.I.Place(new Vector3(0, 0, -22), 180);
                    Events.I.Begin("weed");
                    w = (GoldenWeed)HappeningNow;
                    yield return Wait(0.6f);
                }
                float t = 0;
                for (; t < 27 && !w.Over && w.Live; t += Time.deltaTime)
                {
                    var to = w.At - Player.I.Feet;
                    to.y = 0;
                    var flat = new Vector3(Player.I.Feet.x, 0, Player.I.Feet.z);
                    if (flat.magnitude < 15.5f)
                        to += flat.normalized * 9;
                    Player.I.Forward = Vector3.Slerp(Player.I.Forward, to.normalized, 8 * Time.deltaTime).normalized;
                    Player.I.Pitch = 4;
                    Controls.Bot.move = new Vector2(0, 1);
                    Controls.Bot.sprint = true;
                    yield return null;
                }
                Controls.Bot = default;
                if (!w.Live && t < 25.4f)
                {
                    won++;
                    slowest = Mathf.Max(slowest, t);
                    if (round == 0)
                    {
                        yield return Wait(0.12f);
                        yield return Shot("ev_weed_3");
                        yield return Wait(0.4f);
                        yield return Shot("ev_weed_4");
                    }
                }
                yield return Until(() => !Events.I.Busy, 6);
            }
            Log("caught " + won + " of 6, slowest " + slowest.ToString("0.0"));
            Check(won >= 4, "a runner catches most of them");
            Check(Game.I.Save.money > money + 15, "it pays");
            Check(Game.I.Save.ribbons.Contains("weed"), "ribbon");
            Player.I.Place(new Vector3(0, 0, -22), 180);
            Events.I.Begin("weed");
            yield return Until(() => !Events.I.Busy, 45);
            Check(!Events.I.Busy, "left alone it blows away");
            Events.I.Begin("tumble");
            Check(Events.I.Now == "", "the plain one has no strip");
            yield return Wait(4);
            w = (GoldenWeed)HappeningNow;
            Film(w.At + new Vector3(4, 1.2f, 3), w.At, 50);
            yield return Shot("ev_weed_5", false);
            Give();
            w.Hit(1, w.At + Vector3.back);
            yield return Wait(0.5f);
            Check(!w.Over, "the plain one can be kicked");
            Events.I.Stop();
        }

        IEnumerator EvInspector()
        {
            yield return DayTwo();
            Game.I.Save.tension = 20;
            Events.I.Begin("inspector");
            var i = (Inspector)HappeningNow;
            yield return Wait(3);
            var f = i.Man.transform;
            Film(f.position + f.forward * 2.5f + Vector3.up * 1.3f + f.right * 0.8f, i.Man.Face - Vector3.up * 0.35f, 42);
            yield return Shot("ev_inspector_1", false);
            Film(f.position + f.forward * 0.4f + f.right * 2.6f + Vector3.up * 1.3f, f.position + Vector3.up * 0.95f, 42);
            yield return Shot("ev_inspector_2", false);
            Give();
            yield return Until(() => i.Left < 52, 30);
            f = i.Man.transform;
            Film(f.position + f.forward * 2.4f + Vector3.up * 1.2f - f.right * 0.6f, f.position + Vector3.up * 0.95f, 42);
            yield return Shot("ev_inspector_3", false);
            Give();
            Player.I.Place(f.position + (f.position.normalized * 3.5f), 0);
            Player.I.Forward = -f.position.normalized;
            yield return Wait(0.3f);
            yield return Shot("ev_inspector_4");
            Game.I.Save.tension = 20;
            var money = Game.I.Save.money;
            yield return Until(
                () =>
                {
                    Game.I.Save.tension = Mathf.Min(Game.I.Save.tension, 40);
                    return i.Judged;
                },
                70
            );
            Check(i.Passed, "calm the whole time: he signs");
            Player.I.Place(f.position + f.position.normalized * 2.2f + Vector3.Cross(Vector3.up, f.position.normalized) * 1.4f, 0);
            Player.I.Forward = Vector3.ProjectOnPlane(f.position - Player.I.Feet, Vector3.up).normalized;
            yield return Wait(1.2f);
            yield return Shot("ev_inspector_5");
            yield return Wait(0.5f);
            yield return Shot("ev_inspector_5b");
            yield return Wait(0.6f);
            yield return Shot("ev_inspector_5c");
            yield return Wait(1);
            Check(Game.I.Save.money >= money + 48, "and the county pays");
            yield return Until(() => !Events.I.Busy, 40);
            Check(!Events.I.Busy, "he goes home");
            money = Game.I.Save.money;
            Events.I.Begin("inspector");
            i = (Inspector)HappeningNow;
            yield return Until(() => i.Left < 48, 40);
            Check(Events.I.Title.Contains("under 50"), Events.I.Title);
            Game.I.Save.tension = 62;
            yield return Wait(0.3f);
            Log(Events.I.Title);
            yield return Until(() => i.Judged, 5);
            Check(!i.Passed, "too tight: he does not sign");
            f = i.Man.transform;
            Film(f.position + f.forward * 2.4f + Vector3.up * 1.2f, f.position + Vector3.up * 0.95f, 42);
            yield return Wait(1.8f);
            yield return Shot("ev_inspector_6", false);
            Give();
            yield return Until(() => !Events.I.Busy, 40);
            Check(Mathf.Approximately(Game.I.Save.money, money), "no money for that");
        }

        IEnumerator EvStriker()
        {
            yield return DayTwo(19);
            var place = Town.Find("striker");
            var s = place.go.GetComponent<Striker>();
            var tr = place.go.transform;
            Player.I.Place(tr.TransformPoint(0, 0, 2.2f), tr.eulerAngles.y + 180);
            yield return Wait(0.4f);
            yield return Shot("ev_striker_0");
            Check(Interactable.Prompt == "Test your pull", "prompt: " + Interactable.Prompt);
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Controls.Bot.use = false;
            yield return Wait(0.25f);
            Check(s.Busy && Player.I.Frozen, "steps up");
            yield return Wait(0.7f);
            yield return Shot("ev_striker_1");
            IEnumerator Press(float at, bool rising)
            {
                float was = 2;
                yield return Until(
                    () =>
                    {
                        var ok = s.Aiming && s.Level >= at && s.Level < at + 0.2f && s.Level > was == rising;
                        was = s.Level;
                        return ok;
                    },
                    8
                );
                Controls.Bot.use = true;
                yield return null;
                yield return null;
                Controls.Bot.use = false;
            }
            yield return Press(0.22f, true);
            yield return Wait(0.12f);
            yield return Shot("ev_striker_2");
            yield return Wait(0.5f);
            yield return Shot("ev_striker_3");
            yield return Until(() => s.Aiming, 6);
            Check(s.MissCount == 1, "a weak one is a miss");
            yield return Press(0.6f, true);
            yield return Wait(1.2f);
            yield return Shot("ev_striker_4");
            yield return Until(() => s.Aiming, 6);
            var money = Game.I.Save.money;
            float z = s.Zone;
            Check(z > 0.15f, "the target grew: " + z);
            yield return Press(1 - z + 0.01f, true);
            yield return Until(() => s.RingCount > 0, 3);
            yield return Wait(0.1f);
            yield return Shot("ev_striker_5");
            yield return Wait(0.5f);
            yield return Shot("ev_striker_6");
            Check(s.RingCount == 1 && Game.I.Save.money >= money + 18, "ding, and it pays");
            Check(Game.I.Save.ribbons.Contains("bell"), "ribbon");
            yield return Until(() => !s.Busy, 6);
            Check(!Player.I.Frozen, "free again");
            yield return Wait(0.3f);
            Check(Interactable.Prompt != null && Interactable.Prompt.Contains("glory"), "second time: " + Interactable.Prompt);
            money = Game.I.Save.money;
            s.Begin();
            yield return Until(() => s.Aiming, 3);
            yield return Press(1 - s.Zone + 0.01f, true);
            yield return Until(() => s.RingCount > 1, 4);
            Check(Mathf.Approximately(money, Game.I.Save.money), "only glory");
            Controls.Bot.move = Vector2.up;
            yield return Wait(1.4f);
            Controls.Bot.move = default;
            Check(!s.Busy, "walking leaves");
            int rings = 0,
                tries = 0;
            for (int person = 0; person < 12; person++) // twelve people with human thumbs
            {
                Hour(19);
                for (int n = 0; n < 8; n++)
                {
                    if (!s.Busy)
                    {
                        s.Begin();
                    }
                    yield return Until(() => s.Aiming, 4);
                    int had = s.RingCount;
                    tries++;
                    float late = Random.Range(-0.075f, 0.075f);
                    float mid = 0.88f * (1 + 2 * Random.Range(0, 2));
                    yield return Wait(mid + late - 0.17f);
                    Controls.Bot.use = true;
                    yield return null;
                    yield return null;
                    Controls.Bot.use = false;
                    yield return Wait(0.4f);
                    yield return Until(() => s.Aiming || !s.Busy, 7);
                    if (s.RingCount > had)
                    {
                        rings++;
                        break;
                    }
                }
            }
            Log(rings + " rings in " + tries + " tries");
            Check(rings >= 10 && tries <= 60, "normal people ring within about five");
            yield return Until(() => !s.Busy, 4);
            s.Begin();
            yield return Wait(0.9f);
            Ui.Open(Panel.Pause);
            yield return Wait(0.5f);
            Ui.Close();
            yield return Wait(0.2f);
            Check(s.Busy, "pause in the middle");
            Game.I.Sleep();
            yield return Wait(0.3f);
            Check(!s.Busy && !Player.I.Frozen, "night sends everybody home");
            yield return Until(() => Ui.Now != Panel.None, 12);
            Ui.Close();
            yield return Until(() => Ui.Now == Panel.Breakfast, 12);
            if (Ui.Now == Panel.Breakfast)
            {
                if (Game.I.Save.perkOffer.Count > 0)
                    Game.I.Eat(Game.I.Save.perkOffer[0]);
                Ui.Close();
            }
            yield return Until(() => Game.Playing, 8);
            Check(Game.Playing && !Player.I.Frozen, "and the next morning works");
        }

        IEnumerator EvArcade()
        {
            yield return DayTwo(20.4f);
            Check(Arcade.I, "the cabinet stands");
            var c = Arcade.I.transform;
            Film(c.TransformPoint(1.6f, 1.7f, 3.4f), c.TransformPoint(0, 1.1f, 0), 55);
            yield return Wait(1.5f);
            yield return Shot("ev_arcade_1", false);
            Film(c.TransformPoint(0.15f, 1.55f, 1.25f), c.TransformPoint(0, 1.25f, 0.1f), 45);
            yield return Wait(0.6f);
            yield return Shot("ev_arcade_2", false);
            Give();
            var stand = c.TransformPoint(0, 0, 1.5f);
            stand.y = 0.2f;
            Player.I.Place(stand, c.eulerAngles.y + 180);
            Player.I.Pitch = 12;
            yield return Wait(0.5f);
            yield return Shot("ev_arcade_3");
            Check(Interactable.Prompt != null && Interactable.Prompt.Contains("Moth Panic"), "prompt: " + Interactable.Prompt);
            Controls.Bot.use = true;
            yield return Wait(0.1f);
            Controls.Bot.use = false;
            yield return Wait(0.2f);
            Check(Ui.Now == Panel.Arcade, "opens");
            var run = ArcadePage.Last.Run;
            yield return Shot("ev_arcade_4");
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Shot("ev_arcade_5");
            Controls.Bot.jump = true;
            yield return Wait(0.1f);
            Controls.Bot.jump = false;
            Check(run.Now == MothPanic.Stage.Play, "starts");
            bool done = false;
            Bus.OnDid += Did;
            void Did(Deed d, string _, float __)
            {
                if (d == Deed.Break)
                    done = true;
            }
            int shot = 0;
            bool left = false;
            for (float t = 0; t < 400 && run.Now == MothPanic.Stage.Play; t += Time.unscaledDeltaTime)
            {
                run.Demo = true;
                run.Skill = 0.8f;
                if (t > 3 + shot * 9 && shot < 6)
                {
                    shot++;
                    yield return Shot("ev_arcade_play_" + shot);
                }
                if (!left && t > 20)
                {
                    left = true;
                    int score = run.Score;
                    Ui.Close();
                    yield return Wait(0.5f);
                    Check(Game.Playing, "walk away in the middle");
                    Ui.Open(Panel.Arcade);
                    yield return Wait(0.6f);
                    Check(run.Score == score && run.Now == MothPanic.Stage.Play, "the run waits");
                    for (float w = 0; w < 1; w += Time.unscaledDeltaTime)
                        yield return null;
                    yield return Shot("ev_arcade_wait");
                    Check(run.Score == score, "and counts down");
                }
                yield return null;
            }
            run.Demo = false;
            Log("score " + run.Score + " wave " + run.Wave + " after " + run.Clock.ToString("0") + " s");
            for (float t = 0; t < 2.4f; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Shot("ev_arcade_over");
            Check(!done, "nothing is said behind the glass");
            Ui.Close();
            yield return Wait(0.4f);
            Check(done == run.Score >= 400, "the chore hears about it");
            Check(Arcade.Best >= run.Score, "best " + Arcade.Best);
            yield return Shot("ev_arcade_after");
            Bus.OnDid -= Did;
            Ui.Open(Panel.Arcade);
            yield return Wait(0.6f);
            Controls.Bot.pause = true;
            yield return Wait(0.1f);
            Controls.Bot.pause = false;
            yield return Wait(0.2f);
            Check(Ui.Now == Panel.None, "Esc leaves");
        }

        /// <summary>The cabinet on a tall and on a flat screen, played with one finger.</summary>
        IEnumerator EvFinger()
        {
            yield return DayTwo(20.4f);
            Ui.Open(Panel.Arcade);
            var page = ArcadePage.Last;
            var root = page.Root;
            var run = page.Run;
            IEnumerator Real(float s)
            {
                for (float t = 0; t < s; t += Time.unscaledDeltaTime)
                    yield return null;
            }
            yield return Real(1.4f);
            void Touch<T>(float x, float y)
                where T : PointerEventBase<T>, new()
            {
                var kind =
                    typeof(T) == typeof(PointerDownEvent) ? EventType.MouseDown
                    : typeof(T) == typeof(PointerUpEvent) ? EventType.MouseUp
                    : EventType.MouseDrag;
                using var e = PointerEventBase<T>.GetPooled(
                    new Event
                    {
                        type = kind,
                        button = 0,
                        mousePosition = root.LocalToWorld(new Vector2(x, y)),
                        delta = Vector2.one,
                    }
                );
                e.target = root;
                root.SendEvent(e);
            }
            float high = root.resolvedStyle.height,
                wide = root.resolvedStyle.width;
            root.style.right = StyleKeyword.Auto;
            root.style.width = high * 0.47f;
            yield return Real(0.3f);
            yield return Shot("ev_finger_tall_1");
            Touch<PointerDownEvent>(high * 0.235f, high * 0.8f);
            yield return Real(0.2f);
            Check(run.Now == MothPanic.Stage.Play, "one tap starts");
            float most = 0,
                least = 999;
            for (float t = 0; t < 12 && run.Now == MothPanic.Stage.Play; t += Time.unscaledDeltaTime)
            {
                Touch<PointerMoveEvent>(high * (0.235f + 0.16f * Mathf.Sin(t * 1.6f)), high * 0.8f);
                most = Mathf.Max(most, run.Aim);
                least = Mathf.Min(least, run.Aim);
                yield return null;
            }
            Check(most > 130 && least < 62, "the vest follows the finger: " + least.ToString("0") + " to " + most.ToString("0"));
            Check(run.Fire && run.Score > 0, "and throws by itself: " + run.Score);
            yield return Shot("ev_finger_tall_2");
            Touch<PointerUpEvent>(high * 0.235f, high * 0.8f);
            yield return Real(0.1f);
            Check(!run.Fire, "finger up, no more throwing");
            root.style.width = wide;
            root.style.bottom = StyleKeyword.Auto;
            root.style.height = high * 0.62f;
            yield return Real(0.3f);
            yield return Shot("ev_finger_flat");
            root.style.width = root.style.height = StyleKeyword.Null;
            root.style.right = root.style.bottom = StyleKeyword.Null;
            Ui.Close();
            yield return Wait(0.3f);
            Check(Game.Playing, "back in the lounge");
        }

        IEnumerator EvRules()
        {
            yield return Fresh();
            var e = Events.I;
            var s = Game.I.Save;
            s.clock = 100;
            Check(e.Pick() == null, "day one, morning: nothing");
            s.clock = 310;
            Check(e.Pick() == "tumble", "day one, minute five: a plain tumbleweed");
            s.day = 3;
            s.clock = 20;
            Check(e.Pick() == null, "not in the first 40 seconds");
            s.clock = Game.I.Econ.DaySeconds - 45;
            Check(e.Pick() == null, "not in the last 50 seconds");
            s.clock = 120;
            var seen = new Dictionary<string, int>();
            string was = "";
            for (int i = 0; i < 200; i++)
            {
                var w = e.Pick();
                if (w == null)
                {
                    Fail("nothing to do at noon");
                    break;
                }
                if (w == was)
                    Fail("twice " + w);
                e.Begin(w);
                was = w;
                seen[w] = seen.TryGetValue(w, out var n) ? n + 1 : 1;
                e.Stop();
            }
            foreach (var (k, n) in seen)
                Log(k + " " + n);
            Check(seen.Count == 4, "all four happen");
            s.tension = 60;
            bool strict = true;
            for (int i = 0; i < 40; i++)
            {
                var w = e.Pick();
                if (w == "inspector")
                    strict = false;
                if (w != null)
                {
                    e.Begin(w);
                    e.Stop();
                }
            }
            Check(strict, "no inspector while it hums");
            s.tension = 5;
            Time.timeScale = 1;
            s.clock = 60;
            Check(!e.Busy, "quiet");
            Bus.DayStart();
            float waited = 0;
            while (!e.Busy && waited < 190)
            {
                waited += Mathf.Min(Time.deltaTime, 0.05f);
                yield return null;
            }
            Check(e.Busy && waited is > 95 and < 178, "the first one comes by itself after " + waited.ToString("0") + " s: " + e.Now);
            e.Stop();
            e.Begin("bus");
            yield return Until(() => Game.I.Econ.priceBoost > 1, 20);
            Game.I.Sleep();
            yield return Wait(0.2f);
            Check(Mathf.Approximately(Game.I.Econ.priceBoost, 1), "quitting time ends the bonus");
            yield return Until(() => Ui.Now != Panel.None, 12);
            yield return Wait(0.8f);
            Check(!e.Busy, "the yard is empty at night");
            e.Begin("devil");
            yield return Wait(1);
            Game.Load(Game.Begin.New);
            yield return null;
            yield return null;
            while (!Game.I || !Game.I.Ready)
                yield return null;
            Hook();
            yield return Wait(1);
            Check(Events.I && !Events.I.Busy && Mathf.Approximately(Game.I.Econ.priceBoost, 1), "loading starts clean");
        }
    }
}
#endif
