using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>A round painted badge of whoever is talking. Set Mouth (0..1) while they talk; they blink by themselves when Tick is called.</summary>
    public sealed class Portrait : VisualElement
    {
        Speaker who;
        float mouth,
            blink,
            wait = 2;
        int mouthStep = -1;
        bool shut;
        public Speaker Who
        {
            get => who;
            set
            {
                if (who == value)
                    return;
                who = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>How wide the mouth is open.</summary>
        public float Mouth
        {
            get => mouth;
            set
            {
                var k = Mathf.RoundToInt(Mathf.Clamp01(value) * 4);
                if (k == mouthStep)
                    return;
                mouthStep = k;
                mouth = k / 4f;
                MarkDirtyRepaint();
            }
        }

        public Portrait(Speaker who, float size)
        {
            this.who = who;
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size;
            style.flexShrink = 0;
            generateVisualContent += Paint;
        }

        public void Tick(float dt)
        {
            if ((wait -= dt) > 0)
                return;
            shut = !shut;
            wait = shut ? 0.11f : 1.6f + Mathf.Repeat(wait * -977 + Time.unscaledTime * 3.7f, 2.8f);
            blink = shut ? 1 : 0;
            MarkDirtyRepaint();
        }

        /// <summary>The colour that goes with a speaker.</summary>
        public static Color ColorOf(Speaker s) =>
            s switch
            {
                Speaker.Dot => Tomato,
                Speaker.Hank => TealDark,
                Speaker.Worsted => new Color(0.30f, 0.31f, 0.40f),
                Speaker.Waitress => Shade(Pink, -0.15f),
                _ => Plum,
            };

        public static string NameOf(Speaker s) =>
            s switch
            {
                Speaker.Dot => "Dot",
                Speaker.Hank => "Hank",
                Speaker.Worsted => "Mr. Worsted",
                Speaker.Waitress => "Lorraine",
                _ => "",
            };

        void Paint(MeshGenerationContext g)
        {
            var p = Pen.Fit(g, 128, 1);
            var back = who switch
            {
                Speaker.Dot => Mustard,
                Speaker.Hank => Mint,
                Speaker.Worsted => Steel,
                Speaker.Waitress => Coral,
                _ => Twine,
            };
            p.Disc(64, 64, 62, Ink).Disc(64, 64, 56, back);
            for (int i = 0; i < 12; i++)
            {
                var q = p.Turned(64, 64, i * 30);
                q.Fill("M64 64 L57 9 L71 9 Z", Fade(White, 0.18f));
            } // a sunburst, as on a fruit crate
            p.P.BeginPath();
            p.P.Arc(p.On(64, 64), 57 * (p.On(1, 0).x - p.On(0, 0).x), Angle.Degrees(0), Angle.Degrees(360));
            p.P.PushClip();
            switch (who)
            {
                case Speaker.Dot:
                    Dot(p);
                    break;
                case Speaker.Hank:
                    Hank(p);
                    break;
                case Speaker.Worsted:
                    Worsted(p);
                    break;
                case Speaker.Waitress:
                    Lorraine(p);
                    break;
                default:
                    p.Turned(64, 64, 0, 1.2f).Shape("O 64 64 30", Twine, 4).Line("M44 50 C60 54 78 70 84 82 M52 42 C70 48 86 62 90 74", TwineDark, 4);
                    break;
            }
            p.P.PopClip();
            p.Ring(64, 64, 59, Ink, 6).Ring(64, 64, 54.5f, Cream, 3);
        }

        void Eye(Pen p, float x, float y, float r)
        {
            if (blink > 0.5f)
                p.Line($"M{x - r} {y} Q{x} {y + r} {x + r} {y}", Ink, 3);
            else
                p.Disc(x, y, r, Ink).Disc(x + r * 0.35f, y - r * 0.4f, r * 0.34f, White);
        }

        void Talk(Pen p, float x, float y, float w, Color lip, float smile)
        {
            if (mouth < 0.1f)
            {
                p.Line(FormattableStringPath(x, y, w, smile), lip == default ? Ink : lip, 4);
                return;
            }
            float h = 3 + mouth * 6.5f;
            p.Shape($"E {x} {y + 1} {w * (1 - mouth * 0.25f):0.0} {h:0.0}", TomatoDark, 2.5f);
            p.Fill($"E {x} {y + h * 0.55f:0.0} {w * 0.55f:0.0} {h * 0.4f:0.0}", Pink);
            if (lip != default)
                p.Line($"E {x} {y + 1} {w * (1 - mouth * 0.25f):0.0} {h:0.0}", lip, 3.5f);
        }

        static string FormattableStringPath(float x, float y, float w, float smile) =>
            $"M{x - w:0.0} {y - smile * 0.4f:0.0} Q{x:0.0} {y + smile:0.0} {x + w:0.0} {y - smile * 0.4f:0.0}";

        static readonly (float x, float y, float r)[] Curls =
        {
            (34, 48, 17),
            (46, 30, 18),
            (66, 24, 19),
            (86, 32, 17),
            (96, 50, 17),
            (98, 70, 12),
            (30, 68, 12),
        };

        void Dot(Pen p)
        {
            var skin = new Color(0.93f, 0.70f, 0.51f);
            foreach (var (x, y, r) in Curls)
                p.Disc(x, y, r + 3.5f, Ink);
            foreach (var (x, y, r) in Curls)
                p.Disc(x, y, r, White);
            p.Fill("M34 30 H94 V72 H30 Z", White).Line("M40 34 C42 27 50 25 54 30 M62 22 C66 16 76 18 76 25 M25 50 C27 44 34 44 36 49", Paper, 3);
            p.Shape("M18 130 C20 108 42 102 64 102 C86 102 108 108 110 130 Z", Teal, 3.5f)
                .Fill("M50 100 Q64 116 78 100 L74 94 H54 Z", skin)
                .Line("M46 103 Q64 120 82 103", Cream, 5)
                .Disc(36, 118, 5, Coral)
                .Disc(92, 117, 5, Pink)
                .Disc(36, 118, 2, Mustard)
                .Disc(92, 117, 2, Mustard);
            p.Shape("M36 56 C34 88 48 104 64 104 C80 104 94 88 92 56 Z", skin, 3.5f)
                .Disc(45, 80, 6.5f, Coral)
                .Disc(83, 80, 6.5f, Coral)
                .Disc(34, 82, 3.6f, Mustard)
                .Disc(94, 82, 3.6f, Mustard);
            Eye(p, 50, 66, 5);
            Eye(p, 78, 66, 5);
            p.Line("O 50 66 12.5 O 78 66 12.5 M62.5 65 H65.5", Plum, 4.5f).Line("M62 76 Q65 80 68 76", Shade(skin, -0.3f), 3);
            Talk(p, 64, 88, 11, Tomato, 6);
            p.Shape("M30 56 C32 38 96 38 98 56 C80 48 48 48 30 56 Z", Tomato, 3.5f).Shape("M26 58 C36 46 92 46 102 58 C84 55 44 55 26 58 Z", Mint, 3);
        }

        void Hank(Pen p)
        {
            var skin = new Color(0.80f, 0.49f, 0.31f);
            var grey = new Color(0.55f, 0.50f, 0.49f);
            p.Shape("M14 130 C16 108 40 100 64 100 C88 100 112 108 114 130 Z", TealDark, 3.5f)
                .Fill("M40 102 L46 130 H30 L30 104 Z M88 102 L82 130 H98 L98 104 Z", Coral)
                .Line("M84 98 L104 130", Cream, 9)
                .Line("M88 106 l6 -4 M93 114 l6 -4 M98 122 l6 -4", Tomato, 4);
            p.Shape("M34 44 C28 60 30 74 34 82 L44 60 Z M94 44 C100 60 98 74 94 82 L84 60 Z", grey, 3)
                .Shape("M36 46 C34 84 46 106 64 106 C82 106 94 84 92 46 Z", skin, 3.5f)
                .Disc(44, 76, 6, Tone.Mix(skin, Tomato, 0.45f))
                .Disc(84, 76, 6, Tone.Mix(skin, Tomato, 0.45f));
            Eye(p, 51, 62, 4.6f);
            Eye(p, 77, 62, 4.6f);
            p.Line("M42 53 Q50 48 57 53 M71 53 Q78 48 86 53", grey, 5);
            if (mouth > 0.1f)
                p.Shape($"E 64 {94 + mouth * 3:0.0} {9 - mouth:0.0} {3 + mouth * 7:0.0}", TomatoDark, 2.5f);
            float up = mouth * 2;
            p.Shape(
                    $"M64 {80 - up:0.0} C54 {74 - up:0.0} 38 {78 - up:0.0} 32 {92 + up:0.0} C44 {96 + up:0.0} 58 {94 - up:0.0} 64 {88 - up:0.0} C70 {94 - up:0.0} 84 {96 + up:0.0} 96 {92 + up:0.0} C90 {78 - up:0.0} 74 {74 - up:0.0} 64 {80 - up:0.0} Z",
                    grey,
                    3
                )
                .Shape("E 64 73 10 8", Tone.Mix(skin, Tomato, 0.5f), 3)
                .Disc(61, 70, 2.4f, Fade(White, 0.7f));
            p.Shape("M32 42 C30 12 98 12 96 42 Z", Cream, 3.5f)
                .Shape("M24 46 C34 34 94 34 104 46 C90 52 38 52 24 46 Z", Tomato, 3.5f)
                .Shape("O 64 29 9", Teal, 2.6f)
                .Line("M58 25 L70 33 M58 33 L70 25 M64 21 V37", Mustard, 2);
        }

        void Worsted(Pen p)
        {
            var skin = new Color(0.96f, 0.82f, 0.66f);
            var suit = new Color(0.23f, 0.24f, 0.33f);
            var hair = new Color(0.62f, 0.64f, 0.68f);
            p.Shape("M16 130 C18 112 42 106 64 106 C86 106 110 112 112 130 Z", suit, 3.5f)
                .Fill("M50 104 L64 130 L78 104 Z", White)
                .Fill("M60 112 H68 L71 130 H57 Z", Plum)
                .Line("M46 104 L56 130 M82 104 L72 130", Shade(suit, 0.2f), 4)
                .Shape("M90 116 L98 112 L102 118 Z", Tomato, 1.6f);
            p.Shape("M54 92 H74 V110 L64 116 L54 110 Z", Shade(skin, -0.1f), 3)
                .Shape("M42 40 C40 72 48 104 64 104 C80 104 88 72 86 40 Z", skin, 3.5f)
                .Shape("M38 60 C34 36 42 14 66 14 C90 14 94 38 90 60 L85 44 C76 34 60 34 50 30 C46 40 44 46 43 60 Z", hair, 3.5f)
                .Line("M50 24 C62 20 76 24 82 36", Shade(hair, 0.35f), 3.5f);
            Eye(p, 54, 60, 3.8f);
            Eye(p, 75, 60, 3.8f);
            p.Line("M46 51 Q53 44 60 50 M69 50 Q76 44 83 51", Shade(hair, -0.35f), 4)
                .Line("M65 58 C66 68 70 74 62 75", Shade(skin, -0.3f), 3)
                .Line("M51 76 Q48 82 51 88 M78 76 Q81 82 78 88", Shade(skin, -0.22f), 2.4f);
            Talk(p, 64, 87, 9, default, 3);
        }

        void Lorraine(Pen p)
        {
            var skin = new Color(0.62f, 0.38f, 0.25f);
            var hair = new Color(0.86f, 0.52f, 0.24f);
            var dress = Tone.Mix(Mint, Teal, 0.28f);
            p.Shape("M18 130 C20 110 42 104 64 104 C86 104 108 110 110 130 Z", dress, 3.5f)
                .Fill("M52 100 L64 122 L76 100 Z", skin)
                .Shape("M50 102 L40 112 L56 122 L63 116 Z M78 102 L88 112 L72 122 L65 116 Z", Cream, 2.5f);
            p.Shape("M34 70 C28 48 34 34 42 26 C40 12 52 2 66 2 C82 2 92 12 88 26 C96 36 100 50 94 70 Z", hair, 3.5f)
                .Line("M42 27 C56 32 76 32 88 26 M47 14 C58 18 74 18 84 14", Shade(hair, -0.3f), 3)
                .Shape("M40 50 C38 84 50 104 64 104 C78 104 90 84 88 50 C78 42 50 42 40 50 Z", skin, 3.5f)
                .Fill("M38 56 C48 38 78 36 90 56 C80 46 52 46 38 56 Z", hair);
            Eye(p, 53, 66, 4.6f);
            Eye(p, 76, 66, 4.6f);
            p.Line("M45 60 L48 63 M84 60 L81 63", Ink, 2.6f)
                .Line("M46 56 Q53 51 59 55 M70 55 Q76 51 83 56", Shade(hair, -0.45f), 3)
                .Line("M61 76 Q64 79 68 76", Shade(skin, -0.35f), 3)
                .Disc(46, 80, 5, Fade(Coral, 0.7f))
                .Disc(83, 80, 5, Fade(Coral, 0.7f))
                .Disc(78, 84, 1.6f, Ink)
                .Ring(38, 84, 4.6f, Mustard, 2.6f)
                .Ring(90, 84, 4.6f, Mustard, 2.6f);
            Talk(p, 64, 89, 10, Tomato, 6);
            p.Shape("M44 40 C50 30 78 30 84 40 L80 22 C72 16 56 16 48 22 Z", Cream, 3)
                .Line("M49 35 C58 30 70 30 79 35", Coral, 3)
                .Rope("M84 44 L104 28", Mustard, 4, 2.4f)
                .Disc(104, 28, 3.4f, Pink);
        }
    }
}
