#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The finale, step by step: silk, bands, Pearl, the tower, both endings, and leaving in the middle of each.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterStory()
        {
            All["silk"] = p => p.SilkTour();
            All["bud"] = p => p.BudTour();
            All["yard"] = p => p.YardTour();
            All["tower"] = p => p.TowerTour();
            All["free"] = p => p.FreeTour();
            All["sold"] = p => p.SoldTour();
            All["back"] = p => p.BackTour();
            All["faces"] = p => p.FaceTour();
            All["after"] = p => p.AfterTour();
            All["whole"] = p => p.WholeTour();
        }

        /// <summary>Stands in the game with a prepared save, as if it had been loaded from disk.</summary>
        IEnumerator Resume(SaveData s)
        {
            var old = Game.I;
            Game.Load(Game.Begin.New);
            while (!Game.I || Game.I == old)
                yield return null;
            s = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s));
            Game.I.Chores.Dispose();
            Game.I.Save = s;
            Game.I.Econ = new Econ(s);
            Game.I.Chores = new Chores(s, Game.I.Econ);
            while (!Game.I.Ready)
                yield return null;
            Hook();
            Controls.BotOn = true;
            Controls.Bot = default;
            Ui.Fade(0, 0.1f);
            yield return Wait(0.5f);
        }

        static SaveData Copy()
        {
            Game.I.Store();
            return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Game.I.Save));
        }

        static int ChoreAt(string id) => System.Array.FindIndex(Content.Chores, c => c.id == id);

        /// <summary>A save that stands at a chore, with everything a person owns by then.</summary>
        static SaveData AtChore(string id, int bands = 0)
        {
            var s = new SaveData
            {
                started = true,
                chore = ChoreAt(id),
                choreOpen = true,
                bands = bands,
                choreProgress = id == "unwind" ? bands : 0,
                day = 9,
                money = 1234,
                clock = 200,
            };
            foreach (var c in Content.Chores)
                if (c.unlock != null)
                    s.unlocked.Add(c.unlock);
            s.items.AddRange(
                new[]
                {
                    "rake_1",
                    "rake_2",
                    "rake_3",
                    "shears_2",
                    "shears_3",
                    "gloves_1",
                    "gloves_2",
                    "basket_2",
                    "basket_3",
                    "balloon_1",
                    "lamp_1",
                    "can_1",
                    "boots_1",
                    "shoes_1",
                    "shoes_2",
                    "grinder_1",
                }
            );
            s.stats.straps = 366;
            s.stats.balls = 2411;
            s.stats.earned = 8211;
            s.stats.spent = 5102;
            s.stats.seconds = 7900;
            s.stats.bestRun = 31;
            s.stats.snapbacks = 3;
            s.stats.moths = 42;
            s.stats.pets = 7;
            s.museum.AddRange(new[] { "gnome", "toaster", "canoe" });
            s.cards.AddRange(new[] { "p1", "p2", "p6" });
            s.playerAt = new Vector3(0, 0, -13);
            for (int i = 0; i < 10; i++)
                s.knownMats.Add(((Mat)i).ToString());
            s.ribbons.AddRange(new[] { "first", "run20", "rich" });
            foreach (var b in Content.Barks.Keys)
                if (b is not ("silk" or "pearl" or "worsted" or "tower"))
                    s.barked.Add(b);
            return s;
        }

        static Vector3 Mid => Ball.Centre;

        /// <summary>A shaft from the outside to the silk.</summary>
        static void Shaft(Vector3 dir)
        {
            for (float r = 9; r > 3.35f; r -= 0.5f)
                Ball.I.Dig(Mid + dir * r, 1.15f, 99, 5, Mid, 0, 0);
            foreach (var s in Ball.I.straps.All)
                if (Vector3.Dot((Vector3)s.at, dir) > 0.96f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            Loose.I.All.Clear();
        }

        IEnumerator Pull(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Face(Mid + Vector3.down * 0.2f, 12);
                Controls.Bot.take = true;
                yield return null;
            }
            Controls.Bot.take = false;
        }

        IEnumerator Act(float seconds, System.Action act)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                act();
                yield return null;
            }
            Idle();
            yield return null;
        }

        IEnumerator SilkTour()
        {
            yield return Resume(AtChore("silk"));
            var dir = new Vector3(0.5f, 0.25f, -0.83f).normalized;
            Shaft(dir);
            P.Feet = Mid + dir * 5.0f - Vector3.up * 0.85f;
            P.BootsOn = true;
            P.Up = dir;
            yield return Wait(0.5f);
            yield return Act(0.6f, () => Face(Mid, 20));
            yield return Shot("silk_0");
            Check(Hands.I.HasAim && Hands.I.Aim.mat == Mat.Silk, "looks at silk: " + Hands.I.Aim.mat + " " + Hands.I.Aim.dist);
            float had = S.money;
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                Face(Mid, 20);
                Controls.Bot.take = true;
                yield return null;
            }
            Idle();
            Check(Cocoon.I.Now == Cocoon.Step.Opening, "the silk answers");
            yield return Wait(0.5f);
            yield return Shot("silk_1");
            yield return Wait(1.1f);
            yield return Shot("silk_2");
            yield return Wait(1.5f);
            yield return Shot("silk_3");
            yield return Wait(1.4f);
            yield return Shot("silk_4");
            yield return Wait(3.5f);
            Check(Cocoon.I.Now == Cocoon.Step.Bands, "the hollow is open");
            Check(S.money > had + 100, "silk was paid");
            yield return Shot("silk_5");
            Check(S.chore == ChoreAt("unwind"), "chore moved on");
            yield return Act(2.5f, () =>
            {
                Face(Mid, 8);
                Controls.Bot.move = Vector2.up;
            });
            yield return Wait(1.5f);
            Check(Cocoon.I.Inside, "walked in: " + P.Feet);
            Check(!P.BootsOn, "no velcro in here");
            yield return Shot("silk_in");
            Check(P.Feet.y > 6 && P.Feet.y < 7.4f, "stands on the web: " + P.Feet.y);
            yield return Act(0.6f, () => Face(Mid + Vector3.down * 0.3f, 20));
            for (int i = 0; i < 8 && S.bands < 8; i++)
            {
                yield return Pull(1.6f);
                if (i is 0 or 2)
                    yield return Shot("silk_pull_" + i);
                yield return Pull(2.2f);
                if (i is 0 or 1 or 3 or 5 or 6)
                {
                    yield return Shot("silk_band_" + i);
                    if (i == 3)
                    {
                        P.Pitch = 60;
                        yield return Wait(0.3f);
                        yield return Shot("silk_web");
                    }
                }
                if (i == 2)
                {
                    var half = Copy();
                    Check(half.bands == S.bands, "saved bands " + half.bands);
                }
                Log("bands " + S.bands + " money " + S.money);
            }
            Check(S.bands >= 7, "bands came off: " + S.bands);
        }

        /// <summary>The player that plays the whole game plays the finale too, from the silk to the credits, with nobody helping.</summary>
        IEnumerator WholeTour()
        {
            yield return Resume(AtChore("silk"));
            var dir = new Vector3(0.1f, -0.25f, -0.96f).normalized;
            yield return Wait(4);
            Check((Guide.I.Target.Value - Mid).magnitude < 0.1f, "nobody has blasted: the marker is in the middle");
            Shaft(dir);
            yield return Wait(5);
            Check(
                Vector3.Angle(Guide.I.Target.Value - Mid, dir) < 16,
                "the marker found the hole: " + Vector3.Angle(Guide.I.Target.Value - Mid, dir) + " degrees off"
            );
            yield return Act(0.5f, () => Face(Guide.I.Target.Value, 20));
            yield return Shot("whole_mark");
            float start = Time.time;
            int was = S.chore;
            while (!S.finished && Time.time - start < 600)
            {
                if (S.chore != was)
                {
                    Log("at " + (Time.time - start) + " s: " + (Now?.id ?? "nothing left"));
                    was = S.chore;
                    yield return Shot("whole_" + was);
                }
                if (!Game.Playing)
                    yield return Panels();
                else
                    yield return Step();
                yield return null;
            }
            Check(
                S.finished,
                "from the silk to the end: " + S.ending + " after " + (Time.time - start) + " s, at " + P.Feet + ", bands " + S.bands + ", " + Cocoon.I.Now
            );
            yield return Shot("whole_end");
        }

        IEnumerator BudTour()
        {
            yield return Resume(AtChore("unwind", 7));
            Check(Cocoon.I.Now == Cocoon.Step.Bands, "loads with seven bands off");
            P.Place(new Vector3(0.9f, 6.7f, -1.6f), 0);
            yield return Wait(1.5f);
            yield return Shot("bud_0");
            Check(P.Feet.y > 6, "the web holds: " + P.Feet);
            yield return Pull(4.5f);
            Check(S.bands == 8, "eight");
            for (int i = 1; i <= 16; i++)
            {
                yield return Wait(1.25f);
                yield return Shot("bud_" + i);
                if (Cocoon.I.Now == Cocoon.Step.Held)
                    break;
            }
            for (float t = 0; t < 12 && Cocoon.I.Now != Cocoon.Step.Held; t += Time.deltaTime)
                yield return null;
            Check(Hands.I.Carrying && Hands.I.carried.pearl, "Pearl is in the hands");
            yield return Wait(1);
            yield return Shot("held_0");
            yield return Wait(2.2f);
            yield return Shot("held_1");
            yield return Act(0.8f, () => Face(Cocoon.Door, 8));
            yield return Shot("held_2");
            yield return Wait(2);
            yield return Act(6, () =>
            {
                Face(new Vector3(0, P.Feet.y + 0.6f, -30), 6);
                Controls.Bot.move = Vector2.up;
            });
            Check(P.Feet.y < 0.5f && P.Feet.z < -8, "walked out to " + P.Feet);
            yield return Shot("held_3");
            Check(S.sawPearl, "saw Pearl");
            Hour(12);
            yield return Wait(11);
            float c = S.clock;
            yield return Wait(1);
            Check(S.clock == c && Mathf.Abs(Game.I.Hour - 20.75f) < 0.1f, "a quarter to nine, and it stays that: " + Game.I.Hour);
            Hands.I.Drop(3);
            yield return Wait(1.5f);
            Check(Hands.I.Carrying && Hands.I.carried.pearl, "she comes back");
        }

        IEnumerator YardTour()
        {
            yield return Resume(AtChore("choose", 8));
            Check(Cocoon.I.Now == Cocoon.Step.Held, "loads with Pearl");
            yield return Wait(1.5f);
            P.Place(new Vector3(0, 0, -14), 180);
            yield return Wait(1);
            yield return Shot("yard_0");
            P.Place(new Vector3(-2, 0, -13), 200);
            yield return Wait(1);
            yield return Shot("yard_1");
            Film(new Vector3(-9, 5, -30), Ball.Centre);
            yield return Shot("yard_ball", false);
            Film(new Vector3(0.5f, 1.6f, -14), new Vector3(0, 4, -4));
            yield return Shot("yard_door", false);
            Film(new Vector3(-0.6f, 1.6f, -38.6f), new Vector3(3, 1.0f, -42));
            yield return Shot("yard_worsted", false);
            Film(new Vector3(1.2f, 1.45f, -39.6f), new Vector3(2.1f, 0.95f, -41));
            yield return Shot("yard_case", false);
            Give();
            P.Place(new Vector3(1.6f, 0, -39.2f), 170);
            yield return Wait(1.5f);
            yield return Shot("yard_sale");
            yield return Act(0.9f, () =>
            {
                Face(Worsted.Spot, 20);
                Controls.Bot.use = true;
            });
            yield return Shot("yard_sale_2");
            Check(!S.finished && !Ending.I.Running, "letting go of the button keeps her");
            var a = Cocoon.I.Choice();
            P.Place(new Vector3(0, 0, -20), 0);
            P.Pitch = 0;
            yield return Wait(0.5f);
            yield return Act(0.4f, () => Face(Tower.Top, 20));
            var b = Cocoon.I.Choice();
            Check(a.HasValue && b.HasValue && (a.Value - b.Value).magnitude > 20, "two ways to go");
        }

        /// <summary>Who looks best from where, for the close pictures of the film.</summary>
        IEnumerator FaceTour()
        {
            yield return Resume(AtChore("choose", 8));
            var crowd = Object.FindAnyObjectByType<EndingCrowd>();
            crowd.Watch = new Vector3(0, 23, 0);
            crowd.Soft = 0.3f;
            var key = new GameObject("Key").AddComponent<Light>();
            key.color = new Color(1, 0.85f, 0.68f);
            key.range = 5;
            key.intensity = 2.2f;
            yield return Wait(3);
            for (int i = 0; i < 4; i++)
                foreach (var w in new[] { -1, 1 })
                {
                    var (face, front) = crowd.Face(i);
                    var s = Vector3.Cross(Vector3.up, front);
                    var at = face + front * 1.5f + s * (w * 0.8f) - Vector3.up * 0.22f;
                    key.transform.position = at + Vector3.up * 0.7f + s * (w * 0.6f);
                    Film(at, face + Vector3.up * 0.08f, 42);
                    yield return null;
                    yield return Shot("face_" + i + (w < 0 ? "l" : "r"), false);
                }
        }

        IEnumerator TowerTour()
        {
            yield return Fresh();
            Hour(17.8f);
            var f = Tower.I.transform;
            Vector3 foot = f.TransformPoint(0, 0, 5.6f);
            P.Place(foot, Quaternion.LookRotation(-f.forward).eulerAngles.y);
            yield return Wait(0.4f);
            yield return Shot("tower_0");
            yield return Act(1.2f, () => Controls.Bot.move = Vector2.up);
            Check(Tower.Climbing, "walked onto the ladder " + P.Feet);
            yield return Shot("tower_1");
            yield return Act(2.0f, () => Controls.Bot.move = Vector2.up);
            yield return Act(0.5f, () =>
            {
                Controls.Bot.look = new Vector2(8, 0);
            });
            yield return Shot("tower_2");
            float y = P.Feet.y;
            yield return Wait(0.4f);
            Check(Mathf.Abs(P.Feet.y - y) < 0.1f, "rests on the ladder");
            yield return Act(4.5f, () => Controls.Bot.move = Vector2.up);
            yield return Wait(0.6f);
            Check(!Tower.Climbing && Mathf.Abs(P.Feet.y - 14) < 0.3f, "stands on the platform " + P.Feet);
            yield return Shot("tower_3");
            P.Forward = f.forward;
            P.Pitch = 12;
            yield return Wait(0.2f);
            yield return Shot("tower_4");
            for (int i = 0; i < 6; i++)
            {
                var d = Quaternion.Euler(0, i * 60, 0) * Vector3.forward;
                yield return Act(0.9f, () =>
                {
                    Face(P.Eye + d * 5, 30);
                    Controls.Bot.move = Vector2.up;
                    Controls.Bot.jump = Time.time % 0.5f < 0.1f;
                    Controls.Bot.sprint = true;
                });
                if (Tower.Climbing)
                {
                    Controls.Bot.jump = false;
                    break;
                }
                Check(P.Feet.y > 13.5f, "stays up there " + i + " " + P.Feet);
            }
            P.Place(f.TransformPoint(0, 14.05f, 3.1f), 0);
            P.Forward = f.forward;
            yield return Wait(0.3f);
            yield return Act(0.9f, () =>
            {
                P.Forward = f.forward;
                Controls.Bot.move = Vector2.up;
            });
            Check(Tower.Climbing, "back onto the ladder " + P.Feet);
            yield return Act(5.5f, () => Controls.Bot.move = Vector2.up);
            Check(!Tower.Climbing && P.Feet.y < 0.5f, "down again " + P.Feet);
            yield return Shot("tower_5");
            Check(!Hands.I.Stow && !P.Frozen, "hands are back");
            P.Place(foot, 0);
            P.Forward = -f.forward;
            yield return Wait(0.3f);
            yield return Act(3f, () => Controls.Bot.move = Vector2.up);
            Controls.Bot.jump = true;
            yield return Wait(0.1f);
            Idle();
            yield return Wait(2);
            Check(!Tower.Climbing && P.Feet.y < 0.5f, "jumped off " + P.Feet);
        }

        IEnumerator Reel(string name, float from, float to, float every)
        {
            while (Ending.I.T < from)
                yield return null;
            for (float t = from; t < to; t += every)
            {
                while (Ending.I.T < t && Ending.I.Running && !Ending.I.Credits)
                    yield return null;
                yield return Shot(name + "_" + Ending.I.T.ToString("00.0"));
            }
        }

        IEnumerator FreeTour()
        {
            yield return Resume(AtChore("choose", 8));
            yield return Wait(1);
            P.Place(Tower.I.transform.TransformPoint(1.5f, 14.05f, 2.8f), 0);
            P.Forward = Tower.I.transform.forward;
            P.Pitch = 8;
            yield return Wait(2);
            yield return Shot("free_up");
            Check(Interactable.Prompt == "Open your hands", "prompt: " + Interactable.Prompt);
            yield return Act(1.5f, () => Controls.Bot.use = true);
            Check(Ending.I.Running && Ending.I.Kind == "free", "the film runs");
            Check(!Hud.I.Part<HudTalk>().Busy, "nobody talks into it");
            yield return Reel("free", 0.6f, 85, 1.6f);
            while (!Ending.I.Credits)
                yield return null;
            Check(S.finished && S.pearlFree && S.ending == "free" && S.ribbons.Contains("free"), "it happened");
            Check(Game.I.Chores.AllDone, "list is done");
            yield return Credits("free");
        }

        IEnumerator SoldTour()
        {
            yield return Resume(AtChore("choose", 8));
            yield return Wait(1);
            P.Place(new Vector3(1.6f, 0, -39.2f), 170);
            yield return Wait(1.5f);
            yield return Act(2f, () =>
            {
                if (!Ending.I.Running)
                    Face(Worsted.Spot, 20);
                Controls.Bot.use = true;
            });
            Check(Ending.I.Running && Ending.I.Kind == "sold", "the film runs");
            Check(!Hud.I.Part<HudTalk>().Busy, "nobody talks into it");
            yield return Reel("sold", 0.6f, 46, 1.3f);
            while (!Ending.I.Credits)
                yield return null;
            Check(S.finished && !S.pearlFree && S.ending == "sold" && S.ribbons.Contains("sold"), "it happened");
            yield return Credits("sold");
        }

        IEnumerator Credits(string n)
        {
            Check(Ui.Now == Panel.Ending, "credits");
            for (int i = 0; i < 6; i++)
            {
                yield return Wait(2.6f);
                yield return Shot(n + "_credits_" + i);
                Controls.Bot.use = true;
                yield return null;
                yield return null;
                Controls.Bot.use = false;
                yield return Wait(0.4f);
                Controls.Bot.use = true;
                yield return null;
                yield return null;
                Controls.Bot.use = false;
            }
            yield return Wait(3);
            yield return Shot(n + "_credits_end");
            int straps = Ball.I.straps.Left;
            var said = new List<string>();
            System.Action<Speaker, string> ear = (_, x) => said.Add(x);
            Bus.OnSay += ear;
            Ending.I.Stay();
            for (float t = 0; t < 15 && Ui.Now != Panel.PaySlip; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Wait(1.5f);
            Bus.OnSay -= ear;
            Check(said.Count <= 1, "a quiet evening: " + string.Join(" / ", said));
            yield return Shot(n + "_after_0");
            Check(Ui.Now == Panel.PaySlip, "pay slip: " + Ui.Now);
            Log("straps " + straps + " then " + Ball.I.straps.Left);
            Ui.Close();
            for (float t = 0; t < 12 && !Game.Playing; t += Time.unscaledDeltaTime)
            {
                if (Ui.Now == Panel.Breakfast)
                {
                    Game.I.Eat(S.perkOffer[0]);
                    Ui.Close();
                }
                yield return null;
            }
            Check(Game.Playing && !P.Frozen && !Game.HideHands && DayLight.Hold < 0, "free play, day " + S.day);
            yield return Wait(2);
            yield return Shot(n + "_after_1");
            Check(Cocoon.I.Now == Cocoon.Step.Gone && !Hands.I.Carrying, "everybody went home");
            Hour(20.9f);
            P.Place(new Vector3(4, 0, 30), 30);
            P.Pitch = -25;
            yield return Wait(1);
            yield return Shot(n + "_after_night");
        }

        /// <summary>Free play: the light on the tower, the chalkboard, and starting over.</summary>
        IEnumerator AfterTour()
        {
            var s = AtChore("choose", 8);
            s.chore = Content.Chores.Length;
            s.choreOpen = false;
            s.finished = s.pearlFree = s.sawPearl = true;
            s.ending = "free";
            s.ribbons.Add("free");
            yield return Resume(s);
            Check(Cocoon.I.Now == Cocoon.Step.Gone && !Hands.I.Carrying, "loads after the end");
            yield return Wait(1);
            Film(new Vector3(-2.5f, 1.2f, -32.5f), new Vector3(-3.1f, 0.62f, -34.2f));
            yield return Shot("after_board", false);
            Give();
            P.Place(new Vector3(-2.4f, 0, -32.6f), 0);
            yield return Wait(0.4f);
            yield return Act(0.4f, () => Face(new Vector3(-3.1f, 0.7f, -34.2f), 20));
            Check(Interactable.Prompt == "Wind it all up again", "board: " + Interactable.Prompt);
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Idle();
            yield return Wait(2.5f);
            Check(Ui.Now == Panel.Ending, "opens the book");
            yield return Shot("after_again");
            Ui.Close();
            yield return Wait(0.3f);
            Check(Game.Playing, "not today");
            Hour(20.1f);
            P.Place(Tower.I.transform.TransformPoint(1.0f, 14.05f, 2.8f), 0);
            P.Forward = Tower.I.transform.forward;
            yield return Wait(6);
            var guest = Pearl.I;
            Check(guest && guest.gameObject.activeInHierarchy, "somebody is on the tower");
            yield return Act(0.6f, () => Face(guest.Face, 20));
            yield return Shot("after_guest");
            Check(Interactable.Prompt == "Say hello", "prompt: " + Interactable.Prompt);
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Idle();
            yield return Wait(0.35f);
            yield return Shot("after_hello");
            P.Place(new Vector3(-4, 0, 14), 0);
            yield return Act(0.5f, () => Face(Tower.Top + Vector3.up, 20));
            yield return Shot("after_far");
            S.money = 777;
            int seed = S.seed;
            SaveFile.Folder = System.IO.Path.Combine(Dir, "again");
            System.IO.Directory.CreateDirectory(SaveFile.Folder);
            SaveFile.Disabled = false;
            Ending.I.Again();
            var old = Game.I;
            while (Game.I == old || !Game.I || !Game.I.Ready)
                yield return null;
            Hook();
            Controls.BotOn = true;
            yield return Wait(2);
            Check(
                S.loops == 1
                    && S.money == 0
                    && S.seed != seed
                    && !S.finished
                    && S.museum.Count == 3
                    && S.ribbons.Contains("free")
                    && Cocoon.I.Now == Cocoon.Step.Shut,
                "wound up again: loops " + S.loops + ", $" + S.money
            );
            SaveFile.Delete();
            SaveFile.Disabled = true;
            SaveFile.Folder = null;
            yield return Shot("after_new");
            for (int i = 0; i < 2; i++)
            {
                yield return Wait(1.5f);
                Check(Game.Playing, "a new first day");
            }
        }

        /// <summary>Leaving and coming back at awkward moments.</summary>
        IEnumerator BackTour()
        {
            yield return Resume(AtChore("unwind", 4));
            P.Place(new Vector3(0.9f, 6.7f, -1.6f), 0);
            yield return Wait(1);
            Check(S.bands == 4 && Cocoon.I.Inside, "four bands after loading");
            yield return Pull(1.5f);
            var s = Copy();
            Check(s.bandPart > 0.2f, "half a band is remembered: " + s.bandPart);
            yield return Resume(s);
            Check(
                Mathf.Abs(S.bandPart - s.bandPart) < 0.01f && S.bands == 4 && Cocoon.I.Now == Cocoon.Step.Bands && Ball.I.Depth(P.Body) < 0.5f,
                "back outside, four bands " + P.Feet
            );
            yield return Resume(AtChore("unwind", 8));
            Check(Cocoon.I.Now == Cocoon.Step.Waking, "waits for somebody to come back");
            yield return Wait(1);
            Check(Game.Playing, "and lets them walk");
            P.Place(new Vector3(0.9f, 6.7f, -1.6f), 0);
            yield return Wait(3);
            Check(Game.I.Scene, "then she wakes");
            yield return Resume(AtChore("choose", 8));
            yield return Wait(2);
            P.Place(Tower.I.transform.TransformPoint(1.5f, 14.05f, 2.8f), 0);
            P.Forward = Tower.I.transform.forward;
            yield return Wait(1);
            int left = Ball.I.straps.Left;
            Ending.I.Play("free");
            yield return Wait(6);
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return Wait(0.5f);
            Check(Time.timeScale == 0, "pauses");
            yield return Shot("back_pause");
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return Wait(0.5f);
            Check(Time.timeScale == 1, "goes on");
            s = Copy();
            Check(!s.finished && s.chore == ChoreAt("choose"), "not decided yet");
            yield return Resume(s);
            yield return Wait(2);
            Check(Cocoon.I.Now == Cocoon.Step.Held && Hands.I.Carrying && Ball.I.straps.Left == left, "Pearl is still here");
            s = AtChore("choose", 8);
            s.ribbons.Add("free");
            s.loops = 1;
            yield return Resume(s);
            yield return Wait(2);
            Ending.I.Play("free");
            yield return Wait(2);
            Controls.Bot.use = true;
            yield return Wait(1.6f);
            Controls.Bot.use = false;
            for (float t = 0; t < 4 && !Ending.I.Credits; t += Time.deltaTime)
                yield return null;
            Check(Ending.I.Credits, "skips the second time");
            yield return Wait(2);
            yield return Shot("back_skipped");
            yield return Fresh();
            S.chore = ChoreAt("tape");
            S.choreOpen = true;
            S.items.Add("boots_1");
            var dir = new Vector3(0, 0.2f, -1).normalized;
            Shaft(dir);
            Check(Cocoon.I.Now == Cocoon.Step.Shut, "asleep");
            P.Feet = Mid + dir * 5f - Vector3.up * 0.85f;
            P.BootsOn = true;
            yield return Wait(0.3f);
            yield return Act(1.2f, () =>
            {
                Face(Mid, 20);
                Controls.Bot.take = true;
            });
            Check(Cocoon.I.Now == Cocoon.Step.Opening, "too early, but fine");
            yield return Wait(9);
            Check(S.chore >= ChoreAt("unwind") && Cocoon.I.Now == Cocoon.Step.Bands, "the list caught up: " + S.chore);
        }
    }
}
#endif
