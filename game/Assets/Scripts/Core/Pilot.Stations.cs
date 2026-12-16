#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Checks and pictures of the places where the loop closes: barn, chute, Hank, gift shop, slack shack, cherry picker, diner, motel.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterStations()
        {
            All["barn"] = p => p.BarnTest();
            All["chute"] = p => p.ChuteTest();
            All["gift"] = p => p.GiftTest();
            All["slack"] = p => p.SlackTest();
            All["hank"] = p => p.DoorsTest();
            All["lift"] = p => p.LiftTest(30);
            All["lift20"] = p => p.LiftTest(20);
            All["lift60"] = p => p.LiftTest(60);
            All["lift120"] = p => p.LiftTest(120);
            All["liftlook"] = p => p.LiftLook();
            All["liftcall"] = p => p.LiftCall();
            All["keep"] = p => p.KeepTest();
        }

        IEnumerator Yard(params string[] open)
        {
            yield return Fresh();
            Hour(10);
            S.started = true;
            foreach (var o in open)
                S.unlocked.Add(o);
            S.chore = 8;
            S.choreOpen = false;
        }

        static Vector3 Of(string place, Vector3 local) => Town.Find(place).go.transform.TransformPoint(local);

        static void Load(int each, int kinds = 1)
        {
            for (int i = 0; i < kinds; i++)
                S.basket[i] = each;
        }

        /// <summary>Stands in front of something and looks at it.</summary>
        IEnumerator StandAt(Vector3 feet, Vector3 look)
        {
            feet.y = Mathf.Max(0, feet.y);
            P.Place(feet, 0);
            for (int i = 0; i < 30; i++)
            {
                Face(look, 60);
                yield return null;
            }
            Controls.Bot.look = Vector2.zero;
        }

        static IEnumerator Press()
        {
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Controls.Bot.use = false;
            yield return null;
        }

        IEnumerator Strip(string name, int n, float gap)
        {
            for (int i = 0; i < n; i++)
            {
                yield return Shot(name + "_" + i);
                yield return Wait(gap);
            }
        }

        static string PromptNow => Interactable.Current ? Interactable.Prompt ?? "" : "";

        // ---- the barn --------------------------------------------------------------------------------------------------------------------------
        IEnumerator BarnTest()
        {
            yield return Yard();
            var hopper = Of("barn", new Vector3(-2.2f, 1.0f, 3.1f));
            var stand = Of("barn", new Vector3(-2.2f, 0, 5.2f));
            yield return StandAt(stand, hopper);
            Check(PromptNow == "", "a closed barn does not buy");
            S.unlocked.Add("barn");
            yield return Wait(0.2f);
            Check(PromptNow.Contains("hungry"), "empty basket: " + PromptNow);
            yield return Press();
            Check(S.money == 0, "nothing for nothing");
            float balls = 0,
                value = 0,
                baskets = 0,
                earned = 0;
            void Did(Deed d, string what, float n)
            {
                if (d == Deed.SellBalls)
                    balls += n;
                if (d == Deed.SellValue)
                    value += n;
                if (d == Deed.SellBasket)
                    baskets += n;
            }
            void Money(float m, string why, Vector3? at) => earned += m;
            Bus.OnDid += Did;
            Bus.OnMoney += Money;
            Load(12);
            var want = E.BasketValue;
            yield return Wait(0.2f);
            Check(PromptNow == "Tip the basket ($" + want.ToString("0.00") + ")", "prompt: " + PromptNow);
            yield return Shot("barn_before");
            yield return Press();
            Check(Mathf.Abs(S.money - want) < 0.01f && E.BasketCount == 0, "paid at once " + S.money);
            Check(balls == 12 && Mathf.Abs(value - want) < 0.01f && Mathf.Abs(earned - want) < 0.01f, "deeds and money agree");
            Check(S.stats.baskets == 1 && baskets > 0, "counted the basket");
            Check(PromptNow == "", "no second sale while pouring");
            Game.I.Store();
            int lying = 0;
            foreach (var k in S.loose)
                lying += k;
            Check(lying == 0, "yarn in the air is not saved twice: " + lying);
            yield return Strip("barn_pour", 5, 0.22f);
            yield return Wait(1.2f);
            Check(Loose.I.All.TrueForAll(a => a.state != Loose.State.Pour), "everything has landed");
            S.items.Add("basket_4");
            int size = E.BasketSize;
            Load(size / 6, 6);
            want = E.BasketValue;
            var had = S.money;
            yield return Wait(1.0f);
            yield return Press();
            float t0 = 0;
            while (Loose.I.All.Exists(a => a.state == Loose.State.Pour) || t0 < 0.4f)
            {
                t0 += Time.deltaTime;
                yield return null;
                if (t0 > 6)
                    break;
            }
            Check(t0 < 2.4f, "a basket of " + size + " pours in " + t0.ToString("0.00") + " s");
            Check(Mathf.Abs(S.money - had - want) < 0.05f, "big sale " + (S.money - had));
            yield return Shot("barn_big");
            Film(Of("barn", new Vector3(0.4f, 2.2f, 8.2f)), Of("barn", new Vector3(0, 1.7f, 0)), 55);
            yield return Strip("barn_knit", 4, 1.3f);
            Film(Of("barn", new Vector3(-0.6f, 2.3f, 4.4f)), Of("barn", new Vector3(0.9f, 1.3f, 0)), 60);
            yield return Strip("barn_scarf", 3, 0.7f);
            Film(Of("barn", new Vector3(2.4f, 2.2f, 4.2f)), Of("barn", new Vector3(2.8f, 0.3f, 0.6f)), 60);
            yield return Shot("barn_pile");
            Give();
            had = S.money;
            var mats = new int[10];
            mats[1] = 5;
            mats[0] = 3;
            want = 5 * E.Price(Mat.Wool) + 3 * E.Price(Mat.Twine);
            var got = Barn.I.Deliver(mats, stand + Vector3.up);
            Check(Mathf.Abs(got - want) < 0.01f && Mathf.Abs(S.money - had - want) < 0.01f, "helpers are paid " + got);
            yield return Wait(0.3f);
            yield return Shot("barn_deliver");
            Check(Barn.I.Deliver(new int[10], stand) == 0, "an empty delivery pays nothing");
            // walking off and pausing in the middle
            Load(40);
            yield return Wait(1.5f);
            yield return StandAt(stand, hopper);
            yield return Press();
            Controls.Bot.move = new Vector2(0, -1);
            Controls.Bot.sprint = true;
            yield return Wait(0.6f);
            Ui.Open(Panel.Pause);
            yield return Wait(0.5f);
            Ui.Close();
            yield return Wait(2.5f);
            Idle();
            Check(E.BasketCount == 0 && Loose.I.All.TrueForAll(a => a.state != Loose.State.Pour), "walked off in the middle");
            yield return Wait(45);
            Film(Of("barn", new Vector3(0.4f, 2.2f, 8.2f)), Of("barn", new Vector3(0, 1.7f, 0)), 55);
            yield return Shot("barn_asleep");
            Give();
            var wall = Lib.Part(Barn.I.transform, "body").GetComponent<MeshFilter>().sharedMesh;
            var codes = wall.uv2;
            int knit = 0;
            foreach (var i in wall.triangles)
                if ((int)(codes[i].y * 8 + 0.01f) == Smith.Knit)
                    knit++;
            Check(knit == 0, "only one scarf, also after the ropes have come off: " + knit);
            var wallOn = Lib.Part(Barn.I.transform, "body").GetComponent<MeshFilter>();
            int Painted()
            {
                int k = 0;
                var m = wallOn.sharedMesh;
                var f = m.uv2;
                foreach (var i in m.triangles)
                    if ((int)(f[i].y * 8 + 0.01f) == Smith.Knit)
                        k++;
                return k;
            }
            var full = wallOn.sharedMesh.vertexCount;
            P.Place(new Vector3(-30, 0, 20), 90);
            yield return Wait(1);
            Check(Painted() == 0, $"from far away too, {full} points near, {wallOn.sharedMesh.vertexCount} far");
            Film(new Vector3(-6, 5, 18), Of("barn", new Vector3(0, 2, 0)), 30);
            yield return Shot("barn_far", false);
            Give();
            yield return StandAt(stand, hopper);
            yield return Wait(0.6f);
            Check(wallOn.sharedMesh.vertexCount == full && Painted() == 0, "and back");
            Bus.OnDid -= Did;
            Bus.OnMoney -= Money;
        }

        // ---- the chute -------------------------------------------------------------------------------------------------------------------------
        IEnumerator ChuteTest()
        {
            yield return Yard("barn", "hank", "shelf_1", "shelf_2", "shelf_3", "shelf_4");
            S.money = 500;
            Check(!Chute.I, "no chute yet");
            P.Place(Chute.At + new Vector3(-3.4f, 0, 2.6f), 125);
            Check(E.Buy(Content.Item("chute"), false), "bought the chute");
            Check(Chute.I, "there it is");
            yield return Wait(0.6f);
            yield return Shot("chute_rumble");
            yield return Wait(0.35f);
            yield return Strip("chute_pop", 4, 0.08f);
            yield return Wait(1.2f);
            var f = Chute.I.transform;
            Film(f.TransformPoint(1.6f, 1.9f, 2.6f), f.TransformPoint(0, 1.15f, -0.3f), 55);
            yield return Shot("chute_front");
            Film(f.TransformPoint(-2.6f, 1.5f, -0.4f), f.TransformPoint(0, 1.15f, -0.45f), 55);
            yield return Shot("chute_side");
            Film(f.TransformPoint(0.5f, 2.2f, 1.5f), f.TransformPoint(0, 0.8f, 0), 60);
            yield return Shot("chute_in");
            var exit = Of("barn", new Vector3(-5.5f, 0, 1.5f));
            Film(exit + new Vector3(-3.4f, 2.4f, -3.6f), exit + Vector3.up * 1.6f, 55);
            yield return Shot("chute_exit");
            Give();
            yield return StandAt(f.TransformPoint(0.2f, 0, 2.1f), f.TransformPoint(0, 0.95f, 0.1f));
            S.items.Add("basket_3");
            Load(40, 3);
            var want = E.BasketValue;
            var had = S.money;
            yield return Wait(0.2f);
            Check(PromptNow == "Feed it the basket ($" + want.ToString("0.00") + ")", "prompt: " + PromptNow);
            yield return Shot("chute_prompt");
            yield return Press();
            Check(Mathf.Abs(S.money - had - want) < 0.01f && E.BasketCount == 0, "chute pays " + (S.money - had));
            yield return Strip("chute_pour", 4, 0.3f);
            Film(f.TransformPoint(-2.9f, 1.9f, 1.9f), f.TransformPoint(0, 1.1f, -0.5f), 60);
            yield return Wait(0.35f);
            yield return Strip("chute_fwoomp", 10, 0.03f);
            Film(exit + new Vector3(-3.4f, 2.4f, -4.2f), exit + new Vector3(0, 1.4f, 0), 60);
            yield return Strip("chute_arrive", 14, 0.04f);
            Give();
            yield return Wait(1);
            Hour(20.6f);
            Film(f.TransformPoint(1.6f, 1.9f, 2.8f), f.TransformPoint(0, 1.15f, -0.3f), 55);
            yield return Shot("chute_night");
            Give();
        }

        // ---- the gift shop ---------------------------------------------------------------------------------------------------------------------
        static void Arms(string id)
        {
            var g = Lib.Make("curio_" + id);
            g.transform.position = P.BasketMouth;
            var c = g.AddComponent<Curio>();
            c.def = Content.Curio(id);
            Hands.I.Carry(c);
        }

        IEnumerator GiftTest()
        {
            yield return Yard("gift");
            var counter = Of("gift", new Vector3(-0.1f, 1.15f, 2.35f));
            yield return StandAt(Of("gift", new Vector3(-0.1f, 0, 4.0f)), Of("gift", new Vector3(0.55f, 1.2f, 2.25f)));
            Check(PromptNow == "Ring the bell", "bell: " + PromptNow);
            yield return Press();
            yield return Shot("gift_bell");
            yield return Wait(1.3f);
            int sold = 0;
            bool firsts = false;
            void Sold(CurioDef d, bool first)
            {
                sold++;
                firsts = first;
            }
            Bus.OnCurioSold += Sold;
            Arms("gnome");
            yield return StandAt(Of("gift", new Vector3(-0.1f, 0, 4.0f)), counter);
            var price = E.CurioPrice(Content.Curio("gnome"));
            Check(PromptNow == "Hand over the Garden Gnome ($" + price + ")", "prompt: " + PromptNow);
            yield return Shot("gift_carry");
            yield return Press();
            Check(!Hands.I.Carrying && S.pocket == "gnome", "safe in the pack until it is paid");
            yield return Strip("gift_deal", 12, 0.18f);
            yield return Wait(1.2f);
            Check(
                sold == 1 && firsts && S.museum.Contains("gnome") && S.pocket == "" && Mathf.Abs(S.money - price) < 0.01f && S.todayCurios == price,
                "first gnome: $" + S.money
            );
            Arms("gnome");
            yield return Wait(0.4f);
            Check(PromptNow.Contains("$" + Mathf.Round(price * 0.75f).ToString("0")), "again: " + PromptNow);
            yield return Press();
            yield return Wait(1.9f);
            yield return Shot("gift_again");
            yield return Wait(1.2f);
            Check(sold == 2 && !firsts && S.museum.Count == 1, "the second gnome goes in the box");
            S.items.Add("pack_1");
            S.pocket = "jukebox";
            yield return Wait(0.3f);
            Check(PromptNow.Contains("Jukebox"), "from the pack: " + PromptNow);
            yield return Press();
            yield return Wait(0.6f);
            yield return Shot("gift_pack");
            yield return Wait(0.3f);
            Ui.Open(Panel.Pause);
            yield return Wait(0.3f);
            Ui.Close();
            yield return Wait(2.6f);
            Check(S.pocket == "" && S.museum.Contains("jukebox"), "sold from the pack, with a pause in the middle");
            S.pocket = "canoe";
            Arms("anvil");
            yield return Wait(0.3f);
            yield return Press();
            yield return Wait(0.6f);
            Check(S.pocket == "canoe" && S.museum.Contains("anvil"), "full arms and a full pack: nothing gets lost");
            yield return Wait(2.6f);
            yield return Press();
            yield return Wait(3.2f);
            Check(S.pocket == "" && S.museum.Contains("canoe"), "then the one in the pack");
            Bus.OnCurioSold -= Sold;
            // a full museum, as it looks after loading
            foreach (var c in Content.Curios)
                if (!S.museum.Contains(c.id))
                    S.museum.Add(c.id);
            var save = JsonUtility.ToJson(S);
            GiftShop.I.enabled = false;
            Destroy(GiftShop.I);
            yield return null;
            foreach (Transform t in Town.Find("gift").go.transform)
                if (t.name.StartsWith("Museum"))
                    Destroy(t.gameObject);
            foreach (var i in Town.Find("gift").go.GetComponents<Interactable>())
                Destroy(i);
            yield return null;
            var fresh = Town.Find("gift").go.AddComponent<GiftShop>();
            fresh.Place = Town.Find("gift");
            yield return Wait(0.3f);
            Film(Of("gift", new Vector3(0, 2.0f, 1.9f)), Of("gift", new Vector3(0, 2.05f, -2.3f)), 88);
            yield return Shot("gift_museum", false);
            Film(Of("gift", new Vector3(-1.4f, 2.2f, 0.4f)), Of("gift", new Vector3(-1.5f, 2.1f, -2.3f)), 66);
            yield return Shot("gift_shelf", false);
            Give();
            yield return StandAt(Of("gift", new Vector3(1.4f, 0.1f, 0.4f)), Of("gift", new Vector3(1.35f, 2.35f, -2.28f)));
            yield return Wait(0.8f);
            Check(PromptNow.Length > 10, "museum line: " + PromptNow);
            yield return Shot("gift_line");
            yield return Press();
            yield return Shot("gift_poke");
            Hour(20.5f);
            yield return Wait(0.3f);
            yield return Shot("gift_night");
        }

        // ---- the slack shack ---------------------------------------------------------------------------------------------------------------------
        IEnumerator Stops(int n, float at, float limit = 12)
        {
            int had = SlackShack.I.Stops;
            for (float t = 0; t < limit && SlackShack.I.Cranking && SlackShack.I.Stops < had + n; t += Time.deltaTime)
            {
                Controls.Bot.use = Mathf.Abs(SlackShack.I.Needle - at) < 7;
                yield return null;
                Controls.Bot.use = false;
                yield return null;
            }
        }

        IEnumerator SlackTest()
        {
            yield return Yard("slack");
            var crank = Of("slack", new Vector3(0.18f, 1.45f, 1.9f));
            var stand = Of("slack", new Vector3(0.9f, 0, 4.2f));
            S.tension = 5;
            yield return StandAt(stand, crank);
            Check(PromptNow.Contains("Plenty"), "loose ball: " + PromptNow);
            yield return Press();
            Check(!SlackShack.I.Cranking, "nothing to crank");
            yield return Wait(0.8f);
            S.tension = 96;
            yield return Wait(0.6f);
            yield return Shot("slack_prompt");
            yield return Press();
            Check(SlackShack.I.Cranking, "at the crank");
            yield return Wait(0.3f);
            yield return Shot("slack_step");
            yield return Wait(0.7f);
            yield return Shot("slack_sweep");
            var had = S.tension;
            yield return Stops(1, SlackShack.Sweet);
            Check(SlackShack.I.Stops == 1 && S.tension < had - 17, "first stop: " + S.tension);
            yield return Strip("slack_good", 3, 0.12f);
            yield return Wait(0.6f);
            had = S.tension;
            for (float t = 0; t < 5; t += Time.deltaTime)
            {
                if (SlackShack.I.Needle > 120)
                {
                    yield return Press();
                    break;
                }
                yield return null;
            }
            yield return Wait(0.1f);
            yield return Shot("slack_miss");
            Check(SlackShack.I.Stops == 1 && S.tension > had + 1 && S.tension < had + 4, "a miss costs two points: " + S.tension);
            yield return Stops(2, SlackShack.Sweet, 20);
            yield return Wait(0.15f);
            yield return Strip("slack_done", 3, 0.25f);
            yield return Wait(1.4f);
            Check(!SlackShack.I.Cranking && S.tension < 15, "relaxed: " + S.tension);
            Check(S.ribbons.Contains("calm"), "cool hand");
            yield return Shot("slack_after");
            Check(!P.Frozen && !Hands.I.Stow, "the player is free again");
            // let go with the pause button, by walking away, and by going to bed
            S.tension = 80;
            yield return Wait(0.5f);
            yield return Press();
            yield return Wait(1);
            Controls.Bot.pause = true;
            yield return null;
            yield return null;
            Controls.Bot.pause = false;
            yield return Wait(0.8f);
            Check(!SlackShack.I.Cranking && Ui.Now == Panel.None, "pause lets go");
            yield return Press();
            yield return Wait(1.2f);
            Controls.Bot.move = new Vector2(0, -1);
            yield return Wait(0.8f);
            Idle();
            Check(!SlackShack.I.Cranking, "walking lets go");
            yield return StandAt(stand, crank);
            yield return Press();
            yield return Wait(1);
            Ui.Open(Panel.Pause);
            yield return Wait(0.5f);
            yield return Shot("slack_paused");
            Ui.Close();
            yield return Wait(0.3f);
            Check(SlackShack.I.Cranking, "a pause in the middle is only a pause");
            S.tension = 99.9f;
            Tension.I.Begin();
            yield return Wait(1.0f);
            Check(!SlackShack.I.Cranking, "a snapback throws the player off the crank");
            yield return Shot("slack_snap");
        }

        // ---- quitting in the middle of everything ------------------------------------------------------------------------------------------------------
        IEnumerator KeepTest()
        {
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "big-tangle-stations-test");
            System.IO.Directory.CreateDirectory(folder);
            foreach (var f in new[] { "save.json", "save.json.old", "save.json.new" })
                System.IO.File.Delete(System.IO.Path.Combine(folder, f));
            SaveFile.Folder = folder;
            SaveFile.Disabled = false;
            IEnumerator Again()
            {
                Game.Load(Game.Begin.Continue);
                yield return null;
                yield return null;
                while (!Game.I || !Game.I.Ready)
                    yield return null;
                Hook();
                Controls.BotOn = true;
                Controls.Bot = default;
                Ui.Fade(0, 0.1f);
                yield return Wait(0.5f);
            }
            yield return Yard("barn", "gift", "hank", "slack", "lift", "shelf_1", "shelf_2", "shelf_3", "shelf_4");
            S.items.Add("chute");
            S.money = 10;
            Load(20, 3);
            var want = 10 + E.BasketValue;
            yield return StandAt(Of("barn", new Vector3(-2.2f, 0, 5.2f)), Of("barn", new Vector3(-2.2f, 1.0f, 3.1f)));
            yield return Press();
            yield return Wait(0.3f);
            Game.I.Store();
            yield return Again();
            int lying = 0;
            foreach (var k in S.loose)
                lying += k;
            Check(Mathf.Abs(S.money - want) < 0.01f && E.BasketCount == 0 && lying == 0, "quit in the middle of a pour: paid once, " + S.money);
            Check(Chute.I, "the chute is there after loading");
            Check(Barn.I && SlackShack.I && Lift.I && GiftShop.I && HankShop.I, "every station is back");
            Check(Lift.I.Parked, "the lift starts parked");
            yield return Wait(0.5f);
            Film(Chute.I.transform.TransformPoint(1.6f, 1.9f, 2.6f), Chute.I.transform.TransformPoint(0, 1.15f, -0.3f), 55);
            yield return Shot("keep_chute", false);
            Give();
            Arms("gnome");
            yield return StandAt(Of("gift", new Vector3(-0.1f, 0, 4.0f)), Of("gift", new Vector3(-0.1f, 1.15f, 2.35f)));
            Game.I.Store();
            yield return Again();
            Check(!Hands.I.Carrying && Curio.Loose.Exists(c => c.def?.id == "gnome"), "quit with full arms: the gnome lies in the yard");
            foreach (var c in Curio.Loose.ToArray())
                Destroy(c.gameObject);
            yield return null;
            S.money = 0;
            Arms("gnome");
            yield return StandAt(Of("gift", new Vector3(-0.1f, 0, 4.0f)), Of("gift", new Vector3(-0.1f, 1.15f, 2.35f)));
            yield return Press();
            yield return Wait(0.3f);
            Game.I.Store();
            yield return Again();
            Check(
                S.money > 0 && S.museum.Contains("gnome") && S.pocket == "" || S.money == 0 && S.pocket == "gnome" && !S.museum.Contains("gnome"),
                $"quit during the deal: money {S.money}, pack '{S.pocket}', museum {S.museum.Count}, lying {Curio.Loose.Count}"
            );
            Check(Curio.Loose.Count == 0, "no second gnome");
            S.tension = 80;
            yield return StandAt(Of("slack", new Vector3(0.9f, 0, 4.2f)), Of("slack", new Vector3(0.18f, 1.45f, 1.9f)));
            yield return Press();
            yield return Wait(1);
            Check(SlackShack.I.Cranking, "cranking");
            Game.I.Store();
            yield return Again();
            Check(!SlackShack.I.Cranking && !Hands.I.Stow && !P.Frozen, "quit at the crank: standing there with free hands");
            yield return Shot("keep_slack");
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            yield return Wait(0.2f);
            yield return Ride(() => Vector3.up, 4, new List<string>());
            Game.I.Store();
            yield return Again();
            yield return Wait(2);
            Check(P.Feet.y < 0.6f && Lift.I.Parked, "quit on the platform: back on the ground " + P.Feet);
            yield return Shot("keep_lift");
            SaveFile.Delete();
            SaveFile.Disabled = true;
            SaveFile.Folder = null;
        }

        // ---- Hank, the diner, the motel --------------------------------------------------------------------------------------------------------------
        IEnumerator DoorsTest()
        {
            yield return Yard("hank");
            yield return StandAt(Of("hank", new Vector3(1.7f, 0, 3.4f)), Of("hank", new Vector3(1.75f, 1.05f, 1.35f)));
            Check(PromptNow == "Ring for Hank", "Hank: " + PromptNow);
            yield return Shot("hank_counter");
            yield return Press();
            yield return Wait(0.6f);
            Check(Ui.Now == Panel.Shop, "the shop opens");
            Ui.Close();
            yield return Wait(0.5f);
            S.unlocked.Add("shelf_1");
            yield return Wait(0.1f);
            Check(PromptNow.Contains("new"), "a new shelf: " + PromptNow);
            yield return Press();
            yield return Wait(0.6f);
            Ui.Close();
            yield return Wait(0.5f);
            Check(PromptNow == "Ring for Hank", "seen it");
            yield return Press();
            Ui.Open(Panel.Pause);
            yield return Wait(0.6f);
            Check(Ui.Now == Panel.Pause, "pausing calls it off");
            Ui.Close();
            string said = "";
            void Say(Speaker w, string t) => said = t;
            string note = "";
            void Note(string t) => note = t;
            Bus.OnSay += Say;
            Bus.OnNote += Note;
            yield return StandAt(Of("diner", new Vector3(1.72f, 0, 4.4f)), Of("diner", new Vector3(1.72f, 1.35f, 1.55f)));
            Check(PromptNow.Contains("breakfast"), "diner: " + PromptNow);
            yield return Press();
            yield return Wait(0.8f);
            Check(said != "" && note == "", "hungry: " + said);
            yield return Shot("diner_door");
            E.AddPerk("stack");
            E.AddPerk("stack");
            E.AddPerk("pie");
            yield return Wait(2);
            yield return Press();
            yield return Wait(0.8f);
            Check(note.Contains("Short Stack x2, Cherry Pie"), note);
            Vector3 Door(int i) => Of("motel", new Vector3(8.45f - (i - 1) * 2.55f - 0.48f, 1.3f, 1.0f));
            Vector3 Front(int i) => Of("motel", new Vector3(8.45f - (i - 1) * 2.55f - 0.7f, 0.2f, 3.0f));
            yield return StandAt(Front(1), Door(1));
            Check(PromptNow == "Check-in is at five", "motel by day: " + PromptNow);
            yield return Press();
            Check(!Game.I.Scene, "no sleeping before five");
            yield return Shot("motel_day");
            for (int i = 2; i <= 5; i++)
            {
                yield return StandAt(Front(i), Door(i));
                Check(PromptNow.StartsWith("Knock"), "door " + i + ": " + PromptNow);
                said = "";
                yield return Press();
                yield return Wait(1.1f);
                Check(said.StartsWith("Room " + i), said);
                yield return Shot("motel_" + i);
                if (i == 5)
                {
                    yield return Wait(2);
                    yield return Press();
                    yield return Wait(1.1f);
                    Check(said.Contains("porch lamp"), "the second knock says something else");
                }
            }
            Hour(17.2f);
            yield return StandAt(Front(1), Door(1));
            yield return Wait(0.5f);
            Check(PromptNow == "Call it a day", "evening: " + PromptNow);
            yield return Shot("motel_evening");
            Controls.Bot.use = true;
            yield return Wait(0.35f);
            Check(!Game.I.Scene, "a tap is not enough");
            yield return Shot("motel_hold");
            yield return Wait(0.5f);
            Controls.Bot.use = false;
            Check(Game.I.Scene, "good night");
            yield return Wait(0.3f);
            yield return Shot("motel_sleep");
            yield return Wait(5);
            Check(Ui.Now == Panel.PaySlip, "the pay slip comes");
            Ui.Close();
            yield return Wait(3);
            if (Ui.Now != Panel.None)
                Ui.Close();
            yield return Wait(2);
            Check(S.day == 2, "a new day");
            Hour(20.8f);
            yield return StandAt(Of("motel", new Vector3(5, 0, 12)), Of("motel", new Vector3(5, 3, 0)));
            yield return Wait(0.5f);
            yield return Shot("motel_night");
            Bus.OnSay -= Say;
            Bus.OnNote -= Note;
        }

        // ---- the cherry picker --------------------------------------------------------------------------------------------------------------------------
        static Vector3 OnDeck => Quaternion.Inverse(Lift.I.DeckTurn) * (P.Feet - Lift.I.Deck);

        /// <summary>Holds the button and looks somewhere for a while. Returns false when the rider fell, sank or was pushed off.</summary>
        IEnumerator Ride(System.Func<Vector3> look, float seconds, List<string> bad, System.Func<bool> until = null)
        {
            for (float t = 0; t < seconds && (until == null || !until()); t += Time.deltaTime)
            {
                Face(P.Eye + look() * 5, 12);
                Controls.Bot.use = true;
                yield return null;
                var q = OnDeck;
                if (
                    bad.Count < 6
                    && (
                        !Lift.I.Riding
                        || q.y < -0.08f
                        || q.y > 0.12f
                        || Mathf.Abs(q.x) > Lift.Half - Player.Radius + 0.06f
                        || Mathf.Abs(q.z) > Lift.Half - Player.Radius + 0.06f
                    )
                )
                    bad.Add($"t {t:0.00} at {q} riding {Lift.I.Riding} deck {Lift.I.Deck}");
                if (bad.Count < 6 && Ball.I.Depth(Lift.I.Deck) > -0.5f)
                    bad.Add("deck in the ball " + Lift.I.Deck);
            }
            Controls.Bot.use = false;
            Controls.Bot.look = Vector2.zero;
        }

        IEnumerator LiftTest(int fps)
        {
            Time.captureFramerate = fps;
            yield return Yard("lift");
            S.chore = 4;
            var f = Town.Find("lift").go.transform;
            var bad = new List<string>();
            int tops = 0;
            void Did(Deed d, string a, float n)
            {
                if (d == Deed.RideLift)
                    tops++;
            }
            Bus.OnDid += Did;
            Vector3 Away()
            {
                var d = Lift.I.Deck;
                d.y = 0;
                return d.normalized;
            }
            Check(Lift.I.Parked, "parked");
            P.Place(Away() * 11.6f, 0);
            for (int i = 0; i < 20; i++)
            {
                Face(Lift.I.Deck + Vector3.up * 1.2f, 60);
                yield return null;
            }
            for (float t = 0; t < 3 && !(Lift.I.Riding && Mathf.Abs(OnDeck.z) < 0.3f); t += Time.deltaTime)
            {
                Face(Lift.I.Deck + Vector3.up * 1.2f, 30);
                Controls.Bot.move = Vector2.up;
                yield return null;
            }
            Idle();
            yield return Wait(0.3f);
            Check(Lift.I.Riding, "walked aboard " + OnDeck);
            Check(PromptNow.StartsWith("Hold"), "prompt: " + PromptNow);
            yield return Ride(() => Vector3.up, 12, bad, () => Lift.I.AtTop);
            Check(Lift.I.AtTop, "reached the top, floor at " + Lift.I.Deck.y.ToString("0.0"));
            yield return Wait(1.2f);
            Check(tops > 0, "the chore knows");
            foreach (var b in bad)
                Fail("up: " + b);
            bad.Clear();
            var ahead = -Away();
            yield return Ride(() => ahead, 12, bad, () => Vector3.Dot(Lift.I.Deck, ahead) > 5);
            Check(Vector3.Dot(Lift.I.Deck, ahead) > 5, "over the top to the other side " + Lift.I.Deck);
            foreach (var b in bad)
                Fail("over: " + b);
            bad.Clear();
            yield return Ride(() => Vector3.down, 12, bad, () => Lift.I.Deck.y < 0.6f);
            Check(Lift.I.Deck.y < 0.8f, "down the other side " + Lift.I.Deck.y);
            foreach (var b in bad)
                Fail("down: " + b);
            bad.Clear();
            yield return Ride(() => Vector3.up, 3, bad, () => Lift.I.Deck.y > 7);
            var turned = 0f;
            var last = Mathf.Atan2(Lift.I.Deck.x, Lift.I.Deck.z) * Mathf.Rad2Deg;
            for (int k = 0; k < 30; k++)
            {
                yield return Ride(() => Vector3.Cross(Vector3.up, Away()), 0.25f, bad);
                var now = Mathf.Atan2(Lift.I.Deck.x, Lift.I.Deck.z) * Mathf.Rad2Deg;
                turned += Mathf.Abs(Mathf.DeltaAngle(last, now));
                last = now;
            }
            Check(turned > 80, "round the ball: " + turned.ToString("0") + " degrees");
            foreach (var b in bad)
                Fail("round: " + b);
            bad.Clear();
            // wild riding: look in a new direction all the time, walk and jump on board
            var rnd = new System.Random(5);
            for (int k = 0; k < 14; k++)
            {
                var d = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f).normalized;
                for (float t = 0; t < 0.9f; t += Time.deltaTime)
                {
                    Face(P.Eye + d * 5, 25);
                    Controls.Bot.use = k % 5 != 4;
                    Controls.Bot.move = k % 3 == 1 ? new Vector2(Mathf.Sin(t * 9), Mathf.Cos(t * 7)) * 0.7f : Vector2.zero;
                    yield return null;
                    var q = OnDeck;
                    if (bad.Count < 6 && (q.y < -0.1f || Mathf.Abs(q.x) > Lift.Half || Mathf.Abs(q.z) > Lift.Half))
                        bad.Add($"wild {k} at {q}");
                }
            }
            Idle();
            foreach (var b in bad)
                Fail(b);
            bad.Clear();
            Check(Lift.I.Riding, "still aboard");
            // jump over the railing high up, get back on, walk off over the gate at the foot of the ball, and it comes home by itself
            yield return Ride(() => Vector3.down, 9, bad, () => Lift.I.Deck.y < 5);
            yield return Ride(() => Vector3.up, 4, bad, () => Lift.I.Deck.y > 4);
            yield return Wait(0.6f);
            var over = Vector3.Cross(Vector3.up, Away());
            for (float t = 0; t < 2.5f && Lift.I.Riding; t += Time.deltaTime)
            {
                Face(P.Eye + over * 5, 30);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.jump = t > 0.4f && t < 1;
                yield return null;
            }
            Idle();
            Check(!Lift.I.Riding, "jumped over the railing " + OnDeck);
            yield return Wait(1.5f);
            Check(P.Feet.y < 0.05f && P.Grounded, "landed on the ground " + P.Feet);
            P.Place(Lift.I.Deck + Vector3.up * 0.1f, 0);
            yield return Wait(0.3f);
            Check(Lift.I.Riding, "back on");
            yield return Ride(() => Vector3.down, 9, bad, () => Lift.I.Deck.y < 0.42f);
            yield return Wait(0.6f);
            if (fps == 30)
            {
                for (int i = 0; i < 20; i++)
                {
                    Face(P.Eye - Away() * 2 + Vector3.down * 1.5f, 60);
                    yield return null;
                }
                yield return Shot("lift_foot");
            }
            var gate = -Away();
            for (float t = 0; t < 1.5f && Lift.I.Riding; t += Time.deltaTime)
            {
                Face(P.Eye + gate * 5, 30);
                Controls.Bot.move = Vector2.up;
                yield return null;
            }
            Idle();
            Check(!Lift.I.Riding, "walked off at the foot of the ball " + OnDeck);
            P.Place(Away() * -14, 0);
            yield return Wait(1);
            Check(!Lift.I.Parked, "still where it was");
            yield return Wait(16);
            Check(Lift.I.Parked, "came home by itself " + Lift.I.Deck);
            Lift.I.enabled = true;
            P.Place(Town.Find("lift").go.transform.TransformPoint(0.5f, 0, -2.6f), 0);
            bad.Clear();
            Bus.OnDid -= Did;
            Time.captureFramerate = 30;
        }

        /// <summary>The call button, a player in the way, and a save in the middle of a ride.</summary>
        IEnumerator LiftCall()
        {
            yield return Yard("lift");
            var bad = new List<string>();
            var truck = Town.Find("lift").go.transform;
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            yield return Wait(0.2f);
            yield return Ride(() => Vector3.up, 4, bad);
            Check(Lift.I.Deck.y > 8, "up there " + Lift.I.Deck.y);
            var aside = truck.TransformPoint(0.55f, 0, -2.4f);
            yield return StandAt(aside, truck.TransformPoint(0.55f, 1.02f, -0.95f));
            Check(PromptNow == "Bring the platform down", "button: " + PromptNow);
            yield return Shot("lift_button");
            yield return Press();
            yield return Wait(0.2f);
            Check(PromptNow == "It's on its way", "after the button: " + PromptNow);
            float t = 0;
            while (!Lift.I.Parked && t < 25)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Check(Lift.I.Parked, "parked after " + t.ToString("0.0") + " s");
            yield return Wait(0.5f);
            yield return Shot("lift_called");
            // all the way round: never on the chute, never in a fence, and always with room to step on
            S.items.Add("chute");
            Chute.Build(Town.Find("barn").go.transform, false);
            for (int k = 0; k < 8; k++)
            {
                var way = Quaternion.Euler(0, 22 + k * 47, 0) * Vector3.forward;
                P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
                yield return Wait(0.15f);
                yield return Ride(() => Vector3.up, 0.8f, bad);
                P.Place(way * 11.2f, 0);
                yield return Wait(0.1f);
                Lift.I.Call();
                t = 0;
                while (!Lift.I.Parked && t < 30)
                {
                    t += Time.deltaTime;
                    yield return null;
                }
                yield return Wait(0.6f);
                var deck = Lift.I.Deck;
                var mid = deck + Vector3.up;
                string hit = "";
                foreach (var c in Physics.OverlapBox(mid * 0.97f, new Vector3(1.0f, 0.5f, 1.2f), Lift.I.DeckTurn, 1 << Layers.Solid))
                    if (!c.transform.IsChildOf(truck) && !c.transform.root.name.StartsWith("Cherry") && c.transform.parent?.name is not ("Deck" or "Gate"))
                        hit += c.name + " ";
                Check(
                    Lift.I.Parked && hit == "",
                    $"parking place {k}, asked {22 + k * 47}, got {Mathf.Atan2(deck.x, deck.z) * Mathf.Rad2Deg:0}, {t:0.0} s {hit}"
                );
                P.Place(new Vector3(deck.x, 0, deck.z).normalized * 11.6f, 0);
                for (t = 0; t < 2 && !(Lift.I.Riding && Mathf.Abs(OnDeck.z) < 0.5f); t += Time.deltaTime)
                {
                    Face(Lift.I.Deck + Vector3.up * 1.2f, 40);
                    Controls.Bot.move = Vector2.up;
                    yield return null;
                }
                Idle();
                Check(Lift.I.Riding, "stepped on there");
                if (k is 2 or 5)
                {
                    var dn = new Vector3(deck.x, 0, deck.z).normalized;
                    Film(dn * 8.5f + Vector3.Cross(Vector3.up, dn) * 5 + Vector3.up * 3, deck + Vector3.up * 0.7f, 62);
                    yield return Shot("lift_park_" + k, false);
                    Give();
                }
            }
            // from the other side of the ball, with somebody standing on the ring
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            yield return Wait(0.2f);
            yield return Ride(() => Vector3.up, 2, bad);
            var d = Lift.I.Deck;
            d.y = 0;
            d = d.normalized;
            var side = Vector3.Cross(Vector3.up, d);
            P.Place(side * 13.2f, 0);
            yield return Wait(0.1f);
            Lift.I.Call();
            yield return Wait(2.5f);
            var on = Vector3.Slerp(truck.position, side * Lift.Ring, 0.6f);
            Log($"truck {truck.position} to {side * Lift.Ring}, player {on}");
            P.Place(new Vector3(on.x, 0, on.z), 0);
            var was = P.Feet;
            yield return Wait(8);
            Check((P.Feet - was).magnitude < 0.6f, "the truck does not push anybody around " + (P.Feet - was));
            bool held = !Lift.I.Parked;
            P.Place(side * 8 + d * -8, 0);
            t = 0;
            while (!Lift.I.Parked && t < 30)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Check(Lift.I.Parked, "then it goes on, held up: " + held + ", " + t.ToString("0.0") + " s");
            Check(Vector3.Angle(side, new Vector3(Lift.I.Deck.x, 0, Lift.I.Deck.z)) < 20, "and parks where it was called " + Lift.I.Deck);
            // someone underneath
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            yield return Wait(0.2f);
            yield return Ride(() => Vector3.up, 3, bad);
            d = Lift.I.Deck;
            d.y = 0;
            P.Place(d.normalized * 13.6f, 0);
            yield return Wait(0.1f);
            Lift.I.Call();
            for (t = 0; t < 14; t += Time.deltaTime)
            {
                if (P.Feet.y > 0.5f || P.Feet.y < -0.1f)
                {
                    Fail("squeezed by the platform: " + P.Feet);
                    break;
                }
                yield return null;
            }
            yield return Shot("lift_under_me");
            P.Place(Vector3.forward * -14, 0);
            t = 0;
            while (!Lift.I.Parked && t < 30)
            {
                t += Time.deltaTime;
                yield return null;
            }
            Check(Lift.I.Parked, "down after the player stepped aside");
            // going to bed while the platform is up: next morning it is back by itself
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            yield return Wait(0.2f);
            yield return Ride(() => Vector3.up, 3, bad);
            yield return Wait(0.2f);
            Ui.Open(Panel.Pause);
            yield return null;
            var hung = Lift.I.Deck;
            yield return Wait(0.5f);
            Check((Lift.I.Deck - hung).magnitude < 0.3f && Lift.I.Riding, "a pause holds the platform");
            Ui.Close();
            yield return Wait(0.3f);
            P.BootsOn = false;
            Check(Lift.I.Riding, "still aboard after the pause");
            foreach (var b in bad)
                Fail(b);
            int plate = 0;
            foreach (var f in GameObject.Find("Cherry picker arms").GetComponentsInChildren<MeshFilter>())
                if (f.name == "platform")
                {
                    var v = f.sharedMesh.vertices;
                    foreach (var i in f.sharedMesh.triangles)
                        if (v[i].z > 0.755f && v[i].y > 0.1f && v[i].y < 0.35f)
                            plate++;
                }
            Check(plate == 0, "only one gate, also after the ropes have come off: " + plate);
        }

        IEnumerator LiftLook()
        {
            yield return Yard("lift");
            var bad = new List<string>();
            Vector3 Away()
            {
                var d = Lift.I.Deck;
                d.y = 0;
                return d.normalized;
            }
            var d0 = Away();
            var side = Vector3.Cross(Vector3.up, d0);
            IEnumerator Wide(string n)
            {
                var d = Away();
                var s = Vector3.Cross(Vector3.up, d);
                Film(d * 17 + s * 24 + Vector3.up * 11, d * 11 + Vector3.up * 8.5f, 58);
                yield return Shot(n, false);
                Give();
            }
            Film(d0 * 9.6f + side * 4.2f + Vector3.up * 2.1f, d0 * 15 + Vector3.up * 1.2f, 62);
            yield return Shot("lift_parked", false);
            Film(d0 * 21 + side * 6 + Vector3.up * 3, d0 * 15 + Vector3.up * 2f, 62);
            yield return Shot("lift_behind", false);
            Give();
            yield return Wide("lift_wide_0");
            P.Place(Lift.I.Deck + Vector3.up * 0.05f, 0);
            for (int i = 0; i < 20; i++)
            {
                Face(Ball.Centre, 60);
                yield return null;
            }
            yield return Wait(0.3f);
            yield return Shot("lift_ride_0");
            yield return Ride(() => Vector3.up, 2.2f, bad);
            yield return Shot("lift_ride_1");
            yield return Wide("lift_wide_1");
            yield return Ride(() => Vector3.up, 1.6f, bad);
            for (int i = 0; i < 30; i++)
            {
                Face(Ball.Centre, 20);
                yield return null;
            }
            yield return Shot("lift_ride_2");
            yield return Wide("lift_wide_2");
            yield return Ride(() => Vector3.up, 1.6f, bad);
            yield return Wide("lift_wide_3");
            yield return Ride(() => Vector3.up, 8, bad, () => Lift.I.AtTop);
            yield return Wait(0.5f);
            P.Pitch = 60;
            yield return Shot("lift_ride_top");
            yield return Wide("lift_wide_4");
            var ahead = -Away();
            yield return Ride(() => ahead, 2.4f, bad);
            yield return Wide("lift_wide_5");
            yield return Ride(() => ahead, 1.2f, bad);
            yield return Wide("lift_wide_6");
            yield return Ride(() => ahead, 2.5f, bad);
            yield return Wide("lift_wide_7");
            yield return Ride(() => Vector3.down, 2.5f, bad);
            yield return Wide("lift_wide_8");
            yield return Shot("lift_ride_3");
            yield return Ride(() => Vector3.down, 6, bad, () => Lift.I.Deck.y < 0.5f);
            yield return Wide("lift_wide_9");
            for (int i = 0; i < 30; i++)
            {
                Face(Ball.Centre, 20);
                yield return null;
            }
            yield return Shot("lift_ride_low");
            var d1 = Away();
            Film(d1 * 5 + Vector3.Cross(Vector3.up, d1) * 8 + Vector3.up * 3, d1 * 12 + Vector3.up * 2, 60);
            yield return Shot("lift_under", false);
            Give();
            foreach (var b in bad)
                Fail(b);
        }
    }
}
#endif
