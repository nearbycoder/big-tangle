using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Four armadillos who carry yarn to the barn, paid in crickets.</summary>
    public sealed class RanchPage : HirePage
    {
        static readonly string[] lines =
        {
            "Started at the top. Rolled down from there.",
            "Naps between trips. Naps during trips.",
            "Small, round, hard to swallow.",
            "Margaret will see you now.",
        };
        protected override int[] Levels => S.dillos;
        protected override int Most => Content.DilloMaxLevel;

        protected override string NameOf(int i) => Content.DilloNames[i];

        protected override string LineOf(int i) => lines[i];

        protected override float PriceOf(int i) => Content.DilloPrice[i];

        protected override float TreatPrice(int level) => Content.DilloUpgrade(level);

        protected override string Treats => "Cricket treats";
        protected override string TopRank => "FULL ROLL";
        protected override Deed Hired => Deed.BuyDillo;
        protected override bool Tall => true;

        /// <summary>From the ball to the barn and back, with loading and unloading.</summary>
        static int Rate(int level) => Mathf.RoundToInt(Content.DilloLoad(level) * 60 / (50 / (Content.DilloSpeed(level) * E.DilloSpeed) + 5));

        protected override string Work(int level) => "Carries " + Content.DilloLoad(level) + " at a time\nabout " + Rate(level) + " a minute";

        protected override string Next(int level) => "Next: carries " + Content.DilloLoad(level + 1) + ",\nand rolls a little faster";

        protected override string Sum()
        {
            int n = 0,
                all = 0;
            foreach (var l in S.dillos)
                if (l > 0)
                {
                    n++;
                    all += Rate(l);
                }
            return n == 0 ? "The wheelbarrow is lonely" : (n == 1 ? "1 armadillo hauls about " : n + " armadillos haul about ") + all + " a minute";
        }

        static readonly Color[] accents = { Craft.Coral, Craft.Teal, Craft.Mustard, Craft.Pink };

        protected override Color Accent(int i) => accents[i];

        protected override Rect Place(int i) => new(30 + i * 349, 126, 332, 668);

        protected override void Pip(Painter2D p, Vector2 at, float r, bool on)
        {
            if (on)
            {
                Craft.StarPath(p, at, r * 1.08f, r * 0.56f, 5, 0);
                Craft.Fill(p, Craft.Mustard);
                Craft.Line(p, Craft.Ink, 3);
            }
            else
            {
                Craft.StarPath(p, at, r * 0.9f, r * 0.46f, 5, 0);
                Craft.Fill(p, Craft.Fade(Craft.Ink, 0.16f));
            }
        }

        protected override Helper Make(int i, int level) => new Dillo(i);

        protected override void Cheer(int i, bool hired, int level)
        {
            Sfx.Play(hired ? "armadillo_pop" : "eat", null, 0.9f, hired ? 1 : 1.5f);
            After(hired ? 0.1f : 0.35f, () => Sfx.Play("armadillo_roll", null, 0.55f, 1.2f));
        }

        protected override void Backdrop(Painter2D p, Rect r)
        {
            Craft.Sign(p, new Rect(6, 64, 1428, 752), Craft.Sand, 34, 7, null, 12);
            var b = new Rect(16, 74, 1408, 732);
            Craft.Round(p, b, 26);
            p.PushClip();
            Craft.Box(p, b, 0, Craft.Mix(Craft.Sky, Craft.Cream, 0.35f));
            Craft.Dot(p, new(1180, 190), 64, Craft.Fade(Craft.Mustard, 0.35f));
            Craft.Dot(p, new(1180, 190), 46, Craft.Mustard);
            for (int i = 0; i < 4; i++)
            {
                float x = 60 + i * 400,
                    w = 210 + i * 37 % 90;
                Craft.Poly(p, stackalloc Vector2[] { new(x, 420), new(x + 34, 250 + i % 2 * 50), new(x + w - 30, 250 + i % 2 * 50), new(x + w, 420) });
                Craft.Fill(p, Craft.Mix(Craft.Mesa, Craft.Cream, 0.35f));
            }
            Craft.Box(p, new Rect(b.x, 400, b.width, 420), 0, Craft.Sand);
            Craft.Box(p, new Rect(b.x, 400, b.width, 8), 0, Craft.Fade(Craft.Ink, 0.12f));
            for (int k = 0; k < 2; k++)
            {
                float y = 470 + k * 74;
                Craft.Box(p, new Rect(b.x, y - 3, b.width, 34), 0, Craft.Ink);
                Craft.Box(p, new Rect(b.x, y, b.width, 28), 0, Craft.WoodLight);
                Craft.Box(p, new Rect(b.x, y + 19, b.width, 9), 0, Craft.Wood);
            }
            for (int i = 0; i < 9; i++)
            {
                var x = 22 + i * 172;
                Craft.Box(p, new Rect(x - 3, 432, 40, 196), 6, Craft.Ink);
                Craft.Box(p, new Rect(x, 435, 34, 190), 5, Craft.Wood);
                Craft.Box(p, new Rect(x, 435, 11, 190), 4, Craft.WoodLight);
            }
            p.PopClip();
        }

        protected override VisualElement Title()
        {
            var t = new VisualElement { pickingMode = PickingMode.Ignore }.At(424, -10, 592, 120);
            new Drawn(
                (p, r) =>
                {
                    for (int s = 0; s < 2; s++)
                        Craft.Rope(p, new(110 + s * 370, -12), new(110 + s * 370, 30), 0, 7);
                    Craft.Box(p, new Rect(3, 28, 586, 92), 14, Craft.Fade(Craft.Ink, 0.45f));
                    Craft.Box(p, new Rect(3, 19, 586, 92), 14, Craft.Ink);
                    Craft.Planks(p, new Rect(9, 25, 574, 80), Craft.WoodLight, 3, 8);
                    foreach (var x in new[] { 24f, 568f })
                    foreach (var y in new[] { 40f, 90f })
                        Craft.Dot(p, new(x, y), 5, Craft.Steel, Craft.Ink, 2.5f);
                }
            ).At(0, 0, 592, 120).In(t);
            Craft.Say("ARMADILLO RANCH", 'b', 41, Craft.Ink, TextAnchor.MiddleCenter).At(40, 22, 512, 60).In(t);
            Craft.Say("will haul for crickets", 'p', 20, Craft.Tomato, TextAnchor.MiddleCenter).At(80, 69, 432, 36).In(t);
            return t;
        }

        sealed class Dillo : Helper
        {
            readonly int i;
            Transform head,
                tail;
            Quaternion headAt,
                tailAt;
            Vector3 at;
            readonly Transform[] legs = new Transform[4];
            readonly Quaternion[] legAt = new Quaternion[4];

            public Dillo(int i)
            {
                this.i = i;
                View = new ModelView("armadillo")
                {
                    Yaw = 38,
                    Spin = 0,
                    Pose = Move,
                    Rim = 3,
                    Zoom = i switch
                    {
                        1 => 1,
                        2 => 0.76f,
                        _ => 0.90f,
                    },
                    Maker = on => new DilloRig(i, on).root.gameObject,
                };
            }

            void Move(Transform b, float age)
            {
                if (known != b)
                {
                    known = b;
                    at = b.localPosition;
                    head = Lib.Part(b, "head");
                    tail = Lib.Part(b, "tail");
                    if (head)
                        headAt = head.localRotation;
                    if (tail)
                        tailAt = tail.localRotation;
                    string[] n = { "leg_fl", "leg_fr", "leg_bl", "leg_br" };
                    for (int k = 0; k < 4; k++)
                        if (legs[k] = Lib.Part(b, n[k]))
                            legAt[k] = legs[k].localRotation;
                }
                var c = age + i * 2.3f;
                float spin = Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - joy) * 1.8f)) * (joy > 0 ? 1 : 0),
                    up = joy > 0 ? Mathf.Sin(Mathf.Clamp01((1 - joy) * 1.8f) * Mathf.PI) : 0;
                b.localPosition = at + Vector3.up * (up * 0.28f);
                b.localRotation = Quaternion.Euler(0, Mathf.Sin(no * 26) * 9 * no, 0) * Quaternion.Euler(spin * 360, 0, 0);
                b.localScale = new Vector3(1, 1 + Mathf.Sin(c * 2.8f) * 0.016f, 1);
                if (head)
                    head.localRotation =
                        headAt * Quaternion.Euler(Mathf.Sin(c * 1.1f) * 7 + (chew > 0.1f ? Mathf.Sin(c * 20) * 6 : 0), Mathf.Sin(c * 0.5f) * 16, 0);
                if (tail)
                    tail.localRotation = tailAt * Quaternion.Euler(0, Mathf.Sin(c * 2.2f) * 14, 0);
                for (int k = 0; k < 4; k++)
                    if (legs[k])
                        legs[k].localRotation =
                            legAt[k]
                            * Quaternion.Euler(
                                (joy > 0 ? Mathf.Sin(c * 24 + k * 2) * 24 * joy : 0) + (Mathf.Sin(c * 0.9f + i) > 0.86f && k == 1 ? Mathf.Sin(c * 22) * 12 : 0),
                                0,
                                0
                            );
            }
        }
    }
}
