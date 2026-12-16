using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BigTangle
{
    /// <summary>What the ball is made of, from the outside in. The order is part of the save format.</summary>
    public enum Mat : byte
    {
        Twine,
        Wool,
        Lights,
        Hose,
        Braid,
        Tape,
        Cable,
        Knot,
        Silk,
        Button,
        None = 255,
    }

    /// <summary>Everything a chore can wait for. Raised with Bus.Did(deed, detail, amount).</summary>
    public enum Deed
    {
        Cut,
        Pull,
        Rake,
        Gather,
        SellBasket,
        SellBalls,
        SellValue,
        Buy,
        BuyCat,
        BuyDillo,
        CatLevel,
        Run,
        RideLift,
        Curio,
        Tin,
        Snapback,
        Slack,
        Break,
        StandOnTop,
        Moth,
        Blast,
        Pin,
        OldKnot,
        TouchSilk,
        Unwind,
        Choose,
        Haggle,
        Pet,
        Listen,
        Postcard,
        Breakfast,
        Boots,
        Tumbleweed,
        Bus,
    }

    public sealed class MatDef
    {
        public Mat id;
        public string name,
            plural;
        public float price,
            hardness;
        public int tool;
        public Color color;
        public string needs;
    }

    public sealed class ItemDef
    {
        public string id,
            name,
            line,
            model;
        public float price;
        public int shelf;
        public string slot;
        public int tier;
        public string needs;
        public int pack = 1;
        public bool repeat;
        public string[] facts = Array.Empty<string>();
    }

    public sealed class ChoreDef
    {
        public string id,
            title,
            tip,
            needs,
            unlock,
            unlockName,
            marker;
        public Deed deed;
        public string detail;
        public float count = 1,
            pay;
        public bool money;
        public string done;
    }

    public sealed class PerkDef
    {
        public string id,
            name,
            line;
        public string stat;
        public float add;
        public int max = 3;
        public string requires;
    }

    public sealed class CurioDef
    {
        public string id,
            name,
            line;
        public float price;
        public int depth;
    }

    public sealed class PostcardDef
    {
        public string id,
            date,
            text;
    }

    public sealed class RibbonDef
    {
        public string id,
            name,
            line;
        public bool secret;
    }

    /// <summary>Every number and nearly every word of the game.</summary>
    public static class Content
    {
        static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        // ---- the ball ------------------------------------------------------------------------------------------------
        public static readonly MatDef[] Mats =
        {
            new()
            {
                id = Mat.Twine,
                name = "Twine",
                plural = "twine",
                price = 0.40f,
                hardness = 1f,
                tool = 0,
                color = Hex("#CFA468"),
            },
            new()
            {
                id = Mat.Wool,
                name = "Wool",
                plural = "wool",
                price = 0.65f,
                hardness = 1f,
                tool = 1,
                color = Hex("#E2654A"),
                needs = "rake_1",
            },
            new()
            {
                id = Mat.Lights,
                name = "Christmas Lights",
                plural = "Christmas lights",
                price = 1.30f,
                hardness = 1.1f,
                tool = 1,
                color = Hex("#3FA36A"),
                needs = "rake_1",
            },
            new()
            {
                id = Mat.Hose,
                name = "Garden Hose",
                plural = "garden hose",
                price = 1.00f,
                hardness = 1.9f,
                tool = 2,
                color = Hex("#3E9C5B"),
                needs = "rake_2",
            },
            new()
            {
                id = Mat.Braid,
                name = "Gold Braid",
                plural = "gold braid",
                price = 4.00f,
                hardness = 2.2f,
                tool = 2,
                color = Hex("#F0B93A"),
                needs = "rake_2",
            },
            new()
            {
                id = Mat.Tape,
                name = "Cassette Tape",
                plural = "cassette tape",
                price = 2.40f,
                hardness = 2.8f,
                tool = 3,
                color = Hex("#4A3340"),
                needs = "rake_3",
            },
            new()
            {
                id = Mat.Cable,
                name = "Steel Cable",
                plural = "steel cable",
                price = 1.70f,
                hardness = 3.0f,
                tool = 4,
                color = Hex("#8FA0AB"),
                needs = "grinder_1",
            },
            new()
            {
                id = Mat.Knot,
                name = "The Old Knot",
                plural = "Old Knot",
                price = 2.80f,
                hardness = 99f,
                tool = 5,
                color = Hex("#2C2430"),
                needs = "rocket_3",
            },
            new()
            {
                id = Mat.Silk,
                name = "Silk",
                plural = "silk",
                price = 6.00f,
                hardness = 1f,
                tool = 6,
                color = Hex("#FFF0CF"),
            },
            new()
            {
                id = Mat.Button,
                name = "Buttons",
                plural = "buttons",
                price = 2.00f,
                hardness = 1f,
                tool = 0,
                color = Hex("#F29BB4"),
            },
        };

        public static MatDef Of(Mat m) => Mats[(int)m];

        // ---- Hank's Tailgate -----------------------------------------------------------------------------------------
        public static readonly string[] Shelves = { "Tailgate", "Truck Bed", "Under the Tarp", "Glove Box", "Don't Ask", "Hank's Own Stash" };

        public static readonly ItemDef[] Items =
        {
            // Tailgate
            new()
            {
                id = "rake_1",
                name = "Hand Rake",
                line = "It has five fingers. So did the last fella.",
                price = 9,
                shelf = 0,
                slot = "rake",
                tier = 1,
                facts = new[] { "Digs wool and Christmas lights" },
            },
            new()
            {
                id = "shears_2",
                name = "Kitchen Shears",
                line = "Never been in a kitchen.",
                price = 16,
                shelf = 0,
                slot = "shears",
                tier = 2,
                facts = new[] { "Cuts twine 60% faster" },
            },
            new()
            {
                id = "basket_2",
                name = "Laundry Basket",
                line = "Smells like somebody's Tuesday.",
                price = 24,
                shelf = 0,
                slot = "basket",
                tier = 2,
                facts = new[] { "Holds 35" },
            },
            new()
            {
                id = "gloves_1",
                name = "Work Gloves",
                line = "Two of them. I checked.",
                price = 20,
                shelf = 0,
                slot = "gloves",
                tier = 1,
                facts = new[] { "Pull straps from farther away", "Pulling one strap loosens the next" },
            },
            new()
            {
                id = "shoes_1",
                name = "Good Sneakers",
                line = "Previous owner left in a hurry.",
                price = 28,
                shelf = 0,
                slot = "shoes",
                tier = 1,
                facts = new[] { "Run 18% faster" },
            },
            // Truck Bed
            new()
            {
                id = "rake_2",
                name = "Bow Rake",
                line = "For serious leaves.",
                price = 48,
                shelf = 1,
                slot = "rake",
                tier = 2,
                needs = "rake_1",
                facts = new[] { "Digs garden hose and gold braid", "Bigger bite" },
            },
            new()
            {
                id = "balloon_1",
                name = "Party Balloon",
                line = "Rub it on your hair. Trust me.",
                price = 34,
                shelf = 1,
                slot = "balloon",
                tier = 1,
                facts = new[] { "Static: loose yarn jumps to you from farther off" },
            },
            new()
            {
                id = "shears_3",
                name = "Hedge Clippers",
                line = "The hedge lost.",
                price = 62,
                shelf = 1,
                slot = "shears",
                tier = 3,
                needs = "shears_2",
                facts = new[] { "Cuts most straps in one bite" },
            },
            new()
            {
                id = "lamp_1",
                name = "Miner's Lamp",
                line = "The mine's fine. Don't ask about the miner.",
                price = 30,
                shelf = 1,
                slot = "lamp",
                tier = 1,
                facts = new[] { "Twice the light in tunnels" },
            },
            new()
            {
                id = "pack_1",
                name = "Fanny Pack",
                line = "In some countries you have to ask for it differently.",
                price = 42,
                shelf = 1,
                slot = "pack",
                tier = 1,
                facts = new[] { "Pocket one lost thing and keep your hands free" },
            },
            // Under the Tarp
            new()
            {
                id = "can_1",
                name = "Listening Can",
                line = "Hold the open end to your ear. No, the other ear.",
                price = 55,
                shelf = 2,
                slot = "can",
                tier = 1,
                facts = new[] { "Hears lost things and button tins inside the ball" },
            },
            new()
            {
                id = "basket_3",
                name = "Half a Shopping Cart",
                line = "The good half.",
                price = 95,
                shelf = 2,
                slot = "basket",
                tier = 3,
                needs = "basket_2",
                facts = new[] { "Holds 55" },
            },
            new()
            {
                id = "gloves_2",
                name = "Welding Gloves",
                line = "Good up to nine hundred degrees of string.",
                price = 90,
                shelf = 2,
                slot = "gloves",
                tier = 2,
                needs = "gloves_1",
                facts = new[] { "Pulling a strap takes a cut neighbour along" },
            },
            new()
            {
                id = "pins",
                name = "Safety Pins, 3 pack",
                line = "Giant ones. For giant safety.",
                price = 30,
                shelf = 2,
                slot = "pins",
                tier = 1,
                pack = 3,
                repeat = true,
                facts = new[] { "Holds a tunnel open through any snapback", "Lights it up, too" },
            },
            new()
            {
                id = "mothballs",
                name = "Mothballs, 3 pack",
                line = "Don't lick 'em twice.",
                price = 18,
                shelf = 2,
                slot = "mothballs",
                tier = 1,
                pack = 3,
                repeat = true,
                facts = new[] { "Throw one: no moths around it for a minute", "Calms the ball a little" },
            },
            // Glove Box
            new()
            {
                id = "boots_1",
                name = "Velcro Boots",
                line = "Loops on the ball, hooks on your feet. It's just science.",
                price = 130,
                shelf = 3,
                slot = "boots",
                tier = 1,
                facts = new[] { "Walk on the ball. Any side of it" },
            },
            new()
            {
                id = "rake_3",
                name = "The Thresher",
                line = "It's a rake the way a wolf's a dog.",
                price = 160,
                shelf = 3,
                slot = "rake",
                tier = 3,
                needs = "rake_2",
                facts = new[] { "Digs cassette tape", "Takes hose by the armful" },
            },
            new()
            {
                id = "can_2",
                name = "Two Cans and a Horn",
                line = "Stereo.",
                price = 110,
                shelf = 3,
                slot = "can",
                tier = 2,
                needs = "can_1",
                facts = new[] { "Hears twice as deep", "Hears gold braid and tape" },
            },
            new()
            {
                id = "shoes_2",
                name = "Track Spikes",
                line = "State finals, 1974. I don't talk about it.",
                price = 95,
                shelf = 3,
                slot = "shoes",
                tier = 2,
                needs = "shoes_1",
                facts = new[] { "Run 35% faster", "Jump higher" },
            },
            new()
            {
                id = "zapper",
                name = "Porch Zapper",
                line = "Bzzt. That's the whole pitch.",
                price = 120,
                shelf = 3,
                slot = "zapper",
                tier = 1,
                facts = new[] { "Keeps moths off your yarn at the barn and the dish" },
            },
            // Don't Ask
            new()
            {
                id = "grinder_1",
                name = "Angle Grinder",
                line = "It also grinds straight ahead.",
                price = 240,
                shelf = 4,
                slot = "grinder",
                tier = 1,
                facts = new[] { "Cuts steel cable" },
            },
            new()
            {
                id = "rocket_1",
                name = "Cherry Bombs, 3 pack",
                line = "Legal in this county till noon.",
                price = 45,
                shelf = 4,
                slot = "rocket_1",
                tier = 1,
                pack = 3,
                repeat = true,
                facts = new[] { "Blasts wool, hose and tape", "Four second fuse" },
            },
            new()
            {
                id = "rocket_2",
                name = "Grand Finale Jr., 2 pack",
                line = "For when the party's over and you want everyone to know.",
                price = 90,
                shelf = 4,
                slot = "rocket_2",
                tier = 1,
                pack = 2,
                repeat = true,
                facts = new[] { "Big hole. Goes through cable", "Four second fuse" },
            },
            new()
            {
                id = "shears_4",
                name = "Jaws of Strife",
                line = "Fire department wanted them back. Fire department didn't ask nice.",
                price = 260,
                shelf = 4,
                slot = "shears",
                tier = 4,
                needs = "shears_3",
                facts = new[] { "Cuts a strap and everything touching it" },
            },
            new()
            {
                id = "basket_4",
                name = "Claw-foot Tub",
                line = "Still has the ring.",
                price = 280,
                shelf = 4,
                slot = "basket",
                tier = 4,
                needs = "basket_3",
                facts = new[] { "Holds 90" },
            },
            new()
            {
                id = "chute",
                name = "Pneumatic Chute",
                line = "Goes fwoomp.",
                price = 210,
                shelf = 4,
                slot = "chute",
                tier = 1,
                facts = new[] { "Sell right at the foot of the ball" },
            },
            // Hank's Own Stash
            new()
            {
                id = "rake_4",
                name = "Motor Rake",
                line = "Pull the cord. Stand behind it. Behind it.",
                price = 420,
                shelf = 5,
                slot = "rake",
                tier = 4,
                needs = "rake_3",
                facts = new[] { "Hold it down and walk forward" },
            },
            new()
            {
                id = "grinder_2",
                name = "Plasma Cutter",
                line = "Fell off something moving very fast.",
                price = 460,
                shelf = 5,
                slot = "grinder",
                tier = 2,
                needs = "grinder_1",
                facts = new[] { "Goes through cable like wool" },
            },
            new()
            {
                id = "rocket_3",
                name = "The Reverend",
                line = "One of these and you'll get religion.",
                price = 160,
                shelf = 5,
                slot = "rocket_3",
                tier = 1,
                pack = 1,
                repeat = true,
                facts = new[] { "Goes through anything", "Even the Old Knot", "Five second fuse. Run" },
            },
            new()
            {
                id = "balloon_2",
                name = "Static Hat",
                line = "Don't touch doorknobs. Don't touch me.",
                price = 240,
                shelf = 5,
                slot = "balloon",
                tier = 2,
                needs = "balloon_1",
                facts = new[] { "Yarn comes to you on its own" },
            },
        };
        static Dictionary<string, ItemDef> itemMap;

        public static ItemDef Item(string id) => (itemMap ??= Items.ToDictionary(i => i.id)).TryGetValue(id ?? "", out var d) ? d : null;

        // Tool strength. Index = tier, 0 = bare hands
        public static readonly float[] SnipPower = { 0, 1.0f, 1.7f, 3.2f, 6f };
        public static readonly float[] RakePower = { 0, 1.0f, 1.9f, 3.4f, 5.4f };
        public static readonly float[] RakeRadius = { 0, 0.50f, 0.60f, 0.72f, 0.84f };
        public static readonly float[] RakeTime = { 0, 0.46f, 0.44f, 0.42f, 0.15f };
        public static readonly float[] GrindPower = { 0, 3.0f, 7.0f };
        public static readonly int[] BasketSize = { 0, 20, 35, 55, 90 };
        public static readonly float[] RocketRadius = { 0, 1.5f, 2.2f, 2.9f };
        public static readonly int[] RocketTool = { 0, 3, 4, 5 };

        /// <summary>Balls of yarn in one cubic metre of ball.</summary>
        public const float BallsPerCubicMetre = 9f;

        // ---- helpers -------------------------------------------------------------------------------------------------
        public static readonly string[] CatNames = { "Bobbin", "Purl", "Tuft", "Selvedge", "Moxie", "Gus" };
        public static readonly string[] CatLines =
        {
            "Has unravelled two sofas and a marriage.",
            "Purrs in triple time.",
            "Mostly fluff. Some malice.",
            "Works the edges.",
            "Was here before the ball, she says.",
            "Gus.",
        };
        public static readonly float[] CatPrice = { 45, 110, 190, 300, 440, 620 };
        public static readonly string[] DilloNames = { "Roly", "Dozer", "Pill", "Margaret" };
        public static readonly float[] DilloPrice = { 70, 170, 320, 520 };
        public const int CatMaxLevel = 6,
            DilloMaxLevel = 6;

        public static float CatUpgrade(int level) => Mathf.Round(30 * Mathf.Pow(1.75f, level - 1) / 5) * 5;

        public static float DilloUpgrade(int level) => Mathf.Round(35 * Mathf.Pow(1.75f, level - 1) / 5) * 5;

        /// <summary>Balls per second a cat scratches loose.</summary>
        public static float CatRate(int level) => 0.20f + 0.09f * (level - 1);

        public static int DilloLoad(int level) => 10 + 5 * (level - 1);

        public static float DilloSpeed(int level) => 4.2f + 0.45f * (level - 1);

        // ---- chores --------------------------------------------------------------------------------------------------
        public static readonly ChoreDef[] Chores =
        {
            new()
            {
                id = "pull",
                title = "Snip and pull 12 straps",
                deed = Deed.Pull,
                count = 12,
                marker = "ball",
                unlock = "barn",
                unlockName = "The Yarn Barn",
                tip = "Snip a strap until it goes slack, then pull it off.",
                done = "Look at that. First time anybody's made it smaller.",
            },
            new()
            {
                id = "sell",
                title = "Sell 2 baskets of yarn",
                deed = Deed.SellBasket,
                count = 2,
                marker = "barn",
                unlock = "hank",
                unlockName = "Hank's Tailgate",
                tip = "Gather loose yarn, carry it to the Yarn Barn and tip it in the hopper.",
                done = "Hank's here. Don't buy anything that's ticking.",
            },
            new()
            {
                id = "wool",
                title = "Sell 20 balls of wool",
                deed = Deed.SellBalls,
                detail = "Wool",
                count = 20,
                marker = "ball",
                needs = "rake_1",
                unlock = "gift",
                unlockName = "The Gift Shop",
                tip = "There's wool under the twine. You need a rake for it.",
                done = "I unlocked the Gift Shop. The lost and found is getting out of hand.",
            },
            new()
            {
                id = "curio",
                title = "Bring a lost thing to the Curio Counter",
                deed = Deed.Curio,
                count = 1,
                marker = "curio",
                unlock = "lift",
                unlockName = "The Cherry Picker",
                tip = "Folks have been losing things in that ball since 1911. Dig one out.",
                done = "So that's where that went. Here, take the keys to the Cherry Picker.",
            },
            new()
            {
                id = "lift",
                title = "Ride the Cherry Picker to the top",
                deed = Deed.RideLift,
                count = 1,
                marker = "lift",
                pay = 25,
                tip = "Hop on the platform. It goes up and all the way around.",
                done = "Nice view. That's all of it. That's the town.",
            },
            new()
            {
                id = "lights",
                title = "Sell 15 Christmas lights",
                deed = Deed.SellBalls,
                detail = "Lights",
                count = 15,
                marker = "lights",
                unlock = "shelf_1",
                unlockName = "Hank's Truck Bed",
                tip = "They're tangled into the wool. Follow the glow. Most of them are up high, so take the Cherry Picker.",
                done = "Been looking for those since Christmas of '88.",
            },
            new()
            {
                id = "run",
                title = "Get a run of 10",
                deed = Deed.Run,
                count = 10,
                marker = "ball",
                unlock = "cattery",
                unlockName = "The Cattery",
                tip = "Cut a whole patch of straps first. Then pull them one after the other, quick.",
                done = "That noise woke up the cats. You should meet the cats.",
            },
            new()
            {
                id = "cat",
                title = "Give a cat a job",
                deed = Deed.BuyCat,
                count = 1,
                marker = "cattery",
                pay = 40,
                tip = "Cats unravel things. It's the only thing they've ever wanted to do.",
                done = "Best hire I ever made. No offence.",
            },
            new()
            {
                id = "hose",
                title = "Sell $40 of garden hose",
                deed = Deed.SellValue,
                detail = "Hose",
                count = 40,
                money = true,
                marker = "hose",
                needs = "rake_2",
                unlock = "ranch",
                unlockName = "The Armadillo Ranch",
                tip = "Under the wool it's all garden hose. Bring the Bow Rake.",
                done = "We used to water the whole town. Gate's open at the ranch, by the way.",
            },
            new()
            {
                id = "dillo",
                title = "Hire an armadillo",
                deed = Deed.BuyDillo,
                count = 1,
                marker = "ranch",
                unlock = "shelf_2",
                unlockName = "Under Hank's Tarp",
                tip = "They roll through the loose yarn and carry it to the barn. Cats dig, 'dillos haul.",
                done = "Now you've got people. Sort of.",
            },
            new()
            {
                id = "tin",
                title = "Break open a button tin",
                deed = Deed.Tin,
                count = 1,
                marker = "tin",
                pay = 90,
                tip = "Big round tins, down in the hose. A Listening Can will find you one.",
                done = "Buttons! Every granny in the county just sat up straight.",
            },
            new()
            {
                id = "snap",
                title = "Let the ball snap back. On purpose",
                deed = Deed.Snapback,
                count = 1,
                marker = "ball",
                pay = 100,
                unlock = "striker",
                unlockName = "The High Striker",
                tip = "Insurance man wants to see it. Pull until it's good and tight, then stand back.",
                done = "He says we're not covered. Take the rest of the minute off.",
            },
            new()
            {
                id = "fun",
                title = "Ring the bell, or score 400 in Moth Panic",
                deed = Deed.Break,
                count = 1,
                marker = "striker",
                pay = 60,
                tip = "High Striker's out front. The arcade cabinet is in the motel lounge.",
                done = "Good. A person ought to hit something now and then.",
            },
            new()
            {
                id = "curios",
                title = "Sell 3 more lost things",
                deed = Deed.Curio,
                count = 3,
                marker = "curio",
                unlock = "shelf_3",
                unlockName = "Hank's Glove Box",
                tip = "Use the Listening Can. It points you right at them.",
                done = "Museum's filling up. I may have to dust.",
            },
            new()
            {
                id = "top",
                title = "Stand on top of the ball",
                deed = Deed.StandOnTop,
                count = 1,
                marker = "top",
                needs = "boots_1",
                pay = 120,
                tip = "Velcro Boots. Put them on close to the ball and just keep walking.",
                done = "My grandmother used to eat her lunch up there.",
            },
            new()
            {
                id = "moths",
                title = "Swat 8 moths",
                deed = Deed.Moth,
                count = 8,
                marker = "moth",
                pay = 90,
                tip = "They've started coming in broad daylight, for the loose yarn. Anything you'd hit yarn with works on moths.",
                done = "They never used to come down this low. They want something.",
            },
            new()
            {
                id = "braid",
                title = "Sell $100 of gold braid",
                deed = Deed.SellValue,
                detail = "Braid",
                count = 100,
                money = true,
                marker = "braid",
                unlock = "shelf_4",
                unlockName = "Hank's Don't Ask shelf",
                tip = "It runs in veins through the hose. You'll see it shine.",
                done = "That's off the old opera house curtain. We had an opera house.",
            },
            new()
            {
                id = "blast",
                title = "Set off a rocket in the ball",
                deed = Deed.Blast,
                count = 1,
                marker = "ball",
                needs = "rocket_1",
                pay = 100,
                tip = "Dig a hole. Light it. Leave.",
                done = "I felt that in my teeth. They're not even in.",
            },
            new()
            {
                id = "cable",
                title = "Sell $120 of steel cable",
                deed = Deed.SellValue,
                detail = "Cable",
                count = 120,
                money = true,
                marker = "cable",
                needs = "grinder_1",
                pay = 200,
                tip = "Three and a half metres down it turns to steel. Somebody really didn't want this opened.",
                done = "Who wraps a ball of twine in steel cable?",
            },
            new()
            {
                id = "pins",
                title = "Pin 2 tunnels open",
                deed = Deed.Pin,
                count = 2,
                marker = "ball",
                needs = "pins",
                pay = 80,
                tip = "Stick a Safety Pin where you want your hole to stay a hole.",
                done = "That'll hold. It's what they said about the highway.",
            },
            new()
            {
                id = "catlevel",
                title = "Train a cat to level 4",
                deed = Deed.CatLevel,
                count = 4,
                marker = "cattery",
                unlock = "shelf_5",
                unlockName = "Hank's Own Stash",
                tip = "Fish treats, at the Cattery. They're not cheap. Neither are the cats.",
                done = "Look at the hat. LOOK at the hat.",
            },
            new()
            {
                id = "tape",
                title = "Sell $120 of cassette tape",
                deed = Deed.SellValue,
                detail = "Tape",
                count = 120,
                money = true,
                marker = "tape",
                needs = "rake_3",
                pay = 220,
                tip = "Dark, shiny nests in the hose and the cable. The Thresher gets it loose.",
                done = "Played one. It's just humming. Forty minutes of humming.",
            },
            new()
            {
                id = "knot",
                title = "Blow a hole in the Old Knot",
                deed = Deed.OldKnot,
                count = 1,
                marker = "knot",
                needs = "rocket_3",
                pay = 260,
                tip = "Black, tarred, hard as iron. Nothing cuts it. Ask Hank for the Reverend.",
                done = "Orla tied that herself. My grandmother. She said never.",
            },
            new()
            {
                id = "oldknot",
                title = "Sell $300 of Old Knot",
                deed = Deed.SellValue,
                detail = "Knot",
                count = 300,
                money = true,
                marker = "knot",
                needs = "rocket_3",
                pay = 300,
                tip = "Keep blasting. You can hear it through the wall now.",
                done = "The bank called. I let it ring.",
            },
            new()
            {
                id = "silk",
                title = "Follow the hum",
                deed = Deed.TouchSilk,
                count = 1,
                marker = "middle",
                tip = "There's something soft behind the Knot. Put the tools down.",
                done = "Oh. Oh, my.",
            },
            new()
            {
                id = "unwind",
                title = "Unwind it, gently",
                deed = Deed.Unwind,
                count = 8,
                marker = "middle",
                tip = "Eight threads. Bare hands. Slow.",
                done = "So that's Pearl.",
            },
            new()
            {
                id = "choose",
                title = "Take Pearl where she should go",
                deed = Deed.Choose,
                count = 1,
                marker = "choice",
                tip = "Mr. Worsted is at the gate with a suitcase. The water tower is the highest place in town.",
                done = "",
            },
        };

        // ---- breakfast -----------------------------------------------------------------------------------------------
        public static readonly PerkDef[] Perks =
        {
            new()
            {
                id = "stack",
                name = "Short Stack",
                line = "All yarn sells for 8% more",
                stat = "price",
                add = 0.08f,
            },
            new()
            {
                id = "coffee",
                name = "Coffee, Black",
                line = "Move 10% faster",
                stat = "speed",
                add = 0.10f,
            },
            new()
            {
                id = "hash",
                name = "Hash Browns, Extra Crispy",
                line = "Rakes and grinders are 20% stronger",
                stat = "rake",
                add = 0.20f,
            },
            new()
            {
                id = "steak",
                name = "Steak and Shears",
                line = "Cut straps 30% faster",
                stat = "snip",
                add = 0.30f,
            },
            new()
            {
                id = "gravy",
                name = "Biscuits and Gravy",
                line = "Baskets hold 15% more",
                stat = "basket",
                add = 0.15f,
            },
            new()
            {
                id = "oatmeal",
                name = "Oatmeal, Plain",
                line = "The ball tightens 15% slower",
                stat = "calm",
                add = 0.15f,
            },
            new()
            {
                id = "roll",
                name = "Cinnamon Roll",
                line = "Runs wait one second longer",
                stat = "runtime",
                add = 1f,
            },
            new()
            {
                id = "shake",
                name = "Breakfast Milkshake",
                line = "Runs pay up to 50% more",
                stat = "runmax",
                add = 0.5f,
            },
            new()
            {
                id = "corn",
                name = "Corn Dog, Why Not",
                line = "Gather yarn from 25% farther away",
                stat = "gather",
                add = 0.25f,
            },
            new()
            {
                id = "pie",
                name = "Cherry Pie",
                line = "Lost things are worth 30% more",
                stat = "curio",
                add = 0.30f,
            },
            new()
            {
                id = "pickles",
                name = "Pickle Plate",
                line = "Buttons are worth 40% more",
                stat = "button",
                add = 0.40f,
            },
            new()
            {
                id = "toast",
                name = "Toast, Burnt",
                line = "Rockets blast 12% wider",
                stat = "rocket",
                add = 0.12f,
                requires = "shelf_4",
            },
            new()
            {
                id = "grits",
                name = "Bottomless Grits",
                line = "The day is 40 seconds longer",
                stat = "day",
                add = 40f,
            },
            new()
            {
                id = "tuna",
                name = "Tuna Melt, One Bite Missing",
                line = "Cats work 25% faster",
                stat = "cats",
                add = 0.25f,
                requires = "cat",
            },
            new()
            {
                id = "crickets",
                name = "Bowl of Crickets",
                line = "Armadillos roll 25% faster",
                stat = "dillos",
                add = 0.25f,
                requires = "dillo",
            },
            new()
            {
                id = "senior",
                name = "Senior Special",
                line = "Haggling gets easier, and saves 4% more",
                stat = "haggle",
                add = 0.04f,
            },
            new()
            {
                id = "chili",
                name = "Chili, 7 AM",
                line = "Jump 20% higher",
                stat = "jump",
                add = 0.20f,
            },
            new()
            {
                id = "melon",
                name = "Half a Grapefruit",
                line = "Tins and lost things turn up more often",
                stat = "luck",
                add = 0.25f,
            },
        };

        // ---- lost things ---------------------------------------------------------------------------------------------
        public static readonly CurioDef[] Curios =
        {
            new()
            {
                id = "bowling_ball",
                name = "Bowling Ball",
                price = 18,
                depth = 0,
                line = "Rolled in here in 1954. The league is still looking.",
            },
            new()
            {
                id = "gnome",
                name = "Garden Gnome",
                price = 22,
                depth = 0,
                line = "Not smiling. Was smiling in the photo.",
            },
            new()
            {
                id = "toaster",
                name = "Two-Slice Toaster",
                price = 20,
                depth = 0,
                line = "There is toast in it. Nobody will say how old.",
            },
            new()
            {
                id = "roller_skate",
                name = "Left Roller Skate",
                price = 19,
                depth = 0,
                line = "The right one made it out.",
            },
            new()
            {
                id = "rubber_duck",
                name = "Parade Duck",
                price = 26,
                depth = 0,
                line = "Grand Marshal, 1979. Squeaks if you are kind to it.",
            },
            new()
            {
                id = "mailbox",
                name = "Mailbox",
                price = 24,
                depth = 0,
                line = "Flag is up. Letter inside says never mind.",
            },
            new()
            {
                id = "trumpet",
                name = "School Trumpet",
                price = 28,
                depth = 0,
                line = "Donated by the neighbours of a student.",
            },
            new()
            {
                id = "stop_sign",
                name = "Stop Sign",
                price = 25,
                depth = 0,
                line = "County could not agree on the word.",
            },
            new()
            {
                id = "lava_lamp",
                name = "Lava Lamp",
                price = 52,
                depth = 1,
                line = "Still warm. It is not plugged in.",
            },
            new()
            {
                id = "parking_meter",
                name = "Parking Meter",
                price = 48,
                depth = 1,
                line = "Forty years in the red.",
            },
            new()
            {
                id = "typewriter",
                name = "Typewriter",
                price = 60,
                depth = 1,
                line = "Ribbon says DEAR PEARL and nothing else.",
            },
            new()
            {
                id = "accordion",
                name = "Accordion",
                price = 66,
                depth = 1,
                line = "Found the fellow's note, too. It says he is not sorry.",
            },
            new()
            {
                id = "globe",
                name = "World Globe",
                price = 58,
                depth = 1,
                line = "Has a country on it called Doug.",
            },
            new()
            {
                id = "cuckoo_clock",
                name = "Cuckoo Clock",
                price = 70,
                depth = 1,
                line = "The cuckoo has packed a small suitcase.",
            },
            new()
            {
                id = "cactus_lamp",
                name = "Cactus Lamp",
                price = 64,
                depth = 1,
                line = "Won second prize. There was one entry.",
            },
            new()
            {
                id = "disco_ball",
                name = "Disco Ball",
                price = 78,
                depth = 1,
                line = "From the Legion Hall. It was a Tuesday night thing.",
            },
            new()
            {
                id = "moose_head",
                name = "Plush Moose",
                price = 74,
                depth = 1,
                line = "Shot with a camera. Taxidermy by somebody's aunt.",
            },
            new()
            {
                id = "anvil",
                name = "Anvil",
                price = 120,
                depth = 2,
                line = "Somebody carried this up there. On purpose.",
            },
            new()
            {
                id = "bathtub",
                name = "Bathtub",
                price = 135,
                depth = 2,
                line = "Reserved, says the card.",
            },
            new()
            {
                id = "wedding_cake",
                name = "Wedding Cake",
                price = 150,
                depth = 2,
                line = "June 1962. Petrified. They are still married.",
            },
            new()
            {
                id = "jukebox",
                name = "Jukebox",
                price = 190,
                depth = 2,
                line = "Every button plays the same song. It is the hum.",
            },
            new()
            {
                id = "canoe",
                name = "Canoe",
                price = 165,
                depth = 2,
                line = "Nearest water is ninety miles. He was confident.",
            },
            new()
            {
                id = "space_helmet",
                name = "Space Helmet",
                price = 220,
                depth = 2,
                line = "Inside: one glove, sand, a very good sandwich.",
            },
            new()
            {
                id = "time_capsule",
                name = "Time Capsule",
                price = 260,
                depth = 2,
                line = "To be opened in 2011. It just says keep her warm.",
            },
        };
        static Dictionary<string, CurioDef> curioMap;

        public static CurioDef Curio(string id) => (curioMap ??= Curios.ToDictionary(c => c.id)).TryGetValue(id ?? "", out var d) ? d : null;

        // ---- postcards (found around town and inside the ball) ----------------------------------------------------------
        public static readonly PostcardDef[] Postcards =
        {
            new()
            {
                id = "p1",
                date = "November 1911",
                text =
                    "Dear Ida,\nWe had snow. In the desert! I found the poorest little thing by the well and have brought it in. Papa says it will not last the night. I have put it by the stove with my good wool.\nOrla",
            },
            new()
            {
                id = "p2",
                date = "December 1911",
                text =
                    "Dear Ida,\nPearl is eating. Pearl is eating EVERYTHING. I have wrapped her in the last of the twine because the stove is not enough. She hums when she is warm.\nOrla",
            },
            new()
            {
                id = "p3",
                date = "March 1912",
                text =
                    "Ida,\nA man from the mill came about the silk. I said what silk. He looked at the shed for a long while. I am going to need a good deal more twine.\nO.",
            },
            new()
            {
                id = "p4",
                date = "August 1919",
                text =
                    "Dear Ida,\nIt is as tall as the house now and the neighbours have started to help. They think it is a hobby. Mrs. Pruitt brought four pounds of string and a casserole.\nOrla",
            },
            new()
            {
                id = "p5",
                date = "July 1931",
                text =
                    "To whom it may concern,\nI would not call it a tourist attraction. But if people want to pay a nickel to walk around it, I suppose that keeps the mill away better than a fence.\nO. Loomis",
            },
            new()
            {
                id = "p6",
                date = "May 1946",
                text =
                    "Mama says when I am big I have to keep adding to it. I asked what is inside. She said a promise. I said that is not a thing. She said it hums, doesn't it?\nRuth, age 9",
            },
            new()
            {
                id = "p7",
                date = "October 1957",
                text =
                    "Ruth,\nThe mill sent their lawyer again, the young Mr. Worsted. Very polite. I have had the boys put steel cable on. Pearl did not like the noise. I sang to her until two.\nMama",
            },
            new()
            {
                id = "p8",
                date = "June 1962",
                text = "Wonderful wedding, terrible wind. If anyone finds the cake, please keep the little people on top.\nWarmly, the Hendersons",
            },
            new()
            {
                id = "p9",
                date = "January 1974",
                text =
                    "Ruth,\nI am too old to climb it. I have tied the last knot myself, with tar, so nobody will be tempted. She is not a thing to be sold. If the moths ever come down low, it means she is ready.\nMama",
            },
            new()
            {
                id = "p10",
                date = "April 1988",
                text =
                    "Dot,\nYour mother left you the ball and the bills. The bank is the same bank. The hum is the same hum. I'd stay out of its way when it gets tight.\nUncle Vern",
            },
            new()
            {
                id = "p11",
                date = "Last spring",
                text =
                    "Ms. Loomis,\nWorsted & Sons remain interested in whatever is in the middle. We have been interested for one hundred and thirteen years. We can wait, but the bank, I understand, cannot.\nM. Worsted",
            },
            new()
            {
                id = "p12",
                date = "No date",
                text =
                    "If you are reading this you dug all the way. So listen. She needs the cold, and the dark, and somewhere HIGH. I could never bring myself to do it. I only ever knew how to wrap.\nO.",
            },
        };

        // ---- blue ribbons ---------------------------------------------------------------------------------------------
        public static readonly RibbonDef[] Ribbons =
        {
            new()
            {
                id = "first",
                name = "First Thread",
                line = "Pull a strap",
            },
            new()
            {
                id = "run20",
                name = "Run, Run, Run",
                line = "Get a run of 20",
            },
            new()
            {
                id = "run40",
                name = "Stockings Everywhere",
                line = "Get a run of 40",
            },
            new()
            {
                id = "haggle",
                name = "Silver Tongue",
                line = "Win a perfect haggle",
            },
            new()
            {
                id = "farm",
                name = "Stood Too Close",
                line = "Be inside the ball when it snaps back",
            },
            new()
            {
                id = "calm",
                name = "Cool Hand",
                line = "Slack it off with over 90% tension",
            },
            new()
            {
                id = "through",
                name = "Through and Through",
                line = "Dig a tunnel right through the ball",
            },
            new()
            {
                id = "under",
                name = "Hanging Around",
                line = "Walk underneath the ball",
            },
            new()
            {
                id = "cats",
                name = "Cat Person",
                line = "Employ all six cats",
            },
            new()
            {
                id = "dillos",
                name = "Full Roll",
                line = "Hire all four armadillos",
            },
            new()
            {
                id = "hats",
                name = "Management",
                line = "Train a cat to level 6",
            },
            new()
            {
                id = "pets",
                name = "Good Boss",
                line = "Pet a cat 25 times",
            },
            new()
            {
                id = "tins",
                name = "Button Baron",
                line = "Break 10 button tins",
            },
            new()
            {
                id = "curio12",
                name = "Finders",
                line = "Fill half the museum",
            },
            new()
            {
                id = "curio24",
                name = "Keepers",
                line = "Fill the whole museum",
            },
            new()
            {
                id = "cards",
                name = "Return to Sender",
                line = "Find every postcard",
            },
            new()
            {
                id = "bell",
                name = "Ding",
                line = "Ring the High Striker",
            },
            new()
            {
                id = "panic",
                name = "Wardrobe Malfunction",
                line = "Score 1,500 in Moth Panic",
            },
            new()
            {
                id = "weed",
                name = "Tumble, Dried",
                line = "Catch a golden tumbleweed",
            },
            new()
            {
                id = "rev",
                name = "Amen",
                line = "Break 60 balls with one rocket",
            },
            new()
            {
                id = "rich",
                name = "Comfortable",
                line = "Earn $5,000 in total",
            },
            new()
            {
                id = "day",
                name = "Honest Day's Work",
                line = "Earn $1,000 in one day",
            },
            new()
            {
                id = "sold",
                name = "Sold",
                line = "See one ending",
                secret = true,
            },
            new()
            {
                id = "free",
                name = "Let Go",
                line = "See the other ending",
                secret = true,
            },
        };

        /// <summary>The sign at the gate.</summary>
        public const string Hello = "Big Tangle";

        // ---- Dot on the loudspeaker --------------------------------------------------------------------------------------
        /// <summary>One of the lines for an occasion, with the names of the buttons in it.</summary>
        public static string Line(string key, int nth = 0) =>
            string.IsNullOrEmpty(key) || !Barks.TryGetValue(key, out var lines)
                ? ""
                : lines[nth % lines.Length].Replace("{cut}", Controls.Name("cut")).Replace("{take}", Controls.Name("take"));

        public static readonly Dictionary<string, string[]> Barks = new()
        {
            ["start"] = new[] { "Morning. You're the new hire. That's the ball. Walk up to it." },
            ["walkup"] = new[] { "Go on, get up close. It doesn't bite. Find the marked strap." },
            ["twine"] = new[] { "See the marked strap? {cut}, three times." },
            ["cutready"] = new[] { "That one's loose. {take}, and off it comes." },
            ["other"] = new[] { "{take}, hon. That's the other button." },
            ["firstoff"] = new[] { "That's one. Eleven more and I'll unlock the barn." },
            ["full"] = new[] { "Basket's full. Barn's the big red one.", "That basket's done. So is your back, I bet." },
            ["fullearly"] = new[] { "Keep pulling. Basket's full, but the barn's still locked." },
            ["needrake"] = new[] { "That's wool. Shears won't help you there. See Hank about a rake." },
            ["needhose"] = new[] { "Garden hose. You'll want a bigger rake for that." },
            ["needtape"] = new[] { "Cassette tape. That little rake's just going to play with it." },
            ["needcable"] = new[] { "Steel cable. Don't you dare use my rake on that." },
            ["needknot"] = new[] { "Nothing cuts the Old Knot. That was the idea." },
            ["taut"] = new[] { "It's getting tight. Hear that?", "Ease off a little. Or don't. I'm insured. I was insured." },
            ["tight"] = new[] { "That's real tight. Go see the Slack Shack!", "If it starts to sing, run." },
            ["slackopen"] = new[] { "I opened the Slack Shack. Crank it when the ball gets tight." },
            ["snap"] = new[] { "SNAPBACK! Hold on to something that isn't string!", "There it goes! Mind your hat!" },
            ["snapend"] = new[] { "Well. It took some of that back.", "It does that. Nineteen fifty-three was worse." },
            ["spot"] = new[] { "You're worrying the same spot. Try somewhere else for a bit." },
            ["dusk"] = new[] { "Moths are coming. Pick up anything you want to keep." },
            ["evening"] = new[] { "Last hour. Sell what you've got." },
            ["night"] = new[] { "That's nine o'clock. Pens down." },
            ["morning"] = new[]
            {
                "Morning. The ball says hello. It doesn't, but it's nice to be asked.",
                "Seven o'clock. Coffee's on, sort of.",
                "Up and at it. It didn't get any smaller overnight.",
                "New day. Same ball. Less of it.",
                "Forecast is sun, then sun, then moths.",
            },
            ["bus"] = new[] { "Tour bus! Everything's fifty percent more till they leave!" },
            ["busend"] = new[] { "There they go. One of them bought a magnet." },
            ["devil"] = new[] { "Dust devil. Let it work. It's tidier than you are." },
            ["weed"] = new[] { "Golden tumbleweed! Don't ask, just catch it!" },
            ["inspector"] = new[] { "County inspector's here. Keep it under fifty till he's gone, there's money in it." },
            ["inspectorok"] = new[] { "He signed it. He actually signed it." },
            ["inspectorbad"] = new[] { "He wrote a lot down. I didn't like how much." },
            ["tin"] = new[] { "Button tin! Get 'em before they roll off!" },
            ["hose"] = new[] { "You're through the wool. Smells like 1960 down there." },
            ["cable"] = new[] { "Is that steel? Who'd do that to a ball of twine?" },
            ["knotseen"] = new[] { "That's the Old Knot. Orla tied that one. Nobody's touched it since '74." },
            ["hum"] = new[] { "You hear that? It's not the ball humming. It's IN the ball." },
            ["silk"] = new[] { "Put the tools down, hon. Just your hands now." },
            ["pearl"] = new[] { "All those years I thought Pearl was an aunt." },
            ["worsted"] = new[] { "Ms. Loomis. And this must be the help. My family has waited a long time. Shall we say one million dollars?" },
            ["tower"] = new[] { "You do what you think is right. I'm going to look at my shoes for a minute." },
        };

        public static readonly string[] HankHello =
        {
            "What're we breakin' today?",
            "Everything's for sale but the truck. Make an offer on the truck.",
            "Yes, like the yarn. Yes, I've heard it.",
            "You touch it, you haggle for it.",
            "Fresh in this morning. Don't ask from where.",
            "I can do you a deal. It'll be the same deal.",
        };
        public static readonly string[] HankWin = { "Twenty off. You're killin' me.", "Robbery. I respect it.", "My mother would be ashamed of one of us." };
        public static readonly string[] HankLose = { "That's the price, then.", "Nice try. That wasn't it.", "Sticker says what it says." };
    }
}
