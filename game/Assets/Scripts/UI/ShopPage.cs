using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Hank's Tailgate: six crates of goods, a shelf, a big look at one thing, and an argument about the price.</summary>
    public sealed class ShopPage : Board
    {
        static int shelf = -1;
        static string pick;
        static readonly HashSet<int> seen = new();
        static int hello;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            shelf = -1;
            pick = null;
            seen.Clear();
            hello = 0;
        }

        static readonly string[] Broke =
            {
                "Money first. Then thing. It's an old system.",
                "You're light, friend. Go sell some string.",
                "I'd love to. My landlord wouldn't.",
            },
            Shut =  { "That one's tied down. You didn't see it.", "Not yet. I don't know you like that.", "Dot says no. I do what Dot says." },
            Again =  { "We did this one already. Come back tomorrow with a new face.", "One try a day. I've got a heart condition." },
            Thanks =  { "Pleasure. No refunds. No memory of this.", "Sold! Don't tell me what you do with it." };
        VisualElement shelfBox,
            sheet,
            rays,
            fx,
            bigHold;
        readonly Btn[] crates = new Btn[6];
        readonly List<Btn> goods = new();
        MoneyTag purse;
        Figure hank;
        Talk talk;
        HaggleGame game;
        ItemDef item;
        string lesson;
        float raysTurn;
        int coins;
        bool fresh;

        public ShopPage()
            : base(1440, 820) { }

        // ---- what a thing looks like on a shelf --------------------------------------------------------------------------------------------------
        public static string ModelOf(ItemDef d)
        {
            string n = d.model
                ?? d.id switch
                {
                    "pins" => "pin_prop",
                    "mothballs" => "mothball_prop",
                    "rocket_1" or "rocket_2" or "rocket_3" => d.id + "_prop",
                    _ => d.id,
                };
            return Goods.Has(n) || Lib.Has(n) ? n
                : Lib.Has(d.id) ? d.id
                : d.id == "pins" && Lib.Has("pin_1") ? "pin_1"
                : d.id == "mothballs" && Lib.Has("mothball_1") ? "mothball_1"
                : n;
        }

        /// <summary>The tools lie in the hand with the business end forward. In a shop window they stand up.</summary>
        public static Vector3 TiltOf(ItemDef d) =>
            d.slot switch
            {
                "rake" => new Vector3(62, 0, 0),
                "shears" => new Vector3(66, 0, 0),
                "grinder" => new Vector3(24, 0, 0),
                "can" => new Vector3(58, 0, 0),
                _ => Vector3.zero,
            };

        /// <summary>One line on how to use a thing, with the buttons of the device in use.</summary>
        public static string HowTo(ItemDef d)
        {
            string cut = Controls.Name("cut"),
                take = Controls.Name("take"),
                swap = Controls.Name("cycle"),
                boots = Controls.Name("boots");
            return d.slot switch
            {
                "rake" => d.tier switch
                {
                    1 => $"Cut the twine away first. Then {cut} at the wool, it comes up by itself.",
                    2 => $"{cut} at the green stuff. That's hose. Aim low, it's stubborn.",
                    3 => $"{cut}, same as before. Cassette tape won't know what hit it.",
                    _ => $"Hold {cut} and walk. Don't stop. Don't look down.",
                },
                "shears" => d.tier switch
                {
                    2 => $"{cut} on a strap. Fewer snips, same strap.",
                    3 => $"{cut} once, strap's gone. Then {take}.",
                    _ => $"{cut} on one strap and its friends go too.",
                },
                "basket" => "It's on your arm already. Holds " + Content.BasketSize[d.tier] + ". Lift with your knees.",
                "gloves" => d.tier == 1 ? $"Hold {take} on a loose strap. From over there, even." : $"{take} one strap and its cut neighbour comes along.",
                "shoes" => d.tier == 1 ? "You're wearing 'em. Go be somewhere else, quickly." : "You're wearing 'em. Run. Jump. Deny everything.",
                "balloon" => d.tier == 1 ? $"Hold {take} near loose yarn. It'll come to you." : "Just stand near yarn. It likes you now.",
                "lamp" => "It comes on by itself in the dark. Like my uncle.",
                "pack" => $"Lost things go in there by themselves. Hands stay free.",
                "can" => $"{swap} till you hold it, then {cut} and turn. Louder is closer.",
                "pins" => $"{swap} to pick 'em, {cut} in a tunnel wall. That hole stays.",
                "mothballs" => $"{swap} to pick 'em, {cut} to throw. Moths hate it.",
                "boots" => $"Get right up to the ball and press {boots}. Then keep walking.",
                "zapper" => "I hung it by the barn. Enjoy the bzzt.",
                "grinder" => $"{cut} on steel cable. Sparks mean it's working.",
                "rocket_1" or "rocket_2" => $"{swap} to pick it, {cut} to throw. Four seconds. Be elsewhere.",
                "rocket_3" => $"{swap} to pick it, {cut} to throw. Five seconds. Use all of 'em.",
                "chute" => "It's at the foot of the ball. Put yarn in. Fwoomp.",
                _ => "You'll figure it out.",
            };
        }

        // ---- building ---------------------------------------------------------------------------------------------------------------------------------
        protected override void Build(object arg)
        {
            game = null;
            lesson = null;
            goods.Clear();
            if (arg is string want && Content.Item(want) is { } w)
            {
                shelf = w.shelf;
                pick = w.id;
            }
            else
                Suggest();
            Stage.Add(new Drawn(Truck) { name = "truck" }.At(0, 0, W, H));
            shelfBox = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(304, 122, 668, 566)
                .In(Stage);
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                var b = Crate(k);
                crates[k] = b;
                b.At(34, 128 + k * 78, 250, 70).In(Stage);
            }
            sheet = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(992, 118, 414, 682)
                .In(Stage);
            Stage.Add(new Drawn(Canopy) { name = "awning" }.At(0, 0, W, 150));
            var sign = new VisualElement { pickingMode = PickingMode.Ignore }
                .At(388, -14, 560, 112)
                .In(Stage);
            sign.style.transformOrigin = new TransformOrigin(280, -30);
            new Drawn(
                (p, r) =>
                {
                    for (int s = 0; s < 2; s++)
                        Craft.Rope(p, new(90 + s * 380, -10), new(90 + s * 380, 26), 0, 7);
                    Craft.Sign(p, new Rect(6, 18, 548, 88), Craft.Mustard, 20, 6, null, 9);
                    Craft.Bulbs(p, new Rect(20, 31, 520, 62), 40, 4.6f, (int)(Clock * 3));
                }
            )
            {
                name = "bulbs",
            }
                .At(0, 0, 560, 112)
                .In(sign);
            Craft.Say("Hank's", 'p', 48, Craft.Tomato, TextAnchor.MiddleRight).At(34, 18, 180, 84).In(sign);
            Craft.Say("TAILGATE", 'b', 48, Craft.Ink, TextAnchor.MiddleLeft).At(226, 20, 320, 84).In(sign);
            Go(0.1f, 1.6f, t => sign.style.rotate = new Rotate(Mathf.Sin(t * 14) * 3.2f * (1 - t) * (1 - t)), Lin);
            signBulbs = sign.Q("bulbs");
            purse = new MoneyTag().At(1098, -12);
            Stage.Add(purse);
            Stage.Add(Cross(1356, 22));
            hank = new Figure("hank", 24);
            hank.View.At(4, 594, 196, 226).In(Stage);
            talk = new Talk("hank_blip", 23, 0.45f).At(228, 704, 742, 88);
            Stage.Add(talk);
            hank.Voice = talk;
            fx = new VisualElement { pickingMode = PickingMode.Ignore }.At(0, 0, W, H);
            Stage.Add(fx);
            Bits.Landed = () =>
            {
                coins++;
                Sfx.Play("coin", null, 0.28f, 1 + Mathf.Min(coins, 12) * 0.045f, 0.02f, 0.03f);
            };
            var line = Content.HankHello[hello++ % Content.HankHello.Length];
            After(0.45f, () => talk.Say(line));
            fresh = true;
            Show(shelf);
            fresh = false;
        }

        VisualElement signBulbs;
        protected override VisualElement First => item == null ? null : GoodOf(item.id);

        Btn GoodOf(string id)
        {
            foreach (var g in goods)
                if (g.name == id)
                    return g;
            return goods.Count > 0 ? goods[0] : null;
        }

        /// <summary>Starts where it helps: what Dot's list needs, or the first shelf with something to buy.</summary>
        static void Suggest()
        {
            var need = Content.Item(Game.I.Chores?.Now?.needs);
            if (need != null && E.ShelfOpen(need.shelf) && E.Blocked(need, 0) == null && (!need.repeat || E.Stock(need.id) == 0))
            {
                shelf = need.shelf;
                pick = need.id;
                return;
            }
            if (shelf >= 0 && E.ShelfOpen(shelf))
                return;
            shelf = 0;
            for (int s = 5; s >= 0; s--)
                if (E.ShelfOpen(s))
                    foreach (var d in Content.Items)
                        if (d.shelf == s && !d.repeat && E.Blocked(d, Deals.Price(d)) == null)
                        {
                            shelf = s;
                            pick = d.id;
                            return;
                        }
        }

        static void Truck(Painter2D p, Rect r)
        {
            Craft.Sign(p, new Rect(10, 62, 1420, 748), Craft.Teal, 34, 7, null, 12);
            Craft.Box(p, new Rect(20, 72, 1400, 60), 26, Craft.Dark(Craft.Teal, 0.35f));
            for (int i = 0; i < 2; i++)
            {
                var x = i == 0 ? 10 : 1430;
                Craft.Sign(p, new Rect(x - 17, 560, 34, 128), Craft.Tomato, 12, 5, Craft.Light(Craft.Tomato, 0.35f), 4);
            }
            var bed = new Rect(22, 112, 956, 584);
            Craft.Box(p, Craft.Inset(bed, -5), 16, Craft.Ink);
            Craft.Planks(p, bed, Craft.Dark(Craft.Wood, 0.42f), 9, 4);
            for (int i = 0; i < 6; i++)
                Craft.Box(p, new Rect(bed.x, bed.y + i * 9, bed.width, 54 - i * 9), 0, Craft.Fade(Craft.Ink, 0.09f));
            Craft.Box(p, new Rect(294, 112, 6, 584), 0, Craft.Ink);
            for (int row = 0; row < 2; row++)
            {
                float y = 290 + row * 280;
                Craft.Box(p, new Rect(302, y + 22, 676, 16), 0, Craft.Fade(Craft.Ink, 0.4f));
                Craft.Box(p, new Rect(300, y - 4, 678, 30), 4, Craft.Ink);
                Craft.Box(p, new Rect(300, y, 678, 10), 0, Craft.Light(Craft.WoodLight, 0.15f));
                Craft.Box(p, new Rect(300, y + 10, 678, 12), 0, Craft.Wood);
            }
            foreach (var x in new[] { 36f, 1404f })
            foreach (var y in new[] { 150f, 470f, 786f })
                Craft.Dot(p, new(x < 100 ? 24 : 1416, y), 5, Craft.Chrome, Craft.Ink, 2.5f);
        }

        static void Canopy(Painter2D p, Rect r)
        {
            Craft.Awning(p, new Rect(-8, 10, 1456, 98), 16, Craft.Tomato, Craft.Cream, 22);
        }

        static string ChoreFor(int shelf)
        {
            var id = shelf == 0 ? "hank" : "shelf_" + shelf;
            foreach (var c in Content.Chores)
                if (c.unlock == id)
                    return c.title;
            return "Keep working";
        }

        Btn Crate(int k)
        {
            bool open = E.ShelfOpen(k);
            bool isNew = open && k > 0 && !seen.Contains(k);
            if (isNew)
                foreach (var d in Content.Items)
                    if (d.shelf == k && (E.Owned(d) || d.repeat && E.Stock(d.id) > 0))
                        isNew = false;
            var b = new Btn(
                () => Open(k),
                (p, r, me) =>
                {
                    bool on = k == shelf;
                    var c = open
                        ? on
                            ? Craft.Light(Craft.WoodLight, 0.12f)
                            : me.Hot
                                ? Craft.Light(Craft.Wood, 0.26f)
                                : Craft.Light(Craft.Wood, 0.12f)
                        : Craft.Dark(Craft.Wood, 0.30f);
                    Craft.Box(p, Craft.Move(Craft.Inset(r, -4), 0, 6), 8, Craft.Fade(Craft.Ink, 0.45f));
                    Craft.Box(p, Craft.Inset(r, -4), 8, Craft.Ink);
                    Craft.Planks(p, r, c, 3, 20 + k);
                    foreach (var x in new[] { r.x, r.xMax - 22 })
                    {
                        Craft.Box(p, new Rect(x, r.y, 22, r.height), 0, Craft.Dark(c, 0.14f));
                        Craft.Stroke(p, new(x == r.x ? x + 22 : x, r.y), new(x == r.x ? x + 22 : x, r.yMax), Craft.Fade(Craft.Ink, 0.5f), 3);
                        foreach (var y in new[] { 12f, r.height - 12 })
                            Craft.Dot(p, new(x + 11, y), 3.5f, Craft.Steel, Craft.Ink, 2);
                    }
                    if (on)
                    {
                        Craft.Round(p, Craft.Inset(r, 2), 6);
                        Craft.Line(p, Craft.Bulb, 4);
                    }
                    if (!open)
                    {
                        Craft.Rope(p, new(40, -3), new(40, r.height + 3), 0, 9);
                        Craft.Rope(p, new(r.width - 40, -3), new(r.width - 40, r.height + 3), 0, 9);
                        Craft.Rope(p, new(-3, r.height - 18), new(r.width + 3, r.height - 18), 0, 9);
                    }
                }
            )
            {
                name = "shelf_" + k,
                RingRound = 12,
            };
            Craft
                .Say(Content.Shelves[k], 'b', 19, open ? Craft.Ink : Craft.Fade(Craft.Cream, 0.85f), TextAnchor.MiddleCenter)
                .At(
                    open
                        ? isNew
                            ? 24
                            : 26
                        : 50,
                    open ? 4 : 2,
                    open
                        ? isNew
                            ? 176
                            : 198
                        : 150,
                    open ? 62 : 32
                )
                .Fit(11)
                .In(b);
            if (!open)
            {
                var note = new Drawn((p, r) => Craft.Sheet(p, r, Craft.Cream, 60 + k, 3, 0, 1.5f)).At(16, 36, 218, 30, k % 2 == 0 ? -1.5f : 1.2f).In(b);
                Craft.Say(ChoreFor(k), '7', 15, Craft.Ink, TextAnchor.MiddleCenter).At(6, 1, 206, 28).Fit(10).In(note);
            }
            if (isNew)
            {
                var star = new Drawn(
                    (p, r) =>
                    {
                        Craft.StarPath(p, r.center, 33, 25, 11, 0);
                        Craft.Fill(p, Craft.Tomato);
                        Craft.Line(p, Craft.Ink, 4);
                    }
                ).At(204, -14, 66, 66, 10).In(b);
                Craft.Say("NEW", 'b', 17, Craft.Cream, TextAnchor.MiddleCenter).At(0, 0, 66, 66).In(star);
                Go(0.6f, 1.1f, t => star.style.scale = new Scale(Vector2.one * (1 + Mathf.Sin(t * Mathf.PI * 4) * 0.16f * (1 - t))), Lin);
            }
            return b;
        }

        /// <summary>The player points at a crate.</summary>
        void Open(int k)
        {
            if (game != null)
                return;
            if (!E.ShelfOpen(k))
            {
                Sfx.Play("creak", null, 0.6f, 1.2f);
                Shake(crates[k], 7);
                talk.Say(Shut[k % Shut.Length] + " <color=#E2482E>" + ChoreFor(k) + ".</color>");
                hank.Shrug();
                return;
            }
            if (k == shelf)
            {
                First?.Focus();
                return;
            }
            Sfx.Play("creak", null, 0.5f, 1.5f);
            Pop(crates[k], 0.06f);
            Show(k);
        }

        public void Show(int k)
        {
            shelf = k;
            seen.Add(k);
            shelfBox.Clear();
            goods.Clear();
            foreach (var c in crates)
                c.MarkDirtyRepaint();
            crates[k].Query<VisualElement>().Where(v => v.style.rotate.value.angle.value == 10).ForEach(v => v.style.display = DisplayStyle.None);
            int n = 0;
            ItemDef first = null,
                found = null;
            foreach (var d in Content.Items)
            {
                if (d.shelf != k)
                    continue;
                first ??= d;
                if (d.id == pick)
                    found = d;
                var g = Good(d).At(6 + n % 3 * 222, 6 + n / 3 * 280, 212, 274);
                shelfBox.Add(g);
                goods.Add(g);
                g.style.opacity = 0;
                Go(
                    (fresh ? 0.16f : 0) + n * 0.045f,
                    0.34f,
                    t =>
                    {
                        g.style.opacity = Mathf.Min(1, t * 2);
                        g.style.translate = new Translate(0, (1 - t) * -54);
                    },
                    OutBack,
                    () => g.style.translate = StyleKeyword.Null
                );
                n++;
            }
            Pick(found ?? first, false);
        }

        string State(ItemDef d) => E.Blocked(d, Deals.Price(d));

        Btn Good(ItemDef d)
        {
            var b = new Btn(() => Pick(d, true), null)
            {
                name = d.id,
                Tick = null,
                RingRound = 16,
                RingGap = 1,
            };
            b.Focus_ = () =>
            {
                if (Nav && item != d)
                    Pick(d, false);
            };
            Dress(b, d);
            return b;
        }

        void Dress(Btn b, ItemDef d)
        {
            b.Clear();
            var why = State(d);
            bool mine = why is "Yours" or "You have better",
                first = why != null && why.StartsWith("First");
            var price = Deals.Price(d);
            int deal = Deals.Of(d.id);
            b.Face = (p, r, me) =>
            {
                if (item == d)
                {
                    Craft.Box(p, new Rect(4, 2, r.width - 8, 164), 16, Craft.Fade(Craft.Bulb, 0.20f));
                    Craft.Round(p, new Rect(4, 2, r.width - 8, 164), 16);
                    Craft.Line(p, Craft.Bulb, 4);
                }
                else if (me.Hot)
                    Craft.Box(p, new Rect(4, 2, r.width - 8, 164), 16, Craft.Fade(Craft.Bulb, 0.10f));
                Craft.Oval(p, new(r.center.x, 164), 66, 7, Craft.Fade(Craft.Ink, 0.4f));
            };
            var v = new ModelView(ModelOf(d))
            {
                Spin = 0,
                Yaw = 28,
                Tilt = TiltOf(d),
                Rim = 2.5f,
            }.At(16, 8, 180, 156);
            if (mine)
                v.style.opacity = 0.55f;
            b.Add(v);
            if (mine)
            {
                var s = Stamp(why == "Yours" ? "YOURS" : "GOT BETTER", why == "Yours" ? Craft.Mint : Craft.Steel, why == "Yours" ? 24 : 17, 136, 46, -9);
                s.At(38, 96);
                b.Add(s);
            }
            else
            {
                var tag = PriceTag(
                    d,
                    price,
                    deal,
                    first ? Craft.Paper
                        : why == null ? Craft.Mustard
                        : Craft.Cream,
                    why == null ? Craft.Ink
                        : first ? Craft.Fade(Craft.Ink, 0.6f)
                        : Craft.Tomato,
                    29
                );
                tag.At(34, 180, 144, 46, d.price * 7 % 5 - 2.5f);
                b.Add(tag);
            }
            Craft.Say(d.name, '9', 18, mine ? Craft.Fade(Craft.Cream, 0.7f) : Craft.Cream, TextAnchor.UpperCenter, true).At(4, mine ? 188 : 230, 204, 44).In(b);
            if (d.repeat && E.Stock(d.id) > 0)
            {
                var n = new Drawn(
                    (p, r) =>
                    {
                        Craft.Dot(p, r.center, 21, Craft.Teal, Craft.Ink, 4);
                    }
                ).At(160, 4, 48, 48).In(b);
                Craft.Say(E.Stock(d.id).ToString(), 'b', 20, Craft.Cream, TextAnchor.MiddleCenter).At(0, 0, 48, 48).In(n);
            }
            if (Game.I.Chores?.Now?.needs == d.id && !mine && (!d.repeat || E.Stock(d.id) == 0))
            {
                var l = new Drawn(
                    (p, r) =>
                    {
                        Craft.Sheet(p, r, Craft.White, 5, 3, 0, 1.5f);
                        Craft.Tape(p, new(r.center.x, 1), -4, 40, 14);
                    }
                ).At(4, 16, 76, 44, -9).In(b);
                Craft.Say("ON DOT'S\nLIST", 'b', 12, Craft.Tomato, TextAnchor.MiddleCenter).At(0, 3, 76, 42).In(l);
            }
        }

        /// <summary>A tag in Hank's hand. A won haggle crosses the old price out.</summary>
        static VisualElement PriceTag(ItemDef d, float price, int deal, Color fill, Color ink, float size)
        {
            var t = new Drawn(
                (p, r) =>
                {
                    Craft.Stroke(p, new(r.x + 18, r.y + r.height * 0.5f), new(r.x + 26, r.y - 22), Craft.TwineLight, 3);
                    Craft.Tag(p, r, deal > 0 ? Craft.Mint : fill, 4);
                }
            )
            {
                name = "tag",
            };
            t.style.transformOrigin = new TransformOrigin(18, 0);
            var l = Craft.Say(Ui.Money(price), 'p', size, deal > 0 ? Craft.Ink : ink, TextAnchor.MiddleCenter);
            l.style.position = Position.Absolute;
            l.style.left = size * 0.9f;
            l.style.right = 6;
            l.style.top = -size * 0.22f;
            l.style.bottom = 0;
            l.Fit(size * 0.55f);
            t.Add(l);
            return t;
        }

        // ---- the big look ------------------------------------------------------------------------------------------------------------------------------
        void Pick(ItemDef d, bool press)
        {
            if (d == null || game != null)
                return;
            bool same = d == item && !fresh;
            if (press)
                Sfx.Play("ui_tick", null, 0.6f, same ? 1.3f : 1);
            if (press && same)
            {
                (sheet.Q("buy") ?? sheet.Q("haggle"))?.Focus();
                if (bigHold != null)
                    Pop(bigHold, 0.1f);
                return;
            }
            item = d;
            pick = d.id;
            foreach (var g in goods)
                g.MarkDirtyRepaint();
            Sheet(!fresh);
            if (press && State(d) is { } why && why.StartsWith("First"))
                talk.Say("Not till you've got the " + Content.Item(d.needs).name + ". There's an order to things.");
        }

        void Sheet(bool flick)
        {
            string had = (Root.focusController?.focusedElement as VisualElement)?.name;
            bool inside = had != null && sheet.Q(had) != null;
            sheet.Clear();
            var d = item;
            var why = State(d);
            bool mine = why is "Yours" or "You have better";
            int deal = Deals.Of(d.id);
            var price = Deals.Price(d);
            new Drawn(
                (p, r) =>
                {
                    Craft.Sheet(p, r, Craft.Cream, 9, 8, 0, 2.5f);
                    Craft.Tape(p, new(64, 2), -8, 92, 28);
                    Craft.Tape(p, new(r.width - 60, 4), 7, 92, 28);
                }
            )
            {
                name = "paper",
            }
                .At(0, 0, 414, 682)
                .In(sheet);
            var window = new VisualElement { pickingMode = PickingMode.Ignore }.At(20, 22, 374, 236);
            window.style.overflow = Overflow.Hidden;
            window.style.borderTopLeftRadius =
                window.style.borderTopRightRadius =
                window.style.borderBottomLeftRadius =
                window.style.borderBottomRightRadius =
                    14;
            sheet.Add(window);
            rays = new Drawn(
                (p, r) =>
                {
                    Craft.Box(p, r, 0, Craft.Sky);
                    Craft.Rays(p, r.center + new Vector2(0, 8), 280, 12, raysTurn, Craft.Fade(Craft.White, 0.34f));
                    Craft.Oval(p, new(r.center.x, r.height - 22), 116, 15, Craft.Fade(Craft.Ink, 0.22f));
                }
            ).At(0, 0, 374, 236);
            window.Add(rays);
            bigHold = new VisualElement { pickingMode = PickingMode.Ignore }.At(62, 10, 250, 214);
            window.Add(bigHold);
            var big = new ModelView(ModelOf(d))
            {
                Spin = 34,
                Yaw = 24,
                Tilt = TiltOf(d),
                Rim = 4,
            }.At(0, 0, 250, 214);
            bigHold.Add(big);
            if (flick)
                Go(
                    0,
                    0.36f,
                    t =>
                    {
                        bigHold.style.scale = new Scale(Vector2.one * Mathf.LerpUnclamped(0.72f, 1, t));
                    },
                    OutBack
                );
            new Drawn(
                (p, r) =>
                {
                    Craft.Round(p, Craft.Inset(r, 2), 14);
                    Craft.Line(p, Craft.Ink, 5);
                }
            ).At(18, 20, 378, 240).In(sheet);
            Craft.Say(d.name, 'b', 28, Craft.Ink).At(22, 266, 372, 40).Fit(15).In(sheet);
            Craft.Say(d.line, 'p', 22, Craft.Grape, TextAnchor.UpperLeft, true).At(22, 300, 376, 74).Fit(17).In(sheet);
            float y = d.line.Length > 36 ? 378 : 346;
            foreach (var f in d.facts)
            {
                bool two = f.Length > 37;
                new Drawn(
                    (p, r) =>
                    {
                        Craft.StarPath(p, r.center, 9, 4.5f, 5, 0);
                        Craft.Fill(p, Craft.Tomato);
                    }
                ).At(22, y + 4, 22, 22).In(sheet);
                Craft.Say(f, '7', 19, Craft.Ink, TextAnchor.UpperLeft, true).At(50, y + 2, 346, two ? 50 : 28).In(sheet);
                y += two ? 52 : 31;
            }
            if (d.repeat)
            {
                int n = E.Stock(d.id);
                new Drawn(
                    (p, r) =>
                    {
                        Craft.Dot(p, r.center, 8, Craft.Teal);
                    }
                ).At(22, y + 4, 22, 22).In(sheet);
                Craft
                    .Say(
                        n == 0 ? "You have none"
                            : n == 1 ? "You have one"
                            : "You have " + n,
                        '9',
                        19,
                        Craft.TealDark
                    )
                    .At(50, y + 2, 346, 28)
                    .In(sheet);
            }
            if (mine)
            {
                var s = Stamp(
                    why == "Yours" ? "SOLD" : "YOU HAVE BETTER",
                    why == "Yours" ? Craft.Tomato : Craft.Steel,
                    why == "Yours" ? 54 : 27,
                    why == "Yours" ? 250 : 330,
                    why == "Yours" ? 92 : 66,
                    -8
                );
                s.name = "sold";
                s.At(why == "Yours" ? 82 : 42, 562);
                sheet.Add(s);
                if (why == "Yours")
                {
                    var note = new Drawn(
                        (p, r) =>
                        {
                            Craft.Sheet(p, r, Craft.White, 12, 4, 0, 1.5f);
                            Craft.Tape(p, new(r.center.x, 1), -3, 64, 18);
                        }
                    ).At(26, 446, 362, 88, 1).In(sheet);
                    Craft.Say(HowTo(d), '7', 19, Craft.Ink, TextAnchor.MiddleCenter, true).At(14, 10, 334, 72).Fit(14).In(note);
                }
            }
            else
            {
                var tag = PriceTag(d, price, deal, Craft.Mustard, Craft.Ink, 42);
                tag.name = "bigtag";
                tag.At(26, 494, deal > 0 ? 196 : 212, 64, -2);
                sheet.Add(tag);
                Go(0, 1.1f, t => tag.style.rotate = new Rotate(-2 + Mathf.Sin(t * 13) * 7 * (1 - t) * (1 - t)), Lin);
                if (deal > 0)
                {
                    var old = Craft.Say(Ui.Money(d.price), 'p', 27, Craft.Fade(Craft.Ink, 0.65f), TextAnchor.MiddleCenter).At(236, 496, 150, 44);
                    sheet.Add(old);
                    new Drawn((p, r) => Craft.Crayon(p, new(18, r.height * 0.62f), new(r.width - 18, r.height * 0.42f), Craft.Tomato, 3, 7))
                        .At(236, 496, 150, 44)
                        .In(sheet);
                    Craft.Say(deal > 1 ? "PERFECT DEAL" : "DEAL, TODAY ONLY", '9', 15, Craft.TealDark, TextAnchor.MiddleCenter).At(230, 536, 164, 24).In(sheet);
                }
                else if (d.pack > 1)
                    Craft.Say("for " + d.pack, '7', 20, Craft.Fade(Craft.Ink, 0.75f)).At(252, 504, 140, 44).In(sheet);
                Btn buy;
                if (why == null)
                {
                    buy = Btn.Sign("BUY IT", Buy, Craft.Tomato, Craft.Cream, 34);
                    buy.Tick = null;
                }
                else if (why.StartsWith("First"))
                {
                    buy = Btn.Sign(
                        why.ToUpperInvariant(),
                        () =>
                        {
                            var n = Content.Item(d.needs);
                            pick = n.id;
                            if (n.shelf == shelf)
                            {
                                Pick(n, false);
                                GoodOf(n.id)?.Focus();
                            }
                            else
                                Show(n.shelf);
                        },
                        Craft.Steel,
                        Craft.White,
                        24
                    );
                    buy.Q<Label>("words").Fit(13);
                }
                else
                {
                    float lacks = price - S.money;
                    buy = Btn.Sign(
                        why == "Too dear" ? Ui.Money(Mathf.Max(0.01f, lacks)) + " SHORT" : "NOT YET",
                        No,
                        Craft.Mix(Craft.Steel, Craft.Cream, 0.35f),
                        Craft.Ink,
                        27
                    );
                    buy.Tick = null;
                }
                buy.name = "buy";
                buy.At(22, 580, deal > 0 || why != null && why != "Too dear" ? 370 : 212, 82);
                sheet.Add(buy);
                if (deal == 0 && (why == null || why == "Too dear"))
                {
                    bool tried = Deals.Tried(d.id);
                    var h = Btn.Sign(
                        tried ? "NO DEAL\nTODAY" : "HAGGLE",
                        Haggle,
                        tried ? Craft.Mix(Craft.Steel, Craft.Cream, 0.35f) : Craft.Teal,
                        tried ? Craft.Fade(Craft.Ink, 0.7f) : Craft.Cream,
                        tried ? 17 : 24
                    );
                    h.name = "haggle";
                    h.At(246, 580, 148, 82);
                    sheet.Add(h);
                }
            }
            if (flick)
                Go(0, 0.22f, t => sheet.style.rotate = new Rotate((1 - t) * 1.4f), OutBack);
            if (inside)
                (sheet.Q(had) ?? sheet.Q("buy") ?? First)?.Focus();
        }

        // ---- buying -----------------------------------------------------------------------------------------------------------------------------------------
        void No()
        {
            Sfx.Play("deny", null, 0.8f);
            Shake(sheet.Q("buy"));
            purse.Kick(90);
            hank.Shrug();
            talk.Say(Broke[Random.Range(0, Broke.Length)]);
        }

        void Buy()
        {
            if (game != null)
                return;
            var d = item;
            int deal = Deals.Of(d.id);
            var price = Deals.Price(d);
            bool short_ = State(d) == "Too dear";
            if (!E.Buy(d, deal > 0, deal > 1 ? Deals.Extra : 0))
            {
                if (short_)
                    No();
                else
                    Sheet(false);
                return;
            }
            Deals.Use(d.id);
            lesson = HowTo(d);
            coins = 0;
            Sfx.Play("buy");
            Sfx.Play("coin", null, 0.6f);
            purse.Kick(-200);
            Bits.Coins(Spot(purse) + new Vector2(0, 14), new Vector2(116, 700), Mathf.Clamp(Mathf.RoundToInt(3 + Mathf.Sqrt(price)), 5, 20));
            hank.Hop();
            talk.Say(lesson);
            var at = Spot(bigHold);
            var tagAt = sheet.Q("bigtag") is { } tag ? Spot(tag) : at;
            Sheet(false);
            var good = GoodOf(d.id);
            foreach (var g in goods)
                if (Content.Item(g.name) is { } gi)
                    Dress(g, gi);
            if (good != null)
                Pop(good, 0.12f);
            Rip(tagAt, price, deal);
            Fly(d, at);
            if (d.repeat)
                return;
            var sold = sheet.Q("sold");
            if (sold != null)
            {
                sold.style.scale = new Scale(Vector2.one * 2.6f);
                Slam(sold, -8, 0.28f, () =>
                {
                    Sfx.Play("land", null, 0.9f, 0.75f);
                    Sfx.Play("striker_hit", null, 0.25f, 1.5f);
                    Go(0, 0.3f, t => sheet.style.translate = new Translate(Mathf.Sin(t * 30) * 7 * (1 - t), Mathf.Sin(t * 22) * 5 * (1 - t)), Lin);
                    Bits.Crumbs(Spot(sold), 12, Craft.Tomato);
                });
            }
        }

        /// <summary>The tag tears off its string and tumbles away.</summary>
        void Rip(Vector2 at, float price, int deal)
        {
            var t = PriceTag(item, price, deal, Craft.Mustard, Craft.Ink, 42);
            t.At(at.x - 106, at.y - 32, 212, 64);
            fx.Add(t);
            float x = 0;
            Sfx.Play("snip", null, 0.5f, 1.3f);
            Go(
                0,
                0.85f,
                k =>
                {
                    x = k * -150;
                    t.style.translate = new Translate(x, k * k * 620 - Mathf.Sin(k * Mathf.PI) * 130);
                    t.style.rotate = new Rotate(-2 - k * 240);
                    t.style.opacity = Mathf.Min(1, (1 - k) * 4);
                },
                Lin,
                () => t.RemoveFromHierarchy()
            );
        }

        /// <summary>The thing itself takes a breath and jumps at the player.</summary>
        void Fly(ItemDef d, Vector2 at)
        {
            var v = new ModelView(ModelOf(d))
            {
                Spin = 90,
                Yaw = 24,
                Tilt = TiltOf(d),
                Rim = 4,
            }.At(at.x - 125, at.y - 107, 250, 214);
            fx.Add(v);
            var to = new Vector2(W / 2, H * 0.98f);
            if (!d.repeat)
                bigHold.style.opacity = 0;
            Go(
                0.06f,
                0.24f,
                t =>
                {
                    var k = 1 - Mathf.Sin(t * Mathf.PI * 0.5f) * 0.16f;
                    v.style.scale = new Scale(new Vector2(2 - k, k));
                    v.style.translate = new Translate(0, t * 12);
                },
                Smooth,
                () => Sfx.Play("jump", null, 0.6f, 1.1f)
            );
            Go(
                0.30f,
                0.62f,
                t =>
                {
                    var q = Vector2.Lerp(at, to, t) + Vector2.down * (Mathf.Sin(t * Mathf.PI) * 210);
                    v.style.translate = new Translate(q.x - at.x, q.y - at.y);
                    var k = Mathf.Lerp(0.9f, 2.1f, t);
                    v.style.scale = new Scale(new Vector2(k, k));
                    v.style.opacity = Mathf.Clamp01((1 - t) * 5);
                    v.style.rotate = new Rotate(t * 26);
                },
                InQuad,
                () =>
                {
                    v.RemoveFromHierarchy();
                    Sfx.Play("button_get", null, 0.6f, 0.8f);
                    if (!d.repeat)
                        Go(0, 0.3f, t =>
                        {
                            bigHold.style.opacity = t * 0.8f;
                        });
                }
            );
        }

        // ---- haggling ---------------------------------------------------------------------------------------------------------------------------------------
        void Haggle()
        {
            if (game != null)
                return;
            var d = item;
            if (Deals.Tried(d.id))
            {
                Sfx.Play("deny", null, 0.6f);
                Shake(sheet.Q("haggle"));
                talk.Say(Again[Random.Range(0, Again.Length)]);
                hank.Shrug();
                return;
            }
            var why = State(d);
            if (why != null && why != "Too dear")
                return;
            game = new HaggleGame(
                d,
                end => Struck(d, end),
                () =>
                {
                    game?.RemoveFromHierarchy();
                    game = null;
                    (sheet.Q("buy") ?? First)?.Focus();
                }
            );
            Stage.Add(game);
            Bits.BringToFront();
            hank.View.BringToFront();
            talk.BringToFront();
            game.Focus();
        }

        void Struck(ItemDef d, HaggleGame.End end)
        {
            Deals.Try(d.id);
            var at = game.Point(Stage);
            if (end == HaggleGame.End.Miss)
            {
                talk.Say(Content.HankLose[Random.Range(0, Content.HankLose.Length)]);
                hank.Nod();
                Bits.Crumbs(at, 10, Craft.Tomato);
                Game.I.Store();
                Sheet(false);
                foreach (var g in goods)
                    if (g.name == d.id)
                        Dress(g, d);
                return;
            }
            bool perfect = end == HaggleGame.End.Perfect;
            Deals.Win(d.id, perfect);
            S.stats.haggles++;
            Bus.Did(Deed.Haggle, d.id);
            if (perfect)
            {
                Game.I.Ribbon("haggle");
                Bits.Confetti(at, 70, 900);
                Bits.Sparks(at, 14, Craft.Mustard, 620, 13);
                After(0.12f, () => Sfx.Play("cash_big", null, 0.5f));
            }
            else
                Bits.Sparks(at, 10, Craft.Mint, 420, 10);
            hank.Shrug();
            var line = Content.HankWin[Random.Range(0, Content.HankWin.Length)];
            talk.Say(perfect ? "Robbery. And you did it with a smile." : line);
            foreach (var g in goods)
                if (g.name == d.id)
                    Dress(g, d);
            Sheet(false);
        }

        // ---- every frame --------------------------------------------------------------------------------------------------------------------------------------
        protected override bool Step()
        {
            if (game == null)
                return false;
            game.Finish();
            return true;
        }

        protected override void Frame(float dt)
        {
            purse.Tick(dt);
            talk.Tick(dt);
            game?.Tick(dt);
            raysTurn += dt * 9;
            rays?.MarkDirtyRepaint();
            int lit = (int)(Clock * 3);
            if (lit != bulbs)
            {
                bulbs = lit;
                signBulbs?.MarkDirtyRepaint();
            }
            if (game != null || Leaving)
                return;
            var f = Flip();
            if (f != 0)
                for (int k = shelf + f; k >= 0 && k < 6; k += f)
                    if (E.ShelfOpen(k))
                    {
                        Sfx.Play("creak", null, 0.5f, 1.5f);
                        Pop(crates[k], 0.06f);
                        Show(k);
                        First?.Focus();
                        break;
                    }
        }

        int bulbs = -1;

        public override void Close()
        {
            base.Close();
            game = null;
            shelfBox = sheet = null;
            rays = bigHold = null;
            if (!Game.I || !Game.I.Ready)
                return;
            if (lesson != null)
            {
                var l = lesson;
                lesson = null;
                Bus.Say(Speaker.Hank, l);
            }
            Game.I.Store();
        }

        // for the test pilot
        public ItemDef Item => item;
        public HaggleGame Game_ => game;

        public void Press(string button)
        {
            using var e = NavigationSubmitEvent.GetPooled();
            var b = Stage.Q(button);
            e.target = b;
            b?.SendEvent(e);
        }

        public string Says => talk.Text;
    }
}
