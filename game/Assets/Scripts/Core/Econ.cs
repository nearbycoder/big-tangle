using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Money, upgrades, perks and prices. Pure rules on top of SaveData, no scene needed.</summary>
    public sealed class Econ
    {
        public readonly SaveData S;

        /// <summary>Set by events: 1.5 while the tour bus is here.</summary>
        public float priceBoost = 1f;

        public Econ(SaveData s)
        {
            S = s;
        }

        // ---- upgrades -----------------------------------------------------------------------------------------------
        public bool Has(string item) => S.items.Contains(item);

        public bool Open(string place) => S.unlocked.Contains(place);

        /// <summary>Best tier owned of a kind of tool ("rake", "basket"...). Everybody starts with the shears and the wicker basket.</summary>
        public int Tier(string slot)
        {
            int t = slot is "shears" or "basket" ? 1 : 0;
            foreach (var id in S.items)
            {
                var d = Content.Item(id);
                if (d != null && d.slot == slot && d.tier > t)
                    t = d.tier;
            }
            return t;
        }

        public int Stock(string id)
        {
            foreach (var c in S.stock)
                if (c.id == id)
                    return c.n;
            return 0;
        }

        public void AddStock(string id, int n)
        {
            foreach (var c in S.stock)
                if (c.id == id)
                {
                    c.n = Mathf.Max(0, c.n + n);
                    return;
                }
            S.stock.Add(new Count { id = id, n = Mathf.Max(0, n) });
        }

        public int Perk(string id)
        {
            foreach (var p in S.perks)
                if (p.id == id)
                    return p.n;
            return 0;
        }

        public float Bonus(string stat)
        {
            float v = 0;
            foreach (var p in Content.Perks)
                if (p.stat == stat)
                    v += p.add * Perk(p.id);
            return v;
        }

        public void AddPerk(string id)
        {
            foreach (var p in S.perks)
                if (p.id == id)
                {
                    p.n++;
                    return;
                }
            S.perks.Add(new Count { id = id, n = 1 });
        }

        // ---- what upgrades and perks add up to --------------------------------------------------------------------------
        public float Snip => Content.SnipPower[Tier("shears")] * (1 + Bonus("snip"));
        public float Rake => Content.RakePower[Tier("rake")] * (1 + Bonus("rake"));
        public float RakeRadius => Content.RakeRadius[Tier("rake")];
        public float RakeTime => Content.RakeTime[Tier("rake")];
        public float Grind => Content.GrindPower[Tier("grinder")] * (1 + Bonus("rake"));
        public int BasketSize => Mathf.RoundToInt(Content.BasketSize[Tier("basket")] * (1 + Bonus("basket")));
        public float PullReach => 3.4f + (Tier("gloves") >= 1 ? 1.6f : 0) + (Tier("gloves") >= 2 ? 0.8f : 0);
        public float GatherReach => (2.7f + 1.5f * Tier("balloon")) * (1 + Bonus("gather"));
        public float Speed =>
            (1 + Bonus("speed"))
            * (
                Tier("shoes") switch
                {
                    0 => 1f,
                    1 => 1.18f,
                    _ => 1.35f,
                }
            );
        public float Jump => (1 + Bonus("jump")) * (Tier("shoes") >= 2 ? 1.2f : 1f);
        public float RunTime => 3f + Bonus("runtime");
        public float RunMax => 2f + Bonus("runmax");
        public float Tightness => 1f / (1 + Bonus("calm"));
        public float RocketSize => 1 + Bonus("rocket");
        public float DaySeconds => 480f + Bonus("day");
        public float CatSpeed => 1 + Bonus("cats");
        public float DilloSpeed => 1 + Bonus("dillos");
        public float HaggleOff => 0.20f + Bonus("haggle");
        public float Legacy => 1f + 0.5f * S.loops;

        // ---- prices -------------------------------------------------------------------------------------------------
        public float Price(Mat m) => Content.Of(m).price * (1 + Bonus("price")) * (m == Mat.Button ? 1 + Bonus("button") : 1) * priceBoost * Legacy;

        public float CurioPrice(CurioDef c) => Mathf.Round(c.price * (1 + Bonus("curio")) * priceBoost * Legacy);

        public int BasketCount
        {
            get
            {
                int n = 0;
                foreach (var k in S.basket)
                    n += k;
                return n;
            }
        }
        public float BasketValue
        {
            get
            {
                float v = 0;
                for (int i = 0; i < S.basket.Length; i++)
                    v += S.basket[i] * Price((Mat)i);
                return v;
            }
        }

        public void Earn(float amount, string reason, Vector3? at = null)
        {
            if (amount <= 0)
                return;
            S.money += amount;
            S.earnedToday += amount;
            S.stats.earned += amount;
            S.stats.bestDay = Mathf.Max(S.stats.bestDay, S.earnedToday);
            Bus.Money(amount, reason, at);
        }

        public bool Spend(float amount, string reason)
        {
            if (S.money + 0.001f < amount)
                return false;
            S.money = Mathf.Max(0, S.money - amount);
            S.stats.spent += amount;
            Bus.Money(-amount, reason, null);
            return true;
        }

        /// <summary>For the pay slip.</summary>
        public void Sold(Mat m, int n, float pay)
        {
            while (S.todayMat.Count < 10)
            {
                S.todayMat.Add(0);
                S.todayPay.Add(0);
            }
            S.todayMat[(int)m] += n;
            S.todayPay[(int)m] += pay;
            S.soldMat[(int)m] += n;
        }

        // ---- the shop -----------------------------------------------------------------------------------------------
        public bool ShelfOpen(int shelf) => shelf == 0 ? Open("hank") : Open("shelf_" + shelf);

        public bool Owned(ItemDef d) => !d.repeat && Has(d.id);

        /// <summary>Why an item cannot be bought, or null. A better tool makes the lesser one pointless, so it counts as owned.</summary>
        public string Blocked(ItemDef d, float price)
        {
            if (Owned(d))
                return "Yours";
            if (!d.repeat && Tier(d.slot) >= d.tier && d.slot != "can")
                return "You have better";
            if (!ShelfOpen(d.shelf))
                return "Not yet";
            if (d.needs != null && !Has(d.needs) && Tier(Content.Item(d.needs).slot) < Content.Item(d.needs).tier)
                return "First: " + Content.Item(d.needs).name;
            return S.money + 0.001f < price ? "Too dear" : null;
        }

        /// <summary>extra: further off for a perfect haggle (0.08).</summary>
        public float PriceOf(ItemDef d, bool haggled, float extra = 0) => haggled ? Mathf.Floor(d.price * (1 - HaggleOff - extra) * 100) / 100f : d.price;

        public bool Buy(ItemDef d, bool haggled, float extra = 0)
        {
            var price = PriceOf(d, haggled, extra);
            if (Blocked(d, price) != null || !Spend(price, d.name))
                return false;
            if (d.repeat)
                AddStock(d.id, d.pack);
            else
                S.items.Add(d.id);
            Bus.Bought(d);
            Bus.Did(Deed.Buy, d.id);
            return true;
        }

        // ---- breakfast ----------------------------------------------------------------------------------------------
        public List<PerkDef> OfferPerks(System.Random rng, int n = 3)
        {
            bool Ready(PerkDef p) =>
                Perk(p.id) < p.max
                && (
                    p.requires == null
                    || (
                        p.requires == "cat" ? S.cats.Any(c => c > 0)
                        : p.requires == "dillo" ? S.dillos.Any(c => c > 0)
                        : Open(p.requires)
                    )
                );
            var pool = Content.Perks.Where(Ready).ToList();
            var pick = new List<PerkDef>();
            while (pick.Count < n && pool.Count > 0)
            {
                var k = rng.Next(pool.Count);
                pick.Add(pool[k]);
                pool.RemoveAt(k);
            }
            return pick;
        }
    }
}
