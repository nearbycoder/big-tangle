using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// Wares and breakfasts that only ever appear on panels. They have no model file: they are turned, blown up and bent here out of the same stuff as the models
    /// (vertex colour with baked shade, metric UVs, glow and material code). Goods.Make("balloon_1") works like Lib.Make.
    /// </summary>
    public static class Goods
    {
        const int Paint = 0,
            Metal = 1,
            Knit = 2,
            Wool = 3,
            Glass = 4,
            Neon = 5,
            Wooden = 6,
            Roped = 7;
        static readonly Dictionary<string, Mesh> made = new();
        const float Tau = Mathf.PI * 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => made.Clear();

        public static bool Has(string name) => name != null && Recipes.ContainsKey(name);

        public static IEnumerable<string> All => Recipes.Keys;

        public static GameObject Make(string name, Transform parent)
        {
            if (!made.TryGetValue(name, out var m) || !m)
            {
                var c = new Clay();
                Recipes[name](c);
                made[name] = m = c.Bake(name);
            }
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
            return g;
        }

        static Color C(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        static readonly Color Cream = Craft.Cream,
            White = Craft.White,
            Teal = Craft.Teal,
            TealDark = Craft.TealDark,
            Mustard = Craft.Mustard,
            Tomato = Craft.Tomato,
            Coral = Craft.Coral,
            Plum = Craft.Plum,
            Grape = Craft.Grape,
            Mint = Craft.Mint,
            Pink = Craft.Pink,
            Brass = Craft.Brass,
            Chrome = Craft.Chrome,
            Steel = Craft.Steel,
            Black = C("#2A2028"),
            Egg = C("#FFC23A"),
            Leaf = Craft.Leaf,
            Crust = C("#D9944A"),
            CrustDark = C("#A9602C"),
            Syrup = C("#8A3C14"),
            Butter = C("#FFE07A"),
            Meat = C("#8C4A34"),
            Rubber = C("#4A3F4C");

        static readonly Dictionary<string, Action<Clay>> Recipes = new()
        {
            // ---- Hank ----------------------------------------------------------------------------------------------------------------------
            ["gloves_1"] = c =>
            {
                for (int s = -1; s <= 1; s += 2)
                    Glove(c, s, Mustard, Cream, Teal, 0.16f);
            },
            ["gloves_2"] = c =>
            {
                for (int s = -1; s <= 1; s += 2)
                    Glove(c, s, C("#C9C3BE"), Coral, Tomato, 0.36f);
            },
            ["shoes_1"] = c =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    c.At(s * 0.24f, 0, s * 0.07f, 0, s * 8);
                    Shoe(c, Teal, Cream, 0.10f, Tomato);
                }
            },
            ["shoes_2"] = c =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    c.At(s * 0.24f, 0.05f, s * 0.07f, 0, s * 8);
                    Shoe(c, Tomato, Cream, 0.02f, Mustard);
                    c.Use(Steel, Metal);
                    for (int i = 0; i < 6; i++)
                        c.Lathe(new(i % 2 * 0.17f - 0.085f, -0.105f, 0.30f - i * 0.12f), 6, (0, 0), (0.012f, 0.02f), (0.03f, 0.07f));
                }
            },
            ["boots_1"] = c =>
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    c.At(s * 0.25f, 0.04f, s * 0.07f, 0, s * 8);
                    Shoe(c, Grape, Plum, 0.42f, Mustard);
                    c.Use(C("#B7E05A"), Wool);
                    var r = new System.Random(5);
                    for (int i = 0; i < 46; i++)
                    {
                        float z = (float)r.NextDouble() * 0.9f - 0.43f,
                            x = ((float)r.NextDouble() - 0.5f) * 0.28f;
                        c.Blob(new(x, -0.02f, z), new Vector3(0.045f, 0.05f, 0.045f), 1, 5, 3);
                    }
                    c.Use(Mustard, Wool);
                    c.Ring(new(0, 0.40f, -0.20f), 0.185f, 0.04f, 1, 1.15f);
                    c.Ring(new(0, 0.56f, -0.21f), 0.19f, 0.04f, 1, 1.15f);
                    c.Use(Cream);
                    c.Blob(new(0.15f, 0.40f, -0.07f), new(0.06f, 0.075f, 0.07f), 0.5f);
                    c.Blob(new(0.155f, 0.56f, -0.08f), new(0.06f, 0.075f, 0.07f), 0.5f);
                }
            },
            ["balloon_1"] = c =>
            {
                c.Use(Tomato, Glass, 0.22f)
                    .Lathe(
                        new(0, 0.62f, 0),
                        20,
                        (0, -0.02f),
                        (0.03f, 0.0f),
                        (0.10f, 0.08f),
                        (0.26f, 0.24f),
                        (0.38f, 0.44f),
                        (0.43f, 0.66f),
                        (0.40f, 0.86f),
                        (0.28f, 1.02f),
                        (0.13f, 1.09f),
                        (0, 1.105f)
                    );
                c.Use(Craft.Dark(Tomato, 0.2f)).Lathe(new(0, 0.55f, 0), 10, (0.07f, 0), (0.05f, 0.03f), (0.02f, 0.08f));
                c.Use(Cream, Roped)
                    .Tube(0.016f, 5, new(0, 0.56f, 0), new(0.04f, 0.40f, 0.02f), new(-0.05f, 0.22f, -0.02f), new(0.05f, 0.06f, 0.03f), new(0, -0.12f, 0));
                var r = new System.Random(3);
                c.Use(Mustard, Wool);
                for (int i = 0; i < 9; i++)
                {
                    var a = i * 0.7f;
                    c.Tube(
                        0.012f,
                        4,
                        new(Mathf.Cos(a) * 0.40f, 1.1f + i * 0.04f, Mathf.Sin(a) * 0.40f),
                        new(Mathf.Cos(a) * 0.50f, 1.16f + i * 0.04f, Mathf.Sin(a) * 0.50f),
                        new(Mathf.Cos(a + 0.1f) * 0.58f, 1.12f + i * 0.04f, Mathf.Sin(a + 0.1f) * 0.58f)
                    );
                }
            },
            ["balloon_2"] = c =>
            {
                c.Use(p => Mathf.Repeat(p.y * 7, 1) < 0.5f ? Teal : Cream, Knit)
                    .Lathe(default, 24, (0.43f, 0.08f), (0.44f, 0.16f), (0.42f, 0.30f), (0.36f, 0.46f), (0.24f, 0.59f), (0.10f, 0.65f), (0, 0.66f));
                c.Use(Tomato, Knit).Lathe(default, 24, (0.40f, 0.0f), (0.47f, 0.02f), (0.49f, 0.08f), (0.47f, 0.15f), (0.41f, 0.16f));
                c.Use(Craft.Mix(Brass, Coral, 0.35f), Metal);
                for (int i = 0; i < 5; i++)
                    c.Ring(new(0, 0.70f + i * 0.065f, 0), 0.115f - i * 0.012f, 0.022f);
                c.Use(Steel, Metal).Lathe(new(0, 0.62f, 0), 10, (0.10f, 0), (0.09f, 0.05f), (0.035f, 0.08f), (0.03f, 0.44f));
                c.Use(C("#8FE6FF"), Neon, 0.9f).Blob(new(0, 1.14f, 0), Vector3.one * 0.14f);
                c.Use(Craft.Bulb, Neon, 1f);
                for (int i = 0; i < 5; i++)
                {
                    var a = i * Tau / 5 + 0.3f;
                    Vector3 D(float r, float y, float t) => new(Mathf.Cos(a + t) * r, 1.14f + y, Mathf.Sin(a + t) * r);
                    c.Tube(0.016f, 4, D(0.16f, 0.02f, 0), D(0.23f, 0.09f, 0.18f), D(0.27f, 0.00f, -0.12f), D(0.36f, 0.08f, 0.06f));
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    c.Use(Mustard, Wool).Tube(0.028f, 5, new(s * 0.45f, 0.1f, 0), new(s * 0.52f, -0.02f, 0.02f), new(s * 0.47f, -0.18f, 0.03f));
                    c.Blob(new(s * 0.47f, -0.24f, 0.03f), Vector3.one * 0.08f);
                }
            },
            ["lamp_1"] = c =>
            {
                c.Use(Mustard).Lathe(default, 24, (0.40f, 0.0f), (0.41f, 0.06f), (0.39f, 0.18f), (0.32f, 0.30f), (0.20f, 0.38f), (0, 0.41f));
                c.Lathe(default, 24, (0.30f, 0.005f), (0.52f, -0.01f), (0.54f, 0.02f), (0.50f, 0.045f), (0.38f, 0.06f));
                c.Use(Craft.Dark(Mustard, 0.15f));
                for (int i = -1; i <= 1; i++)
                    c.Tube(
                        0.035f,
                        6,
                        new(i * 0.12f, 0.16f, 0.36f),
                        new(i * 0.12f, 0.36f, 0.20f),
                        new(i * 0.12f, 0.42f, 0),
                        new(i * 0.12f, 0.36f, -0.20f),
                        new(i * 0.12f, 0.16f, -0.36f)
                    );
                c.Use(Tomato).Ring(new(0, 0.085f, 0), 0.405f, 0.025f);
                c.At(0, 0.22f, 0.36f, 72);
                c.Use(Steel, Metal)
                    .Lathe(default, 18, (0, 0), (0.12f, 0), (0.15f, 0.06f), (0.17f, 0.16f), (0.185f, 0.17f), (0.185f, 0.20f), (0.15f, 0.20f), (0.14f, 0.17f));
                c.Use(C("#FFF2C0"), Neon, 1).Lathe(new(0, 0.16f, 0), 18, (0.145f, 0), (0.12f, 0.03f), (0.06f, 0.05f), (0, 0.055f));
            },
            ["pack_1"] = c =>
            {
                c.Use(Coral).Blob(new(0, 0.30f, 0.06f), new(0.42f, 0.23f, 0.17f), 0.45f, 26, 14);
                c.Use(Teal).Blob(new(0, 0.21f, 0.17f), new(0.31f, 0.12f, 0.12f), 0.45f, 24, 12);
                c.Use(Mustard, Metal)
                    .Tube(
                        0.016f,
                        5,
                        new(-0.31f, 0.46f, 0.17f),
                        new(-0.2f, 0.485f, 0.205f),
                        new(0, 0.49f, 0.215f),
                        new(0.2f, 0.485f, 0.205f),
                        new(0.31f, 0.46f, 0.17f)
                    );
                c.Use(Mustard, Metal).Blob(new(0.31f, 0.42f, 0.22f), new(0.022f, 0.05f, 0.012f), 0.5f, 10, 6);
                c.Use(Mustard).Tube(0.014f, 5, new(-0.22f, 0.275f, 0.265f), new(0, 0.29f, 0.29f), new(0.22f, 0.275f, 0.265f));
                var belt = new Vector3[25];
                for (int i = 0; i < 25; i++)
                {
                    var a = Mathf.Lerp(0.22f, Tau - 0.22f, i / 24f) + Mathf.PI / 2;
                    belt[i] = new(Mathf.Cos(a) * 0.56f, 0.32f + Mathf.Sin(a * 2) * 0.02f, Mathf.Sin(a) * 0.36f - 0.30f);
                }
                c.Use(Plum).Strap(belt, 0.075f, 0.022f);
                c.Use(Cream).Blob(new(0, 0.32f, -0.67f), new(0.10f, 0.075f, 0.04f), 0.4f);
            },
            ["zapper"] = c =>
            {
                c.Use(TealDark).Lathe(default, 20, (0, 0), (0.22f, 0), (0.27f, 0.03f), (0.27f, 0.09f), (0.22f, 0.12f), (0, 0.12f));
                c.Lathe(new(0, 0.82f, 0), 20, (0, 0), (0.22f, 0), (0.30f, 0.03f), (0.29f, 0.09f), (0.16f, 0.17f), (0.07f, 0.22f), (0, 0.23f));
                c.Use(C("#C79BFF"), Neon, 1);
                c.Tube(0.04f, 8, new(-0.08f, 0.11f, 0), new(-0.08f, 0.45f, 0), new(-0.08f, 0.84f, 0));
                c.Tube(0.04f, 8, new(0.08f, 0.11f, 0), new(0.08f, 0.45f, 0), new(0.08f, 0.84f, 0));
                c.Use(Chrome, Metal);
                for (int i = 0; i < 12; i++)
                {
                    var a = i * Tau / 12;
                    c.Tube(0.010f, 4, new(Mathf.Cos(a) * 0.245f, 0.10f, Mathf.Sin(a) * 0.245f), new(Mathf.Cos(a) * 0.245f, 0.83f, Mathf.Sin(a) * 0.245f));
                }
                for (int i = 1; i < 5; i++)
                    c.Ring(new(0, 0.10f + i * 0.146f, 0), 0.245f, 0.010f);
                c.Use(Brass, Metal).Ring(new(0, 1.12f, 0), 0.08f, 0.016f, 1, 1, 90);
                c.Use(Mustard).Blob(new(0, 0.06f, 0.26f), new(0.05f, 0.035f, 0.03f), 0.5f);
            },
            ["chute"] = c =>
            {
                c.Use(Brass, Metal);
                var pipe = new List<Vector3> { new(0, 0.30f, 0), new(0, 0.62f, 0) };
                for (int i = 0; i <= 8; i++)
                {
                    var a = i / 8f * Mathf.PI / 2;
                    pipe.Add(new(-0.24f + Mathf.Cos(a) * 0.24f, 0.78f + Mathf.Sin(a) * 0.24f, 0));
                }
                pipe.Add(new(-0.62f, 1.02f, 0));
                c.Tube(0.15f, 16, pipe.ToArray());
                c.Use(Craft.Dark(Brass, 0.1f), Metal);
                c.Ring(new(0, 0.62f, 0), 0.155f, 0.03f);
                c.Ring(new(-0.26f, 1.02f, 0), 0.155f, 0.03f, 1, 1, 0, 90);
                c.Ring(new(-0.60f, 1.02f, 0), 0.155f, 0.035f, 1, 1, 0, 90);
                c.At(-0.70f, 1.02f, 0, 0, 0, 90);
                c.Lathe(default, 18, (0.15f, -0.02f), (0.20f, 0.06f), (0.21f, 0.08f), (0.18f, 0.08f));
                c.Use(Black).Lathe(new(0, 0.07f, 0), 18, (0.185f, 0), (0, 0.004f));
                c.At();
                c.Use(Teal).Lathe(default, 20, (0.18f, 0), (0.20f, 0.02f), (0.20f, 0.30f), (0.17f, 0.34f));
                c.At(0, 0.14f, 0.14f, 58);
                c.Use(Tomato).Lathe(default, 20, (0.10f, 0), (0.12f, 0.10f), (0.25f, 0.28f), (0.27f, 0.30f), (0.25f, 0.31f), (0.11f, 0.13f), (0.0f, 0.10f));
                c.At();
                c.Use(White).Lathe(new(0.09f, 0.50f, 0.14f), 14, (0, 0), (0.07f, 0.01f), (0.07f, 0.04f), (0, 0.045f));
                c.Use(C("#FFB03A"), Neon, 0.8f).Blob(new(-0.10f, 0.42f, 0.155f), Vector3.one * 0.03f);
            },

            // ---- breakfast -------------------------------------------------------------------------------------------------------------------
            ["food_empty"] = c =>
            {
                Plate(c);
                var r = new System.Random(4);
                for (int i = 0; i < 16; i++)
                {
                    float a = (float)r.NextDouble() * Tau,
                        d = Mathf.Sqrt((float)r.NextDouble()) * 0.40f;
                    c.Use(i % 3 == 0 ? CrustDark : Crust).Blob(Round(a, d, 0.052f), Vector3.one * (0.012f + 0.014f * (float)r.NextDouble()), 1, 7, 4);
                }
                c.Use(Chrome, Metal).Tube(0.016f, 6, new(0.16f, 0.07f, -0.30f), new(0.20f, 0.075f, 0.0f), new(0.22f, 0.075f, 0.18f));
                for (int i = -1; i <= 1; i++)
                    c.Tube(0.010f, 5, new(0.22f + i * 0.03f, 0.075f, 0.19f), new(0.225f + i * 0.034f, 0.07f, 0.34f));
            },
            ["food_stack"] = c =>
            {
                Plate(c);
                float y = 0.07f;
                for (int i = 0; i < 4; i++)
                {
                    var o = new Vector3(((i * 37) % 5 - 2) * 0.014f, y, ((i * 23) % 5 - 2) * 0.014f);
                    c.Use(p =>
                            p.y > o.y + 0.075f ? Craft.Mix(Crust, CrustDark, 0.35f)
                            : p.y < o.y + 0.02f ? Crust
                            : C("#F3CF8C")
                        )
                        .Lathe(o, 26, (0, 0), (0.34f, 0), (0.395f, 0.02f), (0.41f, 0.05f), (0.39f, 0.085f), (0.34f, 0.10f), (0, 0.105f));
                    y += 0.10f;
                }
                c.Use(Syrup, Glass, 0.1f).Lathe(new(0, y, 0), 22, (0.30f, -0.01f), (0.29f, 0.02f), (0.20f, 0.03f), (0, 0.03f));
                for (int i = 0; i < 6; i++)
                {
                    var a = i * 1.1f + 0.4f;
                    var l = 0.14f + 0.07f * (i * 7 % 4);
                    c.Tube(
                        0.042f,
                        7,
                        Round(a, 0.22f, y + 0.005f),
                        Round(a, 0.36f, y - 0.005f),
                        Round(a, 0.425f, y - 0.06f),
                        Round(a, 0.43f, y - l),
                        Round(a, 0.43f, y - l - 0.03f)
                    );
                }
                c.At(0.02f, y + 0.075f, 0, 0, 24);
                c.Use(Butter).Blob(default, new(0.11f, 0.055f, 0.10f), 0.35f);
                c.At();
            },
            ["food_coffee"] = c =>
            {
                c.Use(Cream).Lathe(default, 28, (0, 0), (0.22f, 0), (0.40f, 0.03f), (0.46f, 0.07f), (0.44f, 0.08f), (0.24f, 0.04f), (0, 0.04f));
                c.Use(p => p.y > 0.40f && p.y < 0.50f ? Tomato : White)
                    .Lathe(
                        new(0, 0.04f, 0),
                        28,
                        (0, 0),
                        (0.20f, 0),
                        (0.25f, 0.04f),
                        (0.275f, 0.16f),
                        (0.285f, 0.36f),
                        (0.285f, 0.46f),
                        (0.29f, 0.60f),
                        (0.275f, 0.615f),
                        (0.255f, 0.60f),
                        (0.25f, 0.50f)
                    );
                c.Use(C("#33180E"), Glass, 0.05f).Lathe(new(0, 0.55f, 0), 24, (0.255f, 0), (0, 0.002f));
                c.Use(White)
                    .Tube(
                        0.042f,
                        9,
                        new(0.27f, 0.54f, 0),
                        new(0.38f, 0.56f, 0),
                        new(0.46f, 0.47f, 0),
                        new(0.45f, 0.32f, 0),
                        new(0.37f, 0.22f, 0),
                        new(0.27f, 0.22f, 0)
                    );
                c.Use(Chrome, Metal).Tube(0.018f, 6, new(-0.34f, 0.09f, 0.20f), new(-0.10f, 0.085f, 0.36f), new(0.06f, 0.085f, 0.42f));
                c.Blob(new(0.13f, 0.09f, 0.44f), new(0.08f, 0.02f, 0.05f), 1);
            },
            ["food_hash"] = c =>
            {
                Plate(c);
                var r = new System.Random(11);
                float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
                for (int i = 0; i < 90; i++)
                {
                    float d = Mathf.Sqrt(F(0, 1)) * 0.36f,
                        a = F(0, Tau),
                        y = 0.06f + (1 - d * d * 6.2f) * F(0.02f, 0.24f),
                        t = F(0, Tau),
                        l = F(0.07f, 0.13f);
                    var m = new Vector3(Mathf.Cos(a) * d, Mathf.Max(0.07f, y), Mathf.Sin(a) * d);
                    var v = new Vector3(Mathf.Cos(t), F(-0.3f, 0.3f), Mathf.Sin(t)) * l;
                    c.Use(Craft.Mix(C("#F2B650"), CrustDark, F(0, 0.75f))).Tube(0.024f, 4, m - v, m + Vector3.up * 0.012f, m + v);
                }
                c.At(0.27f, 0.10f, 0.28f, 20, 30);
                c.Use(Tomato, Glass, 0.12f).Blob(default, new(0.12f, 0.05f, 0.10f));
                c.At();
            },
            ["food_steak"] = c =>
            {
                Plate(c);
                c.At(-0.04f, 0.12f, -0.02f, 0, 20);
                c.Use(p => Mathf.Abs(Mathf.Repeat(p.x * 7.5f + p.z * 3, 1) - 0.5f) < 0.13f && p.y > 0.02f ? C("#4E2418") : Meat)
                    .Blob(default, new(0.40f, 0.075f, 0.27f), 0.75f, 30, 12, p => p + new Vector3(0, 0, 0.05f * Mathf.Sin(p.x * 8)));
                c.Use(C("#F7E2BE")).Tube(0.035f, 6, new(-0.30f, 0.055f, 0.02f), new(-0.10f, 0.075f, 0.01f), new(0.12f, 0.075f, -0.02f));
                c.Tube(0.030f, 6, new(-0.30f, 0.055f, -0.10f), new(-0.31f, 0.06f, 0.02f), new(-0.28f, 0.055f, 0.13f));
                c.At();
                c.Use(White).Blob(new(0.26f, 0.09f, 0.28f), new(0.19f, 0.03f, 0.17f), 1, 18, 8, p => p + new Vector3(Mathf.Sin(p.z * 22) * 0.02f, 0, 0));
                c.Use(Egg).Blob(new(0.26f, 0.115f, 0.28f), new(0.08f, 0.06f, 0.08f));
                c.Use(Steel, Metal);
                c.Tube(0.015f, 5, new(-0.42f, 0.10f, 0.22f), new(-0.2f, 0.11f, 0.42f), new(-0.02f, 0.10f, 0.56f));
                c.Tube(0.015f, 5, new(-0.30f, 0.11f, 0.20f), new(-0.24f, 0.11f, 0.42f), new(-0.16f, 0.10f, 0.60f));
                c.Use(Tomato).Ring(new(-0.02f + 0.06f, 0.10f, 0.62f), 0.065f, 0.02f);
                c.Ring(new(-0.13f, 0.10f, 0.67f), 0.065f, 0.02f);
            },
            ["food_gravy"] = c =>
            {
                Plate(c);
                Biscuit(c, new(-0.17f, 0.06f, 0.02f), 0);
                Biscuit(c, new(0.19f, 0.06f, -0.05f), 50);
                Biscuit(c, new(0.02f, 0.25f, 0.00f), 20);
                c.Use(C("#F4E6CB"), Glass, 0.18f).Blob(new(0.02f, 0.44f, 0), new(0.23f, 0.05f, 0.22f), 1, 20, 8);
                for (int i = 0; i < 7; i++)
                {
                    var a = i * 0.93f;
                    c.Tube(
                        0.058f,
                        7,
                        Round(a, 0.10f, 0.45f),
                        Round(a, 0.21f, 0.43f),
                        Round(a, 0.265f, 0.34f),
                        Round(a, 0.29f, 0.24f - i % 3 * 0.05f),
                        Round(a, 0.30f, 0.20f - i % 3 * 0.05f)
                    );
                }
                c.Blob(new(0, 0.07f, 0.16f), new(0.44f, 0.028f, 0.34f), 1, 24, 6);
                c.Use(Black);
                for (int i = 0; i < 22; i++)
                    c.Blob(Round(i * 2.4f, 0.02f + 0.0092f * i, 0.492f - i * 0.0012f), Vector3.one * 0.009f, 1, 5, 3);
            },
            ["food_oatmeal"] = c =>
            {
                Bowl(c, Teal, Mint);
                c.Use(C("#DDBE8E"), Wool)
                    .Blob(new(0, 0.335f, 0), new(0.385f, 0.05f, 0.385f), 1, 26, 10, p => p + Vector3.up * (0.014f * Mathf.Sin(p.x * 31) * Mathf.Cos(p.z * 27)));
                c.At(0.14f, 0.37f, -0.05f, -62, 50);
                c.Use(Chrome, Metal).Tube(0.02f, 6, new(0, -0.06f, 0), new(0, 0.2f, 0.01f), new(0, 0.46f, 0.03f));
                c.At();
            },
            ["food_roll"] = c =>
            {
                Plate(c);
                var v = new List<Vector3>();
                for (int i = 0; i <= 46; i++)
                {
                    var t = i / 46f;
                    var a = t * Tau * 2.6f;
                    var d = Mathf.Lerp(0.04f, 0.33f, t);
                    v.Add(new(Mathf.Cos(a) * d, 0.22f + (1 - t) * 0.06f, Mathf.Sin(a) * d));
                }
                c.Use(p => p.y > 0.10f ? C("#C98543") : CrustDark).Snake(0.088f, 9, 1.7f, v.ToArray());
                c.Use(White, Glass, 0.2f);
                for (int i = 0; i < 46; i += 1)
                    if (i % 9 < 6 && i < 42)
                        c.Tube(0.05f, 6, v[i] + Vector3.up * 0.13f, v[i + 1] + Vector3.up * 0.137f, v[i + 2] + Vector3.up * 0.13f);
                for (int i = 0; i < 5; i++)
                {
                    var a = i * 1.3f;
                    c.Tube(0.036f, 6, Round(a, 0.33f, 0.35f), Round(a, 0.41f, 0.31f), Round(a, 0.425f, 0.22f - i % 2 * 0.06f));
                }
            },
            ["food_shake"] = c =>
            {
                c.Use(p => p.y < 0.13f ? C("#E8F4F4") : Pink, Glass, 0.22f)
                    .Lathe(
                        default,
                        24,
                        (0, 0),
                        (0.20f, 0),
                        (0.21f, 0.03f),
                        (0.07f, 0.07f),
                        (0.06f, 0.12f),
                        (0.15f, 0.18f),
                        (0.19f, 0.40f),
                        (0.24f, 0.74f),
                        (0.26f, 0.80f),
                        (0.25f, 0.82f),
                        (0, 0.82f)
                    );
                c.Use(White, Wool);
                for (int k = 0; k < 3; k++)
                {
                    int n = 7 - k * 2;
                    float d = 0.17f - k * 0.06f;
                    for (int i = 0; i < n; i++)
                        c.Blob(Round(i * Tau / n + k, d, 0.86f + k * 0.09f), Vector3.one * (0.09f - k * 0.008f), 1, 10, 6);
                }
                c.Use(Tomato, Glass, 0.2f).Blob(new(0.01f, 1.13f, 0), Vector3.one * 0.075f);
                c.Use(Leaf).Tube(0.010f, 4, new(0.01f, 1.19f, 0), new(0.04f, 1.27f, 0), new(0.10f, 1.31f, 0));
                c.Use(p => Mathf.Repeat(p.y * 8, 1) < 0.5f ? Tomato : White)
                    .Tube(0.028f, 8, new(-0.10f, 0.80f, 0.05f), new(-0.15f, 1.10f, 0.07f), new(-0.17f, 1.26f, 0.08f), new(-0.26f, 1.33f, 0.10f));
            },
            ["food_corn"] = c =>
            {
                Plate(c);
                c.At(0, 0.17f, 0, 0, 25, 90);
                c.Use(C("#D08A32"), Wool)
                    .Lathe(
                        default,
                        18,
                        (0, -0.34f),
                        (0.07f, -0.33f),
                        (0.12f, -0.27f),
                        (0.135f, -0.12f),
                        (0.135f, 0.12f),
                        (0.12f, 0.27f),
                        (0.07f, 0.33f),
                        (0, 0.345f)
                    );
                c.Use(Craft.WoodLight, Wooden).Tube(0.024f, 6, new(0, -0.32f, 0), new(0, -0.48f, 0), new(0, -0.62f, 0));
                var v = new Vector3[25];
                for (int i = 0; i < 25; i++)
                {
                    var t = i / 24f;
                    v[i] = new(0.142f, -0.26f + t * 0.52f, Mathf.Sin(t * 22) * 0.052f);
                }
                c.Use(Mustard, Glass, 0.15f).Tube(0.026f, 6, v);
                c.At();
            },
            ["food_pie"] = c =>
            {
                Plate(c);
                Vector2[] w = new Vector2[10];
                w[0] = new(0, -0.40f);
                for (int i = 0; i < 9; i++)
                {
                    var a = Mathf.Lerp(-0.42f, 0.42f, i / 8f);
                    w[i + 1] = new(Mathf.Sin(a) * 0.80f, -0.40f + Mathf.Cos(a) * 0.80f);
                }
                c.Use(Crust).Slab(w, 0.07f, 0.02f, 0.07f);
                c.Use(C("#B5152B"), Glass, 0.16f).Slab(Shrink(w, 0.95f), 0.19f, 0.03f, 0.12f);
                for (int i = 0; i < 22; i++)
                {
                    var t = 0.15f + i % 8 * 0.11f;
                    var s = i % 2 == 0 ? 1 : -1;
                    var e = w[s > 0 ? 9 : 1];
                    c.Blob(new(e.x * t * 0.98f, 0.16f + i % 3 * 0.065f, Mathf.Lerp(-0.40f, e.y, t)), Vector3.one * 0.055f, 1, 8, 6);
                }
                c.Use(C("#E2A352"));
                for (int i = 0; i < 5; i++)
                {
                    var z = -0.22f + i * 0.13f;
                    var x = (z + 0.40f) * 0.44f;
                    c.Strap(new Vector3[] { new(-x, 0.325f, z), new(0, 0.345f, z + 0.03f), new(x, 0.325f, z) }, 0.035f, 0.02f);
                }
                for (int i = -1; i <= 1; i++)
                    c.Strap(new Vector3[] { new(i * 0.03f, 0.345f, -0.28f), new(i * 0.11f, 0.36f, 0.05f), new(i * 0.20f, 0.34f, 0.37f) }, 0.035f, 0.02f);
                var rim = new Vector3[9];
                for (int i = 0; i < 9; i++)
                    rim[i] = new(w[i + 1].x, 0.31f + 0.02f * (i % 2), w[i + 1].y);
                c.Use(Crust).Tube(0.065f, 8, rim);
                c.Use(White, Wool).Blob(new(0.02f, 0.44f, 0.12f), new(0.14f, 0.11f, 0.14f), 1, 14, 8);
                c.Blob(new(0.02f, 0.55f, 0.12f), new(0.07f, 0.06f, 0.07f), 1, 10, 6);
            },
            ["food_pickles"] = c =>
            {
                Plate(c);
                (float x, float z, float t, float y)[] at =
                {
                    (-0.16f, -0.05f, 20, 0.14f),
                    (0.10f, 0.02f, -15, 0.14f),
                    (0.02f, 0.14f, 60, 0.30f),
                    (-0.02f, -0.20f, 80, 0.14f),
                };
                foreach (var (x, z, t, y) in at)
                {
                    c.At(x, y, z, 90, t);
                    c.Use(p => Craft.Mix(C("#5E8F2E"), C("#A9C44C"), 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(p.z, p.x) * 5)), Glass, 0.10f)
                        .Lathe(
                            default,
                            16,
                            (0, -0.30f),
                            (0.05f, -0.285f),
                            (0.085f, -0.21f),
                            (0.10f, -0.05f),
                            (0.10f, 0.10f),
                            (0.08f, 0.22f),
                            (0.045f, 0.285f),
                            (0, 0.30f)
                        );
                    c.Use(C("#7FA63A"));
                    for (int i = 0; i < 14; i++)
                    {
                        var a = i * 2.4f;
                        c.Blob(new(Mathf.Cos(a) * 0.097f, -0.2f + i * 0.03f, Mathf.Sin(a) * 0.097f), Vector3.one * 0.016f, 1, 5, 3);
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    c.At(0.30f - i * 0.12f, 0.095f + i * 0.012f, 0.36f - i % 2 * 0.06f, 16, i * 40);
                    c.Use(p => new Vector2(p.x, p.z).magnitude > 0.085f ? C("#5E8F2E") : C("#D6E39A"), Glass, 0.12f)
                        .Lathe(default, 16, (0, 0), (0.10f, 0), (0.115f, 0.015f), (0.10f, 0.035f), (0.07f, 0.037f), (0, 0.037f));
                }
                c.At();
            },
            ["food_toast"] = c =>
            {
                Plate(c);
                Vector2[] b = new Vector2[22];
                for (int i = 0; i < 22; i++)
                {
                    var a = i * Tau / 22;
                    var r = 0.31f / Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 5) + Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 5), 0.2f);
                    var p = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                    if (p.y > 0.1f)
                        p.x *= 1.14f;
                    p.y += p.y > 0.2f ? 0.03f * Mathf.Cos(p.x * 9) : 0;
                    b[i] = p;
                }
                for (int k = 0; k < 2; k++)
                {
                    c.At(k * 0.12f - 0.10f, 0.11f + k * 0.13f, -0.06f + k * 0.05f, k * 13 - 4, 18 - k * 45);
                    c.Use(p =>
                        {
                            var d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
                            return d > 0.27f
                                ? C("#3B2016")
                                : Craft.Mix(C("#2B1712"), C("#6E3A1C"), Mathf.Clamp01(d * 3.4f - 0.15f + 0.3f * Mathf.Sin(p.x * 21) * Mathf.Sin(p.z * 17)));
                        })
                        .Slab(b, 0.12f, 0.03f, 0);
                }
                c.Use(Butter).Blob(new(0.04f, 0.075f, 0.0f), new(0.085f, 0.04f, 0.075f), 0.35f);
                c.At();
            },
            ["food_grits"] = c =>
            {
                Bowl(c, Tomato, Cream, 1.12f);
                c.Use(C("#F9EFCF"), Wool)
                    .Blob(new(0, 0.35f, 0), new(0.43f, 0.07f, 0.43f), 1, 26, 10, p => p + Vector3.up * (0.012f * Mathf.Sin(p.x * 41) * Mathf.Cos(p.z * 37)));
                c.Use(Butter, Glass, 0.2f).Blob(new(0, 0.415f, 0), new(0.17f, 0.022f, 0.15f));
                c.At(0.02f, 0.45f, 0, 8, 30);
                c.Use(Butter).Blob(default, new(0.075f, 0.04f, 0.07f), 0.35f);
                c.At();
            },
            ["food_tuna"] = c =>
            {
                Plate(c);
                Vector2[] t =
                {
                    new(-0.40f, -0.28f),
                    new(0.0f, -0.28f),
                    new(0.14f, -0.28f),
                    new(0.145f, -0.20f),
                    new(0.20f, -0.15f),
                    new(0.275f, -0.155f),
                    new(0.30f, -0.08f),
                    new(0.36f, -0.05f),
                    new(0.30f, 0.06f),
                    new(0.02f, 0.36f),
                    new(-0.02f, 0.36f),
                    new(-0.20f, 0.04f),
                };
                Vector2 mid = new(-0.02f, -0.02f);
                for (int i = 0; i < t.Length; i++)
                    t[i] -= mid * 0;
                float y = 0.12f;
                c.Use(C("#D9964E")).Slab(t, 0.09f, 0.03f, y);
                c.Use(C("#E9C7A8"), Wool).Slab(Shrink(t, 1.03f), 0.08f, 0.03f, y + 0.085f);
                c.Use(Leaf).Slab(Shrink(t, 1.10f), 0.025f, 0.01f, y + 0.135f);
                c.Use(C("#FFB637"), Glass, 0.14f).Slab(Shrink(t, 1.06f), 0.045f, 0.02f, y + 0.165f);
                for (int i = 0; i < 4; i++)
                    c.Tube(
                        0.034f,
                        6,
                        new(-0.30f + i * 0.13f, y + 0.165f, -0.29f),
                        new(-0.30f + i * 0.13f, y + 0.12f, -0.32f),
                        new(-0.30f + i * 0.13f, y + 0.08f - i % 2 * 0.06f, -0.325f)
                    );
                c.Use(p => p.y > y + 0.25f ? C("#E0A058") : C("#B8702F")).Slab(t, 0.09f, 0.035f, y + 0.23f);
                c.Use(Craft.WoodLight, Wooden).Tube(0.012f, 4, new(-0.10f, y + 0.2f, 0), new(-0.10f, y + 0.5f, 0));
                c.Use(C("#6E8B2C"), Glass, 0.1f).Blob(new(-0.10f, y + 0.47f, 0), new(0.055f, 0.065f, 0.055f));
                c.Use(Tomato).Blob(new(-0.10f, y + 0.535f, 0), Vector3.one * 0.016f);
            },
            ["food_crickets"] = c =>
            {
                Bowl(c, Mustard, Cream);
                (float x, float z, float t, float y)[] at =
                {
                    (-0.18f, 0.06f, 20, 0.35f),
                    (0.17f, 0.10f, -40, 0.35f),
                    (0.02f, -0.16f, 95, 0.35f),
                    (-0.02f, 0.22f, 5, 0.34f),
                    (0.22f, -0.14f, 160, 0.34f),
                    (-0.22f, -0.17f, 60, 0.34f),
                    (0.01f, 0.03f, -20, 0.45f),
                };
                c.Use(Craft.Dark(Mustard, 0.5f)).Lathe(new(0, 0.28f, 0), 20, (0.36f, 0), (0, 0.02f));
                foreach (var (x, z, t, y) in at)
                {
                    c.At(x, y, z, -10, t);
                    var k = C("#4E6B34");
                    c.Use(k).Blob(default, new(0.065f, 0.06f, 0.15f), 1, 12, 8);
                    c.Use(Craft.Light(k, 0.18f)).Blob(new(0, 0.02f, 0.14f), Vector3.one * 0.062f, 1, 10, 6);
                    c.Use(White).Blob(new(0.035f, 0.055f, 0.175f), Vector3.one * 0.026f, 1, 8, 5);
                    c.Blob(new(-0.035f, 0.055f, 0.175f), Vector3.one * 0.026f, 1, 8, 5);
                    c.Use(Black).Blob(new(0.038f, 0.06f, 0.195f), Vector3.one * 0.013f, 1, 6, 4);
                    c.Blob(new(-0.038f, 0.06f, 0.195f), Vector3.one * 0.013f, 1, 6, 4);
                    c.Use(Craft.Dark(k, 0.25f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        c.Tube(0.014f, 4, new(s * 0.05f, 0, -0.03f), new(s * 0.12f, 0.12f, -0.10f), new(s * 0.10f, -0.04f, -0.22f));
                        c.Tube(0.006f, 3, new(s * 0.02f, 0.07f, 0.18f), new(s * 0.06f, 0.16f, 0.26f), new(s * 0.10f, 0.19f, 0.36f));
                    }
                }
                c.At();
            },
            ["food_senior"] = c =>
            {
                Plate(c, 0.86f);
                c.Use(Teal)
                    .Lathe(
                        new(0, 0.05f, 0),
                        22,
                        (0, 0),
                        (0.15f, 0),
                        (0.16f, 0.03f),
                        (0.07f, 0.07f),
                        (0.07f, 0.11f),
                        (0.15f, 0.18f),
                        (0.18f, 0.28f),
                        (0.165f, 0.29f),
                        (0.14f, 0.22f)
                    );
                c.Use(C("#F6D9B8"))
                    .Lathe(new(0, 0.18f, 0), 20, (0, 0), (0.10f, 0.03f), (0.15f, 0.11f), (0.155f, 0.19f), (0.13f, 0.30f), (0.07f, 0.385f), (0, 0.41f));
                c.Use(p => Mathf.Repeat(p.y * 13, 1) < 0.5f ? Tomato : Cream, Knit)
                    .Lathe(new(0, 0.40f, 0), 20, (0.16f, 0), (0.185f, 0.015f), (0.175f, 0.06f), (0.15f, 0.14f), (0.09f, 0.21f), (0, 0.235f));
                c.Use(Mustard, Wool).Blob(new(0, 0.66f, 0), Vector3.one * 0.065f, 1, 10, 7);
                c.Use(Black).Blob(new(0.055f, 0.37f, 0.146f), new(0.014f, 0.02f, 0.01f), 1, 8, 5);
                c.Blob(new(-0.055f, 0.37f, 0.146f), new(0.014f, 0.02f, 0.01f), 1, 8, 5);
                c.Tube(0.007f, 4, new(-0.04f, 0.315f, 0.152f), new(0, 0.30f, 0.156f), new(0.04f, 0.315f, 0.152f));
                c.Use(C("#4A2038"), Glass, 0.05f);
                for (int i = 0; i < 3; i++)
                    c.Blob(new(0.30f - i * 0.09f, 0.09f, 0.22f + i * 0.08f), new(0.065f, 0.045f, 0.055f), 1, 10, 6);
                c.Use(Crust);
                for (int i = 0; i < 3; i++)
                {
                    c.At(-0.30f + i * 0.02f, 0.085f + i * 0.045f, 0.16f + i * 0.02f, 0, 60 + i * 25);
                    c.Blob(default, new(0.16f, 0.024f, 0.035f), 0.4f, 12, 6);
                }
                c.At();
            },
            ["food_chili"] = c =>
            {
                Bowl(c, Plum, Coral);
                c.Use(C("#A82E14"), Glass, 0.14f).Blob(new(0, 0.33f, 0), new(0.385f, 0.045f, 0.385f), 1, 24, 8);
                var r = new System.Random(7);
                for (int i = 0; i < 26; i++)
                {
                    float a = i * 2.4f,
                        d = 0.33f * Mathf.Sqrt(i / 26f);
                    c.At(Mathf.Cos(a) * d, 0.375f, Mathf.Sin(a) * d, 0, r.Next(360));
                    c.Use(
                            i % 3 == 0 ? C("#7A2318")
                            : i % 3 == 1 ? C("#5A1A22")
                            : C("#D9803A")
                        )
                        .Blob(default, new(0.052f, 0.026f, 0.032f), 1, 8, 5);
                }
                c.At(0.02f, 0.44f, 0.02f, 0, 35);
                c.Use(Tomato, Glass, 0.2f)
                    .Snake(
                        0.055f,
                        9,
                        1,
                        new Vector3[]
                        {
                            new(-0.20f, 0, 0),
                            new(-0.10f, 0.03f, 0.02f),
                            new(0.02f, 0.03f, 0.02f),
                            new(0.14f, 0.01f, -0.02f),
                            new(0.23f, -0.02f, -0.09f),
                        },
                        t => Mathf.Lerp(1.15f, 0.2f, t)
                    );
                c.Use(Leaf).Tube(0.02f, 5, new(-0.20f, 0, 0), new(-0.27f, 0.05f, 0), new(-0.31f, 0.11f, 0.02f));
                c.At();
                c.Use(White, Wool).Blob(new(-0.14f, 0.40f, 0.16f), new(0.10f, 0.04f, 0.09f));
            },
            ["food_melon"] = c =>
            {
                Plate(c);
                c.At(0, 0.07f, 0, 6);
                c.Use(
                        p =>
                        {
                            var d = new Vector2(p.x, p.z).magnitude;
                            if (p.y < 0.305f)
                                return C("#FFC24A");
                            if (d > 0.345f)
                                return C("#FFC24A");
                            if (d > 0.315f)
                                return C("#FFF3DC");
                            var a = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / Tau * 10, 1);
                            return d < 0.05f || Mathf.Abs(a - 0.5f) > 0.43f ? C("#FFE0CC") : Craft.Mix(C("#F0503C"), C("#FF8A6A"), d * 2.2f);
                        },
                        Glass,
                        0.16f
                    )
                    .Disc(
                        new(0, 0, 0),
                        60,
                        (0, 0),
                        (0.14f, 0.02f),
                        (0.27f, 0.10f),
                        (0.345f, 0.20f),
                        (0.36f, 0.30f),
                        (0.35f, 0.315f),
                        (0.33f, 0.318f),
                        (0.312f, 0.312f),
                        (0.22f, 0.315f),
                        (0.12f, 0.315f),
                        (0.05f, 0.312f),
                        (0, 0.31f)
                    );
                c.Use(Tomato, Glass, 0.25f).Blob(new(0, 0.37f, 0), Vector3.one * 0.07f);
                c.At();
                c.Use(Chrome, Metal).Tube(0.018f, 6, new(0.36f, 0.12f, 0.34f), new(0.50f, 0.14f, 0.16f), new(0.60f, 0.13f, -0.06f));
                c.Blob(new(0.31f, 0.12f, 0.42f), new(0.06f, 0.02f, 0.08f));
            },

            // ---- yarn, as it looks in the scrapbook: wound up properly ------------------------------------------------------------------------
            ["wound_0"] = c =>
            {
                Wind(c, C("#D3AA6E"), Roped, 0.052f, 5, 3);
                c.Use(C("#C59A5C"), Roped)
                    .Tube(0.045f, 6, new(0.30f, 0.16f, 0.36f), new(0.50f, 0.04f, 0.38f), new(0.62f, 0.02f, 0.26f), new(0.70f, 0.03f, 0.08f));
            },
            ["wound_1"] = c =>
            {
                Wind(c, C("#E2654A"), Wool, 0.060f, 5, 7);
                c.Use(C("#E2654A"), Wool)
                    .Tube(
                        0.05f,
                        6,
                        new(0.30f, 0.16f, 0.36f),
                        new(0.48f, 0.05f, 0.40f),
                        new(0.62f, 0.04f, 0.24f),
                        new(0.58f, 0.04f, 0.04f),
                        new(0.70f, 0.04f, -0.08f)
                    );
            },
            ["wound_2"] = c =>
            {
                Wind(c, C("#2F7A50"), Paint, 0.030f, 5, 5, C("#1F4A38"));
                var hues = new[] { C("#FF5A48"), C("#FFC23A"), C("#4FB7FF"), C("#FF86C8"), C("#7BE07A") };
                for (int i = 0; i < 22; i++)
                {
                    float y = 1 - 2 * (i + 0.5f) / 22,
                        a = i * 2.4f,
                        r = Mathf.Sqrt(1 - y * y);
                    var n = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    var at = Vector3.up * 0.5f + n * 0.52f;
                    var q = Quaternion.FromToRotation(Vector3.up, n).eulerAngles;
                    c.Use(C("#234F3B")).Blob(at, Vector3.one * 0.036f, 1, 8, 5);
                    c.Use(hues[i % 5], Neon, 0.75f).Blob(at + n * 0.055f, new Vector3(0.048f, 0.062f, 0.048f), 1, 10, 7);
                }
            },
            ["wound_3"] = c =>
            {
                Wind(c, C("#45A95F"), Glass, 0.085f, 3, 9);
                c.Use(C("#45A95F"), Glass).Tube(0.07f, 9, new(0.28f, 0.14f, 0.38f), new(0.48f, 0.07f, 0.42f), new(0.66f, 0.08f, 0.28f));
                c.Use(Brass, Metal).Tube(0.085f, 10, new(0.655f, 0.08f, 0.285f), new(0.73f, 0.08f, 0.22f));
                c.Tube(0.06f, 10, new(0.72f, 0.08f, 0.23f), new(0.84f, 0.085f, 0.13f));
            },
            ["wound_4"] = c =>
            {
                Wind(c, C("#FFCB4D"), Glass, 0.055f, 5, 4, C("#C98B22"), 0.06f);
                c.Use(Tomato, Wool);
                for (int i = 0; i < 9; i++)
                {
                    var a = i * Tau / 9;
                    c.Tube(
                        0.016f,
                        4,
                        new(0.56f, 0.20f, 0.30f),
                        new(0.60f + Mathf.Cos(a) * 0.05f, 0.11f, 0.33f + Mathf.Sin(a) * 0.05f),
                        new(0.61f + Mathf.Cos(a) * 0.08f, 0.01f, 0.34f + Mathf.Sin(a) * 0.08f)
                    );
                }
                c.Use(C("#FFCB4D"), Glass, 0.06f).Tube(0.05f, 8, new(0.26f, 0.26f, 0.34f), new(0.44f, 0.30f, 0.36f), new(0.56f, 0.22f, 0.30f));
                c.Blob(new(0.56f, 0.20f, 0.30f), Vector3.one * 0.06f, 1, 10, 7);
            },
            ["wound_5"] = c =>
            {
                Wind(c, C("#4A2E30"), Glass, 0.030f, 8, 6, C("#2A1A20"));
                c.At(0.08f, 0.60f, 0.40f, -22, 12, -14);
                c.Use(Cream).Blob(default, new(0.30f, 0.19f, 0.055f), 0.22f, 24, 12);
                c.Use(Teal).Blob(new(0, 0.035f, 0.022f), new(0.24f, 0.115f, 0.045f), 0.22f, 22, 10);
                for (int s = -1; s <= 1; s += 2)
                {
                    c.Use(White).Ring(new(s * 0.10f, 0.02f, 0.066f), 0.045f, 0.014f, 1, 1, 90);
                    c.Use(Black).Blob(new(s * 0.10f, 0.02f, 0.058f), new(0.04f, 0.04f, 0.015f), 1, 12, 6);
                }
                c.Use(Mustard).Blob(new(0, 0.105f, 0.065f), new(0.19f, 0.018f, 0.01f), 0.4f, 12, 6);
                c.At();
            },
            ["wound_6"] = c =>
            {
                Wind(c, C("#9DACB6"), Metal, 0.062f, 4, 8, C("#5C6870"));
                c.Use(C("#9DACB6"), Metal).Tube(0.055f, 7, new(0.28f, 0.14f, 0.38f), new(0.50f, 0.06f, 0.40f), new(0.70f, 0.12f, 0.22f));
                for (int i = 0; i < 6; i++)
                {
                    var a = i * Tau / 6;
                    c.Tube(
                        0.012f,
                        4,
                        new(0.69f, 0.12f, 0.23f),
                        new(0.78f + Mathf.Cos(a) * 0.03f, 0.16f + Mathf.Sin(a) * 0.05f, 0.16f),
                        new(0.83f + Mathf.Cos(a) * 0.09f, 0.19f + Mathf.Sin(a) * 0.11f, 0.11f)
                    );
                }
            },
            ["wound_7"] = c =>
            {
                for (int k = 0; k < 2; k++)
                {
                    var p = new Vector3[61];
                    for (int i = 0; i <= 60; i++)
                    {
                        float t = i / 60f * Tau;
                        p[i] =
                            Vector3.up * 0.5f
                            + Quaternion.Euler(k * 70, k * 50, 0)
                                * new Vector3(
                                    (Mathf.Sin(t) + 1.55f * Mathf.Sin(2 * t)) * 0.165f,
                                    (Mathf.Cos(t) - 1.55f * Mathf.Cos(2 * t)) * 0.165f,
                                    -Mathf.Sin(3 * t) * 0.16f
                                );
                    }
                    c.Use(k == 0 ? C("#3A3040") : C("#2E2634"), Glass, 0.02f).Tube(k == 0 ? 0.135f : 0.105f, 10, p);
                }
                c.Use(C("#1E1826"), Glass);
                for (int i = 0; i < 4; i++)
                    c.Blob(new(-0.16f + i * 0.13f, 0.02f + 0.05f * (i % 2), 0.10f + 0.07f * (i % 3)), new Vector3(0.05f, 0.09f, 0.05f), 1, 10, 7);
            },
            ["wound_8"] = c =>
            {
                Wind(c, C("#FFF1D2"), Wool, 0.024f, 9, 11, C("#F3D9A4"), 0.16f);
                c.Use(C("#FFF6E0"), Wool, 0.2f)
                    .Tube(0.02f, 5, new(0.30f, 0.80f, 0.20f), new(0.46f, 0.94f, 0.16f), new(0.60f, 0.86f, 0.06f), new(0.74f, 0.98f, 0.02f));
            },
            ["wound_9"] = c =>
            {
                var hues = new[] { Tomato, Teal, Mustard, Cream, Pink, Craft.Blue };
                var at = new[]
                {
                    new Vector3(-0.28f, 0.05f, 0),
                    new(0.28f, 0.05f, 0.06f),
                    new(0, 0.05f, -0.30f),
                    new(0.02f, 0.06f, 0.34f),
                    new(-0.04f, 0.21f, 0.04f),
                    new(0.20f, 0.36f, 0.10f),
                };
                for (int i = 0; i < 6; i++)
                {
                    c.At(
                        at[i].x,
                        at[i].y,
                        at[i].z,
                        i == 5 ? 64
                            : i == 4 ? 10
                            : 3 * i,
                        i * 50,
                        i == 4 ? 8 : 0
                    );
                    float r = 0.30f - 0.02f * (i % 3);
                    c.Use(hues[i])
                        .Lathe(
                            default,
                            26,
                            (0, 0.03f),
                            (r * 0.70f, 0.03f),
                            (r * 0.78f, 0.05f),
                            (r * 0.92f, 0.05f),
                            (r, 0.025f),
                            (r, -0.02f),
                            (r * 0.9f, -0.045f),
                            (0, -0.045f)
                        );
                    c.Use(Black);
                    for (int h = 0; h < 4; h++)
                    {
                        var a = h * Tau / 4 + 0.78f;
                        c.Blob(new(Mathf.Cos(a) * r * 0.28f, 0.028f, Mathf.Sin(a) * r * 0.28f), new(r * 0.12f, 0.010f, r * 0.12f), 1, 10, 5);
                    }
                }
                c.At();
            },
        };

        /// <summary>A ball wound by hand: bands of thread one over the other, each the other way round.</summary>
        static void Wind(Clay c, Color col, int stuff, float thick, int loops, int seed, Color? core = null, float glow = 0)
        {
            var mid = Vector3.up * 0.5f;
            c.Use(core ?? Craft.Dark(col, 0.35f), stuff == Metal ? Paint : stuff).Blob(mid, Vector3.one * 0.45f, 1, 20, 12);
            var r = new System.Random(seed);
            float Any() => (float)r.NextDouble() - 0.5f;
            const int bands = 5;
            for (int k = 0; k < bands; k++)
            {
                var turn = Quaternion.Euler(k * 67 + Any() * 20, k * 101 + Any() * 30, k * 43);
                float big = 0.452f + k * 0.011f,
                    half = Mathf.Min(0.34f, thick * 0.92f * (loops - 1));
                for (int i = 0; i < loops; i++)
                {
                    float d = loops == 1 ? 0 : Mathf.Lerp(-half, half, i / (loops - 1f)),
                        tilt = Any() * 5;
                    var p = new Vector3[25];
                    float ring = Mathf.Sqrt(Mathf.Max(0.02f, big * big - d * d));
                    for (int q = 0; q <= 24; q++)
                    {
                        float a = q * Tau / 24;
                        p[q] = mid + turn * Quaternion.Euler(tilt, 0, 0) * new Vector3(Mathf.Cos(a) * ring, d, Mathf.Sin(a) * ring);
                    }
                    c.Use(Craft.Mix(Craft.Dark(col, 0.14f), Craft.Light(col, 0.12f), 0.5f + Any() * 0.9f), stuff, glow).Tube(thick, 5, p);
                }
            }
        }

        // ---- parts the recipes share ----------------------------------------------------------------------------------------------------------
        static Vector3 Round(float a, float r, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);

        static Vector2[] Shrink(Vector2[] o, float k)
        {
            var m = Vector2.zero;
            foreach (var p in o)
                m += p / o.Length;
            var r = new Vector2[o.Length];
            for (int i = 0; i < o.Length; i++)
                r[i] = m + (o[i] - m) * k;
            return r;
        }

        static void Plate(Clay c, float k = 1) =>
            c.Use(p =>
                {
                    var d = new Vector2(p.x, p.z).magnitude / k;
                    return d is > 0.50f and < 0.545f ? Teal
                        : d is > 0.565f and < 0.58f ? Teal
                        : White;
                })
                .Disc(
                    default,
                    40,
                    (0, 0),
                    (0.36f * k, 0),
                    (0.50f * k, 0.035f),
                    (0.62f * k, 0.085f),
                    (0.635f * k, 0.10f),
                    (0.62f * k, 0.105f),
                    (0.585f * k, 0.094f),
                    (0.57f * k, 0.09f),
                    (0.55f * k, 0.082f),
                    (0.53f * k, 0.074f),
                    (0.50f * k, 0.062f),
                    (0.40f * k, 0.045f),
                    (0, 0.045f)
                );

        static void Bowl(Clay c, Color outside, Color inside, float k = 1)
        {
            c.Use(p =>
                {
                    var d = new Vector2(p.x, p.z).magnitude;
                    return p.y > 0.20f && p.y < 0.26f && d > 0.36f * k ? inside : outside;
                })
                .Lathe(
                    default,
                    32,
                    (0, 0),
                    (0.20f * k, 0),
                    (0.21f * k, 0.035f),
                    (0.30f * k, 0.09f),
                    (0.375f * k, 0.18f),
                    (0.395f * k, 0.205f),
                    (0.415f * k, 0.25f),
                    (0.425f * k, 0.275f),
                    (0.44f * k, 0.38f),
                    (0.425f * k, 0.395f),
                    (0.405f * k, 0.38f)
                );
            c.Use(inside).Lathe(default, 32, (0.405f * k, 0.38f), (0.39f * k, 0.30f), (0.33f * k, 0.18f));
        }

        static void Biscuit(Clay c, Vector3 at, float turn)
        {
            c.At(at.x, at.y, at.z, 3, turn);
            c.Use(p =>
                    p.y > 0.14f ? C("#D88F3E")
                    : Mathf.Abs(p.y - 0.10f) < 0.018f ? C("#F8E3B0")
                    : C("#EDBE78")
                )
                .Lathe(
                    default,
                    20,
                    (0, 0),
                    (0.17f, 0),
                    (0.19f, 0.03f),
                    (0.185f, 0.08f),
                    (0.175f, 0.10f),
                    (0.19f, 0.12f),
                    (0.185f, 0.17f),
                    (0.15f, 0.20f),
                    (0, 0.21f)
                );
            c.At();
        }

        static void Glove(Clay c, int s, Color hide, Color cuff, Color trim, float arm)
        {
            c.At(s * 0.27f, arm, 0, -6, s * -14, s * -7);
            c.Use(hide).Blob(new(0, 0.22f, 0), new(0.185f, 0.19f, 0.095f), 0.8f, 18, 10);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.135f + i * 0.09f,
                    h = i == 0 ? 0.50f
                    : i == 3 ? 0.52f
                    : 0.58f,
                    b = x * 1.15f;
                c.Tube(0.056f, 9, new(x, 0.24f, 0), new(b, 0.40f, 0.02f), new(b * 1.06f, h, 0.05f), new(b * 1.06f, h + 0.03f, 0.065f));
            }
            c.Tube(0.060f, 9, new(s * -0.12f, 0.12f, 0.02f), new(s * -0.24f, 0.22f, 0.05f), new(s * -0.28f, 0.34f, 0.07f), new(s * -0.275f, 0.375f, 0.075f));
            c.Use(Craft.Dark(hide, 0.22f));
            for (int i = 0; i < 3; i++)
                c.Tube(0.010f, 4, new(-0.09f + i * 0.09f, 0.14f, -0.092f), new(-0.095f + i * 0.095f, 0.24f, -0.095f), new(-0.10f + i * 0.10f, 0.33f, -0.075f));
            c.Use(cuff).Lathe(default, 20, (0.155f, 0.10f), (0.17f, 0.06f), (0.19f, -0.02f), (0.205f, -arm), (0.19f, -arm - 0.012f), (0.16f, -arm), (0.13f, 0));
            c.Use(trim).Ring(new(0, 0.055f, 0), 0.172f, 0.022f);
            c.Ring(new(0, -arm + 0.01f, 0), 0.20f, 0.024f);
            c.At();
        }

        static void Shoe(Clay c, Color skin, Color sole, float shaft, Color lace)
        {
            static float Wide(float z) =>
                z > 0.22f ? 0.175f * Mathf.Sqrt(Mathf.Max(0.0f, 1 - Mathf.Pow((z - 0.22f) / 0.29f, 2)))
                : z < -0.28f ? 0.145f * Mathf.Sqrt(Mathf.Max(0.0f, 1 - Mathf.Pow((z + 0.28f) / 0.19f, 2)))
                : Mathf.Lerp(0.145f, 0.175f, Mathf.SmoothStep(0, 1, (z + 0.28f) / 0.5f));
            var o = new Vector2[30];
            for (int i = 0; i < 15; i++)
            {
                var t = i / 14f;
                var z = Mathf.Lerp(0.505f, -0.465f, t * t * (3 - 2 * t));
                o[i] = new(Wide(z) + 0.012f, z);
                o[29 - i] = new(-Wide(z) - 0.012f, z);
            }
            c.Use(sole).Slab(o, 0.10f, 0.025f, 0.02f);
            static float High(float z) =>
                z > 0.02f
                    ? Mathf.Lerp(0.30f, 0.135f, Mathf.SmoothStep(0, 1, (z - 0.02f) / 0.36f))
                        * Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow(Mathf.Max(0, z - 0.30f) / 0.195f, 2)))
                    : Mathf.Lerp(0.33f, 0.30f, (z + 0.47f) / 0.49f) * Mathf.Sqrt(Mathf.Max(0.02f, 1 - Mathf.Pow(Mathf.Max(0, -0.36f - z) / 0.105f, 2)));
            c.Use(p => p.z > 0.28f && p.y < 0.22f ? sole : skin)
                .Grid(
                    22,
                    22,
                    (u, v) =>
                    {
                        var z = Mathf.Lerp(-0.462f, 0.492f, v);
                        float a = u * Tau,
                            x = Mathf.Cos(a),
                            y = Mathf.Sin(a),
                            q = 0.72f;
                        return new Vector3(
                            Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), q) * Wide(z) * Mathf.Lerp(1, 0.78f, Mathf.Max(0, y)),
                            0.06f + Mathf.Max(0, Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), q)) * High(z) - Mathf.Max(0, -y) * 0.02f,
                            z
                        );
                    },
                    1,
                    1
                );
            if (shaft > 0.2f)
            {
                c.Use(skin)
                    .Lathe(
                        new(0, 0.28f, -0.205f),
                        20,
                        1.18f,
                        (0.165f, -0.02f),
                        (0.158f, 0.10f),
                        (0.165f, shaft - 0.04f),
                        (0.185f, shaft),
                        (0.17f, shaft + 0.015f),
                        (0.14f, shaft - 0.01f),
                        (0.13f, shaft - 0.12f),
                        (0, shaft - 0.14f)
                    );
            }
            else
            {
                c.Use(Craft.Light(skin, 0.2f)).Ring(new(0, 0.36f + shaft * 0.3f, -0.215f), 0.135f, 0.038f, 1, 1.28f, 8);
                c.Use(Craft.Dark(sole, 0.45f)).Blob(new(0, 0.355f + shaft * 0.3f, -0.215f), new(0.12f, 0.02f, 0.16f));
            }
            c.Use(lace);
            for (int i = 0; i < 4; i++)
            {
                float z = 0.04f + i * 0.068f,
                    y = 0.075f + High(z),
                    w = 0.075f;
                c.Tube(
                    0.017f,
                    5,
                    new(-w, y - 0.035f, z),
                    new(-w * 0.4f, y + 0.006f, z + 0.01f),
                    new(w * 0.4f, y + 0.006f, z + 0.018f),
                    new(w, y - 0.035f, z + 0.028f)
                );
            }
            c.Tube(0.015f, 5, new(0, 0.385f, 0.03f), new(0.09f, 0.44f, 0.05f), new(0.10f, 0.37f, 0.09f), new(0, 0.385f, 0.03f));
            c.Tube(0.015f, 5, new(0, 0.385f, 0.03f), new(-0.09f, 0.44f, 0.05f), new(-0.10f, 0.37f, 0.09f), new(0, 0.385f, 0.03f));
        }

        /// <summary>Soft clay: shapes are added one after the other, with the colour and the place set before.</summary>
        sealed class Clay
        {
            readonly List<Vector3> v = new(),
                n = new();
            readonly List<Color> k = new();
            readonly List<Vector2> uv = new(),
                fx = new();
            readonly List<int> t = new();
            Color col;
            Func<Vector3, Color> dye;
            Vector2 stuff;
            Matrix4x4 m = Matrix4x4.identity;

            public Clay Use(Color c, int stuff_ = 0, float glow = 0)
            {
                col = c;
                dye = null;
                stuff = new(glow, (stuff_ + 0.5f) / 8);
                return this;
            }

            /// <summary>Colour by place (in the space of the shape, before At).</summary>
            public Clay Use(Func<Vector3, Color> c, int stuff_ = 0, float glow = 0)
            {
                dye = c;
                stuff = new(glow, (stuff_ + 0.5f) / 8);
                return this;
            }

            public void At(float x = 0, float y = 0, float z = 0, float rx = 0, float ry = 0, float rz = 0) =>
                m = Matrix4x4.TRS(new(x, y, z), Quaternion.Euler(0, ry, 0) * Quaternion.Euler(rx, 0, rz), Vector3.one);

            int Put(Vector3 p, Vector3 normal, Vector2 map)
            {
                v.Add(m.MultiplyPoint3x4(p));
                n.Add(m.MultiplyVector(normal).normalized);
                k.Add(dye != null ? dye(p) : col);
                uv.Add(map);
                fx.Add(stuff);
                return v.Count - 1;
            }

            void Tri(int a, int b, int c)
            {
                var g = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (g.sqrMagnitude < 1e-14f)
                    return;
                if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0)
                    (b, c) = (c, b);
                t.Add(a);
                t.Add(b);
                t.Add(c);
            }

            /// <summary>Any surface: u goes round (0..1), v along (0..1). mapU and mapV are its size in metres, for the stitches and the grain.</summary>
            public Clay Grid(int nu, int nv, Func<float, float, Vector3> f, float mapU, float mapV, float flip = 1)
            {
                int start = v.Count;
                const float e = 0.004f;
                for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float a = i / (float)nu,
                        b = j / (float)nv,
                        c = Mathf.Clamp(b, e * 2, 1 - e * 2);
                    var du = f(a + e, c) - f(a - e, c);
                    var dv = f(a, c + e) - f(a, c - e);
                    var q = Vector3.Cross(dv, du) * flip;
                    float long_ = q.magnitude;
                    Put(f(a, b), long_ < 1e-12f ? Vector3.up : q / long_, new(a * mapU, b * mapV));
                }
                for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int o = start + j * (nu + 1) + i;
                    Tri(o, o + 1, o + nu + 1);
                    Tri(o + 1, o + nu + 2, o + nu + 1);
                }
                return this;
            }

            /// <summary>Turned on the lathe: (radius, height) from the bottom outside to the top and over the rim.</summary>
            public Clay Lathe(Vector3 at, int seg, params (float r, float y)[] p) => Lathe(at, seg, 1, p);

            public Clay Lathe(Vector3 at, int seg, float deep, params (float r, float y)[] p) => Turned(at, seg, deep, p, false);

            /// <summary>Like Lathe, for things whose colour changes along the rings: more rings, hard colour edges.</summary>
            public Clay Disc(Vector3 at, int seg, params (float r, float y)[] p) => Turned(at, seg, 1, p, true);

            Clay Turned(Vector3 at, int seg, float deep, (float r, float y)[] p, bool fine)
            {
                float long_ = 0,
                    wide = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    wide = Mathf.Max(wide, p[i].r);
                    if (i > 0)
                        long_ += Vector2.Distance(new(p[i].r, p[i].y), new(p[i - 1].r, p[i - 1].y));
                }
                int last = p.Length - 1;
                Vector3 F(float u, float w)
                {
                    w = Mathf.Clamp01(w) * last;
                    int i = Mathf.Min((int)w, last - 1);
                    var s = w - i;
                    float r = Mathf.Lerp(p[i].r, p[i + 1].r, s),
                        y = Mathf.Lerp(p[i].y, p[i + 1].y, s),
                        a = u * Tau;
                    return at + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * deep);
                }
                return Grid(seg, fine ? last * 3 : last, F, Tau * wide, long_);
            }

            /// <summary>An egg, or with round below 1 a pillow, or near 0 a box with soft edges. size = half the lengths.</summary>
            public Clay Blob(Vector3 at, Vector3 size, float round = 1, int seg = 14, int rings = 9, Func<Vector3, Vector3> bend = null)
            {
                static float P(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
                Vector3 F(float u, float w)
                {
                    float a = u * Tau,
                        b = (w - 0.5f) * Mathf.PI,
                        c = P(Mathf.Cos(b), round);
                    var q = new Vector3(P(Mathf.Cos(a), round) * c * size.x, P(Mathf.Sin(b), round) * size.y, P(Mathf.Sin(a), round) * c * size.z);
                    return at + (bend != null ? bend(q) : q);
                }
                return Grid(seg, rings, F, Tau * Mathf.Max(size.x, size.z), Mathf.PI * size.y);
            }

            /// <summary>A lying ring; rx and rz tip it over.</summary>
            public Clay Ring(Vector3 at, float big, float small, float high = 1, float deep = 1, float rx = 0, float rz = 0)
            {
                var q = Quaternion.Euler(rx, 0, rz);
                return Grid(
                    26,
                    8,
                    (u, w) =>
                    {
                        float a = u * Tau,
                            b = w * Tau,
                            r = big + Mathf.Cos(b) * small;
                        return at + q * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(b) * small * high, Mathf.Sin(a) * r * deep);
                    },
                    Tau * big,
                    Tau * small
                );
            }

            public Clay Tube(float r, int seg, params Vector3[] p) => Snake(r, seg, 1, p);

            /// <summary>A sausage along points. high stretches it upwards, thick changes its width along the way.</summary>
            public Clay Snake(float r, int seg, float high, Vector3[] p, Func<float, float> thick = null)
            {
                int start = v.Count,
                    n_ = p.Length;
                float run = 0;
                var up = Vector3.up;
                int rows = 0;
                void Row(Vector3 at, Vector3 d, float w, float back, Vector3 point)
                {
                    if (Mathf.Abs(Vector3.Dot(d, up)) > 0.94f)
                        up = Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up;
                    var side = Vector3.Cross(up, d).normalized;
                    var top = Vector3.Cross(d, side).normalized;
                    up = top;
                    for (int i = 0; i <= seg; i++)
                    {
                        var a = i * Tau / seg;
                        var o = side * Mathf.Cos(a) + top * (Mathf.Sin(a) * high);
                        Put(at + o * w, (o + point * back).normalized, new(a * r, run));
                    }
                    rows++;
                }
                for (int i = 0; i < n_; i++)
                {
                    var d = (p[Mathf.Min(i + 1, n_ - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                    if (d.sqrMagnitude < 0.5f)
                        d = Vector3.forward;
                    if (i > 0)
                        run += Vector3.Distance(p[i], p[i - 1]);
                    float w = r * (thick?.Invoke(i / (n_ - 1f)) ?? 1);
                    if (i == 0)
                    {
                        Row(p[0] - d * w * 0.9f, d, w * 0.05f, 8, -d);
                        Row(p[0] - d * w * 0.62f, d, w * 0.72f, 0.9f, -d);
                    }
                    Row(p[i], d, w, 0, d);
                    if (i == n_ - 1)
                    {
                        Row(p[i] + d * w * 0.62f, d, w * 0.72f, 0.9f, d);
                        Row(p[i] + d * w * 0.9f, d, w * 0.05f, 8, d);
                    }
                }
                for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < seg; i++)
                {
                    int o = start + j * (seg + 1) + i;
                    Tri(o, o + 1, o + seg + 1);
                    Tri(o + 1, o + seg + 2, o + seg + 1);
                }
                return this;
            }

            /// <summary>A flat band along points, standing upright where the points lie level (a belt), lying where they climb.</summary>
            public Clay Strap(Vector3[] p, float wide, float thin)
            {
                for (int i = 0; i < p.Length - 1; i++)
                {
                    var d = p[i + 1] - p[i];
                    var c = (p[i] + p[i + 1]) / 2;
                    var keep = m;
                    m *= Matrix4x4.TRS(c, Quaternion.LookRotation(d, Vector3.up), Vector3.one);
                    bool belt = wide > 0.05f;
                    Blob(default, belt ? new Vector3(thin, wide, d.magnitude * 0.56f) : new Vector3(wide, thin, d.magnitude * 0.56f), 0.4f, 12, 6);
                    m = keep;
                }
                return this;
            }

            /// <summary>A lying board cut out of an outline (x, z), with soft edges. at = height of its lower side.</summary>
            public Clay Slab(Vector2[] o, float thick, float soft, float at)
            {
                int c = o.Length;
                var mid = Vector2.zero;
                foreach (var p in o)
                    mid += p / c;
                float area = 0;
                for (int i = 0; i < c; i++)
                    area += o[i].x * o[(i + 1) % c].y - o[(i + 1) % c].x * o[i].y;
                var side = new Vector2[c];
                for (int i = 0; i < c; i++)
                {
                    var d = (o[(i + 1) % c] - o[(i + c - 1) % c]).normalized;
                    side[i] = new Vector2(d.y, -d.x) * Mathf.Sign(area);
                }
                int Row(float inset, float y, float ny, float out_)
                {
                    int s = v.Count;
                    for (int i = 0; i < c; i++)
                    {
                        var p = o[i] - side[i] * inset;
                        Put(new(p.x, y, p.y), new Vector3(side[i].x * out_, ny, side[i].y * out_).normalized, p);
                    }
                    return s;
                }
                void Join(int a, int b)
                {
                    for (int i = 0; i < c; i++)
                    {
                        int j = (i + 1) % c;
                        Tri(a + i, a + j, b + i);
                        Tri(a + j, b + j, b + i);
                    }
                }
                int r0 = Row(soft, at, -1, 0.3f),
                    r1 = Row(0, at + soft, -0.3f, 1),
                    r2 = Row(0, at + thick - soft, 0.3f, 1),
                    r3 = Row(soft, at + thick, 1, 0.3f);
                Join(r0, r1);
                Join(r1, r2);
                Join(r2, r3);
                int b0 = Row(soft, at, -1, 0),
                    t0 = Row(soft, at + thick, 1, 0),
                    t1 = v.Count;
                for (int i = 0; i < c; i++)
                {
                    var p = mid + (o[i] - mid) * 0.5f;
                    Put(new(p.x, at + thick, p.y), Vector3.up, p);
                }
                Join(t0, t1);
                int b = Put(new(mid.x, at, mid.y), Vector3.down, mid),
                    h = Put(new(mid.x, at + thick, mid.y), Vector3.up, mid);
                for (int i = 0; i < c; i++)
                {
                    int j = (i + 1) % c;
                    Tri(b0 + i, b0 + j, b);
                    Tri(t1 + i, t1 + j, h);
                }
                return this;
            }

            /// <summary>Adds the shade that the art kit bakes into its models: darker below and near the ground.</summary>
            public Mesh Bake(string name)
            {
                float lo = float.MaxValue,
                    hi = float.MinValue;
                foreach (var p in v)
                {
                    lo = Mathf.Min(lo, p.y);
                    hi = Mathf.Max(hi, p.y);
                }
                var c = new Color[v.Count];
                for (int i = 0; i < c.Length; i++)
                {
                    var shade =
                        Mathf.Lerp(0.55f, 1, Mathf.Clamp01((n[i].y + 1) * 0.75f))
                        * Mathf.Lerp(0.80f, 1, Mathf.Clamp01((v[i].y - lo) / Mathf.Max(0.01f, (hi - lo) * 0.45f)));
                    c[i] = k[i];
                    c[i].a = shade;
                }
                var mesh = new Mesh { name = name };
                if (v.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetColors(c);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, fx);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                return mesh;
            }
        }
    }
}
