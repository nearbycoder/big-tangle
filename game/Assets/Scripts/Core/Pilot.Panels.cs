#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void PanelScenarios()
        {
            All["goods"] = p => p.GoodsWall();
            All["shop"] = p => p.ShopTest();
            All["hire"] = p => p.HireTest();
            All["breakfast"] = p => p.BreakfastTest();
            All["payslip"] = p => p.PaySlipTest();
            All["postcard"] = p => p.PostcardTest();
            All["book"] = p => p.BookTest();
            All["panelsizes"] = p => p.SizesTest();
            All["panelkeys"] = p => p.KeysTest();
            All["panelstress"] = p => p.StressTest();
        }

        /// <summary>Every model that a panel can show, on one wall.</summary>
        IEnumerator GoodsWall()
        {
            yield return Fresh();
            Film(new Vector3(0, 30, -60), new Vector3(0, 40, 0));
            var names = Goods.All.ToList();
            names.AddRange(Content.Items.Select(i => ShopPage.ModelOf(i)).Where(i => !Goods.Has(i)));
            names.AddRange(new[] { "cat", "armadillo", "hank", "dot", "waitress", "crate" });
            names.AddRange(Content.Curios.Select(c => Lib.Has("curio_" + c.id) ? "curio_" + c.id : c.id));
            int at = 0,
                n = 0;
            while (at < names.Count)
            {
                var wall = new VisualElement();
                wall.style.position = Position.Absolute;
                wall.style.left = wall.style.top = wall.style.right = wall.style.bottom = 0;
                wall.style.backgroundColor = Craft.Paper;
                wall.style.flexDirection = FlexDirection.Row;
                wall.style.flexWrap = Wrap.Wrap;
                Ui.I.Stage.Add(wall);
                for (int i = 0; i < 21 && at < names.Count; i++, at++)
                {
                    var d = Content.Items.FirstOrDefault(k => ShopPage.ModelOf(k) == names[at]);
                    var b = new VisualElement();
                    b.style.width = 226;
                    b.style.height = 290;
                    wall.Add(b);
                    var v = new ModelView(names[at])
                    {
                        Yaw = 28,
                        Spin = 0,
                        Tilt = d != null ? ShopPage.TiltOf(d) : default,
                        Lean = names[at].StartsWith("food") ? 24 : 0,
                    };
                    v.style.width = 220;
                    v.style.height = 250;
                    b.Add(v);
                    var l = new Label(names[at]);
                    l.style.fontSize = 18;
                    l.style.color = Craft.Ink;
                    b.Add(l);
                }
                yield return Wait(0.4f);
                yield return Shot("goods_" + n++);
                wall.RemoveFromHierarchy();
            }
        }

        static T On<T>()
            where T : Board => Board.Shown as T;

        /// <summary>Waits in the time of the panels, which is real time.</summary>
        static IEnumerator Sec(float seconds)
        {
            for (float t = 0; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                yield return null;
        }

        /// <summary>A day somewhere in the middle of the game, with everything unlocked up to a shelf.</summary>
        static SaveData Rich(float money, int shelves)
        {
            var s = Game.I.Save;
            s.money = money;
            foreach (var u in new[] { "barn", "hank", "gift", "lift", "cattery", "ranch" })
                if (!s.unlocked.Contains(u))
                    s.unlocked.Add(u);
            for (int i = 1; i <= shelves; i++)
                if (!s.unlocked.Contains("shelf_" + i))
                    s.unlocked.Add("shelf_" + i);
            return s;
        }

        IEnumerator ShopTest()
        {
            yield return Fresh();
            Hour(10);
            var s = Rich(64, 1);
            var e = Game.I.Econ;
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            string said = null;
            int hags = 0,
                buys = 0;
            Bus.OnSay += (w, t) =>
            {
                if (w == Speaker.Hank)
                    said = t;
            };
            Bus.OnDid += (d, x, n) =>
            {
                if (d == Deed.Haggle)
                    hags++;
                if (d == Deed.Buy)
                    buys++;
            };
            Ui.Open(Panel.Shop);
            yield return Sec(0.2f);
            yield return Shot("shop_a_opening");
            yield return Sec(2.2f);
            var p = On<ShopPage>();
            Check(p != null && p.Item != null, "the shop opens with something picked");
            yield return Shot("shop_b_open");
            // too dear, then a haggle that misses
            p.Show(0);
            yield return Sec(0.8f);
            p.Press("shoes_1");
            yield return Sec(0.5f);
            p.Press("haggle");
            yield return Sec(0.16f);
            yield return Shot("shop_c_haggle_in");
            yield return Sec(0.2f);
            p.Game_.Press();
            Check(p.Game_.Ready == false, "a press while the tape comes out does nothing");
            yield return Sec(0.8f);
            yield return Shot("shop_d_haggle");
            var g = p.Game_;
            for (int i = 0; i < 400 && Mathf.Abs(g.Needle - g.Centre) < g.Green * 0.75f; i++)
                yield return null;
            float before = Deals.Price(p.Item);
            g.Press();
            yield return Sec(0.45f);
            yield return Shot("shop_e_miss");
            yield return Sec(1.6f);
            Check(p.Game_ == null, "the haggle goes away by itself");
            Check(Deals.Tried("shoes_1") && Deals.Of("shoes_1") == 0 && Deals.Price(p.Item) == before, "a miss costs nothing and the price stays");
            p.Press("haggle");
            yield return Sec(0.3f);
            Check(p.Game_ == null, "no second try on the same day");
            // a perfect one
            p.Press("shears_2");
            yield return Sec(0.3f);
            p.Press("haggle");
            yield return Sec(0.7f);
            g = p.Game_;
            for (int i = 0; i < 900 && Mathf.Abs(g.Needle - g.Centre) > g.Gold * 0.3f; i++)
                yield return null;
            g.Press();
            yield return Sec(0.5f);
            yield return Shot("shop_f_perfect");
            yield return Sec(2f);
            yield return Shot("shop_g_deal");
            Check(Deals.Of("shears_2") == 2 && Mathf.Abs(Deals.Price(p.Item) - 16 * 0.72f) < 0.011f, "perfect is 28 off: " + Deals.Price(p.Item));
            Check(hags == 1 && s.stats.haggles == 1 && s.ribbons.Contains("haggle"), "haggle counted, ribbon given");
            // leaving and coming back keeps the deal, also through a save
            Ui.Close();
            yield return Sec(0.2f);
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s));
            Check(copy.deals.Contains("shears_2*") && copy.haggleDay == s.day, "the deal is in the save");
            Ui.Open(Panel.Shop);
            yield return Sec(0.7f);
            p.Press("shears_2");
            yield return Sec(0.4f);
            float had = s.money,
                price = Deals.Price(p.Item);
            p.Press("buy");
            yield return Sec(0.22f);
            yield return Shot("shop_h_buy");
            yield return Sec(0.28f);
            yield return Shot("shop_i_fly");
            yield return Sec(0.35f);
            yield return Shot("shop_j_sold");
            yield return Sec(2.5f);
            yield return Shot("shop_k_after");
            Check(e.Has("shears_2") && Mathf.Abs(s.money - (had - price)) < 0.01f && buys == 1, "bought once at the good price, " + s.money);
            p.Press("buy");
            yield return Sec(0.2f);
            Check(buys == 1, "a sold thing cannot be bought again");
            for (int i = 0; i < 12; i++)
            {
                p.Press("shoes_1");
                p.Press("buy");
                yield return null;
            }
            Check(e.Has("shoes_1") && s.money >= 0, "hammering the button buys one");
            yield return Sec(0.2f);
            s.money = 9;
            p.Press("basket_2");
            yield return Sec(0.4f);
            yield return Shot("shop_l_short");
            p.Press("buy");
            yield return Sec(0.5f);
            Check(!e.Has("basket_2"), "too dear stays too dear");
            Ui.Close();
            yield return Sec(0.2f);
            Check(said != null && Board.Shown == null, "Hank says how to use it: " + said);
            // consumables, everything open, all shelves
            s = Rich(5000, 5);
            Ui.Open(Panel.Shop);
            yield return Sec(0.8f);
            for (int k = 0; k < 6; k++)
            {
                p.Show(k);
                yield return Sec(0.9f);
                yield return Shot("shop_shelf_" + k);
            }
            p.Show(2);
            yield return Sec(0.4f);
            p.Press("pins");
            yield return Sec(0.3f);
            p.Press("haggle");
            yield return Sec(0.7f);
            g = p.Game_;
            for (int i = 0; i < 900 && Mathf.Abs(g.Needle - g.Centre) > g.Green * 0.4f; i++)
                yield return null;
            g.Press();
            yield return Sec(2f);
            int deal = Deals.Of("pins");
            p.Press("buy");
            yield return Sec(0.3f);
            p.Press("buy");
            yield return Sec(1.2f);
            Check(deal > 0 && e.Stock("pins") == 6 && Deals.Of("pins") == 0 && Deals.Tried("pins"), "a deal on a pack is good for one pack");
            yield return Shot("shop_m_pins");
            // Esc in the middle of a haggle only cancels it
            p.Press("mothballs");
            yield return Sec(0.2f);
            p.Press("haggle");
            yield return Sec(0.7f);
            Ui.Close();
            yield return Sec(0.3f);
            Check(!Deals.Tried("mothballs") && Ui.Now == Panel.None, "leaving in the middle of a haggle costs nothing");
            s.day++;
            Check(!Deals.Tried("pins"), "a new day, a new try");
            Ui.Open(Panel.Shop, "rake_4");
            yield return Sec(0.5f);
            Check(p.Item.id == "rake_4", "opens at a thing");
            Ui.Close();
            Give();
        }

        IEnumerator HireTest()
        {
            yield return Fresh();
            Hour(10);
            var s = Rich(60, 3);
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            var did = new List<string>();
            Bus.OnDid += (d, x, n) =>
            {
                if (d is Deed.BuyCat or Deed.CatLevel or Deed.BuyDillo)
                    did.Add(d + ":" + x + ":" + n);
            };
            Ui.Open(Panel.Cattery);
            yield return Sec(0.3f);
            yield return Shot("cats_a");
            yield return Sec(1);
            yield return Shot("cats_b");
            var p = On<HirePage>();
            p.Press(3);
            yield return Sec(0.3f);
            Check(s.cats[3] == 0 && s.money == 60, "a cat that is too dear stays");
            p.Press(0);
            yield return Sec(0.35f);
            yield return Shot("cats_c_hired");
            Check(s.cats[0] == 1 && s.money == 15 && did.Contains("BuyCat:Bobbin:1"), "hired Bobbin");
            s.money = 9000;
            for (int k = 0; k < 2; k++)
            {
                p.Press(0);
                yield return Sec(0.2f);
            }
            yield return Sec(0.5f);
            yield return Shot("cats_d_hat");
            for (int k = 0; k < 9; k++)
            {
                p.Press(0);
                yield return Sec(0.12f);
            }
            yield return Sec(0.4f);
            yield return Shot("cats_e_top");
            Check(s.cats[0] == 6 && did.Count(d => d.StartsWith("CatLevel:Bobbin")) == 5 && did.Contains("CatLevel:Bobbin:6"), "level six and no further");
            for (int i = 1; i < 6; i++)
            for (int k = 0; k < i; k++)
                p.Press(i);
            yield return Sec(1.4f);
            yield return Shot("cats_f_all");
            Ui.Close();
            yield return Sec(0.2f);
            s.money = 80;
            Ui.Open(Panel.Ranch);
            yield return Sec(0.3f);
            yield return Shot("ranch_a");
            yield return Sec(1);
            yield return Shot("ranch_b");
            p = On<HirePage>();
            p.Press(0);
            yield return Sec(0.35f);
            yield return Shot("ranch_c_hired");
            s.money = 9000;
            for (int i = 0; i < 4; i++)
            for (int k = 0; k < 2 + i * 2; k++)
            {
                p.Press(i);
                yield return null;
            }
            yield return Sec(0.25f);
            yield return Shot("ranch_d_roll");
            yield return Sec(1.5f);
            yield return Shot("ranch_e_all");
            Check(s.dillos[3] == 6 && s.dillos[0] == 3 && did.Count(d => d.StartsWith("BuyDillo")) == 4, "four armadillos");
            Ui.Close();
            Give();
        }

        IEnumerator BreakfastTest()
        {
            yield return Fresh();
            Hour(7.2f);
            var s = Rich(60, 3);
            var e = Game.I.Econ;
            int seen = 0;
            s.day = 2;
            e.AddPerk("coffee");
            e.AddPerk("stack");
            e.AddPerk("stack");
            for (int n = 0; n < 6; n++)
            {
                s.perkOffer.Clear();
                for (int i = 0; i < 3; i++)
                    s.perkOffer.Add(Content.Perks[n * 3 + i].id);
                Ui.Open(Panel.Breakfast);
                if (n == 0)
                {
                    yield return Sec(0.62f);
                    yield return Shot("eat_0_in");
                }
                yield return Sec(2.6f);
                yield return Shot("eat_" + n + "_menu");
                var p = On<BreakfastPage>();
                Check(p.Served == 3 && !p.CanLeave, "three plates");
                var id = s.perkOffer[n % 3];
                int had = e.Perk(id);
                p.Press(n % 3);
                p.Press((n + 1) % 3);
                if (n == 0)
                {
                    yield return Sec(0.22f);
                    yield return Shot("eat_0_stamp");
                    yield return Sec(0.75f);
                    yield return Shot("eat_0_empty");
                }
                for (int i = 0; i < 300 && Ui.Now != Panel.None; i++)
                    yield return null;
                Check(Ui.Now == Panel.None && e.Perk(id) == had + 1 && s.perkOffer.Count == 0, "ate " + id + " and left");
                seen++;
                yield return Sec(0.1f);
            }
            s.perkOffer.Add("nonsense");
            Ui.Open(Panel.Breakfast);
            yield return Sec(0.8f);
            Check(Ui.Now == Panel.None, "an empty menu lets you go");
            foreach (var k in Content.Perks)
                Check(BreakfastPage.Joke(k.id) != "Chef's secret." && Goods.Has("food_" + k.id), "food and joke for " + k.id);
        }

        static void Chew(float amount, int seed)
        {
            var b = Ball.I;
            var rng = new System.Random(seed);
            foreach (var st in b.straps.All)
                if (rng.NextDouble() < amount * 1.3f && st.on)
                {
                    st.on = false;
                    b.straps.Touch(st);
                }
            int n = (int)(amount * 520);
            for (int i = 0; i < n; i++)
            {
                var d = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.35f, (float)rng.NextDouble() * 0.5f - 0.5f).normalized;
                b.Dig(Ball.Centre + d * Mathf.Lerp(8.6f, 8.6f - amount * 6.5f, (float)rng.NextDouble()), 1.1f, 99, 6, Ball.Centre + d * 14, 0);
            }
            Loose.I.All.Clear();
        }

        IEnumerator PaySlipTest()
        {
            yield return Fresh();
            Hour(12);
            var s = Rich(0, 3);
            var e = Game.I.Econ;
            float t = Time.realtimeSinceStartup;
            float l0 = BallPicture.Left;
            Log("left takes " + (Time.realtimeSinceStartup - t) * 1000 + " ms");
            Check(l0 > 0.999f, "a new ball is whole: " + l0);
            t = Time.realtimeSinceStartup;
            BallPicture.Make(false, BallPicture.Plane());
            Log("picture takes " + (Time.realtimeSinceStartup - t) * 1000 + " ms");
            Ui.Open(Panel.PaySlip);
            yield return Sec(0.5f);
            var p = On<PaySlipPage>();
            Check(!p.CanLeave, "no leaving while it prints");
            for (float w = 0; w < 14 && !p.Done; w += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                yield return null;
            yield return Sec(3.2f);
            yield return Shot("slip_0_nothing");
            Check(p.Done, "an empty day prints");
            p.Press();
            yield return Sec(1.2f);
            Check(Ui.Now == Panel.None, "and then to bed");
            s.day = 3;
            s.money = 412.5f;
            Chew(0.16f, 3);
            e.Sold(Mat.Twine, 64, 25.6f);
            e.Sold(Mat.Wool, 112, 72.8f);
            e.Sold(Mat.Lights, 25, 32.5f);
            s.todayChores = 65;
            s.todayCurios = 18;
            e.Earn(228.4f, "test");
            s.stats.bestDay = 300;
            Ui.Open(Panel.PaySlip);
            yield return Sec(1.6f);
            yield return Shot("slip_1_printing");
            p = On<PaySlipPage>();
            for (float w = 0; w < 14 && !p.Done; w += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                yield return null;
            yield return Sec(0.2f);
            yield return Shot("slip_2_ready");
            yield return Sec(3);
            yield return Shot("slip_3_remark");
            Check(p.Left is > 0.5f and < 0.97f, "left " + p.Left);
            p.Press();
            yield return Sec(1.2f);
            s.day = 14;
            Chew(0.75f, 5);
            for (int m = 0; m < 10; m++)
                e.Sold((Mat)m, 20 + m * 133, 14.3f + m * 91);
            s.todayChores = 260;
            s.todayCurios = 190;
            e.Earn(5400, "test");
            s.money = 12345;
            Ui.Open(Panel.PaySlip);
            yield return Sec(0.6f);
            p = On<PaySlipPage>();
            p.Press();
            for (float w = 0; w < 14 && !p.Done; w += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                yield return null;
            yield return Sec(3);
            yield return Shot("slip_4_long");
            Log("left " + p.Left + ", lines " + p.Lines);
            p.Press();
            p.Press();
            yield return Sec(1.2f);
            Check(Ui.Now == Panel.None, "to bed");
        }

        IEnumerator PostcardTest()
        {
            yield return Fresh();
            Hour(15);
            var s = Game.I.Save;
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            Game.I.Postcard("p1");
            yield return Sec(0.35f);
            yield return Shot("card_a_in");
            for (int i = 0; i < 12; i++)
            {
                if (i > 0)
                {
                    Ui.Close();
                    yield return Sec(0.1f);
                    Game.I.Postcard(Content.Postcards[i].id);
                }
                yield return Sec(1);
                yield return Shot("card_front_" + (i + 1).ToString("00"));
                var p = On<PostcardPage>();
                p.Press();
                if (i == 0)
                {
                    yield return Sec(0.1f);
                    yield return Shot("card_b_turning");
                }
                yield return Sec(0.8f);
                Check(p.Card.Back, "turned over");
                yield return Shot("card_back_" + (i + 1).ToString("00"));
            }
            Check(s.cards.Count == 12 && s.ribbons.Contains("cards"), "twelve cards");
            Ui.Close();
            yield return Sec(0.2f);
            Check(Ui.Now == Panel.None && Time.timeScale == 1, "back to work");
            Give();
        }

        IEnumerator BookTest()
        {
            yield return Fresh();
            Hour(15);
            var s = Game.I.Save;
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            for (float w = 0; w < 6 && !s.choreOpen; w += Time.unscaledDeltaTime)
                yield return null;
            Ui.Open(Panel.Book);
            yield return Sec(0.2f);
            yield return Shot("book_a_in");
            yield return Sec(1.4f);
            var p = On<BookPage>();
            Check(Time.timeScale == 0, "time stands still");
            yield return Shot("book_b_first_day");
            for (int i = 1; i < 6; i++)
            {
                p.Turn(i);
                yield return Sec(0.16f);
                if (i == 1)
                    yield return Shot("book_c_turning");
                yield return Sec(1);
                yield return Shot("book_d_empty_" + i);
            }
            Ui.Close();
            yield return Sec(0.1f);
            Check(Time.timeScale == 1, "time goes on");
            // somewhere in the middle
            Rich(300, 3);
            s.chore = 17;
            s.choreOpen = true;
            s.choreProgress = 0;
            foreach (var i in new[] { 0, 2, 4, 7, 8, 11, 15, 17, 19, 21 })
                s.museum.Add(Content.Curios[i].id);
            foreach (var i in new[] { 0, 2, 4, 5, 7 })
                s.cards.Add("p" + (i + 1));
            foreach (var r in new[] { "first", "run20", "haggle", "farm", "bell", "cards", "weed", "under" })
                s.ribbons.Add(r);
            foreach (var m in new[] { "Wool", "Lights", "Hose", "Braid", "Button" })
                if (!s.knownMats.Contains(m))
                    s.knownMats.Add(m);
            for (int i = 0; i < 5; i++)
                s.soldMat[i] = 400 - i * 77;
            foreach (var f in new[] { "stack", "stack", "coffee", "pie", "chili", "melon", "grits" })
                Game.I.Econ.AddPerk(f);
            Ui.Open(Panel.Book, "chores");
            yield return Sec(1.6f);
            p = On<BookPage>();
            Check(p.Tab == 0, "opens at the chores");
            yield return Shot("book_e_chores");
            for (int i = 1; i < 6; i++)
            {
                p.Turn(i);
                yield return Sec(1.2f);
                Check(p.Tab == i, "tab " + i);
                yield return Shot("book_f_" + i);
            }
            p.Turn(1);
            yield return Sec(0.5f);
            p.Pick(3);
            yield return Sec(0.7f);
            yield return Shot("book_g_unknown");
            p.Turn(2);
            yield return Sec(0.6f);
            p.Pick(5);
            yield return Sec(0.5f);
            p.Flip_();
            yield return Sec(0.9f);
            yield return Shot("book_h_back");
            p.Pick(6);
            yield return Sec(0.5f);
            yield return Shot("book_i_no_card");
            for (int i = 0; i < 24; i++)
            {
                p.Turn((i * 5) % 6);
                yield return Sec(i < 12 ? 0.03f : 0.12f);
            }
            yield return Sec(0.8f);
            Check(p.Sheets == 2, "two pages after a lot of turning: " + p.Sheets);
            Ui.Close();
            yield return Sec(0.1f);
            Ui.Open(Panel.Book);
            yield return Sec(0.3f);
            Check(On<BookPage>().Tab == (23 * 5) % 6, "opens where it was closed");
            Ui.Close();
            // everything
            s.choreOpen = false;
            Ui.Open(Panel.Book, "chores");
            yield return Sec(1.2f);
            yield return Shot("book_j_between");
            Ui.Close();
            s.chore = Content.Chores.Length;
            foreach (var c in Content.Curios)
                if (!s.museum.Contains(c.id))
                    s.museum.Add(c.id);
            foreach (var c in Content.Postcards)
                if (!s.cards.Contains(c.id))
                    s.cards.Add(c.id);
            foreach (var r in Content.Ribbons)
                if (!s.ribbons.Contains(r.id))
                    s.ribbons.Add(r.id);
            for (int i = 0; i < 10; i++)
            {
                s.soldMat[i] = 1234 + i;
                s.knownMats.Add(((Mat)i).ToString());
            }
            foreach (var f in Content.Perks)
                while (Game.I.Econ.Perk(f.id) < f.max)
                    Game.I.Econ.AddPerk(f.id);
            Ui.Open(Panel.Book, "chores");
            p = On<BookPage>();
            yield return Sec(2);
            for (int i = 0; i < 6; i++)
            {
                p.Turn(i);
                yield return Sec(1.2f);
                yield return Shot("book_k_full_" + i);
            }
            Ui.Close();
            yield return Sec(0.1f);
            Check(Time.timeScale == 1 && Ui.Now == Panel.None, "closed");
            Give();
        }

        static readonly Panel[] mine = { Panel.Shop, Panel.Cattery, Panel.Ranch, Panel.Breakfast, Panel.PaySlip, Panel.Postcard, Panel.Book };

        static void Halfway()
        {
            var s = Rich(300, 3);
            s.chore = 11;
            s.cats[0] = 2;
            s.cats[3] = 4;
            s.dillos[1] = 1;
            s.perkOffer.Clear();
            s.perkOffer.AddRange(new[] { "stack", "senior", "chili" });
            foreach (var i in new[] { 0, 2, 9, 17 })
                if (!s.museum.Contains(Content.Curios[i].id))
                    s.museum.Add(Content.Curios[i].id);
            foreach (var c in new[] { "p1", "p4", "p9" })
                if (!s.cards.Contains(c))
                    s.cards.Add(c);
            foreach (var m in new[] { "Wool", "Lights", "Hose" })
                if (!s.knownMats.Contains(m))
                    s.knownMats.Add(m);
        }

        static void Show(Panel p) => Ui.Open(p, p == Panel.Postcard ? "p4" : null);

        void PanelSize(int w, int h)
        {
            Width = w;
            Height = h;
            view = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            panel = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = view;
            FindAnyObjectByType<UIDocument>().panelSettings.targetTexture = panel;
        }

        /// <summary>Every panel on an old screen, on a very wide one and on a telephone.</summary>
        IEnumerator SizesTest()
        {
            yield return Fresh();
            Hour(12);
            Halfway();
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            foreach (var (w, h) in new[] { (1200, 900), (2100, 900), (844, 390) })
            {
                PanelSize(w, h);
                yield return Sec(0.2f);
                foreach (var p in mine)
                {
                    Show(p);
                    yield return Sec(2.6f);
                    yield return Shot("size_" + w + "_" + p);
                    var b = On<Board>();
                    foreach (var e in b.Root.Query<Btn>().ToList())
                    {
                        var r = e.worldBound;
                        var all = b.Root.worldBound;
                        if (
                            e.enabledInHierarchy
                            && e.resolvedStyle.opacity > 0.5f
                            && (r.xMin < all.xMin - 2 || r.xMax > all.xMax + 2 || r.yMin < all.yMin - 2 || r.yMax > all.yMax + 14)
                        )
                            Fail(p + " at " + w + "x" + h + ": " + e.name + " is off the screen " + r);
                    }
                    Ui.Close();
                    yield return Sec(0.1f);
                }
            }
            PanelSize(1600, 900);
            Game.Light = true;
            yield return Sec(0.2f);
            foreach (var p in mine)
            {
                Show(p);
                yield return Sec(2);
                yield return Shot("light_" + p);
                Ui.Close();
                yield return Sec(0.1f);
            }
            Game.Light = false;
            Give();
        }

        static VisualElement Focused(Board b) => b.Root.focusController?.focusedElement as VisualElement;

        /// <summary>Walks over every panel with the arrow keys only and looks whether every button can be reached.</summary>
        IEnumerator KeysTest()
        {
            yield return Fresh();
            Hour(12);
            Halfway();
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            Board.Nav = true;
            var dirs = new[]
            {
                NavigationMoveEvent.Direction.Right,
                NavigationMoveEvent.Direction.Down,
                NavigationMoveEvent.Direction.Left,
                NavigationMoveEvent.Direction.Up,
            };
            foreach (var p in mine)
                for (int page = 0; page < (p == Panel.Book ? 6 : 1); page++)
                {
                    Show(p);
                    Board.Nav = true;
                    var b = On<Board>();
                    yield return Sec(p == Panel.PaySlip ? 9 : 1.8f);
                    if (b is BookPage book)
                    {
                        book.Turn(page);
                        yield return Sec(0.8f);
                    }
                    else
                        Check(Focused(b) != null, p + " starts with something in focus");
                    string name = p + (p == Panel.Book ? " page " + page : "");
                    var seen = new HashSet<string>();
                    var next = new Queue<string>();
                    var first = Focused(b) ?? b.Root.Q<Btn>();
                    seen.Add(first.name);
                    next.Enqueue(first.name);
                    yield return Shot("keys_" + name.Replace(' ', '_'));
                    while (next.Count > 0)
                    {
                        var at = next.Dequeue();
                        foreach (var d in dirs)
                        {
                            var e = b.Root.Q(at);
                            if (e == null)
                                break;
                            e.Focus();
                            yield return null;
                            e = b.Root.Q(at);
                            if (e == null)
                                break;
                            using (var go = NavigationMoveEvent.GetPooled(d))
                            {
                                go.target = e;
                                e.SendEvent(go);
                            }
                            yield return null;
                            var now = Focused(b);
                            if (now != null && !string.IsNullOrEmpty(now.name) && seen.Add(now.name))
                                next.Enqueue(now.name);
                        }
                    }
                    var missed = b
                        .Root.Query<Btn>()
                        .Where(e => e.enabledInHierarchy && e.resolvedStyle.display == DisplayStyle.Flex && !seen.Contains(e.name))
                        .ToList()
                        .Select(e => e.name);
                    Check(!missed.Any(), name + ": reached " + seen.Count + " by keys" + (missed.Any() ? ", not " + string.Join(" ", missed) : ""));
                    if (p == Panel.Postcard)
                    {
                        var t = b.Root.Q("turn");
                        t.Focus();
                        using (var go = NavigationSubmitEvent.GetPooled())
                        {
                            go.target = t;
                            t.SendEvent(go);
                        }
                        yield return Sec(0.8f);
                        Check(On<PostcardPage>().Card.Back, "Enter turns the card");
                    }
                    Ui.Close();
                    yield return Sec(0.1f);
                }
            Board.Nav = false;
            Give();
        }

        /// <summary>Somebody impatient: opens, presses anything at any moment, and closes in the middle of everything.</summary>
        IEnumerator StressTest()
        {
            yield return Fresh();
            Hour(12);
            Halfway();
            var s = Game.I.Save;
            Film(new Vector3(6, 3, -24), new Vector3(0, 6, 0));
            var r = new System.Random(4);
            float most = 0;
            for (int n = 0; n < 110; n++)
            {
                var p = mine[n % mine.Length];
                if (n % 13 == 0)
                {
                    s.money = 900;
                    s.perkOffer.Clear();
                    s.perkOffer.AddRange(new[] { "coffee", "pie", "melon" });
                }
                Show(p);
                int presses = r.Next(7);
                for (int k = 0; k < presses && Board.Shown != null; k++)
                {
                    yield return Sec((float)r.NextDouble() * 0.35f);
                    most = Mathf.Max(most, Time.unscaledDeltaTime);
                    var b = Board.Shown;
                    if (b == null)
                        break;
                    var all = b.Root.Query<Btn>().Where(e => e.enabledInHierarchy && e.name != "cross").ToList();
                    if (all.Count == 0)
                        continue;
                    var e = all[r.Next(all.Count)];
                    e.Focus();
                    using (var go = NavigationSubmitEvent.GetPooled())
                    {
                        go.target = e;
                        e.SendEvent(go);
                    }
                }
                yield return Sec((float)r.NextDouble() * 0.25f);
                Ui.Close();
                if (n % 3 == 0)
                    yield return null;
                if (Ui.Now != Panel.None || Time.timeScale != 1 || Board.Shown != null)
                {
                    Fail("did not close: " + p);
                    break;
                }
                if (!(s.money >= 0))
                {
                    Fail("money " + s.money);
                    break;
                }
                var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s));
                if (Mathf.Abs(copy.money - s.money) > 0.01f || copy.items.Count != s.items.Count)
                {
                    Fail("the save differs");
                    break;
                }
            }
            Check(Ui.Now == Panel.None, "110 impatient visits, money " + s.money + ", longest frame " + (most * 1000).ToString("0") + " ms");
            Give();
        }
    }
}
#endif
