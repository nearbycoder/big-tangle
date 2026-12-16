using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>
    /// A little painted picture. new Icon("rake", 48). All names: Icon.Names. "yarn" and "spool" take a colour.
    /// Works in every panel; scales to any size, no image files.
    /// </summary>
    public sealed class Icon : VisualElement
    {
        string name_ = "";
        Color tint;

        /// <summary>Which picture. Changing it repaints.</summary>
        public string Art
        {
            get => name_;
            set
            {
                if (name_ == value)
                    return;
                name_ = value ?? "";
                MarkDirtyRepaint();
            }
        }
        public Color Tint
        {
            get => tint;
            set
            {
                if (tint == value)
                    return;
                tint = value;
                MarkDirtyRepaint();
            }
        }

        public Icon(string art, float size, Color? tint = null, params string[] classes)
        {
            name_ = art ?? "";
            this.tint = tint ?? Tomato;
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size;
            style.flexShrink = 0;
            foreach (var c in classes)
                AddToClassList(c);
            generateVisualContent += g => Draw(Pen.Fit(g, 64, 1), name_, this.tint);
        }

        /// <summary>Draws a picture (64 x 64 units) with any pen, for things that paint themselves.</summary>
        public static void Draw(Pen p, string art, Color tint)
        {
            if (Art64.TryGetValue(art, out var paint))
                paint(p, tint);
        }

        public static bool Has(string art) => Art64.ContainsKey(art);

        public static IEnumerable<string> Names => Art64.Keys;

        /// <summary>The picture for something Hank sells.</summary>
        public static string ForItem(string id) =>
            id is "pins" or "mothballs" or "zapper" or "chute" ? id
            : id.StartsWith("rocket") ? id
            : id[..^2] switch
            {
                "gloves" => "gloves",
                "shoes" => "shoes",
                "balloon" => "balloon",
                "lamp" => "lamp",
                "pack" => "pack",
                var k => Art64.ContainsKey(k) ? k : "bag",
            };

        /// <summary>The picture for a material of the ball.</summary>
        public static string ForMat(Mat m) =>
            m switch
            {
                Mat.Lights => "bulb",
                Mat.Braid => "braid",
                Mat.Tape => "tape",
                Mat.Button => "button",
                _ => "yarn",
            };

        const string Star5 = "M32 5 L40 23 L60 25 L45 38 L50 58 L32 47 L14 58 L19 38 L4 25 L24 23 Z";

        static readonly Dictionary<string, Action<Pen, Color>> Art64 = new()
        {
            // ---- tools
            ["shears"] = (p, _) =>
            {
                p.Shape("M36 38 L22 4 L16 10 L27 42 Z", Steel, 3)
                    .Shape("M28 38 L42 4 L48 10 L37 42 Z", White, 3)
                    .Rope("O 19 50 8", Tomato, 5)
                    .Rope("O 45 50 8", Tomato, 5)
                    .Disc(32, 34, 3.2f, Ink);
            },
            ["rake"] = (p, _) =>
            {
                p.Rope("M32 4 V38", WoodLight, 5).Rope("M15 42 V58 M26.5 42 V60 M37.5 42 V60 M49 42 V58", Steel, 3.5f).Rope("M14 40 H50", Tomato, 6);
            },
            ["grinder"] = (p, _) =>
            {
                p.Rope("M30 34 L54 10", Mustard, 12)
                    .Shape("O 24 40 18", Steel, 3)
                    .Line("M24 25 V29 M24 51 V55 M9 40 H13 M35 40 H39 M13.5 29.5 L16.5 32.5 M31.5 47.5 L34.5 50.5", SteelDark, 2.6f)
                    .Disc(24, 40, 6, Tomato)
                    .Disc(24, 40, 2.4f, Ink)
                    .Line("M4 58 L10 54 M8 62 L12 58 M2 51 L6 50", Mustard, 2.6f);
            },
            ["basket"] = (p, _) =>
            {
                p.Rope("M16 28 C16 2 48 2 48 28", WoodLight, 4)
                    .Shape("M8 26 H56 L50 58 H14 Z", Twine, 3.5f)
                    .Line("M11 36 H53 M12.5 46 H51.5", TwineDark, 2.5f)
                    .Line("M21 28 L24 57 M32 28 V57 M43 28 L40 57", TwineDark, 2.5f)
                    .Rope("M7 26 H57", WoodLight, 4);
            },
            ["gloves"] = (p, _) =>
            {
                p.Shape(
                        "M20 60 V44 C12 38 6 30 10 26 C14 23 18 28 21 33 V14 C21 8 29 8 29 14 V28 L30 10 C30 4 38 4 38 10 L38 28 L40 14 C41 8 48 9 47 16 L45 42 C45 48 43 50 43 60 Z",
                        Mustard,
                        3.5f
                    )
                    .Rope("M19 52 H44", Tomato, 5);
            },
            ["shoes"] = (p, _) =>
            {
                p.Shape("M8 20 C14 26 22 24 26 18 L42 34 C52 36 60 38 59 48 H7 C5 38 6 28 8 20 Z", Tomato, 3.5f)
                    .Shape("M6 47 H60 V55 H6 Z", White, 3.5f)
                    .Line("M28 27 L34 22 M34 32 L40 27", Cream, 3)
                    .Line("M10 36 H22", Cream, 4);
            },
            ["boots"] = (p, _) =>
            {
                p.Shape("M16 6 H40 V32 C50 34 59 38 59 48 V52 H12 C12 40 16 30 16 6 Z", Teal, 3.5f)
                    .Shape("M10 51 H60 V59 H10 Z", Plum, 3.5f)
                    .Line("M18 16 H39 M17 28 H40", Mustard, 5.5f)
                    .Line("M15 59 v-4 M22 59 v-4 M29 59 v-4 M36 59 v-4 M43 59 v-4 M50 59 v-4", Pink, 2);
            },
            ["balloon"] = (p, _) =>
            {
                p.Line("M32 46 C26 52 38 56 32 63", Ink, 3)
                    .Shape("M32 4 C48 4 53 16 50 27 C47 37 40 42 35 44 L37 49 H27 L29 44 C24 42 17 37 14 27 C11 16 16 4 32 4 Z", Tomato, 3.5f)
                    .Line("M22 14 C19 18 19 23 20 26", Pink, 4);
            },
            ["lamp"] = (p, _) =>
            {
                p.Shape("M12 34 C12 8 52 8 52 34 Z", Mustard, 3.5f)
                    .Shape("M6 34 H58 V42 H6 Z", MustardDark, 3.5f)
                    .Shape("O 32 28 9", White, 3.5f)
                    .Line("M32 46 V52 M18 47 L14 53 M46 47 L50 53", Bulb, 4);
            },
            ["pack"] = (p, _) =>
            {
                p.Rope("M4 24 C18 32 46 32 60 24", Plum, 6)
                    .Shape("M12 28 C24 33 40 33 52 28 C56 40 52 56 32 56 C12 56 8 40 12 28 Z", Pink, 3.5f)
                    .Line("M18 38 C26 42 38 42 46 38", Ink, 3)
                    .Disc(45, 39, 3, Mustard);
            },
            ["can"] = (p, _) =>
            {
                p.Line("M46 26 C60 22 60 46 50 52 C44 56 52 62 60 60", Ink, 5.5f)
                    .Line("M46 26 C60 22 60 46 50 52 C44 56 52 62 60 60", Twine, 2.4f)
                    .Shape("M10 12 H44 V54 C44 60 10 60 10 54 Z", Steel, 3.5f)
                    .Fill("M10 22 H44 V44 H10 Z", Tomato)
                    .Line("M18 33 H36", Cream, 5)
                    .Shape("E 27 12 17 6", SteelDark, 3.5f);
            },
            ["zapper"] = (p, _) =>
            {
                p.Line("M32 2 V12", Ink, 4)
                    .Shape("M16 10 H48 V18 H16 Z", Plum, 3.5f)
                    .Shape("M19 18 H45 V50 H19 Z", Sky, 3.5f)
                    .Line("M27 20 V48 M37 20 V48", Grape, 4)
                    .Shape("M16 50 H48 V58 H16 Z", Plum, 3.5f)
                    .Line("M6 26 L12 30 L7 35 L13 39 M58 26 L52 30 L57 35 L51 39", Mustard, 3);
            },
            ["chute"] = (p, _) =>
            {
                p.Rope("M14 60 V34 C14 20 24 16 34 16 H52", Teal, 14)
                    .Shape("M48 4 H60 V28 H48 Z", Mustard, 3.5f)
                    .Line("M9 46 H19 M28 12 V21", TealDark, 3)
                    .Disc(14, 38, 3.4f, Tomato)
                    .Disc(38, 16, 3.4f, Pink);
            },
            ["bag"] = (p, _) =>
            {
                p.Rope("M22 22 C22 4 42 4 42 22", Plum, 4).Shape("M10 20 H54 L50 58 H14 Z", Tomato, 3.5f).Disc(32, 38, 8, Cream);
            },
            // ---- things to throw, plant and find
            ["rocket_1"] = (p, _) =>
            {
                p.Line("M34 18 C36 6 46 12 50 5", Ink, 7)
                    .Line("M34 18 C36 6 46 12 50 5", Mint, 3)
                    .Shape("O 32 38 20", Tomato, 3.5f)
                    .Line("M20 34 C21 28 24 25 28 24", Pink, 4)
                    .Line("M50 5 l5 -3 M50 5 l6 3 M50 5 l0 -4", Mustard, 2.6f);
            },
            ["rocket_2"] = (p, _) =>
            {
                p.Shape("M12 26 H52 V58 H12 Z", Teal, 3.5f)
                    .Line("M12 36 H52 M12 48 H52", Mustard, 4)
                    .Rope("M20 26 V12 M32 26 V6 M44 26 V12", Tomato, 7, 3)
                    .Disc(20, 8, 2.5f, Mustard)
                    .Disc(32, 3, 2.5f, Mustard)
                    .Disc(44, 8, 2.5f, Mustard);
            },
            ["rocket_3"] = (p, _) =>
            {
                p.Shape("M18 40 L8 56 H20 Z M46 40 L56 56 H44 Z", Mustard, 3.5f)
                    .Shape("M32 2 C42 10 46 22 46 32 V54 H18 V32 C18 22 22 10 32 2 Z", Plum, 3.5f)
                    .Fill("M19 46 H45 V52 H19 Z", White)
                    .Line("M32 18 V40 M25 25 H39", Mustard, 4.5f);
            },
            ["pins"] = (p, _) =>
            {
                p.Rope("M14 46 L48 12", Steel, 4)
                    .Rope("M14 46 C6 54 14 62 22 54 L50 26", Steel, 4)
                    .Shape("M40 8 C46 0 62 14 56 22 L48 30 L34 16 Z", Tomato, 3.5f);
            },
            ["mothballs"] = (p, _) =>
            {
                p.Shape("O 22 42 15", White, 3.5f)
                    .Shape("O 45 44 13", White, 3.5f)
                    .Shape("O 34 20 13", White, 3.5f)
                    .Line("M14 38 C15 34 18 32 21 31 M27 16 C28 13 30 12 33 11 M38 40 C39 37 41 36 44 35", Sky, 3.5f);
            },
            ["curio"] = (p, _) =>
            {
                p.Shape("M8 26 H56 V58 H8 Z", Mustard, 3.5f)
                    .Shape("M5 14 H59 V26 H5 Z", Tomato, 3.5f)
                    .Line("M26 36 C26 29 39 29 38 37 C37 42 32 42 32 47", Ink, 4.5f)
                    .Disc(32, 53, 2.8f, Ink);
            },
            ["tin"] = (p, _) =>
            {
                p.Shape("M8 26 V46 C8 60 56 60 56 46 V26 Z", Teal, 3.5f)
                    .Line("M9 40 C14 49 50 49 55 40", Cream, 4)
                    .Shape("E 32 25 24 14", Pink, 3.5f)
                    .Disc(27, 22, 2.6f, Ink)
                    .Disc(37, 22, 2.6f, Ink)
                    .Disc(27, 29, 2.6f, Ink)
                    .Disc(37, 29, 2.6f, Ink);
            },
            ["card"] = (p, _) =>
            {
                p = p.Turned(32, 32, -7);
                p.Shape("M5 14 H59 V50 H5 Z", White, 3.5f)
                    .Line("M33 18 V46", Steel, 2)
                    .Line("M11 24 H28 M11 31 H26 M11 38 H28 M39 38 H54 M39 44 H50", Grape, 2.6f)
                    .Fill("M43 18 H54 V30 H43 Z", Tomato);
            },
            ["braid"] = (p, _) =>
            {
                p.Rope("M22 4 C50 14 14 22 22 32 C30 42 50 46 22 60", Mustard, 8)
                    .Rope("M42 4 C14 14 50 22 42 32 C34 42 14 46 42 60", MustardDark, 8)
                    .Line("M31 10 C40 14 40 18 34 22 M24 38 C30 42 38 45 38 49", Bulb, 2.6f);
            },
            ["tape"] = (p, _) =>
            {
                p.Shape("M4 12 H60 V52 H4 Z", Ink, 3)
                    .Fill("M9 17 H55 V38 H9 Z", Cream)
                    .Fill("M9 17 H55 V22 H9 Z", Tomato)
                    .Fill("M16 26 H48 V36 H16 Z", Plum)
                    .Disc(23, 31, 4.6f, White)
                    .Disc(41, 31, 4.6f, White)
                    .Disc(23, 31, 1.8f, Ink)
                    .Disc(41, 31, 1.8f, Ink)
                    .Fill("M18 52 L22 43 H42 L46 52 Z", Plum);
            },
            ["yarn"] = (p, c) =>
            {
                var d = Shade(c, -0.32f);
                p.Line("M44 52 C52 58 58 54 62 58", Ink, 7)
                    .Line("M44 52 C52 58 58 54 62 58", c, 3)
                    .Shape("O 30 32 24", c, 3.5f)
                    .Line("M12 20 C24 24 36 34 42 52 M20 12 C32 16 46 30 50 46 M31 9 C40 12 50 22 53 32", d, 2.8f)
                    .Line("M8 38 C18 34 24 44 24 54 M8 30 C20 26 32 42 33 55", d, 2.8f);
            },
            ["bulb"] = (p, c) =>
            {
                p.Shape("M24 6 H40 V20 H24 Z", TealDark, 3.5f)
                    .Shape("M32 18 C48 18 50 34 44 44 C40 52 34 56 32 60 C30 56 24 52 20 44 C14 34 16 18 32 18 Z", Mustard, 3.5f)
                    .Line("M24 28 C22 34 23 39 25 42", White, 4);
            },
            ["button"] = (p, _) =>
            {
                p.Shape("O 32 32 25", Pink, 3.5f)
                    .Ring(32, 32, 18, Shade(Pink, -0.25f), 3)
                    .Disc(26, 26, 3.4f, Ink)
                    .Disc(38, 26, 3.4f, Ink)
                    .Disc(26, 38, 3.4f, Ink)
                    .Disc(38, 38, 3.4f, Ink);
            },
            ["spool"] = (p, c) =>
            {
                p.Shape("M16 12 H48 V52 H16 Z", c, 3.5f)
                    .Line("M16 20 L48 24 M16 28 L48 32 M16 36 L48 40 M16 44 L48 48", Shade(c, -0.3f), 2.6f)
                    .Shape("M10 4 H54 V13 H10 Z M10 51 H54 V60 H10 Z", WoodLight, 3.5f);
            },
            // ---- crosshair friends
            ["hand"] = (p, _) =>
            {
                p.Shape(
                    "M20 60 V44 C12 38 6 30 10 26 C14 23 18 28 21 33 V14 C21 8 29 8 29 14 V28 L30 10 C30 4 38 4 38 10 L38 28 L40 14 C41 8 48 9 47 16 L46 30 L49 23 C51 18 57 20 56 26 L51 44 C50 50 46 52 46 60 Z",
                    Cream,
                    3.5f
                );
            },
            ["grab"] = (p, _) =>
            {
                p.Shape(
                        "M18 60 V46 C10 40 8 30 14 28 C13 20 22 18 25 22 C27 16 36 16 37 22 C40 18 48 20 47 27 C53 26 55 32 53 38 C51 46 46 48 46 60 Z",
                        Cream,
                        3.5f
                    )
                    .Line("M25 24 V34 M37 24 V34 M47 28 V35", Ink, 2.6f);
            },
            ["cross"] = (p, _) =>
            {
                p.Rope("M14 14 L50 50 M50 14 L14 50", Tomato, 8);
            },
            ["check"] = (p, _) =>
            {
                p.Rope("M10 34 L26 50 L54 14", Teal, 9);
            },
            ["arrow"] = (p, c) =>
            {
                p.Shape("M32 60 L8 34 H22 V6 H42 V34 H56 Z", c, 3.5f);
            },
            ["swap"] = (p, _) =>
            {
                p.Rope("M14 24 H46 M18 42 H50", Cream, 5).Shape("M42 12 L58 24 L42 36 Z M22 30 L6 42 L22 54 Z", Mustard, 3);
            },
            ["jump"] = (p, _) =>
            {
                p.Shape("M32 4 L54 28 H42 V42 H22 V28 H10 Z", Mint, 3.5f).Rope("M12 56 H52", Cream, 5);
            },
            // ---- places
            ["barn"] = (p, _) =>
            {
                p.Shape("M8 30 L18 12 L32 5 L46 12 L56 30 V58 H8 Z", Tomato, 3.5f)
                    .Line("M8 30 L18 12 L32 5 L46 12 L56 30", Cream, 4)
                    .Shape("M22 34 H42 V58 H22 Z", TomatoDark, 2)
                    .Line("M22 34 L42 58 M42 34 L22 58 M22 34 H42", Cream, 3)
                    .Disc(32, 21, 5, Cream);
            },
            ["truck"] = (p, _) =>
            {
                p.Shape("M4 26 H34 V46 H4 Z", Teal, 3.5f)
                    .Shape("M34 16 H48 L58 32 V46 H34 Z", Teal, 3.5f)
                    .Fill("M39 21 H46 L52 31 H39 Z", Sky)
                    .Shape("O 16 48 8", Ink, 1)
                    .Shape("O 46 48 8", Ink, 1)
                    .Disc(16, 48, 3.6f, Steel)
                    .Disc(46, 48, 3.6f, Steel)
                    .Line("M6 33 H32", Mustard, 3);
            },
            ["shop"] = (p, _) =>
            {
                p.Shape("M10 26 H54 V58 H10 Z", Cream, 3.5f)
                    .Fill("M16 34 H30 V48 H16 Z", Sky)
                    .Fill("M36 34 H48 V58 H36 Z", TealDark)
                    .Shape("M6 10 H58 V24 C58 30 48 30 48 24 C48 30 37 30 37 24 C37 30 27 30 27 24 C27 30 16 30 16 24 C16 30 6 30 6 24 Z", Tomato, 3.5f)
                    .Fill("M16 11 H27 V25 C24 28 19 28 16 25 Z M37 11 H48 V25 C45 28 40 28 37 25 Z", Cream);
            },
            ["crank"] = (p, _) =>
            {
                p.Shape("O 26 36 20", Mustard, 3.5f).Disc(26, 36, 12, Cream).Rope("M26 36 L46 18", Steel, 5).Rope("M46 18 V6", Tomato, 8).Disc(26, 36, 4, Ink);
            },
            ["cat"] = (p, _) =>
            {
                p.Shape("M10 34 L10 8 L24 18 C29 16.5 35 16.5 40 18 L54 8 V34 C56 46 46 57 32 57 C18 57 8 46 10 34 Z", Coral, 3.5f)
                    .Line("M26 18 V26 M32 17 V27 M38 18 V26", TomatoDark, 3.5f)
                    .Disc(22, 35, 3.6f, Ink)
                    .Disc(42, 35, 3.6f, Ink)
                    .Fill("M28 42 H36 L32 47 Z", Pink)
                    .Line("M32 47 C30 51 26 51 24 49 M32 47 C34 51 38 51 40 49 M4 40 L14 42 M4 48 L14 47 M60 40 L50 42 M60 48 L50 47", Ink, 2.2f);
            },
            ["dillo"] = (p, _) =>
            {
                p.Rope("M50 48 C58 48 60 42 62 40", Wood, 4)
                    .Shape("M6 46 C2 42 4 34 12 34 C14 20 26 12 36 14 C50 16 56 30 54 48 H10 Z", WoodLight, 3.5f)
                    .Line("M24 18 C20 28 20 38 22 47 M33 15 C30 26 30 38 32 47 M42 17 C41 28 41 38 42 47", WoodDark, 3)
                    .Disc(11, 40, 2.6f, Ink)
                    .Shape("M16 48 H24 V56 H16 Z M40 48 H48 V56 H40 Z", Wood, 3)
                    .Shape("E 15 28 4 7", Pink, 3);
            },
            ["lift"] = (p, _) =>
            {
                p.Shape("M6 48 H46 V58 H6 Z", Mustard, 3.5f)
                    .Rope("M20 48 L40 28 L26 12", Mustard, 5)
                    .Shape("M10 4 H34 V18 H10 Z", Tomato, 3.5f)
                    .Disc(14, 58, 5, Ink)
                    .Disc(38, 58, 5, Ink)
                    .Disc(40, 28, 3.5f, Ink);
            },
            ["striker"] = (p, _) =>
            {
                p.Rope("M24 60 L46 22", WoodLight, 5)
                    .Shape("M30 6 L58 22 L50 36 L22 20 Z", Tomato, 3.5f)
                    .Line("M8 12 L14 18 M4 26 H12 M18 4 L20 11", Mustard, 4);
            },
            ["tower"] = (p, _) =>
            {
                p.Rope("M18 34 L12 60 M46 34 L52 60 M16 46 L48 54 M48 46 L16 54", SteelDark, 3)
                    .Shape("M12 16 H52 V34 C52 40 12 40 12 34 Z", Mint, 3.5f)
                    .Shape("M8 17 L32 3 L56 17 Z", Tomato, 3.5f)
                    .Line("M12 27 H52", Teal, 4);
            },
            ["bed"] = (p, _) =>
            {
                p.Rope("M6 12 V56 M58 34 V56", WoodDark, 4)
                    .Shape("M6 34 H58 V48 H6 Z", Grape, 3.5f)
                    .Shape("M10 24 H26 V34 H10 Z", White, 3.5f)
                    .Line("M36 10 H46 L36 20 H46 M50 4 H56 L50 10 H56", Cream, 3);
            },
            ["cup"] = (p, _) =>
            {
                p.Rope("M44 28 C60 26 60 48 44 46", White, 5)
                    .Shape("M10 22 H46 V46 C46 60 10 60 10 46 Z", White, 3.5f)
                    .Fill("E 28 23 16 4", WoodDark)
                    .Line("M11 38 H45", Tomato, 4)
                    .Line("M20 14 C17 10 23 8 20 3 M32 14 C29 10 35 8 32 3", Cream, 3);
            },
            ["museum"] = (p, _) =>
            {
                p.Shape("M4 22 L32 5 L60 22 V27 H4 Z", Cream, 3.5f)
                    .Rope("M13 30 V50 M26 30 V50 M38 30 V50 M51 30 V50", White, 5, 2.6f)
                    .Shape("M4 51 H60 V59 H4 Z", Cream, 3.5f)
                    .Disc(32, 18, 4, Tomato);
            },
            // ---- what is going on
            ["bus"] = (p, _) =>
            {
                p.Shape("M4 12 H56 C60 12 61 18 61 24 V46 H4 Z", Teal, 3.5f)
                    .Fill("M9 18 H19 V29 H9 Z M22 18 H32 V29 H22 Z M35 18 H45 V29 H35 Z M48 18 H57 V29 H48 Z", Bulb)
                    .Line("M5 36 H60", Mustard, 4)
                    .Shape("O 17 48 7", Ink, 1)
                    .Shape("O 47 48 7", Ink, 1)
                    .Disc(17, 48, 3, Steel)
                    .Disc(47, 48, 3, Steel);
            },
            ["devil"] = (p, _) =>
            {
                p.Rope("M10 12 C22 4 48 6 54 14 C46 22 20 20 14 24 C22 32 42 28 46 33 C38 40 24 36 22 41 C28 46 38 44 38 48 C34 52 30 52 31 58", Sand, 5);
            },
            ["weed"] = (p, _) =>
            {
                p.Rope("O 32 34 20", Mustard, 5)
                    .Line(
                        "M16 24 C30 12 50 24 46 40 C42 56 20 52 20 38 C20 26 40 22 42 36 C42 46 28 48 27 39 M14 38 C20 52 44 56 50 34 M24 16 C40 24 46 44 34 54",
                        Mustard,
                        4
                    )
                    .Line("M18 26 C30 16 46 24 44 38", Bulb, 2.4f)
                    .Line("M50 6 V16 M45 11 H55 M8 8 V14 M5 11 H11", Bulb, 3);
            },
            ["clipboard"] = (p, _) =>
            {
                p.Shape("M10 10 H54 V60 H10 Z", Wood, 3.5f)
                    .Fill("M16 16 H48 V54 H16 Z", White)
                    .Shape("M22 5 H42 V16 H22 Z", Steel, 3.5f)
                    .Line("M22 28 H42 M22 36 H42", SteelDark, 3)
                    .Line("M22 45 L27 50 L38 41", Tomato, 4);
            },
            ["moth"] = (p, _) =>
            {
                p.Shape(
                        "M32 26 C22 6 4 8 4 22 C4 34 16 36 26 34 C14 38 12 52 22 54 C30 55 32 44 32 40 C32 44 34 55 42 54 C52 52 50 38 38 34 C48 36 60 34 60 22 C60 8 42 6 32 26 Z",
                        Paper,
                        3.5f
                    )
                    .Disc(16, 21, 5, Coral)
                    .Disc(48, 21, 5, Coral)
                    .Disc(16, 21, 2, Ink)
                    .Disc(48, 21, 2, Ink)
                    .Rope("M32 24 V46", Wood, 6, 2.6f)
                    .Line("M30 18 C28 10 24 8 21 8 M34 18 C36 10 40 8 43 8", Ink, 2.6f);
            },
            ["snap"] = (p, _) =>
            {
                p.Shape("M36 2 L12 36 H28 L24 62 L52 24 H35 Z", Mustard, 3.5f);
            },
            ["ribbon"] = (p, _) =>
            {
                p.Shape("M20 36 L12 61 L22 56 L29 63 L33 40 Z M44 36 L52 61 L42 56 L35 63 L31 40 Z", TealDark, 3)
                    .Shape(
                        "M32 2 L38 7 L46 5 L49 12 L56 15 L55 23 L59 29 L54 35 L53 43 L45 43 L40 49 L32 46 L24 49 L19 43 L11 43 L10 35 L5 29 L9 23 L8 15 L15 12 L18 5 L26 7 Z",
                        Teal,
                        3.5f
                    )
                    .Disc(32, 26, 13, Cream)
                    .Turned(32, 26, 0, 0.34f)
                    .Fill(Star5, Tomato);
            },
            ["star"] = (p, _) =>
            {
                p.Shape(Star5, Mustard, 3.5f);
            },
            ["coin"] = (p, _) =>
            {
                p.Shape("O 32 32 25", Mustard, 3.5f)
                    .Ring(32, 32, 18.5f, MustardDark, 3)
                    .Line("M39 25 C36 20 25 21 26 27 C27 33 39 31 39 38 C39 44 27 44 25 39 M32 16 V48", Ink, 3.6f);
            },
            ["key"] = (p, _) =>
            {
                p.Rope("M28 32 H58 M48 32 V42 M56 32 V40", Mustard, 5).Rope("O 18 32 10", Mustard, 6);
            },
            ["sun"] = (p, _) =>
            {
                for (int i = 0; i < 8; i++)
                {
                    var q = p.Turned(32, 32, i * 45);
                    q.Shape("M27 13 L32 1 L37 13 Z", Mustard, 2.6f);
                }
                p.Shape("O 32 32 16", Mustard, 3.5f).Line("M24 27 C25 24 28 23 30 22", Bulb, 3.4f);
            },
            ["moon"] = (p, _) =>
            {
                p.Shape("M40 6 C22 8 12 22 14 37 C16 52 32 60 48 53 C34 50 27 40 28 28 C28 19 33 10 40 6 Z", Cream, 3.5f)
                    .Disc(21, 36, 2.4f, Paper)
                    .Disc(27, 47, 3, Paper);
            },
            // ---- panels
            ["play"] = (p, _) =>
            {
                p.Shape("M16 8 L54 32 L16 56 Z", Cream, 3.5f);
            },
            ["pause"] = (p, _) =>
            {
                p.Shape("M14 10 H27 V54 H14 Z M37 10 H50 V54 H37 Z", Cream, 3.5f);
            },
            ["list"] = (p, _) =>
            {
                p.Shape("M10 6 H54 V58 H10 Z", White, 3.5f)
                    .Line("M26 19 H46 M26 32 H46 M26 45 H46", SteelDark, 3.4f)
                    .Line("M15 19 L18 22 L22 16 M15 32 L18 35 L22 29", Teal, 3)
                    .Ring(18.5f, 45, 2.6f, Tomato, 2.4f);
            },
            ["gear"] = (p, _) =>
            {
                for (int i = 0; i < 8; i++)
                    p.Turned(32, 32, i * 45).Shape("M27 4 H37 L38 16 H26 Z", Steel, 3);
                p.Shape("O 32 32 19", Steel, 3).Shape("O 32 32 7", Plum, 2.6f);
            },
            ["door"] = (p, _) =>
            {
                p.Shape("M10 4 H44 V60 H10 Z", Wood, 3.5f)
                    .Fill("M16 10 H38 V28 H16 Z", WoodDark)
                    .Disc(37, 36, 3, Mustard)
                    .Rope("M40 46 H54", Cream, 5)
                    .Shape("M50 36 L62 46 L50 56 Z", Cream, 3);
            },
            ["trash"] = (p, _) =>
            {
                p.Shape("M14 18 H50 L46 60 H18 Z", Steel, 3.5f)
                    .Line("M25 26 L26 52 M32 26 V52 M39 26 L38 52", SteelDark, 3)
                    .Shape("M8 10 H56 V18 H8 Z M26 4 H38 V10 H26 Z", Steel, 3.5f);
            },
            ["speaker"] = (p, _) =>
            {
                p.Shape("M6 24 H18 L34 10 V54 L18 40 H6 Z", Cream, 3.5f).Rope("M42 24 C47 29 47 35 42 40 M49 16 C59 26 59 38 49 48", Mustard, 4, 2.6f);
            },
            ["note"] = (p, _) =>
            {
                p.Rope("M22 46 V12 L50 7 V40", Plum, 5, 2.4f).Shape("E 15 48 9 7", Grape, 3.5f).Shape("E 43 42 9 7", Grape, 3.5f);
            },
            ["sparkle"] = (p, _) =>
            {
                p.Shape("M28 4 C30 22 34 26 52 30 C34 34 30 38 28 58 C26 38 22 34 4 30 C22 26 26 22 28 4 Z", Mustard, 3)
                    .Shape("M50 42 C51 49 53 51 60 52 C53 53 51 55 50 62 C49 55 47 53 40 52 C47 51 49 49 50 42 Z", Cream, 3);
            },
            ["eye"] = (p, _) =>
            {
                p.Shape("M2 32 C14 10 50 10 62 32 C50 54 14 54 2 32 Z", White, 3.5f).Disc(32, 32, 12, Teal).Disc(32, 32, 6, Ink).Disc(36, 28, 2.6f, White);
            },
            ["text"] = (p, _) =>
            {
                p.Rope("M8 54 L22 12 L36 54 M13 42 H31", Cream, 5).Rope("M42 54 L49 32 L56 54 M44.5 47 H53.5", Mustard, 4, 2.6f);
            },
            ["shake"] = (p, _) =>
            {
                p.Turned(32, 32, 10).Shape("M20 14 H44 V50 H20 Z", Cream, 3.5f).Fill("M24 20 H40 V40 H24 Z", Sky);
                p.Line("M10 18 C4 26 4 36 8 44 M54 20 C60 28 60 38 56 46", Mustard, 4);
            },
            ["invert"] = (p, _) =>
            {
                p.Shape("M20 4 L36 22 H26 V42 H14 V22 H4 Z", Mint, 3).Shape("M44 60 L28 42 H38 V22 H50 V42 H60 Z", Coral, 3);
            },
            ["aim"] = (p, _) =>
            {
                p.Rope("O 32 32 17", Cream, 4).Rope("M32 4 V16 M32 48 V60 M4 32 H16 M48 32 H60", Tomato, 4);
            },
            ["camera"] = (p, _) =>
            {
                p.Shape("M22 8 H42 L46 16 H60 V54 H4 V16 H18 Z", Plum, 3.5f)
                    .Shape("O 32 34 13", Steel, 3)
                    .Disc(32, 34, 7, Night)
                    .Disc(35, 31, 2.4f, White)
                    .Disc(53, 23, 2.6f, Mustard);
            },
            ["gem"] = (p, _) =>
            {
                p.Shape("M16 10 H48 L60 26 L32 58 L4 26 Z", Sky, 3.5f).Line("M4 26 H60 M22 26 L32 58 L42 26 M16 10 L22 26 L32 10 L42 26 L48 10", White, 2.4f);
            },
        };
    }
}
