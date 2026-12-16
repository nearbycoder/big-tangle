using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// MOTH PANIC, the whole game without a screen. You are a cardigan with three sleeves on a washing line. Moths nibble, you throw mothballs.
    /// Set Move or Aim and Fire, call Tick, then Draw it on anything. The page plays it, and the cabinet in the lounge lets it play itself.
    /// </summary>
    public sealed class MothPanic
    {
        public const int W = 192,
            H = 144;
        const float Window = 2.2f,
            Line = 112,
            Left = 18,
            Right = W - 18;

        public enum Stage
        {
            Title,
            Play,
            Over,
        }

        enum Kind : byte
        {
            Nibbler,
            Diver,
            Fat,
            Carrier,
            Boss,
        }

        enum Drop : byte
        {
            Button,
            Spool,
            Tin,
            Hat,
        }

        struct Moth
        {
            public Kind kind;
            public float x,
                y,
                home,
                amp,
                w,
                ph,
                vy,
                t,
                hurt,
                dive,
                diveX,
                cool;
            public int hp;
            public bool fed,
                angry;
        }

        struct Shot
        {
            public float x,
                y,
                vx,
                vy;
        }

        struct Lint
        {
            public float x,
                y,
                vx,
                vy;
        }

        struct Item
        {
            public Drop kind;
            public float x,
                y,
                vx,
                vy,
                t;
            public char look;
        }

        struct Bit
        {
            public float x,
                y,
                vx,
                vy,
                life,
                full,
                size,
                g;
            public char c;
        }

        struct Pop
        {
            public float x,
                y,
                t;
            public int n;
            public string s;
            public char c;
        }

        struct Spawn
        {
            public float at,
                x;
            public Kind kind;
            public float amp,
                ph;
        }

        struct Rope
        {
            public Vector2 a,
                b,
                c,
                d,
                va,
                vb,
                vc,
                vd;
            public bool on;
            public float gone;
        }

        public Stage Now { get; private set; }
        public int Score { get; private set; }
        public int Wave { get; private set; }
        public int Sleeves { get; private set; } = 3;

        /// <summary>The best score before this run started.</summary>
        public int Best;
        public int Combo { get; private set; }
        public int Times =>
            Combo < 8 ? 1
            : Combo < 22 ? 2
            : Combo < 42 ? 3
            : 4;
        public float Clock { get; private set; }

        /// <summary>The second half of the game over screen: another run can start.</summary>
        public bool CanRestart => Now == Stage.Title || Now == Stage.Over && stage > 0.9f;

        /// <summary>It plays itself, for the cabinet and for balancing. Skill 0 is an uncle, 1 is a teenager.</summary>
        public bool Demo;
        public float Skill = 0.6f;
        public float Move,
            Aim = -1;
        public bool Fire;

        /// <summary>name, volume, pitch.</summary>
        public Action<string, float, float> Sound;

        readonly System.Random rng;
        readonly List<Moth> moths = new(32);
        readonly List<Shot> shots = new(16);
        readonly List<Lint> lint = new(16);
        readonly List<Item> items = new(16);
        readonly List<Bit> bits = new(200);
        readonly List<Pop> pops = new(12);
        readonly Queue<Spawn> queue = new(40);
        readonly Rope[] sleeves = new Rope[3];
        readonly List<Rope> lost = new(3);
        float time,
            stage,
            px = W / 2f,
            pv,
            cool,
            comboLeft,
            safe,
            shake,
            slow,
            flash,
            banner,
            waveTime,
            camphor,
            squash,
            holes,
            think,
            botX,
            errX;
        int chain,
            runs;
        string title = "",
            line = "";
        bool wasFire,
            botFire,
            record;

        public MothPanic(int seed)
        {
            rng = new System.Random(seed);
            ResetSleeves();
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        bool Chance(float p) => rng.NextDouble() < p;

        void Say(string n, float v = 1, float p = 1) => Sound?.Invoke(n, v, p);

        // ---- beginning and ending ---------------------------------------------------------------------------------------------------
        public void Start()
        {
            Now = Stage.Play;
            stage = 0;
            Clock = 0;
            Score = Wave = Combo = chain = 0;
            Sleeves = 3;
            holes = 0;
            px = W / 2f;
            pv = 0;
            safe = 1.5f;
            camphor = slow = shake = 0;
            record = false;
            runs++;
            moths.Clear();
            shots.Clear();
            lint.Clear();
            items.Clear();
            bits.Clear();
            pops.Clear();
            queue.Clear();
            lost.Clear();
            ResetSleeves();
            Say("arcade_start", 0.9f);
            NextWave();
            wasFire = true;
        }

        public void ToTitle()
        {
            Now = Stage.Title;
            stage = 0;
            moths.Clear();
            lint.Clear();
            items.Clear();
            shots.Clear();
            queue.Clear();
            Sleeves = 3;
            holes = 0;
            ResetSleeves();
            lost.Clear();
        }

        void ResetSleeves()
        {
            for (int i = 0; i < 3; i++)
            {
                var o = Socket(i);
                sleeves[i] = new Rope
                {
                    on = true,
                    a = o,
                    b = o + new Vector2(Side(i), 2),
                    c = o + new Vector2(Side(i) * 1.5f, 5),
                    d = o + new Vector2(Side(i) * 2, 8),
                };
            }
        }

        static float Side(int i) =>
            i == 0 ? -1.6f
            : i == 1 ? 1.6f
            : 0.4f;

        Vector2 Socket(int i) =>
            new(
                px
                    + (
                        i == 0 ? -6.5f
                        : i == 1 ? 6.5f
                        : 4.5f
                    ),
                Sag(px) + (i == 2 ? 11.5f : 4f)
            );

        float Sag(float x)
        {
            var d = (x - px) / 60f;
            return Line + 3.4f / (1 + d * d * 3) + MathF.Sin(x * 0.033f + time) * 0.4f;
        }

        static readonly string[] Names =
        {
            "LAUNDRY DAY",
            "LIGHT BREEZE",
            "WOOL WEATHER",
            "OPEN WINDOW",
            "THE HAT",
            "CLOSET SPACE",
            "PORCH LIGHT",
            "MOTH BALL",
            "LAST CLEAN ONE",
            "THE HAT, AGAIN",
            "SPIN CYCLE",
            "STATIC",
            "HAND WASH ONLY",
            "DO NOT IRON",
            "HIS BROTHER",
        };

        void NextWave()
        {
            if (Wave > 0)
            {
                var bonus = 5 * Math.Min(Wave, 10);
                Score += bonus;
                Popup(W / 2f, 66, bonus, 'm');
                Say("arcade_start", 0.35f, 1.5f);
            }
            Wave++;
            waveTime = 0;
            banner = 1.9f;
            title = "WAVE";
            line = Names[Math.Min((Wave - 1) % 15, Names.Length - 1)];
            queue.Clear();
            float at = 1.3f;
            if (Wave % 5 == 0)
            {
                queue.Enqueue(
                    new Spawn
                    {
                        at = at,
                        x = W / 2f,
                        kind = Kind.Boss,
                    }
                );
                return;
            }
            int n = Math.Min(5 + Wave * 2, 24),
                form = (Wave - 1) % 5 < 2 ? rng.Next(3) : rng.Next(4);
            float step = Mathf.Max(0.26f, 0.78f - Wave * 0.06f),
                side = Chance(0.5f) ? 1 : -1,
                amp = R(10, 22);
            for (int i = 0; i < n; i++)
            {
                float u = n == 1 ? 0.5f : i / (n - 1f);
                var s = new Spawn
                {
                    at = at,
                    amp = amp,
                    ph = i * 0.7f,
                };
                switch (form)
                {
                    case 0:
                        s.x = R(30, W - 30);
                        s.amp = R(6, 24);
                        s.ph = R(0, 6);
                        at += step;
                        break; // a loose cloud
                    case 1:
                        s.x = Mathf.Lerp(30, W - 30, side > 0 ? u : 1 - u);
                        s.amp = 9;
                        at += step;
                        break; // stairs
                    case 2:
                        s.x = W / 2f + (i % 2 == 0 ? 1 : -1) * (12 + i * 5.2f % 64);
                        s.amp = 8;
                        s.ph = i % 2 == 0 ? 0 : 3.14f;
                        at += i % 2 == 0 ? 0.02f : step * 1.9f;
                        break; // pairs
                    default:
                        s.x = W / 2f;
                        s.amp = 52;
                        s.ph = i * 0.32f;
                        at += step * 0.75f;
                        break; // a long snake
                }
                s.kind =
                    Wave >= 2 && i % 5 == 3 ? Kind.Carrier
                    : Wave >= 3 && Chance(0.10f + Wave * 0.03f) ? Kind.Diver
                    : Wave >= 4 && i % 6 == 5 ? Kind.Fat
                    : Wave == 1 && i == 3 ? Kind.Carrier
                    : Kind.Nibbler;
                queue.Enqueue(s);
            }
        }

        void Over()
        {
            Now = Stage.Over;
            stage = 0;
            record = Score > Best;
            Say("arcade_over");
            shake = 1;
            slow = 0.5f;
            queue.Clear();
            shots.Clear();
            lint.Clear();
            for (int i = 0; i < 26; i++)
                Puff(px + R(-7, 7), Line + R(2, 16), "toTcC"[rng.Next(5)], 60, 1.6f);
        }

        // ---- every frame ------------------------------------------------------------------------------------------------------------------
        public void Tick(float dt)
        {
            if (dt <= 0)
                return;
            dt = Mathf.Min(dt, 0.05f);
            time += dt;
            if (slow > 0)
            {
                slow -= dt;
                dt *= 0.25f;
            }
            stage += dt;
            shake = Mathf.MoveTowards(shake, 0, dt * 3);
            flash = Mathf.MoveTowards(flash, 0, dt * 4);
            squash = Mathf.MoveTowards(squash, 0, dt * 7);
            if (Demo)
            {
                if (CanRestart && stage > (Now == Stage.Over ? 4 : 5))
                {
                    if (Now == Stage.Over)
                        ToTitle();
                    else
                        Start();
                }
                if (Now == Stage.Play)
                    Bot(dt);
            }
            if (Now == Stage.Play)
            {
                Clock += dt;
                Hero(dt);
                Waves(dt);
            }
            else if (Now == Stage.Title)
                Idle(dt);
            else if (wasFire && !Fire)
                wasFire = false;
            Moths(dt);
            Shots(dt);
            Lints(dt);
            Items(dt);
            Ropes(dt);
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.life -= dt;
                if (b.life <= 0)
                {
                    bits.RemoveAt(i);
                    continue;
                }
                b.vy += b.g * dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                b.vx *= 1 - 1.4f * dt;
                bits[i] = b;
            }
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                p.t += dt;
                if (p.t > 0.9f)
                    pops.RemoveAt(i);
                else
                    pops[i] = p;
            }
        }

        void Idle(float dt)
        {
            px = W / 2f + MathF.Sin(time * 0.7f) * 46;
            pv = MathF.Cos(time * 0.7f) * 32;
            if (moths.Count < 5 && Chance(dt * 1.5f))
                moths.Add(
                    new Moth
                    {
                        kind =
                            Chance(0.2f) ? Kind.Fat
                            : Chance(0.3f) ? Kind.Carrier
                            : Kind.Nibbler,
                        x = R(20, W - 20),
                        home = R(20, W - 20),
                        y = -10,
                        amp = R(10, 30),
                        w = R(0.7f, 1.4f),
                        ph = R(0, 6),
                        vy = R(10, 16),
                        hp = 1,
                        cool = 9,
                    }
                );
        }

        void Hero(float dt)
        {
            float was = pv,
                want = Mathf.Clamp(Move, -1, 1) * 118;
            if (Demo)
                want = Mathf.Clamp((botX - px) * 7, -112, 112);
            else if (Aim >= 0 && MathF.Abs(Move) < 0.1f)
                want = Mathf.Clamp((Aim - px) * 13, -190, 190);
            pv = Mathf.Lerp(pv, want, 1 - MathF.Exp(-16 * dt));
            px += pv * dt;
            if (px < Left)
            {
                px = Left;
                pv = 0;
            }
            if (px > Right)
            {
                px = Right;
                pv = 0;
            }
            safe -= dt;
            camphor -= dt;
            cool -= dt;
            if (comboLeft > 0 && (comboLeft -= dt) <= 0)
                Combo = 0;
            bool fire = Demo ? botFire : Fire,
                down = fire && !wasFire;
            wasFire = fire;
            if (!fire || cool > (down ? 0.08f : 0) || shots.Count > 14)
                return;
            cool = 0.21f;
            squash = 1;
            Shoot(0);
            if (camphor > 0)
            {
                Shoot(-34);
                Shoot(34);
            }
            Say("arcade_shoot", 0.28f, R(0.95f, 1.08f));
            Puff(px, Line, 'w', 18, 0.2f);
        }

        void Shoot(float vx) =>
            shots.Add(
                new Shot
                {
                    x = px,
                    y = Line - 1,
                    vx = vx + pv * 0.10f,
                    vy = -172,
                }
            );

        void Waves(float dt)
        {
            waveTime += dt;
            banner -= dt;
            while (queue.Count > 0 && queue.Peek().at <= waveTime)
                Hatch(queue.Dequeue());
            if (queue.Count == 0 && moths.Count == 0 && lint.Count == 0 && stage > 1)
            {
                if (waveTime > 2.2f)
                    NextWave();
            }
        }

        float Speed => Mathf.Min(13 + Wave * 1.7f + MathF.Max(0, Wave - 4) * 1.5f, 50);

        void Hatch(Spawn s)
        {
            var m = new Moth
            {
                kind = s.kind,
                x = s.x,
                home = s.x,
                y = -10,
                amp = s.amp,
                w = R(1.1f, 1.5f) + Wave * 0.04f,
                ph = s.ph,
                vy =
                    Speed
                    * (
                        s.kind == Kind.Fat ? 0.62f
                        : s.kind == Kind.Diver ? 0.85f
                        : 1
                    ),
                hp =
                    s.kind == Kind.Fat ? 3
                    : s.kind == Kind.Boss ? 14 + 6 * (Wave / 5)
                    : 1,
                cool = R(0.4f, 1.6f),
            };
            if (s.kind == Kind.Boss)
            {
                m.y = -24;
                m.amp = 58;
                m.w = 0.8f;
                m.cool = 2.5f;
                Say("moth_loop", 0.6f, 0.6f);
            }
            moths.Add(m);
        }

        void Moths(float dt)
        {
            bool play = Now == Stage.Play;
            for (int i = moths.Count - 1; i >= 0; i--)
            {
                var m = moths[i];
                m.t += dt;
                m.hurt = Mathf.MoveTowards(m.hurt, 0, dt * 8);
                if (m.fed)
                {
                    m.y -= 46 * dt;
                    m.x += MathF.Sin(m.t * 9) * 26 * dt;
                    if (m.y < -14)
                    {
                        moths.RemoveAt(i);
                        continue;
                    }
                    moths[i] = m;
                    continue;
                }
                if (m.kind == Kind.Boss)
                {
                    if (!Big(ref m, dt))
                    {
                        moths.RemoveAt(i);
                        continue;
                    }
                    moths[i] = m;
                    continue;
                }
                var flap = 0.5f + 0.9f * MathF.Max(0, MathF.Sin(m.t * 4.2f + m.ph));
                m.cool -= dt;
                if (m.dive > 0)
                {
                    m.dive -= dt;
                    if (m.dive > 0.9f)
                        m.x += MathF.Sin(m.t * 70) * 22 * dt;
                    else
                    {
                        var to = new Vector2(m.diveX - m.x, Line + 8 - m.y);
                        var l = Mathf.Max(to.magnitude, 1);
                        m.y += Mathf.Max(to.y / l, 0.5f) * (78 + Wave * 3) * dt;
                        m.x += to.x / l * (78 + Wave * 3) * dt;
                        m.home = m.x;
                        m.amp = 0;
                    }
                }
                else
                {
                    m.y += m.vy * flap * dt;
                    m.amp = Mathf.MoveTowards(m.amp, 14, dt * 4);
                    if (play && m.y > 40)
                        m.home = Mathf.MoveTowards(m.home, px, dt * Mathf.Min(4 + Wave * 1.6f, 22));
                    m.home = Mathf.Clamp(m.home, 16, W - 16);
                    m.x = Mathf.Lerp(m.x, Mathf.Clamp(m.home + m.amp * MathF.Sin(m.t * m.w + m.ph), 8, W - 8), 1 - MathF.Exp(-7 * dt));
                    if (play && m.kind == Kind.Diver && m.cool < 0 && m.y > 18 && m.y < 74)
                    {
                        m.dive = 1.25f;
                        m.diveX = px;
                        m.cool = 3;
                        Say("moth_away", 0.35f, 1.5f);
                    }
                }
                if (play && m.y > Line - 3 && m.y < Line + 17 && MathF.Abs(m.x - px) < 11.5f && safe <= 0)
                {
                    m.fed = true;
                    m.t = 0;
                    Bite(m.x, m.y);
                }
                if (m.y > H + 10)
                {
                    m.y = -10;
                    m.dive = 0;
                    m.home = R(20, W - 20);
                    m.vy *= 1.08f;
                    m.cool = R(0.5f, 2);
                    if (!play)
                    {
                        moths.RemoveAt(i);
                        continue;
                    }
                }
                if (i < moths.Count)
                    moths[i] = m;
                if (Now != Stage.Play && play)
                    return;
            }
        }

        /// <summary>The one with the hat: sways, drops lint, sends friends and swoops. False = he has had enough.</summary>
        bool Big(ref Moth m, float dt)
        {
            float hurry = m.angry ? 1.5f : 1;
            m.ph += dt * hurry;
            m.x = W / 2f + MathF.Sin(m.ph * m.w) * m.amp;
            float y = 34 + MathF.Sin(m.ph * 1.9f) * 5;
            if (m.dive > 0)
            {
                m.dive -= dt;
                y += MathF.Sin(Mathf.Clamp01(1 - m.dive / 2.2f) * MathF.PI) * 46;
            }
            m.y = Mathf.MoveTowards(m.y, y, dt * 70);
            if (Now != Stage.Play)
                return true;
            m.cool -= dt * hurry;
            if (m.cool < 0)
            {
                var k = rng.Next(m.angry ? 4 : 3);
                m.cool = R(1.5f, 2.3f);
                if (k <= 1)
                {
                    for (int a = -1; a <= 1; a++)
                        lint.Add(
                            new Lint
                            {
                                x = m.x + a * 5,
                                y = m.y + 10,
                                vx = a * 17 + R(-4, 4),
                                vy = 36 + Wave,
                            }
                        );
                    Say("moth_hit", 0.4f, 0.7f);
                }
                else if (k == 2)
                {
                    for (int a = -1; a <= 1; a += 2)
                        moths.Add(
                            new Moth
                            {
                                kind = Kind.Nibbler,
                                x = m.x + a * 16,
                                home = m.x + a * 30,
                                y = m.y + 4,
                                amp = 14,
                                w = 1.3f,
                                ph = R(0, 6),
                                vy = Speed * 0.9f,
                                hp = 1,
                                cool = 1,
                            }
                        );
                    Say("moth_away", 0.5f, 1.2f);
                }
                else
                {
                    m.dive = 2.2f;
                    Say("moth_away", 0.7f, 0.7f);
                }
            }
            if (MathF.Abs(m.x - px) < 16 && m.y > Line - 18 && safe <= 0)
                Bite(px, Line);
            return m.hp > 0;
        }

        void Shots(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.x += s.vx * dt;
                s.y += s.vy * dt;
                if (s.y < -4)
                {
                    shots.RemoveAt(i);
                    continue;
                }
                shots[i] = s;
                bool hit = false;
                for (int k = lint.Count - 1; k >= 0 && !hit; k--)
                    if (MathF.Abs(lint[k].x - s.x) < 5 && MathF.Abs(lint[k].y - s.y) < 5)
                    {
                        Puff(lint[k].x, lint[k].y, 'C', 24, 0.4f);
                        lint.RemoveAt(k);
                        Score += 1;
                        hit = true;
                    }
                for (int k = moths.Count - 1; k >= 0 && !hit; k--)
                {
                    var m = moths[k];
                    if (m.fed || m.y < 1)
                        continue;
                    float hw = m.kind == Kind.Boss ? 14
                        : m.kind == Kind.Fat ? 9
                        : 7.5f,
                        hh = m.kind == Kind.Boss ? 11 : 7;
                    if (MathF.Abs(m.x - s.x) > hw || MathF.Abs(m.y - s.y) > hh)
                        continue;
                    hit = true;
                    m.hp--;
                    m.hurt = 1;
                    for (int b = 0; b < 3; b++)
                        Puff(s.x, s.y, 'w', 34, 0.3f);
                    if (m.hp > 0)
                    {
                        moths[k] = m;
                        Say("moth_hit", 0.45f, 1.2f);
                        if (m.kind != Kind.Boss)
                        {
                            m.y -= 3;
                            moths[k] = m;
                        }
                        else
                        {
                            Score += 1;
                            if (!m.angry && m.hp < 4 + 3 * (Wave / 5))
                            {
                                m.angry = true;
                                moths[k] = m;
                                items.Add(
                                    new Item
                                    {
                                        kind = Drop.Hat,
                                        x = m.x,
                                        y = m.y - 10,
                                        vx = R(-30, 30),
                                        vy = -60,
                                    }
                                );
                                slow = 0.25f;
                                shake = 0.6f;
                                Popup(m.x, m.y - 18, 0, 't', "MY HAT!");
                                Say("arcade_hit", 0.8f, 0.6f);
                            }
                        }
                        continue;
                    }
                    moths.RemoveAt(k);
                    Kill(m);
                }
                if (hit)
                    shots.RemoveAt(i);
            }
        }

        void Kill(in Moth m)
        {
            Combo++;
            comboLeft = Window;
            int worth =
                (
                    m.kind switch
                    {
                        Kind.Diver => 8,
                        Kind.Fat => 12,
                        Kind.Boss => 40 + 2 * Wave,
                        _ => 5,
                    }
                ) * Times;
            Score += worth;
            Popup(m.x, m.y - 6, worth, Times > 1 ? 'y' : 'w');
            Say("arcade_hit", 0.55f, 0.85f + 0.05f * Math.Min(Combo, 16));
            slow = MathF.Max(slow, 0.03f);
            if (Combo is 8 or 22 or 42)
            {
                Popup(px, Line - 14, 0, 'p', "x" + Times);
                Say("button_get", 0.6f, 1 + Times * 0.1f);
            }
            var look = Look(m);
            for (int i = 0; i < (m.kind == Kind.Boss ? 60 : 11); i++)
                Puff(m.x + R(-5, 5), m.y + R(-4, 4), look[rng.Next(4)], m.kind == Kind.Boss ? 90 : 46, 0.7f);
            if (m.kind == Kind.Carrier)
                Give(Drop.Button, m.x, m.y);
            else if (m.kind == Kind.Fat && Chance(0.4f) && camphor <= 0)
                Give(Drop.Tin, m.x, m.y);
            if (m.kind != Kind.Boss)
                return;
            slow = 0.7f;
            shake = 1;
            flash = 1;
            Give(Sleeves < 3 ? Drop.Spool : Drop.Tin, m.x, m.y);
            for (int i = 0; i < 5; i++)
                Give(Drop.Button, m.x + i * 6 - 12, m.y);
            foreach (var l in lint)
                Puff(l.x, l.y, 'C', 30, 0.5f);
            lint.Clear();
            Say("button_burst", 0.7f);
            Say("arcade_hit", 1, 0.5f);
        }

        void Give(Drop k, float x, float y) =>
            items.Add(
                new Item
                {
                    kind = k,
                    x = x,
                    y = y,
                    vx = R(-26, 26),
                    vy = R(-58, -28),
                    look = "pymo"[rng.Next(4)],
                }
            );

        void Lints(float dt)
        {
            for (int i = lint.Count - 1; i >= 0; i--)
            {
                var l = lint[i];
                l.x += (l.vx + MathF.Sin(time * 5 + i) * 9) * dt;
                l.y += l.vy * dt;
                if (l.y > H)
                {
                    lint.RemoveAt(i);
                    continue;
                }
                lint[i] = l;
                if (Now == Stage.Play && safe <= 0 && MathF.Abs(l.x - px) < 9 && l.y > Line - 1 && l.y < Line + 15)
                {
                    lint.RemoveAt(i);
                    Bite(l.x, l.y);
                    return;
                }
            }
        }

        void Items(float dt)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var a = items[i];
                a.t += dt;
                a.vy = Mathf.Min(a.vy + 110 * dt, a.kind == Drop.Hat ? 90 : 44);
                a.x += a.vx * dt;
                a.vx *= 1 - dt;
                a.y += a.vy * dt;
                if (a.x < 8 || a.x > W - 8)
                {
                    a.vx = -a.vx;
                    a.x = Mathf.Clamp(a.x, 8, W - 8);
                }
                if (a.kind != Drop.Hat && Now == Stage.Play && MathF.Abs(a.x - px) < 13.5f && a.y > Line - 5 && a.y < Line + 18)
                {
                    items.RemoveAt(i);
                    Catch(a);
                    continue;
                }
                if (a.y > H - 8)
                {
                    if (a.kind == Drop.Button && a.t < 50)
                    {
                        chain = 0;
                        a.t = 50;
                    }
                    a.y = H - 8;
                    a.vy = -MathF.Abs(a.vy) * 0.45f;
                    if (a.vy > -12)
                    {
                        if (a.t < 100)
                            a.t = 100;
                    }
                }
                if (a.t > 101.2f)
                {
                    items.RemoveAt(i);
                    continue;
                }
                items[i] = a;
            }
        }

        void Catch(in Item a)
        {
            for (int i = 0; i < 8; i++)
                Puff(a.x, a.y, a.kind == Drop.Button ? a.look : 'm', 40, 0.5f);
            squash = 1;
            if (a.kind == Drop.Button)
            {
                chain = Math.Min(chain + 1, 6);
                int v = chain * 5;
                Score += v;
                Popup(a.x, Line - 8, v, 'p');
                Say("button_get", 0.8f, 0.9f + chain * 0.08f);
            }
            else if (a.kind == Drop.Tin)
            {
                camphor = 7;
                Popup(px, Line - 12, 0, 'm', "CAMPHOR!");
                Say("arcade_start", 0.7f, 1.25f);
            }
            else
            {
                if (Sleeves < 3)
                {
                    sleeves[Sleeves].on = true;
                    var o = Socket(Sleeves);
                    sleeves[Sleeves].a = sleeves[Sleeves].b = sleeves[Sleeves].c = sleeves[Sleeves].d = o;
                    Sleeves++;
                    Popup(px, Line - 12, 0, 'm', "SLEEVE!");
                }
                Say("chord_10", 0.6f);
                flash = 0.5f;
            }
        }

        /// <summary>Ow. A sleeve.</summary>
        void Bite(float x, float y)
        {
            Sleeves--;
            safe = 2.2f;
            shake = 0.9f;
            slow = 0.22f;
            flash = 0.6f;
            Combo = chain = 0;
            comboLeft = 0;
            holes++;
            if (Sleeves >= 0 && Sleeves < 3)
            {
                var s = sleeves[Sleeves];
                s.on = false;
                sleeves[Sleeves] = s;
                s.vd = new Vector2(R(-40, 40), -70);
                s.va = s.vb = s.vc = new Vector2(R(-30, 30), -40);
                s.gone = 2.5f;
                lost.Add(s);
            }
            for (int i = 0; i < 12; i++)
                Puff(x, y, "totc"[rng.Next(4)], 52, 0.8f);
            Say("snip_cut", 0.9f, 0.9f);
            Say("arcade_hit", 0.7f, 0.45f);
            if (Sleeves <= 0)
                Over();
            else
                Popup(px, Line - 14, 0, 't', Sleeves == 1 ? "LAST SLEEVE!" : "OW. SLEEVE.");
        }

        void Puff(float x, float y, char c, float speed, float life)
        {
            if (bits.Count > 180)
                return;
            var a = R(0, 6.283f);
            var v = R(0.2f, 1) * speed;
            life *= R(0.5f, 1.2f);
            bits.Add(
                new Bit
                {
                    x = x,
                    y = y,
                    vx = MathF.Cos(a) * v,
                    vy = MathF.Sin(a) * v,
                    life = life,
                    full = life,
                    size = R(1, 2.4f),
                    g = 55,
                    c = c,
                }
            );
        }

        void Popup(float x, float y, int n, char c, string s = null)
        {
            if (pops.Count > 10)
                pops.RemoveAt(0);
            pops.Add(
                new Pop
                {
                    x = Mathf.Clamp(x, s == null ? 24 : 36, W - (s == null ? 24 : 36)),
                    y = MathF.Max(y, 34),
                    n = n,
                    s = s,
                    c = c,
                }
            );
        }

        // ---- sleeves are little ropes ------------------------------------------------------------------------------------------------------------
        void Ropes(float dt)
        {
            for (int i = 0; i < 3; i++)
            {
                var s = sleeves[i];
                s.a = Socket(i);
                Swing(ref s.b, ref s.vb, s.a, 3.6f, dt);
                Swing(ref s.c, ref s.vc, s.b, 3.6f, dt);
                Swing(ref s.d, ref s.vd, s.c, 3.2f, dt);
                if (i == 2)
                    s.vd.y -= 70 * dt * MathF.Max(0, MathF.Sin(time * 2.1f));
                sleeves[i] = s;
            } // the third one waves
            for (int i = lost.Count - 1; i >= 0; i--)
            {
                var s = lost[i];
                s.gone -= dt;
                if (s.gone <= 0)
                {
                    lost.RemoveAt(i);
                    continue;
                }
                s.va.y += 160 * dt;
                s.a += s.va * dt;
                if (s.a.y > H - 8)
                {
                    s.a.y = H - 8;
                    s.va = Vector2.zero;
                }
                Swing(ref s.b, ref s.vb, s.a, 3.6f, dt);
                Swing(ref s.c, ref s.vc, s.b, 3.6f, dt);
                Swing(ref s.d, ref s.vd, s.c, 3.2f, dt);
                s.b.y = Mathf.Min(s.b.y, H - 7);
                s.c.y = Mathf.Min(s.c.y, H - 7);
                s.d.y = Mathf.Min(s.d.y, H - 7);
                lost[i] = s;
            }
        }

        static void Swing(ref Vector2 p, ref Vector2 v, Vector2 from, float l, float dt)
        {
            v.y += 170 * dt;
            v *= 1 - 2.6f * dt;
            var q = p + v * dt;
            var d = q - from;
            var m = d.magnitude;
            if (m > l)
                q = from + d / m * l;
            if (dt > 0.0001f)
                v = Vector2.ClampMagnitude((q - p) / dt, 150);
            p = q;
        }

        // ---- an uncle plays ---------------------------------------------------------------------------------------------------------------------------
        void Bot(float dt)
        {
            if (Chance(dt * (1 - Skill) * 0.55f))
            {
                think = R(0.4f, 1.1f);
                botX = Mathf.Clamp(px + R(-50, 50), Left, Right);
                botFire = Chance(0.5f);
            }
            if ((think -= dt) > 0)
                return;
            think = Mathf.Lerp(0.42f, 0.08f, Skill) * R(0.7f, 1.4f);
            errX = Mathf.Lerp(errX, R(-1, 1) * Mathf.Lerp(20, 2.5f, Skill), 0.5f);
            botFire = true;
            float best = -1e9f,
                to = W / 2f,
                danger = 0,
                dodge = 0;
            foreach (var m in moths)
            {
                if (m.fed)
                    continue;
                float lead = (Line - m.y) / 172,
                    x = m.x + (m.kind == Kind.Boss ? MathF.Cos(m.ph * m.w) * m.w * m.amp * lead * Skill : 0),
                    v = m.y * 1.1f - MathF.Abs(x - px) * 0.55f + (m.dive > 0 ? 40 : 0);
                if (m.y > Line - 2)
                    v = -200;
                if (v > best)
                {
                    best = v;
                    to = x;
                }
                if (m.y > Line - 22 && m.y < Line + 14 && MathF.Abs(m.x - px) < 19 && MathF.Abs(m.x - px) > 5)
                {
                    danger = 1;
                    dodge = px - MathF.Sign(m.x - px) * 34;
                }
            }
            foreach (var l in lint)
                if (l.y > Line - 40 && MathF.Abs(l.x - px) < 14)
                {
                    danger = 1;
                    dodge = px - (l.x == px ? 1 : MathF.Sign(l.x - px)) * 26;
                }
            foreach (var a in items)
                if (a.kind != Drop.Hat && a.y > 50 && a.y < Line + 12 && best < 78)
                {
                    to = a.x;
                    best = 78;
                }
            if (danger > 0 && Chance(Skill * 1.3f - 0.1f))
                to = dodge < Left || dodge > Right ? px + (px - dodge) : dodge;
            botX = Mathf.Clamp(to + errX, Left, Right);
        }

        // ---- pictures --------------------------------------------------------------------------------------------------------------------------------------
        static string Look(in Moth m) =>
            m.kind switch
            {
                Kind.Diver => Pix.Mustard,
                Kind.Fat => Pix.Teal,
                Kind.Carrier => Pix.Pink,
                Kind.Boss => m.angry ? Pix.Tomato : Pix.Plum,
                _ => Pix.Plum,
            };

        static readonly string[] Dusk = { "N", "N", "U" };
        static readonly (int x, int y, char c)[] Stars = MakeStars();

        static (int, int, char)[] MakeStars()
        {
            var s = new (int, int, char)[46];
            var r = new System.Random(5);
            for (int i = 0; i < s.Length; i++)
                s[i] = (r.Next(W), r.Next(84), "wcsl"[r.Next(4)]);
            return s;
        }

        /// <summary>The desert at night. Does not change, so it can be drawn once.</summary>
        public static void Backdrop(IPaint p)
        {
            Color32 M(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);
            var top = new Color32(0x12, 0x12, 0x36, 255);
            var mid = new Color32(0x3A, 0x20, 0x52, 255);
            var low = new Color32(0xA8, 0x44, 0x5E, 255);
            for (int y = 0; y < 126; y += 3)
            {
                var t = y / 126f;
                p.Rect(0, y, W, 3, t < 0.6f ? M(top, mid, t / 0.6f) : M(mid, low, (t - 0.6f) / 0.4f));
            }
            for (int i = 0; i < 7; i++)
            {
                float r = 11 * MathF.Sqrt(1 - MathF.Pow((i - 3f) / 3.6f, 2));
                p.Rect(158 - r, 14 + i * 3, r * 2, 3, Pix.Of('c'));
            }
            p.Rect(152, 20, 4, 3, Pix.Of('C'));
            p.Rect(159, 26, 5, 3, Pix.Of('C'));
            p.Rect(161, 18, 3, 2, Pix.Of('C')); // the moon
            var far = new Color32(0x4B, 0x24, 0x50, 255);
            var near = new Color32(0x33, 0x18, 0x3E, 255);
            void Mesa(float x, float w, float h, Color32 c)
            {
                p.Rect(x, 126 - h, w, h, c);
                p.Rect(x - 4, 126 - h * 0.62f, w + 8, h * 0.62f, c);
                p.Rect(x - 9, 126 - h * 0.28f, w + 18, h * 0.28f, c);
            }
            Mesa(6, 30, 34, far);
            Mesa(46, 12, 24, far);
            Mesa(128, 40, 28, far);
            Mesa(96, 18, 16, near);
            Mesa(168, 30, 20, near);
            for (int i = 0; i < 9; i++)
            {
                float r = 13 * MathF.Sqrt(1 - MathF.Pow((i - 4f) / 4.7f, 2));
                p.Rect(72 - r, 100 + i * 3, r * 2, 3, near);
                if (i % 2 == 0)
                    p.Rect(72 - r * 0.8f, 101 + i * 3, r * 1.3f, 1, far);
            } // the ball
            p.Rect(0, 126, W, 18, new Color32(0x24, 0x12, 0x2E, 255));
            p.Rect(0, 126, W, 1, Pix.Of('g'));
            for (int i = 0; i < 26; i++)
                p.Rect(i * 7.7f + i * i % 5, 130 + i * 7 % 12, 3 + i % 3, 1, Pix.Of('U'));
            foreach (var x in new[] { 5f, W - 8f })
            {
                p.Rect(x, Line - 5, 3, 32, Pix.Of('R'));
                p.Rect(x, Line - 5, 1, 32, Pix.Of('r'));
                p.Rect(x - 4, Line - 4, 11, 2, Pix.Of('r'));
            }
        }

        /// <summary>Everything that moves. full = with score, names and titles.</summary>
        public void Draw(IPaint o)
        {
            var p = new Shaken
            {
                to = o,
                x = MathF.Sin(time * 71) * shake * 3,
                y = MathF.Cos(time * 59) * shake * 2.4f,
            };
            foreach (var s in Stars)
            {
                var a = 0.35f + 0.45f * MathF.Sin(time * 1.7f + s.x * 3 + s.y);
                if (a > 0.1f)
                    o.Rect(s.x, s.y, 1, 1, Pix.Fade(s.c, a));
            }
            for (float x = 6; x < W - 6; x += 4)
            {
                float a = Sag(x),
                    b = Sag(x + 4);
                p.Rect(x, MathF.Min(a, b), 4, 1 + MathF.Abs(a - b), Pix.Of('e'));
            }
            Sock(p, 24, 'm', 'b');
            Sock(p, W - 27, 'y', 't');
            foreach (var a in items)
            {
                if (a.t > 100 && ((int)(time * 16) & 1) == 0)
                    continue;
                if (a.kind != Drop.Hat)
                    Halo(p, a.x, a.y, 8, a.kind == Drop.Button ? a.look : 'm', 0.16f);
                switch (a.kind)
                {
                    case Drop.Button:
                        Pix.Button[(int)(a.t * 5) & 1].Draw(p, a.x, a.y, Two(a.look));
                        break;
                    case Drop.Spool:
                        Pix.Spool.Draw(p, a.x, a.y, "t");
                        break;
                    case Drop.Tin:
                        Pix.Tin.Draw(p, a.x, a.y);
                        break;
                    default:
                        Pix.Hat.Draw(p, a.x, a.y - 2, null, 1, null, a.vy < -30);
                        break;
                }
            }
            foreach (var m in moths)
                One(p, m);
            foreach (var l in lint)
            {
                Halo(p, l.x, l.y, 5, 'l', 0.2f);
                p.Rect(l.x - 2, l.y - 1, 4, 3, Pix.Of('l'));
                p.Rect(l.x - 1, l.y - 2, 2, 5, Pix.Of('w'));
            }
            foreach (var s in shots)
            {
                p.Rect(s.x - 1, s.y + 2, 2, 5, Pix.Fade(camphor > 0 ? 'm' : 's', 0.35f));
                Pix.Ball.Draw(p, s.x, s.y);
            }
            foreach (var s in lost)
                Arm(p, s, s.gone < 0.8f ? s.gone / 0.8f : 1);
            if (Now != Stage.Over)
                Cardigan(p);
            foreach (var b in bits)
            {
                var z = b.size * (0.3f + 0.7f * b.life / b.full);
                p.Rect(b.x - z / 2, b.y - z / 2, z, z, Pix.Of(b.c));
            }
            foreach (var q in pops)
            {
                var y = q.y - MathF.Sqrt(q.t) * 13;
                var c = q.t > 0.65f && ((int)(time * 20) & 1) == 0 ? 'K' : q.c;
                if (q.s != null)
                    Pix.Shout(p, q.s, q.x, y, c, 'K');
                else
                {
                    Pix.Number(p, q.n, q.x + 1, y + 1, Pix.Of('K'), 0.5f);
                    Pix.Number(p, q.n, q.x, y, Pix.Of(c), 0.5f);
                }
            }
            if (flash > 0)
                o.Rect(0, 0, W, H, Pix.Fade('c', flash * 0.35f));
            Words(o);
        }

        static string Two(char c) =>
            c switch
            {
                'p' => "pkPk",
                'y' => "ykYk",
                'm' => "mkbk",
                _ => "okTk",
            };

        /// <summary>A soft glow out of three squares.</summary>
        static void Halo(IPaint p, float x, float y, float r, char c, float a)
        {
            p.Rect(x - r, y - r * 0.5f, r * 2, r, Pix.Fade(c, a * 0.6f));
            p.Rect(x - r * 0.5f, y - r, r, r * 2, Pix.Fade(c, a * 0.6f));
            p.Rect(x - r * 0.7f, y - r * 0.7f, r * 1.4f, r * 1.4f, Pix.Fade(c, a * 0.6f));
        }

        void One(IPaint p, in Moth m)
        {
            var look = Look(m);
            Color32? all = m.hurt > 0.5f ? Pix.Of('w') : null;
            float beat = m.t * (m.kind == Kind.Boss ? 9 : 11) + m.ph;
            if (m.kind == Kind.Boss)
            {
                Halo(p, m.x, m.y, 26, look[0], 0.16f);
                Pix.Boss[(int)beat & 1].Draw(p, m.x, m.y, look, 1, all, false, m.angry ? Pix.HatRows - 1 : 0);
                return;
            }
            if (m.kind == Kind.Diver && m.dive > 0.9f && ((int)(time * 18) & 1) == 0)
                all = Pix.Of('t');
            if (m.kind == Kind.Fat)
                Pix.Fat[(int)beat & 1].Draw(p, m.x, m.y, look, 1, all);
            else
                Pix.Moth[
                        ((int)beat & 3) switch
                        {
                            0 => 0,
                            2 => 2,
                            _ => 1,
                        }
                    ]
                    .Draw(p, m.x, m.y, look, 1, all);
            if (m.kind == Kind.Carrier && !m.fed)
                Pix.Button[0].Draw(p, m.x, m.y + 8 + MathF.Sin(beat) * 0.7f, "pkPk", 0.72f);
            if (m.fed)
            {
                p.Rect(m.x - 2, m.y + 5, 5, 2, Pix.Of('t'));
                p.Rect(m.x - 3, m.y + 7, 3, 2, Pix.Of('o'));
            }
        }

        void Cardigan(IPaint p)
        {
            if (safe > 0 && Now == Stage.Play && Clock > 1.5f && ((int)(time * 14) & 1) == 0)
                return;
            float y = Sag(px) + 8.5f,
                s = squash * 0.8f,
                lean = Mathf.Clamp(pv * 0.012f, -1.6f, 1.6f);
            for (int i = 0; i < 3; i++)
                if (sleeves[i].on)
                    Arm(p, sleeves[i], 1);
            if (camphor > 0)
                Halo(p, px, y, 16, 'm', camphor < 1.5f && ((int)(time * 10) & 1) == 0 ? 0.03f : 0.12f);
            Pix.Vest.Draw(
                new Shaken
                {
                    to = p,
                    x = 0,
                    y = 0,
                    lean = -lean,
                    mid = y - 7,
                },
                px,
                y + s,
                null
            );
            var h = (int)holes;
            if (h > 0)
            {
                p.Rect(px - 4, y + 1, 2, 2, Pix.Of('N'));
                p.Rect(px - 5, y + 2, 1, 1, Pix.Of('N'));
            }
            if (h > 1)
            {
                p.Rect(px + 2, y + 4, 3, 2, Pix.Of('N'));
                p.Rect(px + 3, y + 3, 1, 1, Pix.Of('N'));
            }
            Pix.Peg.Draw(p, px - 5.5f, y - 8.5f);
            Pix.Peg.Draw(p, px + 5.5f, y - 8.5f);
        }

        static void Arm(IPaint p, in Rope s, float size)
        {
            void Seg(Vector2 a, Vector2 b, char c, float w)
            {
                var m = (a + b) / 2;
                w *= size;
                p.Rect(m.x - w / 2, m.y - w / 2, w, w, Pix.Of(c));
            }
            Seg(s.a, s.a, 't', 4.2f);
            Seg(s.a, s.b, 'o', 4);
            Seg(s.b, s.b, 't', 4);
            Seg(s.b, s.c, 'c', 4);
            Seg(s.c, s.c, 't', 4);
            Seg(s.c, s.d, 'o', 3.8f);
            Seg(s.d, s.d, 'T', 4);
        }

        void Sock(IPaint p, float x, char c, char d)
        {
            float y = Sag(x) - 1,
                k = MathF.Sin(time * 1.6f + x) * 0.8f;
            p.Rect(x, y, 5, 2, Pix.Of('w'));
            p.Rect(x + k * 0.4f, y + 2, 5, 3, Pix.Of(c));
            p.Rect(x + k * 0.7f, y + 5, 5, 2, Pix.Of(d));
            p.Rect(x + k, y + 7, 5, 3, Pix.Of(c));
            p.Rect(x + k - 3, y + 10, 8, 3, Pix.Of(c));
            p.Rect(x + k - 3, y + 10, 2, 3, Pix.Of(d));
            Pix.Peg.Draw(p, x + 2.5f, y + 0.5f);
        }

        /// <summary>The others on the list. They have had years.</summary>
        public static readonly (string name, int score)[] House = { ("DOT", 1911), ("HANK", 640), ("VERN", 270), ("GUS", 9) };

        void Table(IPaint p, float y, int mine)
        {
            int row = 0;
            bool done = mine <= 0;
            for (int i = 0; row < 5 && (i < House.Length || !done); row++)
            {
                bool me = !done && (i >= House.Length || mine >= House[i].score);
                var c = me ? (((int)(time * 6) & 1) == 0 ? 'w' : 'y') : 'l';
                Pix.Text(p, me ? "YOU" : House[i].name, 58, y + row * 10, Pix.Of(c));
                Pix.Number(p, me ? mine : House[i].score, 134, y + row * 10, Pix.Of(c), 1);
                if (me)
                    done = true;
                else
                    i++;
            }
        }

        void Words(IPaint p)
        {
            if (Now == Stage.Title)
            {
                Logo(p, 14);
                if (stage % 12 < 7 || Demo)
                {
                    if (Best > 0)
                    {
                        Pix.Text(p, "BEST", 73, 78, Pix.Of('l'));
                        Pix.Number(p, Best, 102, 78, Pix.Of('y'));
                    }
                    if (((int)(time * 2.4f) & 1) == 0 || time < 0.5f)
                        Pix.Shout(p, Prompt, W / 2f, 92, 'w', 'u');
                }
                else
                {
                    p.Rect(48, 70, 96, 54, Pix.Fade('N', 0.75f));
                    Table(p, 73, Best);
                }
                return;
            }
            Pix.Number(p, Score, 6, 5, Pix.Of('K'), 0, 1, 4);
            Pix.Number(p, Score, 5, 4, Pix.Of('y'), 0, 1, 4);
            int top = Math.Max(Best, Score);
            if (top > 0)
            {
                Pix.Text(p, "BEST", W - 6 - Digits(top) * 6, 4, Pix.Of('l'), 1);
                Pix.Number(p, top, W - 5, 4, Pix.Of(Score > Best && Best > 0 ? 'm' : 'c'), 1);
            }
            for (int i = 0; i < 3; i++)
                Pix.Sleeve.Draw(p, 8 + i * 8, 19, null, 1, i < Sleeves ? null : Pix.Fade('u', 0.8f));
            if (Combo >= 8 && Now == Stage.Play)
            {
                Pix.Text(p, "x", W / 2f - 8, 4, Pix.Of('p'));
                Pix.Number(p, Times, W / 2f - 1, 4, Pix.Of('p'));
                p.Rect(W / 2f - 12, 13, 24, 2, Pix.Fade('u', 0.8f));
                p.Rect(W / 2f - 12, 13, 24 * Mathf.Clamp01(comboLeft / Window), 2, Pix.Of('p'));
            }
            if (Now == Stage.Play && banner > 0)
            {
                float k = Mathf.Clamp01((1.9f - banner) * 5),
                    z = Mathf.Clamp01(banner * 5),
                    x = W / 2f + (1 - k) * 80 - (1 - z) * 80;
                if (z > 0.05f)
                {
                    Pix.Shout(p, title, x - 4, 44, 'c', 't', 0.5f, 2);
                    Pix.Number(p, Wave, x + 29, 45, Pix.Of('t'), 0, 2);
                    Pix.Number(p, Wave, x + 28, 44, Pix.Of('y'), 0, 2);
                    Pix.Text(p, line, W / 2f - (1 - k) * 80 + (1 - z) * 80, 63, Pix.Of('m'), 0.5f);
                }
                if (Wave == 1 && runs <= 1 && !Demo)
                {
                    Pix.Text(p, Help, W / 2f, 84, Pix.Of('c'), 0.5f);
                }
            }
            if (Now != Stage.Over)
                return;
            float a = Mathf.Clamp01(stage * 1.6f);
            p.Rect(0, 24, W, 84 * a, Pix.Fade('N', 0.82f * a));
            if (stage < 0.35f)
                return;
            Pix.Shout(p, Score >= 1500 ? "LEGENDARY KNITWEAR" : "IT'S A VEST NOW", W / 2f, 30, 'c', 't', 0.5f, 1, 1.2f, time);
            if (stage > 0.6f)
            {
                Pix.Number(p, Score, W / 2f + 1, 43, Pix.Of('t'), 0.5f, 2);
                Pix.Number(p, Score, W / 2f, 42, Pix.Of('y'), 0.5f, 2);
            }
            if (stage > 0.8f)
            {
                if (record && Best > 0 && ((int)(time * 5) & 1) == 0)
                    Pix.Text(p, "NEW BEST", W / 2f + 42, 46, Pix.Of('m'));
                Table(p, 61, Math.Max(Best, Score));
            }
            if (stage > 1 && ((int)(time * 2.4f) & 1) == 0 && !Demo)
                Pix.Shout(p, Again, W / 2f, 116, 'w', 'u');
        }

        /// <summary>The words for the device in use.</summary>
        public string Prompt = "PRESS TO START",
            Again = "AGAIN?",
            Help = "< > MOVE   HOLD TO THROW";

        static int Digits(int v)
        {
            int n = 1;
            while (v >= 10)
            {
                v /= 10;
                n++;
            }
            return n;
        }

        void Logo(IPaint p, float y)
        {
            for (int i = 0; i < 9; i++)
            {
                var k = i < 4;
                var g = k ? "MOTH" : "PANIC";
                int j = k ? i : i - 4;
                float size = k ? 4 : 3.4f,
                    w = (g.Length * 6 - 1) * size,
                    x = W / 2f - w / 2 + j * 6 * size,
                    yy = y + (k ? 0 : 31) + MathF.Sin(time * 3 + i * 0.7f) * 1.5f;
                var s = k ? Moths4[j] : Panic5[j];
                Pix.Text(p, s, x + size * 0.5f + 0.6f, yy + size * 0.5f + 0.6f, Pix.Of('U'), 0, size);
                Pix.Text(p, s, x, yy, Pix.Of(k ? 'c' : 'o'), 0, size);
            }
        }

        static readonly string[] Moths4 =  { "M", "O", "T", "H" },
            Panic5 =  { "P", "A", "N", "I", "C" };

        /// <summary>Moves (and slants) everything that is drawn through it.</summary>
        sealed class Shaken : IPaint
        {
            public IPaint to;
            public float x,
                y,
                lean,
                mid;

            public void Rect(float a, float b, float w, float h, Color32 c) => to.Rect(a + x + (lean != 0 ? (b - mid) * lean * 0.12f : 0), b + y, w, h, c);
        }
    }
}
