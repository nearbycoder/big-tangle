using UnityEngine;

namespace BigTangle
{
    /// <summary>One moth. Comes out of the dark, dances round a lamp, eats yarn, bumps into people. One slap and it is dizzy, drops everything and flaps off.</summary>
    public sealed class Moth : IHittable
    {
        public enum Mood
        {
            Gone,
            Come,
            Lamp,
            Seek,
            Land,
            Eat,
            Shy,
            Bump,
            Dizzy,
            Leave,
            Star,
        }

        public Mood mood;
        public Vector3 p,
            v;
        public bool pale;
        public float size = 1,
            glow = 1;
        public float Flap { get; private set; }
        public Quaternion Turn { get; private set; } = Quaternion.identity;
        public float Squash { get; private set; }
        readonly int[] ate = new int[10];
        int meals,
            spins;
        float clock,
            flit,
            look,
            stay,
            yaw,
            pitch,
            roll,
            beat,
            beatSpeed = 9,
            fold,
            seed,
            dodge,
            chew;
        Vector3 jitter,
            goal,
            dodgeBy;
        Wobble squash;
        static readonly Color fluff = Dye.H("#CD8FA9"),
            dust = Dye.H("#FFF3D9");

        public Vector3 HitAt => p + Vector3.up * 0.05f;
        public float HitSize => 0.55f;
        public bool CanHit => mood is not (Mood.Gone or Mood.Dizzy or Mood.Star);
        public bool Alive => mood != Mood.Gone;
        public bool Flying => mood is not (Mood.Gone or Mood.Eat);
        public Vector3 Goal => goal;
        static float Day => Game.I.Save.day;

        public void Start(Vector3 at, bool pale, Mood first)
        {
            if (mood == Mood.Gone)
                Hittables.All.Add(this);
            p = at;
            v = Vector3.zero;
            this.pale = pale;
            mood = first;
            meals = 0;
            System.Array.Clear(ate, 0, ate.Length);
            seed = Random.value * 100;
            size = Random.Range(0.95f, 1.2f) * (pale ? 0.9f : 1);
            stay = first == Mood.Come ? 12 : 1;
            fold = 0;
            glow = 1;
            goal = Moths.Lamp(p, seed);
        }

        public void End()
        {
            if (mood == Mood.Gone)
                return;
            mood = Mood.Gone;
            Hittables.All.Remove(this);
        }

        public void Go(Mood m, float time = 3)
        {
            mood = m;
            stay = time;
            if (m == Mood.Leave)
                goal = new Vector3(p.x, 0, p.z).normalized * 62 + Vector3.up * Random.Range(7f, 12f);
        }

        /// <summary>One slap.</summary>
        public void Hit(float power, Vector3 from)
        {
            if (!CanHit)
                return;
            var away = p - from;
            away.y = 0;
            away = away.sqrMagnitude < 0.01f ? Random.insideUnitSphere : away.normalized;
            v = away * Mathf.Min(9, 4 + power * 0.4f) + Vector3.up * 3.5f;
            Go(Mood.Dizzy, 2.6f);
            spins = Random.value < 0.5f ? -1 : 1;
            squash.Kick(5);
            goal = away;
            for (int i = 0; i < ate.Length; i++)
            for (; ate[i] > 0; ate[i]--)
                Loose.I.Spawn((Mat)i, p, away * 0.8f + Random.insideUnitSphere * 1.6f + Vector3.up * 2.4f);
            size = Mathf.Min(size, 1.1f);
            Sfx.Play("moth_hit", p, 0.9f, 1, 0.08f, 0, 40);
            Sfx.Play("moth_away", p, 0.7f, 1, 0.08f, 0, 45);
            Fx.Puff(p, pale ? dust : fluff, 7, 0.28f, 2.4f);
            Fx.Dust(p, away + Vector3.up, dust, 8);
            for (int i = 0; i < 4; i++)
                Emote.Show(Emote.Kind.Star, p + Random.insideUnitSphere * 0.35f, Random.Range(0.12f, 0.2f), 1.1f, 0.6f);
            Game.I.Save.stats.moths++;
            Game.I.Econ.Earn(1.5f * Day, "Moth bounty", p);
            Bus.Did(Deed.Moth);
        }

        public void Tick(float dt, bool playing)
        {
            clock += dt;
            var step = playing || mood == Mood.Star ? dt : 0;
            if (step > 0)
                Think(step);
            else
                p.y += Mathf.Cos(clock * 2 + seed) * 0.08f * dt;
            fold = Mathf.MoveTowards(fold, mood == Mood.Eat ? 1 : 0, dt * 4);
            var want = mood switch
            {
                Mood.Dizzy => 21f,
                Mood.Star => 5f,
                Mood.Eat => 1.1f,
                _ => 11f + Mathf.Max(0, v.y) * 2,
            };
            beatSpeed = Mathf.Lerp(beatSpeed, want, dt * 6);
            beat += beatSpeed * dt * 6.283f * 0.5f;
            if (beat > 6283)
                beat -= 6283;
            var s = Mathf.Sin(beat + seed);
            Flap = Mathf.Lerp(12 + s * 46, 42 + s * 22, fold);
            Squash = squash.Tick(dt, 150, 9);
            var flat = new Vector3(v.x, 0, v.z);
            if (flat.sqrMagnitude > 0.06f && mood is not (Mood.Dizzy or Mood.Eat))
            {
                var y = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                var d = Mathf.DeltaAngle(yaw, y);
                yaw += d * (1 - Mathf.Exp(-7 * dt));
                roll = Mathf.Lerp(roll, Mathf.Clamp(-d * 0.6f, -40, 40), dt * 6);
            }
            else
                roll = Mathf.Lerp(roll, 0, dt * 6);
            if (mood == Mood.Dizzy)
            {
                yaw += spins * 900 * step;
                roll = Mathf.Sin(clock * 17) * 34;
            }
            pitch = Mathf.Lerp(pitch, mood == Mood.Eat ? 12 + Mathf.Abs(Mathf.Sin(clock * 5.5f)) * 14 : Mathf.Clamp(-v.y * 12 - 8, -42, 34), dt * 8);
            Turn = Quaternion.Euler(pitch, yaw, roll);
        }

        void Think(float dt)
        {
            stay -= dt;
            look -= dt;
            var player = Player.I ? Player.I.Eye : new Vector3(0, -99, 0);
            var near = (player - p).magnitude;
            bool smell = Moths.Covered(p);
            switch (mood)
            {
                case Mood.Come:
                    Fly(goal, 5.2f, dt);
                    if ((goal - p).sqrMagnitude < 9 || stay < 0)
                        Go(Mood.Lamp, Random.Range(2f, 6f));
                    break;
                case Mood.Lamp:
                {
                    if (look < 0)
                    {
                        look = 1.4f;
                        goal = Moths.Lamp(p, seed);
                    }
                    var a = clock * 2.3f + seed;
                    Fly(goal + new Vector3(Mathf.Cos(a) * 1.5f, Mathf.Sin(a * 1.7f) * 0.7f, Mathf.Sin(a) * 1.5f), 4.2f, dt, 3.4f);
                    if (stay < 0)
                        Go(Mood.Seek, 9);
                    break;
                }
                case Mood.Seek:
                    if (look < 0)
                    {
                        look = 0.7f;
                        if (!Moths.Food(p, this, out goal))
                        {
                            if (stay < 4)
                            {
                                Go(Mood.Lamp, Random.Range(5f, 10f));
                                look = 0;
                            }
                            else
                                goal = p + Random.insideUnitSphere * 2;
                            break;
                        }
                    }

                    {
                        var over = goal + Vector3.up * (0.5f + Mathf.Min(2.5f, new Vector2(goal.x - p.x, goal.z - p.z).magnitude * 0.35f));
                        Fly(over, 4.4f, dt);
                        if ((over - p).sqrMagnitude < 0.5f)
                            Go(Mood.Land, 2);
                        else if (stay < 0)
                            Go(Mood.Lamp, 4);
                        if (near < 2.2f)
                            Startle();
                    }
                    break;
                case Mood.Land:
                {
                    var on = goal + Vector3.up * 0.2f;
                    v = Vector3.Lerp(v, (on - p) * 4.5f, 1 - Mathf.Exp(-7 * dt));
                    p += v * dt;
                    if ((on - p).sqrMagnitude < 0.006f)
                    {
                        mood = Mood.Eat;
                        stay = 2.5f;
                        v = Vector3.zero;
                    }
                    else if (stay < 0)
                        Go(Mood.Seek, 8);
                    if (near < 2.4f)
                        Startle();
                    break;
                }
                case Mood.Eat:
                    v = Vector3.zero;
                    p = Vector3.Lerp(p, goal + Vector3.up * 0.2f, dt * 5);
                    if ((chew -= dt) < 0)
                    {
                        chew = 0.42f;
                        if (near < 12)
                            Fx.Strands(p + Turn * Vector3.forward * 0.12f, Vector3.up, dust, 1);
                    }
                    if (near < 2.6f)
                    {
                        Startle();
                        break;
                    }
                    if (smell)
                    {
                        Go(Mood.Leave, 12);
                        break;
                    }
                    if (stay < 0)
                    {
                        if (!Loose.I.Eat(goal, 0.45f, out var m))
                        {
                            Go(Mood.Seek, 8);
                            look = 0;
                            break;
                        }
                        ate[(int)m]++;
                        meals++;
                        stay = 2.5f;
                        size = Mathf.Min(1.5f, size + 0.045f);
                        squash.Kick(2.4f);
                        Fx.Puff(p + Vector3.up * 0.1f, pale ? dust : fluff, 2, 0.14f, 0.8f);
                        Sfx.Play("eat", p, 0.35f, 1.7f, 0.12f, 0.1f, 22);
                        if (meals >= 5)
                            Go(Mood.Leave, 14);
                        else
                        {
                            Go(Mood.Seek, 8);
                            look = 0;
                        }
                    }
                    break;
                case Mood.Shy:
                    if (look < 0)
                    {
                        look = 0.5f;
                        var off = p - player;
                        off.y = 0;
                        off = off.sqrMagnitude < 0.1f ? Random.onUnitSphere : off.normalized;
                        goal = player + Quaternion.AngleAxis(Random.Range(-70f, 70f), Vector3.up) * off * Random.Range(1.9f, 3.2f);
                        goal.y = Mathf.Max(1.5f, player.y + Random.Range(-0.2f, 0.7f));
                    }
                    Fly(goal, 4.6f, dt, 4);
                    if (stay < 0)
                        Go(
                            Random.value < 0.4f && Player.I.Lamp && Player.I.Lamp.enabled ? Mood.Bump
                                : Random.value < 0.5f ? Mood.Seek
                                : Mood.Lamp,
                            5
                        );
                    break;
                case Mood.Bump:
                {
                    goal = player + (Player.I ? Player.I.Look * 0.55f : Vector3.zero);
                    Fly(goal, 5.5f, dt, 6);
                    if ((goal - p).sqrMagnitude < 0.12f)
                    {
                        v = -v * 0.6f + Vector3.up * 2;
                        if (Player.I)
                            v += Player.I.Look * 3.5f;
                        squash.Kick(3.5f);
                        Bus.Shake(0.09f);
                        Sfx.Play("moth_hit", p, 0.35f, 1.4f, 0.1f, 0.2f, 12);
                        Fx.Dust(p, Vector3.up, dust, 5);
                        Go(Mood.Seek, 7);
                    }
                    else if (stay < 0)
                        Go(Mood.Seek, 7);
                    break;
                }
                case Mood.Dizzy:
                {
                    var a = clock * 9 * spins;
                    v += (new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 22 + goal * 5 + Vector3.up * 3.2f) * dt;
                    v *= Mathf.Exp(-1.3f * dt);
                    p += v * dt;
                    if (p.y < 0.3f)
                    {
                        p.y = 0.3f;
                        v.y = Mathf.Abs(v.y) * 0.5f;
                    }
                    Solid(0);
                    if (look < 0)
                    {
                        look = 0.12f;
                        Fx.Dust(p, Vector3.up, pale ? dust : fluff, 1);
                    }
                    if (stay < 0)
                        Go(Mood.Leave, 9);
                    break;
                }
                case Mood.Leave:
                    Fly(goal, 6.5f, dt, 1.6f);
                    if (stay < 0 || p.x * p.x + p.z * p.z > 56 * 56)
                        End();
                    break;
                case Mood.Star:
                    Star(dt);
                    break;
            }
        }

        /// <summary>The player is too close: up and round his head for a while. That is the moment to swing.</summary>
        void Startle()
        {
            Go(Mood.Shy, Random.Range(1.8f, 3.4f));
            look = 0;
            v = Vector3.up * 3.6f + Random.insideUnitSphere * 1.5f;
            squash.Kick(-2.2f);
            Sfx.Play("moth_away", p, 0.3f, 1.35f, 0.1f, 0.15f, 18);
            Fx.Dust(p, Vector3.up, dust, 3);
        }

        void Fly(Vector3 to, float speed, float dt, float grip = 2.4f)
        {
            var d = to - p;
            var m = d.magnitude;
            var want = d / Mathf.Max(m, 0.01f) * (speed * Mathf.Clamp01(m * 0.8f + 0.12f));
            if ((flit -= dt) < 0)
            {
                flit = Random.Range(0.12f, 0.38f);
                jitter = Random.insideUnitSphere * speed * 0.7f;
            }
            want += jitter;
            if (p.y < 0.5f)
                want.y += 2.5f;
            want += Moths.Stink(p) * 9;
            if ((dodge -= dt) < 0)
            {
                dodge = 0.22f;
                dodgeBy = Vector3.zero;
                if (v.sqrMagnitude > 1 && Physics.Raycast(p, v.normalized, out var hit, 1.5f, 1 << Layers.Solid, QueryTriggerInteraction.Ignore))
                    dodgeBy = hit.normal * 5 + Vector3.up * 3;
            }
            want += dodgeBy;
            v = Vector3.Lerp(v, want, 1 - Mathf.Exp(-grip * dt));
            p += v * dt;
            Solid(dt);
        }

        /// <summary>Never into the ball, never into the ground.</summary>
        void Solid(float dt)
        {
            var c = p - Ball.Centre;
            var r = c.magnitude;
            if (r < 10.4f && dt > 0)
                v += c / r * ((10.4f - r) * 14 * dt);
            if (r < 9.35f)
                p = Ball.Centre + c / r * 9.35f;
            if (p.y < 0.2f)
                p.y = 0.2f;
        }

        // ---- the last night ------------------------------------------------------------------------------------------------------------------
        /// <summary>They forget about eating and circle like stars.</summary>
        void Star(float dt)
        {
            var (mid, radius) = Moths.Sky;
            float k = Mathf.Repeat(seed * 7.31f, 1),
                tall = Mathf.Repeat(seed * 3.17f, 1),
                a = seed + clock * Mathf.Lerp(0.10f, 0.22f, k) * (seed % 2 < 1.4f ? 1 : -1);
            var r = radius * Mathf.Lerp(1, 1.7f, k);
            goal = mid + new Vector3(Mathf.Cos(a) * r, (tall - 0.4f) * radius * 0.9f + Mathf.Sin(clock * 0.7f + seed) * 0.6f, Mathf.Sin(a) * r);
            if (goal.y < 1.6f)
                goal.y = 1.6f + tall * 2;
            var d = goal - p;
            v = Vector3.Lerp(v, Vector3.ClampMagnitude(d * 1.4f, 7), 1 - Mathf.Exp(-1.8f * dt));
            p += v * dt;
            Solid(0);
            glow = Mathf.MoveTowards(glow, 2.6f + Mathf.Sin(clock * 1.7f + seed) * 0.5f, dt * 0.7f);
        }

        public void Place()
        {
            clock = Random.value * 50;
            Star(0.01f);
            p = goal;
            v = Vector3.zero;
        }
    }
}
