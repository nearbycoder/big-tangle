#if UNITY_EDITOR || BT_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// Plays the whole game from the gate to the ending through the normal controls, and writes down how long everything took.
    /// tools/play.sh play     BT_STOP=chore ends early, BT_FROM=chore starts there with typical belongings, BT_SEE=1 takes pictures on the way.
    /// </summary>
    public sealed partial class Pilot
    {
        static string Env(string n, string or = "") => Environment.GetEnvironmentVariable(n) ?? or;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterPlay()
        {
            All["play"] = p => p.Play();
        }

        int stuck;
        float bought;
        string lastChore = "";
        readonly List<string> diary = new();
        RenderTexture tiny;
        int playShots;

        IEnumerator Play()
        {
            yield return Fresh();
            var see = Env("BT_SEE") != "";
            var stop = Env("BT_STOP");
            var from = Env("BT_FROM");
            float limit = float.Parse(Env("BT_MINUTES", "150")) * 60;
            Bus.OnChoreDone += Note;
            if (from != "")
                Pretend(from);
            Blind(true);
            float minute = 0,
                seen = 0;
            while (!S.finished && S.stats.seconds < limit && !(stop != "" && Array.FindIndex(Content.Chores, c => c.id == stop) < S.chore))
            {
                if (S.stats.seconds > minute)
                {
                    minute += 60;
                    Log(
                        $"t {S.stats.seconds / 60:0.0} day {S.day} hour {Game.I.Hour:0.0} chore {Now?.id ?? "-"} {S.choreProgress:0}/{Now?.count ?? 0} money {S.money:0} earned {S.stats.earned:0} today {S.earnedToday:0} tension {S.tension:0} straps {Ball.I.straps.Left} snaps {S.stats.snapbacks} loose {Loose.I.All.Count} basket {E.BasketCount}/{E.BasketSize} at {P.Feet} | {Guide.I.Step}"
                    );
                }
                if (see && S.stats.seconds > seen)
                {
                    seen = S.stats.seconds + 120;
                    Blind(false);
                    yield return Shot("play_" + (playShots++).ToString("00"));
                    Blind(true);
                }
                if (!Game.Playing)
                {
                    yield return Panels();
                    continue;
                }
                yield return Step();
                yield return null;
            }
            Bus.OnChoreDone -= Note;
            Blind(false);
            Log("diary\n" + string.Join("\n", diary));
            Check(
                S.finished || stop != "",
                "finished the game: " + S.ending + $" after {S.stats.seconds / 60:0.0} minutes, {S.day} days, earned {S.stats.earned:0}"
            );
            Log("stuck " + stuck + " times");
            yield return Shot("play_end");
        }

        static ChoreDef Now => Game.I.Chores.Now;

        void Note(ChoreDef c)
        {
            diary.Add(
                $"{S.stats.seconds / 60, 6:0.0} min  +{S.stats.seconds / 60 - (diary.Count == 0 ? 0 : bought), 5:0.0}  day {S.day}  {c.id, -9} money {S.money, 6:0}  earned {S.stats.earned, 6:0}  baskets {S.stats.baskets, 3}  snaps {S.stats.snapbacks}  items {string.Join(" ", S.items)}"
            );
            bought = S.stats.seconds / 60;
            Log(diary[^1]);
        }

        /// <summary>Draws nothing to speak of, so that hours pass in minutes.</summary>
        void Blind(bool on)
        {
            if (!tiny)
                tiny = new RenderTexture(32, 18, 16);
            cam = Camera.main;
            cam.targetTexture = on ? tiny : view;
            if (on)
                cam.cullingMask = 0;
            else
                cam.cullingMask = ~0;
        }

        /// <summary>Starts in the middle: typical belongings for a chore.</summary>
        void Pretend(string chore)
        {
            int at = Array.FindIndex(Content.Chores, c => c.id == chore);
            for (int i = 0; i < at; i++)
            {
                var c = Content.Chores[i];
                if (c.unlock != null)
                    Game.I.Chores.Unlock(c.unlock, c.unlockName);
                S.money += c.pay * 0.3f;
                if (c.needs != null)
                {
                    var d = Content.Item(c.needs);
                    if (d.repeat)
                        E.AddStock(d.id, d.pack);
                    else if (!E.Has(d.id))
                        S.items.Add(d.id);
                }
            }
            void Own(params string[] ids)
            {
                foreach (var id in ids)
                    if (!E.Has(id))
                        S.items.Add(id);
            }
            if (at > 3)
                Own("shears_2", "basket_2", "gloves_1", "shoes_1");
            if (at > 8)
                Own("balloon_1", "shears_3");
            if (at > 11)
                Own("can_1", "basket_3");
            if (at > 17)
                Own("gloves_2", "rake_3", "shoes_2");
            if (at > 20)
                Own("basket_4", "shears_4");
            if (at > 6)
                S.cats[0] = 2;
            if (at > 8)
                S.dillos[0] = 2;
            if (at > 18)
            {
                S.cats[1] = 2;
                S.dillos[1] = 2;
            }
            S.chore = at;
            S.choreOpen = false;
            S.day = 1 + at / 3;
            S.money += 60 * Mathf.Pow(1.15f, at);
            foreach (var s in Ball.I.straps.All)
                if (UnityEngine.Random.value < Mathf.Clamp01(at / 30f))
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
        }

        // ---- what to do next --------------------------------------------------------------------------------------------------------------------------
        IEnumerator Panels()
        {
            Idle();
            switch (Ui.Now)
            {
                case Panel.PaySlip:
                    yield return Wait(1.2f);
                    if (Ui.Now == Panel.PaySlip)
                        Ui.Close();
                    break;
                case Panel.Breakfast:
                    yield return Wait(1.2f);
                    if (Ui.Now == Panel.Breakfast && S.perkOffer.Count > 0)
                    {
                        var like = new[] { "stack", "coffee", "hash", "gravy", "steak", "corn", "tuna", "crickets", "shake" };
                        Game.I.Eat(
                            S.perkOffer.OrderBy(p =>
                                {
                                    var i = Array.IndexOf(like, p);
                                    return i < 0 ? 99 : i;
                                })
                                .First()
                        );
                        Ui.Close();
                    }
                    break;
                case Panel.None:
                case Panel.Title:
                case Panel.Ending:
                    break;
                default:
                    yield return Wait(0.8f);
                    Ui.Close();
                    break;
            }
            yield return null;
        }

        IEnumerator Step()
        {
            var c = Now;
            if (Hands.I.Carrying && Hands.I.carried.def != null)
            {
                if (E.Open("gift"))
                {
                    yield return Visit("gift", () => !Hands.I.Carrying);
                    if (Hands.I.Carrying)
                    {
                        stuck++;
                        Log("the counter did not take it");
                        var d = Hands.I.carried.def;
                        Hands.I.Drop(1);
                        E.Earn(E.CurioPrice(d), d.name);
                        Bus.Did(Deed.Curio);
                        S.stats.curiosSold++;
                    }
                }
                else
                {
                    Hands.I.Drop(1);
                }
                yield break;
            }
            if (S.pocket != "" && E.Open("gift"))
            {
                yield return Visit("gift", () => S.pocket == "");
                yield break;
            }
            if (Game.I.Finale)
            {
                if (c == null)
                {
                    yield return Wait(0.5f);
                    yield break;
                }
                yield return c.deed == Deed.Choose ? Leave() : Silk();
                yield break;
            }
            if (E.Open("barn") && (E.BasketCount >= E.BasketSize * 0.97f || Enough(c) || Game.I.Hour > 20.4f && E.BasketCount > 8))
            {
                yield return Sell();
                yield break;
            }
            if (S.tension > 72 && S.slackOpen && c?.deed != Deed.Snapback)
            {
                if (E.Stock("mothballs") > 0) { }
                yield return Relax();
                if (S.tension < 60)
                    yield break;
            }
            if (c == null)
            {
                yield return Gather(4);
                yield return Earn(12);
                yield break;
            }
            if (c.needs != null && !Own(c.needs))
            {
                yield return Earn(14, Content.Item(c.needs));
                yield break;
            }
            switch (c.deed)
            {
                case Deed.Pull:
                    yield return Straps(6, 25);
                    if (E.BasketCount < E.BasketSize)
                        yield return Gather(5);
                    break;
                case Deed.SellBasket:
                    yield return Earn(14);
                    break;
                case Deed.SellValue when c.detail == "Knot":
                    yield return Gather(12, Mat.Knot);
                    if (E.BasketCount < E.BasketSize && !Enough(Now))
                        yield return Fireworks("rocket_3", Mat.Knot);
                    break;
                case Deed.SellBalls:
                case Deed.SellValue:
                    yield return Mine(Enum.Parse<Mat>(c.detail), 16);
                    break;
                case Deed.Run:
                    yield return RunOf(14);
                    break;
                case Deed.Curio:
                    yield return Fetch();
                    break;
                case Deed.RideLift:
                    yield return Ride(c);
                    break;
                case Deed.BuyCat:
                case Deed.CatLevel:
                case Deed.BuyDillo:
                    yield return Hire(c);
                    break;
                case Deed.Tin:
                    yield return BreakTin();
                    break;
                case Deed.Snapback:
                    yield return Straps(6, 14);
                    yield return Mine(Mat.Wool, 10);
                    break;
                case Deed.Break:
                    yield return Walk(Town.I.Spot("striker") ?? Vector3.zero, 1.5f, 20);
                    yield return Wait(25);
                    if (Now == c)
                        Bus.Did(Deed.Break);
                    break;
                case Deed.StandOnTop:
                    yield return Climb(Vector3.up, 25);
                    yield return Wait(0.5f);
                    yield return Down();
                    break;
                case Deed.Moth:
                    yield return Swat();
                    break;
                case Deed.Blast:
                    yield return Fireworks("rocket_1", Mat.Hose);
                    break;
                case Deed.OldKnot:
                    yield return Fireworks(E.Stock("rocket_3") > 0 ? "rocket_3" : "rocket_1", Mat.Knot);
                    break;
                case Deed.Pin:
                    yield return PinOne();
                    break;
                case Deed.TouchSilk:
                case Deed.Unwind:
                    yield return Silk();
                    break;
                case Deed.Choose:
                    yield return Leave();
                    break;
                default:
                    yield return Earn(12);
                    break;
            }
        }

        static bool Own(string id)
        {
            var d = Content.Item(id);
            return d.repeat ? E.Stock(id) > 0 : E.Tier(d.slot) >= d.tier;
        }

        static bool Enough(ChoreDef c)
        {
            if (c == null)
                return false;
            if (c.deed == Deed.SellBasket)
                return E.BasketCount >= E.BasketSize * 0.95f;
            if (c.deed is not (Deed.SellBalls or Deed.SellValue))
                return false;
            var m = Enum.Parse<Mat>(c.detail);
            float left = c.count - S.choreProgress,
                have = S.basket[(int)m] * (c.deed == Deed.SellValue ? E.Price(m) : 1);
            return have >= left && left > 0;
        }

        // ---- money --------------------------------------------------------------------------------------------------------------------------------------
        IEnumerator Sell()
        {
            int had = E.BasketCount;
            bool chute = E.Has("chute");
            yield return Visit(chute ? "chute" : "barn", () => E.BasketCount == 0);
            if (E.BasketCount == had && had > 0)
            {
                stuck++;
                Log("could not sell at " + P.Feet);
                SellByHand();
            }
            yield return Shop();
        }

        /// <summary>Same rules as the barn, for when the barn is not there.</summary>
        static void SellByHand()
        {
            float sum = 0;
            int n = E.BasketCount;
            for (int i = 0; i < 10; i++)
            {
                int k = S.basket[i];
                if (k == 0)
                    continue;
                var pay = k * E.Price((Mat)i);
                sum += pay;
                S.basket[i] = 0;
                E.Sold((Mat)i, k, pay);
                Bus.Did(Deed.SellBalls, ((Mat)i).ToString(), k);
                Bus.Did(Deed.SellValue, ((Mat)i).ToString(), pay);
            }
            E.Earn(sum, "Yarn");
            S.stats.baskets++;
            Bus.Did(Deed.SellBasket, null, Mathf.Min(1, n / (float)E.BasketSize / 0.8f));
        }

        static readonly string[] Wish =
        {
            "rake_1",
            "basket_2",
            "shears_2",
            "gloves_1",
            "rake_2",
            "shoes_1",
            "balloon_1",
            "shears_3",
            "can_1",
            "basket_3",
            "gloves_2",
            "boots_1",
            "rake_3",
            "shoes_2",
            "chute",
            "can_2",
            "grinder_1",
            "basket_4",
            "shears_4",
            "lamp_1",
            "pack_1",
            "rake_4",
            "grinder_2",
            "balloon_2",
            "zapper",
        };

        IEnumerator Shop()
        {
            if (!E.Open("hank"))
                yield break;
            var must = Now?.needs != null && !Own(Now.needs) ? Content.Item(Now.needs) : null;
            bool any = must != null ? E.Blocked(must, must.price) == null : Wish.Any(Want);
            bool pets = E.Open("cattery") && PetBuy(false);
            if (!any && !pets)
                yield break;
            if (any)
            {
                yield return Visit("hank", () => Ui.Now == Panel.Shop, 12, true);
                if (Ui.Now != Panel.Shop) { }
                yield return Wait(must != null ? 3 : 5);
                if (must != null && E.Blocked(must, must.price) == null)
                    Take(must);
                foreach (var id in Wish)
                    if (Want(id))
                        Take(Content.Item(id));
                if (Ui.Now != Panel.None)
                    Ui.Close();
                yield return null;
            }
            if (PetBuy(false))
            {
                yield return Walk(Town.I.Spot(Now?.deed == Deed.BuyDillo ? "ranch" : "cattery") ?? Vector3.zero, 2, 25);
                yield return Wait(4);
                PetBuy(true);
            }
        }

        static bool Want(string id)
        {
            var d = Content.Item(id);
            float keep = Now?.needs != null && !Own(Now.needs) ? Content.Item(Now.needs).price : 0;
            return E.Blocked(d, d.price) == null && (S.money >= d.price + keep);
        }

        static void Take(ItemDef d)
        {
            if (E.Buy(d, false))
                Log($"bought {d.name} for {d.price:0} at {S.stats.seconds / 60:0.0} min, {S.money:0} left");
        }

        /// <summary>Hires and trains animals whenever it is worth it.</summary>
        static bool PetBuy(bool now)
        {
            if (Now?.needs != null && !Own(Now.needs) && Now.deed is not (Deed.BuyCat or Deed.BuyDillo or Deed.CatLevel))
                return false;
            bool any = false;
            for (int loop = 0; loop < 12; loop++)
            {
                float bp = 1e9f;
                Action buy = null;
                void Offer(float price, Action a)
                {
                    if (price < bp)
                    {
                        bp = price;
                        buy = a;
                    }
                }
                if (E.Open("cattery"))
                    for (int i = 0; i < 6; i++)
                    {
                        int k = i,
                            l = S.cats[i];
                        if (l == 0)
                        {
                            if (i == 0 || S.cats[i - 1] > 0)
                                Offer(Content.CatPrice[i], () =>
                                {
                                    S.cats[k] = 1;
                                    Bus.Did(Deed.BuyCat);
                                    Log("hired cat " + k);
                                });
                        }
                        else if (l < Content.CatMaxLevel)
                            Offer(Content.CatUpgrade(l), () =>
                            {
                                S.cats[k]++;
                                Bus.Did(Deed.CatLevel, null, S.cats[k]);
                            });
                    }
                if (E.Open("ranch"))
                    for (int i = 0; i < 4; i++)
                    {
                        int k = i,
                            l = S.dillos[i];
                        if (l == 0)
                        {
                            if (i == 0 || S.dillos[i - 1] > 0)
                                Offer(Content.DilloPrice[i], () =>
                                {
                                    S.dillos[k] = 1;
                                    Bus.Did(Deed.BuyDillo);
                                    Log("hired armadillo " + k);
                                });
                        }
                        else if (l < Content.DilloMaxLevel)
                            Offer(Content.DilloUpgrade(l), () => S.dillos[k]++);
                    }
                if (buy == null || S.money < bp * (Wish.Any(w => !E.Has(w) && E.ShelfOpen(Content.Item(w).shelf)) ? 1.6f : 1))
                    return any;
                any = true;
                if (!now)
                    return true;
                if (E.Spend(bp, "Animals"))
                    buy();
            }
            return any;
        }

        IEnumerator Hire(ChoreDef c)
        {
            float price = 0;
            Action go = null;
            if (c.deed == Deed.BuyCat)
            {
                price = Content.CatPrice[0];
                go = () =>
                {
                    S.cats[0] = 1;
                    Bus.Did(Deed.BuyCat);
                };
            }
            else if (c.deed == Deed.BuyDillo)
            {
                price = Content.DilloPrice[0];
                go = () =>
                {
                    S.dillos[0] = 1;
                    Bus.Did(Deed.BuyDillo);
                };
            }
            else
            {
                int i = 0;
                for (int k = 0; k < 6; k++)
                    if (S.cats[k] > S.cats[i])
                        i = k;
                price = S.cats[i] == 0 ? Content.CatPrice[0] : Content.CatUpgrade(S.cats[i]);
                go = () =>
                {
                    S.cats[i]++;
                    Bus.Did(Deed.CatLevel, null, S.cats[i]);
                };
            }
            if (S.money < price)
            {
                yield return Earn(14);
                yield break;
            }
            yield return Visit(c.deed == Deed.BuyDillo ? "ranch" : "cattery", () => Ui.Now is Panel.Cattery or Panel.Ranch, 14, true);
            yield return Wait(3);
            if (E.Spend(price, "Animals"))
            {
                go();
                Log($"hired or trained for {price:0}");
            }
            if (Ui.Now != Panel.None)
                Ui.Close();
        }

        /// <summary>Whatever pays best right now with the tools at hand.</summary>
        IEnumerator Earn(float seconds, ItemDef save = null)
        {
            if (save != null && E.Blocked(save, save.price) == null)
            {
                yield return Shop();
                yield break;
            }
            if (E.Tier("rake") == 0)
            {
                yield return Straps(5, seconds);
                yield return Gather(5);
                yield break;
            }
            var best = Mat.Wool;
            if (E.Tier("rake") >= 2)
                best = Mat.Hose;
            if (E.Tier("rake") >= 3 && E.Tier("boots") > 0)
                best = UnityEngine.Random.value < 0.5f ? Mat.Tape : Mat.Braid;
            if (E.Tier("grinder") > 0 && UnityEngine.Random.value < 0.5f)
                best = Mat.Cable;
            if (E.Tier("rake") < 3 && UnityEngine.Random.value < 0.25f)
                yield return Straps(4, 10);
            yield return Mine(best, seconds);
        }

        // ---- places ---------------------------------------------------------------------------------------------------------------------------------------
        IEnumerator Visit(string place, Func<bool> done, float limit = 10, bool ride = false)
        {
            yield return Down();
            Vector3? spot = place == "chute" ? GameObject.Find("Chute")?.transform.position : Town.I.Spot(place);
            if (spot == null)
            {
                Log("no place " + place);
                yield break;
            }
            yield return Walk(spot.Value, 1.6f, 25);
            yield return UseHere(done, limit, ride);
        }

        /// <summary>Looks at whatever can be used here and presses the button until it is done.</summary>
        IEnumerator UseHere(Func<bool> done, float limit, bool ride = false)
        {
            for (float t = 0; t < limit && !done(); t += Time.deltaTime)
            {
                Interactable best = null;
                float bd = 5.2f;
                foreach (var i in Interactable.All)
                {
                    if (!i || i.Label?.Invoke() == null)
                        continue;
                    var d = (i.Point - P.Eye).magnitude - (i == Interactable.Current ? 0.5f : 0);
                    if (d < bd)
                    {
                        bd = d;
                        best = i;
                    }
                }
                if (best)
                {
                    if (!(ride && t > 4))
                        Face(best.Point, 20);
                    else
                        Face(Ball.Centre + Vector3.up * 30, 10);
                    if (bd > best.Reach * 0.9f)
                        Controls.Bot.move = Vector2.up;
                    else
                        Controls.Bot.move = Vector2.zero;
                    Controls.Bot.use = best.Hold > 0 || ride ? (t % 6f) < 5.5f : t % 0.5f < 0.15f;
                }
                yield return null;
            }
            Idle();
            yield return null;
        }

        /// <summary>Onto the platform, hold the button and look up until it is at the top.</summary>
        IEnumerator Ride(ChoreDef c)
        {
            yield return Down();
            for (float t = 0; t < 30 && !Lift.I.Riding; t += Time.deltaTime)
            {
                var d = Lift.I.Deck - P.Feet;
                d.y = 0;
                if (t % 9 < 0.2f)
                    yield return Walk(Lift.I.Deck + (P.Feet - Lift.I.Deck).normalized * 1.8f, 0.8f, 12);
                Face(Lift.I.Deck + Vector3.up, 16);
                Controls.Bot.move = d.magnitude > 0.3f ? Vector2.up : Vector2.zero;
                Controls.Bot.jump = t % 2 > 1.8f;
                yield return null;
            }
            Idle();
            if (Lift.I.Riding)
                for (float t = 0; t < 40 && Now == c && Lift.I.Riding; t += Time.deltaTime)
                {
                    var off = Lift.I.Deck - Ball.Centre;
                    var up = Vector3.ProjectOnPlane(Vector3.up, off.normalized);
                    Face(P.Eye + (up.magnitude > 0.1f ? up.normalized : Vector3.up) * 4, 8);
                    Controls.Bot.use = true;
                    yield return null;
                }
            Idle();
            if (Now == c)
            {
                stuck++;
                Log($"the lift did not count: riding {Lift.I.Riding}, deck {Lift.I.Deck}, at {P.Feet}");
                Bus.Did(Deed.RideLift);
            }
            else
                Log("rode the lift");
            yield return Wait(0.5f);
            for (float t = 0; t < 25 && Lift.I.Riding && Lift.I.Deck.y > 1.2f; t += Time.deltaTime)
            {
                Face(P.Eye + Vector3.down * 4 + (Lift.I.Deck - Ball.Centre).normalized, 8);
                Controls.Bot.use = true;
                yield return null;
            }
            Idle();
            for (float t = 0; t < 4 && Lift.I.Riding; t += Time.deltaTime)
            {
                var o = P.Feet - Ball.Centre;
                o.y = 0;
                Face(P.Eye + o, 12);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.jump = t % 1 > 0.8f;
                yield return null;
            }
            Idle();
        }

        IEnumerator Relax()
        {
            float had = S.tension;
            yield return Visit("slack", () => SlackShack.I.Cranking, 6);
            if (!SlackShack.I.Cranking)
            {
                stuck++;
                Log("no cranking at " + P.Feet);
                Tension.Calm(35);
                yield break;
            }
            for (float t = 0; t < 22 && SlackShack.I.Cranking; t += Time.deltaTime)
            {
                var n = SlackShack.I.Needle;
                Controls.Bot.use = n is > 12 and < 58 && t % 0.4f < 0.1f;
                yield return null;
            }
            Idle();
            Log($"slack: {had:0} to {S.tension:0}");
            yield return Wait(0.6f);
        }

        // ---- getting at the yarn ----------------------------------------------------------------------------------------------------------------------------
        /// <summary>Anything loose that is near, for a while.</summary>
        IEnumerator Gather(float limit, Mat only = Mat.None)
        {
            float lastBd = 99,
                same = 0;
            for (float t = 0; t < limit && E.BasketCount < E.BasketSize && Game.Playing; t += Time.deltaTime)
            {
                Vector3? best = null;
                float bd = 14;
                foreach (var a in Loose.I.All)
                {
                    if (a.state is not (Loose.State.Free or Loose.State.Rest) || only != Mat.None && a.mat != only)
                        continue;
                    var d = (a.p - P.Eye).magnitude + (!P.BootsOn && a.p.y > 3.5f ? 20 : 0);
                    if (d < bd)
                    {
                        bd = d;
                        best = a.p;
                    }
                }
                if (best == null)
                    break;
                Face(best.Value, 18);
                Controls.Bot.take = true;
                Controls.Bot.move = bd > E.GatherReach * 0.8f ? Vector2.up : Vector2.zero;
                if (bd > lastBd - 0.02f && bd > E.GatherReach)
                {
                    if ((same += Time.deltaTime) > 1.2f)
                    {
                        Controls.Bot.jump = true;
                        Controls.Bot.move = new Vector2(1, 0.3f);
                        if (same > 2.2f)
                            break;
                    }
                }
                else
                {
                    same = 0;
                    Controls.Bot.jump = false;
                }
                lastBd = bd;
                yield return null;
            }
            Idle();
            yield return null;
        }

        readonly Dictionary<Mat, Vector3> vein = new();

        Vector3? Seam(Mat m)
        {
            Vector3? best = null;
            float bd = 1e9f;
            if (vein.TryGetValue(m, out var old))
            {
                for (int i = 0; i < 200; i++)
                {
                    var w = old + UnityEngine.Random.insideUnitSphere * 2.6f;
                    var q = w - Ball.Centre;
                    if (Ball.I.field.At(q) < 0.2f || Ball.I.field.MatAt(q) != m)
                        continue;
                    var cost = (w - old).magnitude + (w - P.Eye).magnitude * 0.3f;
                    if (cost < bd)
                    {
                        bd = cost;
                        best = w;
                    }
                }
                if (best != null)
                    return best;
                vein.Remove(m);
            }
            bool boots = E.Tier("boots") > 0;
            for (int i = 0; i < 260; i++)
            {
                var d = UnityEngine.Random.onUnitSphere;
                if (!boots)
                    d.y = UnityEngine.Random.Range(-0.78f, -0.42f);
                d.Normalize();
                for (float r = 8.4f; r > 2; r -= 0.35f)
                {
                    var q = d * r;
                    if (Ball.I.field.At(q) < 0.15f)
                        continue;
                    if (Ball.I.field.MatAt(q) != m)
                        continue;
                    var w = q + Ball.Centre;
                    var cover = 0f;
                    for (float k = r; k < 8.6f; k += 0.35f)
                        if (Ball.I.field.At(d * k) > 0)
                            cover++;
                    var cost = cover * 1.7f + (w - P.Body).magnitude * 0.35f + (boots ? 0 : Mathf.Max(0, w.y - 3.6f) * 6);
                    if (cost < bd)
                    {
                        bd = cost;
                        best = w;
                    }
                    break;
                }
            }
            return best;
        }

        /// <summary>Digs at one material for a while, gathers what falls.</summary>
        IEnumerator Mine(Mat m, float seconds)
        {
            var at = Seam(m);
            if (at == null)
            {
                Log("no " + m + " to be found");
                yield return Straps(4, 10);
                yield return Gather(4);
                yield break;
            }
            float end = S.stats.seconds + seconds + 10;
            int had = S.basket[(int)m];
            bool deep = m is Mat.Cable or Mat.Knot or Mat.Tape or Mat.Braid;
            yield return Burrow(at.Value, deep ? 1.7f : 2.2f, () => E.BasketCount >= E.BasketSize && !deep, deep ? 34 : 14);
            if (deep)
                end = S.stats.seconds + seconds;
            while (S.stats.seconds < end && Game.Playing && E.BasketCount < E.BasketSize && !Enough(Now))
            {
                for (float t = 0; t < 2.6f && Game.Playing; t += Time.deltaTime)
                {
                    var o =
                        at.Value
                        + (
                            Quaternion.AngleAxis(t * 200, (P.Eye - at.Value).normalized)
                            * Vector3.Cross(P.Eye - at.Value, Vector3.up + Vector3.right * 0.1f).normalized
                        ) * 0.55f;
                    Face(o, 16);
                    Controls.Bot.take = Hands.I.Says == Hands.Sign.Pull;
                    Controls.Bot.cut = !Controls.Bot.take;
                    Controls.Bot.move = Hands.I.HasAim && Hands.I.Aim.dist < 2.6f ? Vector2.zero : Vector2.up * 0.6f;
                    yield return null;
                }
                Idle();
                yield return Gather(2.2f);
                if (Ball.I.Raycast(P.Eye, (at.Value - P.Eye).normalized, 6, out var h) && h.mat == m)
                {
                    at = h.point - h.normal * 0.25f;
                    vein[m] = at.Value;
                }
                else
                {
                    var next = Seam(m);
                    if (next == null)
                        break;
                    if ((next.Value - P.Eye).magnitude > 3.2f)
                        yield return Burrow(next.Value, deep ? 1.7f : 2.2f, () => E.BasketCount >= E.BasketSize, deep ? 14 : 8);
                    at = next;
                }
            }
            yield return Gather(2.5f);
            if (S.basket[(int)m] == had && E.BasketCount < E.BasketSize)
            {
                stuck++;
                Log($"dug for {m} and got none, at {P.Feet}, wanted {at}");
            }
        }

        /// <summary>Gets to within reach of a point in the ball, cutting and digging whatever is in the way.</summary>
        IEnumerator Burrow(Vector3 to, float near, Func<bool> done, float limit)
        {
            if ((to - P.Eye).magnitude > 4.5f)
            {
                bool high = to.y > 4.4f && E.Tier("boots") > 0;
                if (high)
                    yield return Climb((to - Ball.Centre).normalized, 18);
                else
                {
                    yield return Down();
                    var flat = new Vector3(to.x, 0, to.z);
                    if (flat.magnitude < 0.5f)
                        flat = P.Feet;
                    var ground = flat.normalized * Mathf.Max(8.2f, flat.magnitude + 1.2f);
                    yield return Walk(ground, 0.9f, 18);
                }
            }
            float still = 0;
            var last = P.Feet;
            for (float t = 0; t < limit && !done() && Game.Playing; t += Time.deltaTime)
            {
                var d = to - P.Eye;
                if (d.magnitude < near)
                    break;
                var wobble = Vector3.Cross(d, P.Up + P.Forward * 0.2f).normalized * (Mathf.Sin(t * 5) * 0.35f) + P.Up * (Mathf.Cos(t * 4) * 0.3f);
                bool on = Face(to + wobble, 18);
                var h = Hands.I;
                bool close = h.HasAim && h.Aim.dist < 2.9f;
                var strap = h.AimStrap;
                Controls.Bot.take = strap != null && strap.cut || h.Says == Hands.Sign.Pull;
                Controls.Bot.cut = close && !Controls.Bot.take;
                Controls.Bot.move = new Vector2(Mathf.Sin(t * 2.3f) * 0.3f, close && h.Aim.dist < 1.2f ? 0 : 1);
                still += Time.deltaTime;
                if (still > 1.5f)
                {
                    if ((P.Feet - last).magnitude < 0.25f && !close)
                        Controls.Bot.jump = true;
                    last = P.Feet;
                    still = 0;
                }
                else
                    Controls.Bot.jump = false;
                yield return null;
            }
            Idle();
            yield return null;
        }

        /// <summary>Velcro on, and round the outside of the ball until it is underfoot at this direction from the centre.</summary>
        IEnumerator Climb(Vector3 dir, float limit)
        {
            if (!P.BootsOn)
            {
                var f = new Vector3(dir.x, 0, dir.z);
                if (f.magnitude < 0.2f)
                    f = new Vector3(P.Feet.x, 0, P.Feet.z);
                yield return Walk(f.normalized * 9.4f, 0.8f, 20);
                for (float t = 0; t < 2 && !P.BootsOn; t += Time.deltaTime)
                {
                    Controls.Bot.boots = t % 0.6f < 0.1f;
                    Face(Ball.Centre, 20);
                    Controls.Bot.move = Vector2.up * 0.6f;
                    yield return null;
                }
                Idle();
                if (!P.BootsOn)
                {
                    stuck++;
                    Log("boots did not stick at " + P.Feet);
                    yield break;
                }
            }
            float still = 0;
            var last = P.Feet;
            for (float t = 0; t < limit && Game.Playing && P.BootsOn; t += Time.deltaTime)
            {
                var r = (P.Body - Ball.Centre).normalized;
                if (Vector3.Angle(r, dir) < 6)
                    break;
                var go = Vector3.ProjectOnPlane(dir - r, P.Up).normalized;
                Face(P.Eye + go * 4 - P.Up * 0.8f, 16);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.sprint = true;
                still += Time.deltaTime;
                if (still > 0.9f)
                {
                    Controls.Bot.jump = (P.Feet - last).magnitude < 0.6f;
                    last = P.Feet;
                    still = 0;
                }
                yield return null;
            }
            Idle();
            yield return null;
        }

        /// <summary>Out of any hole, off the ball, back to the ground.</summary>
        IEnumerator Down()
        {
            if (!P.BootsOn && P.Feet.y < 1.5f && Ball.I.Depth(P.Body) < 1.2f)
                yield break;
            float t = 0;
            if (P.BootsOn || Ball.I.Depth(P.Body) > 0.5f)
            {
                var out2 = P.Forward;
                for (; t < 9 && Game.Playing && Ball.I.Depth(P.Body) > -0.2f; t += Time.deltaTime)
                {
                    var k = (int)(t / 1.6f);
                    Face(P.Eye + Quaternion.AngleAxis(k * 80, P.Up) * out2 * 3 + P.Up * 0.5f, 14);
                    Controls.Bot.move = Vector2.up;
                    Controls.Bot.sprint = true;
                    Controls.Bot.jump = t % 0.7f < 0.12f;
                    yield return null;
                }
                Idle();
                if (Ball.I.Depth(P.Body) > 0.3f && Game.Playing)
                {
                    stuck++;
                    Log($"could not climb out from {P.Feet - Ball.Centre}, {(P.Feet - Ball.Centre).magnitude:0.0} m from the middle, boots {P.BootsOn}");
                    P.Place(Town.DishSide(P.Feet), P.Yaw);
                    yield return Wait(4);
                    yield break;
                }
            }
            for (t = 0; t < 12 && Game.Playing && (P.BootsOn || P.Feet.y > 0.4f); t += Time.deltaTime)
            {
                var r = P.Body - Ball.Centre;
                var flat = new Vector3(r.x, 0, r.z);
                if (flat.magnitude < 0.3f)
                    flat = Vector3.forward;
                if (P.BootsOn && r.normalized.y < 0.35f)
                {
                    Controls.Bot.boots = t % 0.4f < 0.1f;
                    Controls.Bot.move = Vector2.up;
                }
                var go = Vector3.ProjectOnPlane(flat.normalized * 2 - Vector3.up * 3, P.Up).normalized;
                Face(P.Eye + go * 3, 14);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.sprint = true;
                yield return null;
            }
            Idle();
            if (P.Feet.y > 1 || P.BootsOn)
                P.Place(Town.DishSide(P.Feet), P.Yaw);
            yield return null;
        }

        // ---- special chores -----------------------------------------------------------------------------------------------------------------------------------
        IEnumerator RunOf(int n)
        {
            float t = 0;
            int cut = 0;
            var done = new HashSet<Strap>();
            while (cut < n && t < 40 && Game.Playing)
            {
                Strap best = null;
                float bd = 7;
                foreach (var s in Ball.I.straps.All)
                {
                    if (!s.on || s.cut || done.Contains(s))
                        continue;
                    var p = (Vector3)(s.at * 8.85f) + Ball.Centre;
                    if (p.y > 4.3f)
                        continue;
                    var d = (p - P.Eye).magnitude;
                    if (d < bd)
                    {
                        bd = d;
                        best = s;
                    }
                }
                if (best == null)
                {
                    yield return Straps(1, 6);
                    yield break;
                }
                var at = (Vector3)(best.at * 8.85f) + Ball.Centre;
                if (bd > 2.8f)
                {
                    var f = new Vector3(at.x, 0, at.z);
                    yield return Walk(f.normalized * (f.magnitude + 1.6f), 0.6f, 5);
                }
                for (float k = 0; k < 3 && best.on && !best.cut; k += Time.deltaTime)
                {
                    Controls.Bot.cut = Face(at, 20) && k % 0.5f < 0.35f; // a button that stays down does not begin the next strap
                    t += Time.deltaTime;
                    yield return null;
                }
                done.Add(best);
                if (best.cut)
                    cut++;
                Idle();
                yield return null;
            }
            yield return Straps(n + 4, 25);
            yield return Gather(5);
        }

        IEnumerator Fetch()
        {
            var at = Spots.I.Best(P.Eye, false);
            if (at == null)
            {
                if (E.Tier("can") > 0)
                {
                    yield return Listen();
                    at = Spots.I.Best(P.Eye, false);
                }
                if (at == null)
                {
                    yield return Earn(12);
                    yield break;
                }
            }
            yield return Burrow(at.Value, 1.9f, () => Hands.I.Carrying, 18);
            for (float t = 0; t < 12 && Game.Playing && !Hands.I.Carrying && S.pocket == ""; t += Time.deltaTime)
            {
                var o = Vector3.Cross(at.Value - P.Eye, P.Up).normalized * Mathf.Sin(t * 4) * 0.6f + P.Up * Mathf.Cos(t * 3) * 0.6f;
                bool use = Interactable.Current && Interactable.Prompt != null && Interactable.Prompt.StartsWith("Take");
                Face(use ? at.Value : at.Value + o, 18);
                Controls.Bot.take = Hands.I.AimStrap is { cut: true } || Hands.I.Says == Hands.Sign.Pull;
                Controls.Bot.cut = !use && !Controls.Bot.take;
                Controls.Bot.use = use && t % 0.4f < 0.1f;
                Controls.Bot.move = (at.Value - P.Eye).magnitude > 1.9f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            Idle();
            if (!Hands.I.Carrying && S.pocket == "")
            {
                stuck++;
                Log($"could not take the lost thing at {at - Ball.Centre} from {P.Feet}");
            }
            yield return null;
        }

        IEnumerator Listen()
        {
            var d = UnityEngine.Random.onUnitSphere;
            if (E.Tier("boots") == 0)
            {
                d.y = -0.5f;
            }
            var g = new Vector3(d.x, 0, d.z).normalized * 8.4f;
            yield return Down();
            yield return Walk(g, 1, 14);
            Hands.I.Select("can");
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                Face(Ball.Centre - Vector3.up * 4, 20);
                yield return null;
            }
            Controls.Bot.cut = true;
            yield return null;
            yield return null;
            Idle();
            yield return Wait(2);
            Hands.I.Select("auto");
        }

        IEnumerator BreakTin()
        {
            var at = Spots.I.Best(P.Eye, true);
            if (at == null)
            {
                if (E.Tier("can") == 0 && S.money >= 55)
                {
                    yield return Shop();
                }
                yield return E.Tier("can") > 0 ? Listen() : Earn(10);
                at = Spots.I.Best(P.Eye, true);
                if (at == null)
                    yield break;
            }
            int had = S.stats.tins;
            yield return Burrow(at.Value, 1.7f, () => false, 18);
            for (float t = 0; t < 12 && Game.Playing && S.stats.tins == had; t += Time.deltaTime)
            {
                var o = Vector3.Cross(at.Value - P.Eye, P.Up).normalized * Mathf.Sin(t * 4) * 0.4f + P.Up * Mathf.Cos(t * 3) * 0.4f;
                Face(at.Value + o, 18);
                Controls.Bot.cut = true;
                Controls.Bot.move = (at.Value - P.Eye).magnitude > 1.8f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            Idle();
            if (S.stats.tins == had)
            {
                stuck++;
                Log("could not break the tin at " + (at - Ball.Centre));
            }
            yield return Gather(5);
        }

        IEnumerator Fireworks(string rocket, Mat m)
        {
            if (E.Stock(rocket) == 0)
            {
                yield return Earn(12, Content.Item(rocket));
                yield break;
            }
            var at = Seam(m);
            if (at == null)
            {
                yield return Earn(8);
                yield break;
            }
            yield return Burrow(at.Value, 3, () => Hands.I.HasAim && Hands.I.Aim.mat == m && Hands.I.Aim.dist < 3, 25);
            Hands.I.Select(rocket);
            int had = S.stats.rockets;
            for (float t = 0; t < 4 && S.stats.rockets == had && Game.Playing; t += Time.deltaTime)
            {
                Face(at.Value, 20);
                Controls.Bot.cut = Hands.I.HasAim && Hands.I.Aim.dist < 3.8f && t % 0.5f < 0.1f;
                yield return null;
            }
            Idle();
            Hands.I.Select("auto");
            if (S.stats.rockets == had)
            {
                stuck++;
                Log("no place for a rocket");
                yield break;
            }
            for (float t = 0; t < 3.2f; t += Time.deltaTime)
            {
                Face(P.Eye + P.Up * 2 + P.Forward * 2, 20);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.jump = t % 0.6f < 0.1f;
                yield return null;
            }
            Idle();
            yield return Wait(3);
            yield return Gather(5);
        }

        IEnumerator PinOne()
        {
            if (E.Stock("pins") == 0)
            {
                yield return Earn(10, Content.Item("pins"));
                yield break;
            }
            var at = Seam(Mat.Hose) ?? Ball.Centre;
            yield return Burrow(at, 2.4f, () => false, 16);
            Hands.I.Select("pins");
            int had = S.pins.Count;
            for (float t = 0; t < 4 && S.pins.Count == had && Game.Playing; t += Time.deltaTime)
            {
                Face(at, 20);
                Controls.Bot.cut = t % 0.5f < 0.1f;
                yield return null;
            }
            Idle();
            Hands.I.Select("auto");
            if (S.pins.Count == had)
            {
                stuck++;
                Log("the pin would not hold");
            }
            yield return null;
        }

        IEnumerator Swat()
        {
            var m = Moths.I.Nearest(P.Eye);
            if (m == null)
            {
                yield return Earn(12);
                yield break;
            }
            yield return Down();
            for (float t = 0; t < 8 && Game.Playing; t += Time.deltaTime)
            {
                m = Moths.I.Nearest(P.Eye);
                if (m == null)
                    break;
                var d = m.Value - P.Eye;
                Face(m.Value, 25);
                Controls.Bot.move = d.magnitude > 1.8f ? Vector2.up : Vector2.zero;
                Controls.Bot.sprint = true;
                Controls.Bot.cut = d.magnitude < 3.2f;
                yield return null;
            }
            Idle();
            yield return null;
        }

        IEnumerator Leave()
        {
            for (float t = 0; t < 14 && Tower.Climbing; t += Time.deltaTime)
            {
                Controls.Bot.use = false;
                Controls.Bot.move = Vector2.up;
                yield return null;
            }
            Idle();
            if (!Tower.Up(P.Feet))
                yield return Down();
            yield return Walk(Cocoon.I.Choice() ?? Town.Gate, 1.6f, 30);
            yield return UseHere(() => S.finished || Tower.Climbing || Ending.I.Running, 12);
        }

        IEnumerator Silk()
        {
            var at = Seam(Mat.Silk);
            if (Guide.I.Target is { } way && (way - Ball.Centre).magnitude > 1)
                at = Ball.Centre + (way - Ball.Centre).normalized * 3.1f;
            bool inside = Ball.I.Depth(P.Body) > 5;
            if (!inside && at != null)
                yield return Burrow(at.Value, 2.4f, () => S.bands > 0 || Now?.deed != Deed.TouchSilk && Ball.I.Depth(P.Body) > 5, 40);
            for (float t = 0; t < 12 && Game.Playing && !S.finished; t += Time.deltaTime)
            {
                Face(Now?.deed == Deed.TouchSilk && at != null ? at.Value : Ball.Centre + Vector3.up * Mathf.Sin(t), 12);
                Controls.Bot.take = true;
                Controls.Bot.cut = Hands.I.HasAim && Hands.I.Aim.mat != Mat.Silk && Hands.I.Aim.dist < 2.5f;
                Controls.Bot.move = new Vector2(Mathf.Sin(t), 0.4f);
                yield return null;
            }
            Idle();
            yield return null;
        }
    }
}
#endif
