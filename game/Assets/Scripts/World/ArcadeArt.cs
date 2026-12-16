using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Anything the arcade game can be drawn on. x and y count fat pixels from the top left corner.</summary>
    public interface IPaint
    {
        void Rect(float x, float y, float w, float h, Color32 c);
    }

    /// <summary>A little picture made of letters, stored as as few rectangles as possible. '.' is empty, 1 to 4 are the colours of whoever wears it.</summary>
    public sealed class Sprite8
    {
        struct Run
        {
            public byte x,
                y,
                w,
                h;
            public char c;
        }

        readonly Run[] runs;
        public readonly int W,
            H;

        /// <summary>half: the rows are the left side and the middle column, the right side is the mirror image.</summary>
        public Sprite8(bool half, params string[] rows)
        {
            H = rows.Length;
            int n = rows[0].Length;
            W = half ? n * 2 - 1 : n;
            var g = new char[W, H];
            var list = new List<Run>();
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var r = rows[y];
                int i = half && x >= n ? W - 1 - x : x;
                g[x, y] = i < r.Length ? r[i] : '.';
            }
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var c = g[x, y];
                if (c is '.' or ' ')
                    continue;
                int w = 1,
                    h = 1;
                while (x + w < W && g[x + w, y] == c)
                    w++;
                for (bool ok = true; y + h < H; h++)
                {
                    for (int k = 0; k < w && ok; k++)
                        ok = g[x + k, y + h] == c;
                    if (!ok)
                        break;
                }
                for (int b = 0; b < h; b++)
                for (int a = 0; a < w; a++)
                    g[x + a, y + b] = '.';
                list.Add(
                    new Run
                    {
                        x = (byte)x,
                        y = (byte)y,
                        w = (byte)w,
                        h = (byte)h,
                        c = c,
                    }
                );
            }
            runs = list.ToArray();
        }

        /// <summary>Draws it centred on (x, y). look = the four colours of 1 to 4, all = paint everything in this colour (a white flash, a shadow).</summary>
        public void Draw(IPaint p, float x, float y, string look = null, float size = 1, Color32? all = null, bool down = false, int skip = 0)
        {
            x -= W * size * 0.5f;
            y -= H * size * 0.5f;
            foreach (var r in runs)
            {
                if (r.y < skip)
                    continue;
                var c = r.c;
                if (c is >= '1' and <= '4' && look != null)
                    c = look[c - '1'];
                p.Rect(x + r.x * size, y + (down ? H - r.y - r.h : r.y) * size, r.w * size, r.h * size, all ?? Pix.Of(c));
            }
        }
    }

    /// <summary>The pictures, the letters and the colours of the arcade machine. The same palette as the town.</summary>
    public static class Pix
    {
        static Color32 H(uint h) => new((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);

        static readonly Color32[] colours = Palette();

        static Color32[] Palette()
        {
            var c = new Color32[128];
            void Set(char k, uint h) => c[k] = H(h);
            Set('k', 0x1D1822);
            Set('K', 0x2B2230);
            Set('w', 0xFFFDF6);
            Set('c', 0xFFF0D2);
            Set('C', 0xE3CFA6);
            Set('y', 0xF2B134);
            Set('Y', 0xC98322);
            Set('t', 0xE2482E);
            Set('T', 0xA32E2A);
            Set('o', 0xF47F5C);
            Set('p', 0xF29BB4);
            Set('P', 0xC76A93);
            Set('u', 0x5E2C50);
            Set('U', 0x3F1D3E);
            Set('g', 0x8B4C86);
            Set('l', 0xCBA0D6);
            Set('b', 0x1F8F8E);
            Set('B', 0x14605F);
            Set('m', 0x9AD8BC);
            Set('s', 0x8FD0E0);
            Set('n', 0x25304F);
            Set('N', 0x171B3C);
            Set('d', 0xCFA468);
            Set('D', 0x9E7442);
            Set('e', 0xE8C88E);
            Set('r', 0xA66B43);
            Set('R', 0x6C4330);
            Set('1', 0xFFFFFF);
            Set('2', 0xFFFFFF);
            Set('3', 0xFFFFFF);
            Set('4', 0xFFFFFF);
            return c;
        }

        public static Color32 Of(char c) => c < 128 ? colours[c] : colours['w'];

        public static Color32 Fade(char c, float a)
        {
            var k = Of(c);
            k.a = (byte)(Mathf.Clamp01(a) * 255);
            return k;
        }

        /// <summary>1 wing, 2 light, 3 edge, 4 spot.</summary>
        public const string Plum = "gluy",
            Mustard = "yeYt",
            Teal = "bmBc",
            Pink = "pcPt",
            Tomato = "toTy",
            Ghost = "wcCs";

        public static readonly Sprite8[] Moth =
        {
            new(true, "33...C..", "3113..C.", "312113.c", "312421cc", "312221kc", "31222.kc", ".3112ccc", "..331ccP", "..3223cc", "..32413C", "...33..C"),
            new(true, "........", ".....C..", "......C.", ".3333..c", "311221cc", "312422kc", "31122.kc", ".3311ccP", "..3223cc", "..3243.C", "...33..C"),
            new(true, "........", ".....C..", "......C.", ".......c", "..3311cc", ".31122kc", "311242kc", "31222ccP", "3121.3cc", ".33..33C", ".......C"),
        };

        /// <summary>The slow one: a fat body with stripes and small wings.</summary>
        public static readonly Sprite8[] Fat =
        {
            new(
                true,
                ".......C.",
                "......C.C",
                "33.....cc",
                "3113.cccc",
                "31213ckkc",
                ".3121ckwc",
                "..311cccc",
                "...312222",
                "....32222",
                "....11111",
                "....32222",
                ".....3111",
                "......322"
            ),
            new(
                true,
                ".......C.",
                "......C.C",
                ".......cc",
                ".....cccc",
                ".33..ckkc",
                "311.1ckwc",
                "31211cccc",
                "312112222",
                ".33.32222",
                "....11111",
                "....32222",
                ".....3111",
                "......322"
            ),
        };
        public static readonly Sprite8[] Boss =
        {
            new(
                true,
                "...........tttttt",
                "..........ttttttt",
                "..........toototo",
                "..........ttttttt",
                "..........yyyyyyy",
                "..........yYYYYYY",
                "........ttttttttt",
                "33......TTTTTTTTT",
                "3113.....cccccccc",
                "311133..ccccccccc",
                "31221133cckkkcccc",
                "31222111cwwkkkccc",
                "31244211ckwkkkccc",
                ".3124221ckkkkkccc",
                ".3122221cckkkcccc",
                "..312221.cccccccD",
                "...31122.cDDDDDDD",
                "....3311..DDcccDD",
                "......33...cccTTT",
                ".....33...1222222",
                "...33113..1111111",
                "...311243.1222222",
                "...312231..111111",
                "....3113....22222",
                ".....33.......111"
            ),
            new(
                true,
                "...........tttttt",
                "..........ttttttt",
                "..........toototo",
                "..........ttttttt",
                "..........yyyyyyy",
                "..........yYYYYYY",
                "........ttttttttt",
                "........TTTTTTTTT",
                ".........cccccccc",
                "........ccccccccc",
                "........cckkkcccc",
                "...33333cwwkkkccc",
                ".3311111ckwkkkccc",
                "31112222ckkkkkccc",
                "31222222cckkkcccc",
                "31224422.cccccccD",
                "31224422.cDDDDDDD",
                ".3122221..DDcccDD",
                "..331113...cccTTT",
                "....333.3.1222222",
                "...33113..1111111",
                "...311243.1222222",
                "...312231..111111",
                "....3113....22222",
                ".....33.......111"
            ),
        };

        /// <summary>Boss without his hat: how many rows to leave out.</summary>
        public const int HatRows = 8;
        public static readonly Sprite8 Hat = new(true, "...tttttt", "..ttttttt", "..toototo", "..ttttttt", "..yyyyyyy", "..yYYYYYY", "ttttttttt", "TTTTTTTTT");

        /// <summary>The hero, without sleeves. Those are ropes of their own.</summary>
        public static readonly Sprite8 Vest = new(
            true,
            "tt.....",
            "ttt....",
            "otttk..",
            "tottok.",
            "ttottok",
            "cctccto",
            "ttttttt",
            "tottoty",
            "ttottot",
            "cctcctc",
            "ttttttt",
            "tottoty",
            "ttottot",
            "TTTTTTT",
            "otototo"
        );
        public static readonly Sprite8 Peg = new(false, "dD", "dD", "eD", "dD");
        public static readonly Sprite8 Ball = new(true, ".ww", "www", "wwC", ".CC");
        public static readonly Sprite8[] Button =
        {
            new(true, "..11", ".111", "11k1", "1111", "11k1", ".311", "..33"),
            new(false, "..1..", ".111.", ".1k1.", ".111.", ".1k1.", ".111.", "..3.."),
        };
        public static readonly Sprite8 Spool = new(true, "rrrrr", ".RRRR", ".t1t1", ".1t1t", ".t1t1", ".1t1t", "rrrrr", "RRRRR"),
            Tin = new(true, ".mmmm", "mmmmm", "bbbbb", "bwwww", "bwbwb", "bwwww", "bbbbb", "BBBBB");
        public static readonly Sprite8 Sleeve = new(false, ".tt..", "tott.", ".otto", "..cct", "..ttt", "...oo");

        const string Letters =
            "AERRVRRR BURRURRU CFOOOOOF DURRRRRU EVOOUOOV FVOOUOOO GFOORRRF HRRRVRRR IUCCCCCU J7333RRE KRRUSURR LOOOOOOV MRVVLHHH NPTTNNJJ OERRRRRE PURRUOOO QERRRRSF RURRUURR SFOOE33U TUUCCCCC URRRRRRE VRRRRRE4 WHHHLVVR XRRE4ERR YRRECCCC ZV37ESOV 0ERRRRRE 16E6666F 2U33EOOV 3U33E33U 4RRRV333 5VOU333U 6EOOURRE 7V3366CC 8ERRERRE 9ERRF33E .00000CC ,0000CC8 !CCCC0CC ?U33E0CC :0CC0CC0 -000U000 +044V440 'CC80000 $4FKE5U4 x00RE4ER <04CVC40 >046V640";
        static Sprite8[] font;

        static Sprite8 Glyph(char c)
        {
            if (font == null)
            {
                font = new Sprite8[128];
                foreach (var g in Letters.Split(' '))
                {
                    var rows = new string[7];
                    for (int r = 0; r < 7; r++)
                    {
                        var k = g[r + 1];
                        int v = k <= '9' ? k - '0' : k - 'A' + 10;
                        var s = new char[5];
                        for (int b = 0; b < 5; b++)
                            s[b] = (v >> (4 - b) & 1) != 0 ? 'w' : '.';
                        rows[r] = new string(s);
                    }
                    font[g[0]] = new Sprite8(false, rows);
                }
            }
            return c < 128 ? font[c] : null;
        }

        /// <summary>align: 0 starts at x, 0.5 is centred on x, 1 ends at x. y is the top of the letters. wave makes them bob.</summary>
        public static void Text(IPaint p, string s, float x, float y, Color32 c, float align = 0, float size = 1, float wave = 0, float t = 0)
        {
            x -= (s.Length * 6 - 1) * size * align;
            for (int i = 0; i < s.Length; i++)
            {
                var g = Glyph(s[i]);
                if (g != null)
                    g.Draw(p, x + (i * 6 + 2.5f) * size, y + 3.5f * size + (wave > 0 ? MathF.Sin(t * 5 + i * 0.6f) * wave : 0), null, size, c);
            }
        }

        /// <summary>Letters with a hard shadow.</summary>
        public static void Shout(IPaint p, string s, float x, float y, char c, char shadow, float align = 0.5f, float size = 1, float wave = 0, float t = 0)
        {
            Text(p, s, x + size, y + size, Of(shadow), align, size, wave, t);
            Text(p, s, x, y, Of(c), align, size, wave, t);
        }

        static readonly char[] digits = new char[8];

        /// <summary>A number without making a string.</summary>
        public static void Number(IPaint p, int v, float x, float y, Color32 c, float align = 0, float size = 1, int min = 1)
        {
            int n = 0;
            v = Math.Max(0, v);
            while ((v > 0 || n < min) && n < 8)
            {
                digits[n++] = (char)('0' + v % 10);
                v /= 10;
            }
            x -= (n * 6 - 1) * size * align;
            for (int i = 0; i < n; i++)
                Glyph(digits[n - 1 - i]).Draw(p, x + (i * 6 + 2.5f) * size, y + 3.5f * size, null, size, c);
        }
    }
}
