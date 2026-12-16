using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>One armadillo: dozes at the ranch until it is hired, then rolls through loose yarn and takes what sticks to the Yarn Barn. What it carries stays yarn all the time, so nothing can get lost.</summary>
    public sealed class Dillo
    {
        public readonly int id;
        public readonly DilloRig rig;
        public string Name => Content.DilloNames[id];
        public bool Hired => level > 0;
        public int Level => level;
        public Vector3 At => at;
        public bool Rolling => rig.Curled && pace > 0.4f;
        public float Pace => pace;

        /// <summary>Balls on its back right now, counted by Dillos every frame.</summary>
        public int Load { get; internal set; }
        public int Room => Content.DilloLoad(level);
        float Speed => Content.DilloSpeed(level) * Game.I.Econ.DilloSpeed;

        /// <summary>Middle of the shell and how it lies: what the yarn sticks to.</summary>
        public Vector3 Middle => at + Vector3.up * High;
        public Quaternion Lie => lie;

        /// <summary>With yarn around it, it rolls on the yarn.</summary>
        float High => rig.Shell + fat;
        internal Vector3? Spot;
        internal Vector3 Goal;
        Vector3 skip;
        readonly string boop;
        readonly Mind mind = new();
        readonly int[] per = new int[10];
        readonly System.Func<Vector3, Vector3> stick;
        readonly System.Func<Loose.Piece, bool> mine,
            off,
            drop;
        Way path;
        int level,
            bonks;
        float dt,
            pace,
            heading,
            roll,
            lean,
            fat,
            bump,
            zed,
            took;
        bool moved,
            scared,
            home;
        Vector3 at;
        Quaternion lie = Quaternion.identity;

        public Dillo(int id, Transform parent)
        {
            this.id = id;
            boop = "Boop " + Name;
            rig = new DilloRig(id, parent);
            level = Game.I.Save.dillos[id];
            stick = p => Quaternion.Inverse(lie) * (p - Middle);
            mine = Mine;
            off = a =>
            {
                per[(int)a.mat] += a.n;
                return true;
            };
            drop = _ => false;
            Interactable
                .On(rig.walker.gameObject, new Vector3(0, 0.22f, 0.1f), () => rig.Curled || scared || home || level == 0 ? null : boop, Boop, 2.6f)
                .Size = 0.4f;
            Morning();
        }

        // ---- every frame ---------------------------------------------------------------------------------------------------------------
        public void Tick(float time, bool playing)
        {
            dt = playing ? time : 0;
            moved = false;
            var lv = Game.I.Save.dillos[id];
            if (lv != level)
            {
                bool first = level == 0;
                level = lv;
                New(
                    lv == 0 ? Doze()
                    : first ? Hire()
                    : Promote()
                );
            }
            if (playing)
            {
                if (mind.Idle)
                    mind.Do(level > 0 ? Life() : Doze());
                mind.Step();
            }
            if (!moved)
                pace = Mathf.MoveTowards(pace, 0, time * 7);
            fat = Mathf.Lerp(fat, Mathf.Min(0.26f, Load * 0.017f), 1 - Mathf.Exp(-5 * time));
            roll += pace / Mathf.Max(0.3f, High) * Mathf.Rad2Deg * dt;
            if (roll > 360)
                roll -= 360;
            lean = Mathf.Lerp(lean, 0, time * 4);
            lie = Quaternion.Euler(0, heading, -lean) * Quaternion.Euler(roll, 0, 0);
            var hop = rig.Curled && pace > 0.5f ? Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad * 1.5f)) * (0.02f + 0.05f * Mathf.Clamp01(Load / 14f)) : 0; // a lumpy ball does not roll smoothly
            if (rig.Curled && moved && pace > 2 && (bump -= dt) < 0)
            {
                bump = 0.11f;
                Fx.Dust(at + Vector3.up * 0.08f - Quaternion.Euler(0, heading, 0) * Vector3.forward * 0.3f, Vector3.up, Dye.H("#E3B57E"), 1);
            }
            if (!rig.Curled)
            {
                var eye = Player.I ? Player.I.Eye : at;
                rig.look = eye;
                rig.interest = !rig.asleep && rig.want.head < 12 && (eye - at).sqrMagnitude < 60 ? 1 : 0;
            }
            rig.pace = rig.Curled ? 0 : pace;
            rig.Tick(time, at + Vector3.up * hop, heading, lie, High);
        }

        void New(IEnumerator plan)
        {
            Spot = null;
            scared = false;
            rig.asleep = false;
            rig.shiver = rig.dig = rig.kick = 0;
            at.y = 0;
            mind.Do(plan);
        }

        IEnumerator Wait(float s)
        {
            for (; s > 0; s -= dt)
                yield return null;
        }

        bool Turn(Vector3 to, float speed)
        {
            to.y = 0;
            if (to.sqrMagnitude < 1e-5f)
                return true;
            var a = Mathf.DeltaAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            var b = Mathf.Clamp(a, -speed * dt, speed * dt);
            heading += b;
            if (rig.Curled && dt > 0)
                lean = Mathf.Lerp(lean, Mathf.Clamp(b / dt * 0.09f, -24, 24), dt * 8);
            return Mathf.Abs(a) < 8;
        }

        Vector3 Ahead => Quaternion.Euler(0, heading, 0) * Vector3.forward;

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v;
        }

        static bool Late => Game.I.Hour >= 20.9f;

        // ---- getting around ------------------------------------------------------------------------------------------------------------------
        /// <summary>Rolled up: rolls. On its feet: trots. sweep = yarn on the way sticks.</summary>
        IEnumerator Go(Vector3 to, float speed, float near, float limit, bool sweep = false)
        {
            path.Reset(at);
            bonks = 0;
            to.y = 0;
            var ring = Way.Keep(rig.Curled ? High : 0.2f) + 0.15f;
            if (to.magnitude < ring)
                to = (to.sqrMagnitude < 0.01f ? Flat(at) : to).normalized * ring;
            for (; limit > 0 && Flat(to - at).magnitude > near; limit -= dt)
            {
                if (dt > 0)
                {
                    float size = rig.Curled ? 0.40f * rig.Size + fat * 0.5f : 0.26f * rig.Size,
                        far = Flat(to - at).magnitude;
                    var d = path.Go(at, to, size, Way.Keep(rig.Curled ? High : 0.2f) + 0.12f, dt, Dillos.I.Crowd, id);
                    Turn(d, rig.Curled ? 300 : 260);
                    var brake = sweep ? 1 : Mathf.Clamp01(far * 0.55f + 0.25f);
                    pace = Mathf.MoveTowards(pace, speed * brake * Mathf.Clamp(Vector3.Dot(Ahead, d) * 1.2f, 0.15f, 1), dt * (rig.Curled ? 7 : 5));
                    moved = true;
                    var step = pace * dt;
                    if (!Way.Wall(at, Ahead, size, step))
                        at += Ahead * step;
                    else if (sweep && far < 1.7f)
                        yield break;
                    else
                        yield return Bonk(d);
                    if (sweep)
                        Sweep();
                }
                if (path.Stuck >= 4)
                {
                    yield return Burrow(to);
                    path.Reset(at);
                }
                yield return null;
            }
        }

        /// <summary>Walks through gates and out of dens, where nobody else ever is.</summary>
        IEnumerator March(Vector3 to, float speed)
        {
            for (float left = 12; left > 0 && Flat(to - at).magnitude > 0.1f; left -= dt)
            {
                Turn(to - at, 300);
                pace = Mathf.MoveTowards(pace, speed, dt * 5);
                moved = true;
                at = Vector3.MoveTowards(at, new Vector3(to.x, 0, to.z), pace * Mathf.Clamp01(Vector3.Dot(Ahead, Flat(to - at).normalized)) * dt);
                yield return null;
            }
        }

        /// <summary>Bumps into something, is surprised, looks for another way.</summary>
        IEnumerator Bonk(Vector3 way)
        {
            var hard = pace > 1.6f && bonks++ < 2;
            pace = 0;
            if (hard)
            {
                rig.Kick(0.3f);
                Sfx.Play("striker_hit", at, 0.28f, 1.7f, 0.1f, 0.1f, 22);
                for (int i = 0; i < 3; i++)
                    Emote.Show(Emote.Kind.Star, rig.Over + Random.insideUnitSphere * 0.2f, 0.12f, 0.9f, 0.35f);
            }
            var back = -Ahead;
            for (var t = 0f; t < 0.3f; t += dt)
            {
                var s = (hard ? 1.6f : 0.8f) * (1 - t / 0.3f) * dt;
                if (!Way.Wall(at, back, 0.3f, s))
                    at += back * s;
                yield return null;
            }
            if (hard)
                yield return Wait(0.25f);
            for (var t = 0f; t < 0.35f; t += dt)
            {
                Turn(Quaternion.AngleAxis(id % 2 == 0 ? 60 : -60, Vector3.up) * way, 300);
                yield return null;
            }
        }

        /// <summary>No way through? Then under it. Dirt flies, and it comes up somewhere closer.</summary>
        IEnumerator Burrow(Vector3 to)
        {
            rig.Curl(true);
            var d = Flat(to - at);
            Vector3 up = default;
            bool ok = false;
            for (int i = 0; i < 14 && !ok; i++)
            {
                up = Flat(at) + Quaternion.AngleAxis(i % 2 == 0 ? i * 11 : -i * 11, Vector3.up) * d.normalized * Mathf.Min(d.magnitude, 2.5f + i * 0.35f);
                ok = Way.Clear(up, 0.4f) && up.magnitude > Way.Keep(High) + 0.1f;
            }
            if (!ok)
                yield break;
            Sfx.Play("rake", at, 0.5f, 0.6f, 0.05f, 0, 26);
            for (var t = 0f; t < 0.5f; t += dt)
            {
                at.y = -1.6f * t * t * 4;
                roll += 900 * dt;
                if (Random.value < 0.6f)
                    Fx.Dust(Flat(at) + Vector3.up * 0.1f, Vector3.up, Dye.H("#C98F58"), 2);
                yield return null;
            }
            yield return Wait(0.45f);
            at = up + Vector3.down * 1.4f;
            Sfx.Play("armadillo_pop", up, 0.6f);
            Fx.Puff(up, Dye.H("#DDAA70"), 8, 0.5f, 2);
            for (var t = 0f; t < 0.55f; t += dt)
            {
                var k = t / 0.55f;
                at.y = -1.4f * (1 - k) * (1 - k) + Mathf.Sin(k * Mathf.PI) * 0.6f;
                yield return null;
            }
            at.y = 0;
            rig.Kick(0.25f);
        }

        // ---- work ----------------------------------------------------------------------------------------------------------------------------------
        IEnumerator Life()
        {
            if (home)
                yield return Out();
            while (true)
            {
                if (Late && Load == 0)
                {
                    yield return Idle();
                    continue;
                }
                if (Load > 0)
                {
                    yield return Deliver();
                    continue;
                }
                if (!Loose.I.Heap(at, out var heap, mine))
                {
                    yield return Idle();
                    continue;
                }
                yield return Fetch(heap);
            }
        }

        /// <summary>Yarn it can get at, that nobody else is after.</summary>
        bool Mine(Loose.Piece a)
        {
            if (a.p.y > 0.7f || a.p.x * a.p.x + a.p.z * a.p.z < 3.9f * 3.9f || (a.p - skip).sqrMagnitude < 0.8f)
                return false;
            foreach (var d in Dillos.I.All)
                if (d != null && d != this && d.Hired && d.Goal != Vector3.zero && (d.Goal - a.p).sqrMagnitude < 4)
                    return false;
            return true;
        }

        IEnumerator Fetch(Vector3 heap)
        {
            Goal = heap;
            if (!rig.Curled)
            {
                rig.Pose(DilloPose.Crouch, 16);
                for (var t = 0f; t < 0.2f; t += dt)
                {
                    Turn(heap - at, 420);
                    yield return null;
                }
                at.y = 0;
                rig.Curl(true);
                roll = 0;
                yield return Wait(0.1f);
            }
            yield return Go(heap, Speed, 0.5f, 20, true);
            for (float left = 13, dry = 0; left > 0 && Load < Room && !Late; )
            {
                if (!Next(out var p))
                {
                    if ((dry += dt) > 0.9f)
                        break;
                    left -= dt;
                    yield return null;
                    continue;
                }
                Goal = p;
                int had = Load;
                var leg = Go(p, Speed * 0.72f, 0.3f, 4, true);
                while (leg.MoveNext() && Load < Room)
                {
                    left -= dt;
                    if (leg.Current is IEnumerator inner)
                        yield return inner;
                    else
                        yield return null;
                }
                if (Load == had)
                {
                    if (Flat(p - at).magnitude < 2 + rig.Shell && Loose.I.Take(p, 0.35f, id + 1, stick, 3) is var got and > 0)
                        Got(got);
                    else
                        skip = p;
                }
                left -= 0.1f;
                dry = 0; // wedged into a corner: what it cannot roll over jumps to it, what is further away is left to others
            }
            Goal = Vector3.zero;
        }

        /// <summary>The nearest ball around here, rather ahead than behind.</summary>
        bool Next(out Vector3 p)
        {
            p = default;
            float best = 49;
            var all = Loose.I.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].state != Loose.State.Rest)
                    continue;
                var d = all[i].p - at;
                var m = d.sqrMagnitude * (1.25f - 0.4f * Vector3.Dot(Ahead, d.normalized));
                if (m < best && Mine(all[i]))
                {
                    best = m;
                    p = all[i].p;
                }
            }
            return best < 49;
        }

        void Sweep()
        {
            if (Load >= Room || (took -= dt) > 0)
                return;
            took = 0.05f;
            var deep = at.x * at.x + at.z * at.z < 6.3f * 6.3f ? 0.9f : 0;
            var got = Loose.I.Take(Middle - Vector3.up * 0.2f, High + 0.24f + deep, id + 1, stick, Mathf.Min(2, Room - Load));
            if (got > 0)
                Got(got); // under the ball it reaches a little further
        }

        void Got(int n)
        {
            Load += n;
            rig.Kick(0.07f);
            Sfx.Play("plink_" + Mathf.Clamp(Load * 15 / Room + 1, 1, 16).ToString("00"), at, 0.34f, 1, 0.02f, 0.05f, 26);
        }

        IEnumerator Deliver()
        {
            var barn = Town.Find("barn").go.transform;
            var hopper = barn.TransformPoint(new Vector3(-2.2f, 0, 3f));
            rig.Curl(true);
            for (float wait = 0; ; wait += dt)
            {
                Spot = null;
                for (int i = 0; i < 5 && !Spot.HasValue; i++)
                {
                    var p = hopper + Quaternion.AngleAxis((i + 1) / 2 * (i % 2 == 0 ? -38 : 38), Vector3.up) * barn.forward * 2.15f;
                    if (Dillos.I.Free(p, this) && Way.Clear(p, 0.45f))
                        Spot = p;
                }
                if (Spot.HasValue)
                    break;
                var q = hopper + barn.forward * 5.5f + barn.right * (id - 1.5f) * 1.4f;
                if (Flat(q - at).magnitude > 1.5f)
                    yield return Go(q, Speed, 1, 15);
                if (wait > 6)
                {
                    Spot = hopper + barn.forward * 2.3f;
                    break;
                }
                yield return null;
            }
            yield return Go(Spot.Value, Speed, 0.3f, 40);
            if (Flat(Spot.Value - at).magnitude > 1.2f)
                yield break;
            if (Load > 0)
                yield return Shake(hopper);
            Spot = null;
        }

        /// <summary>Like a wet dog: a jump, a spin, and everything flies into the hopper.</summary>
        IEnumerator Shake(Vector3 hopper)
        {
            for (var t = 0f; t < 0.22f; t += dt)
            {
                Turn(hopper - at, 700);
                yield return null;
            }
            rig.Kick(0.3f);
            yield return Wait(0.12f);
            Sfx.Play("jump", at, 0.5f, 1.2f, 0.05f, 0, 26);
            bool off_ = false;
            const float length = 0.72f;
            float was = heading;
            for (var t = 0f; t < length; t += dt)
            {
                var k = t / length;
                at.y = 4 * 1.25f * k * (1 - k);
                heading = was + 1080 * Mathf.SmoothStep(0, 1, k);
                roll += 260 * dt;
                if (!off_ && k > 0.4f)
                {
                    off_ = true;
                    System.Array.Clear(per, 0, per.Length);
                    Loose.I.Release(id + 1, off);
                    int n = 0;
                    for (int i = 0; i < per.Length; i++)
                    {
                        n += per[i];
                        if (per[i] > 0)
                            Fx.Strands(Middle, (hopper - at).normalized + Vector3.up, Loose.ColorOf((Mat)i, i), 3);
                    }
                    Load = 0;
                    if (n > 0)
                    {
                        Barn.I.Deliver(per, Middle + Vector3.up * 0.2f);
                        Game.I.Save.stats.dilloTrips++;
                        Sfx.Play("zip", at, 0.45f, 1.1f, 0.05f, 0, 30);
                    }
                }
                yield return null;
            }
            heading = was;
            at.y = 0;
            rig.Kick(0.34f);
            Sfx.Play("land", at, 0.4f, 1.1f, 0.05f, 0, 24);
            Fx.Dust(at, Vector3.up, Dye.H("#E3B57E"), 6);
            yield return Wait(0.12f);
            var away = Quaternion.Euler(0, heading + (id % 2 == 0 ? 150 : -150), 0) * Vector3.forward;
            for (var t = 0f; t < 0.2f; t += dt)
            {
                Turn(away, 900);
                yield return null;
            }
            if (Random.value < 0.45f)
            {
                rig.Curl(false);
                rig.Pose(DilloPose.Rear, 12);
                yield return Wait(0.9f);
                rig.Pose(DilloPose.Stand);
                yield return Wait(0.2f);
            } // proud
        }

        /// <summary>Lets go of everything. The yarn falls where it is.</summary>
        internal void Drop()
        {
            if (!Loose.I || Load == 0)
                return;
            Loose.I.Release(id + 1, drop);
            var all = Loose.I.All;
            var mid = Middle;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a.owner != id + 1 || a.state != Loose.State.Free)
                    continue;
                a.owner = -1;
                a.v = (a.p - mid).normalized * 2.2f + Vector3.up * 1.5f;
                a.p.y = Mathf.Max(a.p.y, 0.1f);
                all[i] = a;
            }
            Load = 0;
        }

        // ---- nothing to do ------------------------------------------------------------------------------------------------------------------------------
        bool Yarn => !Late && Loose.I.Heap(at, out _, mine);

        IEnumerator Until(float s)
        {
            for (float look = 1; s > 0; s -= dt)
            {
                if ((look -= dt) < 0)
                {
                    look = 0.8f;
                    if (Yarn)
                        yield break;
                }
                yield return null;
            }
        }

        IEnumerator Idle()
        {
            Goal = Vector3.zero;
            if (rig.Curled)
            {
                yield return Wait(0.25f);
                rig.Curl(false);
            }
            rig.Pose(DilloPose.Stand);
            yield return Wait(0.3f);
            if (Yarn)
                yield break;
            var r = Flat(at).magnitude;
            if (r < 13.5f || r > 25)
            {
                var a = at.sqrMagnitude < 0.1f ? Vector3.back : Flat(at).normalized;
                yield return Go(Quaternion.AngleAxis(Random.Range(-40f, 40f), Vector3.up) * a * Random.Range(15f, 19f), 1.5f, 0.6f, 14);
                if (Yarn)
                    yield break;
            }
            switch (Random.Range(0, 7))
            {
                case 0:
                case 1:
                {
                    rig.Pose(DilloPose.Sniff, 7);
                    for (int i = 0; i < 3 && !Yarn; i++)
                    {
                        yield return Go(
                            at + Quaternion.Euler(0, heading + Random.Range(-70f, 70f), 0) * Vector3.forward * Random.Range(1f, 2.2f),
                            0.7f,
                            0.25f,
                            4
                        );
                        yield return Wait(Random.Range(0.5f, 1.2f));
                    }
                    break;
                }
                case 2:
                    yield return DigHole();
                    break;
                case 3:
                {
                    rig.Pose(DilloPose.Back, 7);
                    rig.Kick(-0.12f);
                    yield return Wait(0.5f);
                    rig.kick = 1;
                    yield return Until(Random.Range(3f, 6f));
                    rig.kick = 0;
                    rig.Pose(DilloPose.Stand, 9);
                    rig.Kick(0.15f);
                    yield return Wait(0.4f);
                    break;
                }
                case 4:
                {
                    rig.Curl(true);
                    rig.asleep = true;
                    for (var t = Random.Range(5f, 10f); t > 0 && !Yarn; t -= 0.5f)
                    {
                        Snore();
                        yield return Wait(0.5f);
                    }
                    rig.asleep = false;
                    rig.Curl(false);
                    rig.Pose(DilloPose.Rear, 8);
                    yield return Wait(0.8f);
                    rig.Pose(DilloPose.Stand);
                    break;
                }
                case 5:
                {
                    rig.Pose(DilloPose.Rear, 8);
                    for (var t = 0f; t < 2.2f; t += dt)
                    {
                        heading += Mathf.Sin(t * 2.4f) * 70 * dt;
                        yield return null;
                    }
                    rig.Pose(DilloPose.Stand);
                    yield return Wait(0.3f);
                    break;
                }
                default:
                    yield return Go(at + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * 4, 2.1f, 0.5f, 5);
                    break; // a trot for no reason
            }
        }

        void Snore()
        {
            zed -= 0.5f;
            if (zed > 0)
                return;
            zed = 1.5f;
            Emote.Show(Emote.Kind.Zed, rig.Over, 0.15f, 1.9f, 0.45f);
        }

        IEnumerator DigHole()
        {
            rig.Pose(DilloPose.Dig, 9);
            yield return Wait(0.25f);
            var tip = at + Ahead * (0.42f * rig.Size);
            for (float t = 0, puff = 0; t < 2.6f; t += dt)
            {
                rig.dig = 0.01f + t * 3.6f;
                if ((puff -= dt) < 0)
                {
                    puff = 0.14f;
                    Fx.Dust(tip + Vector3.up * 0.05f, Vector3.up - Ahead * 1.2f, Dye.H("#C98F58"), 2);
                    Sfx.Play("step_dirt", tip, 0.3f, 1.5f, 0.2f, 0.12f, 14);
                }
                yield return null;
            }
            rig.dig = 0;
            rig.Pose(DilloPose.Sniff);
            yield return Wait(0.5f);
            if (Random.value < 0.12f)
            {
                Loose.I.Spawn(Mat.Button, tip + Vector3.up * 0.2f, Vector3.up * 3 - Ahead);
                Emote.Show(Emote.Kind.Bang, rig.Over, 0.26f, 1, 0.4f);
                Sfx.Play("button_get", tip, 0.6f, 1.2f, 0, 0, 24);
                rig.Pose(DilloPose.Rear);
                yield return Wait(1);
            }
            rig.Pose(DilloPose.Stand);
        }

        void Boop()
        {
            if (rig.Curled || scared)
                return;
            New(Booped());
        }

        IEnumerator Booped()
        {
            rig.Kick(0.3f);
            rig.Curl(true);
            roll = 0;
            for (var t = 0f; t < 0.42f; t += dt)
            {
                at.y = Mathf.Sin(t / 0.42f * Mathf.PI) * 0.5f;
                yield return null;
            }
            at.y = 0;
            rig.Kick(0.25f);
            yield return Wait(0.5f);
            Emote.Show(Emote.Kind.Heart, rig.Over, 0.17f, 1.4f);
            rig.Curl(false);
            rig.Pose(DilloPose.Rear, 12);
            yield return Wait(0.9f);
            rig.Pose(DilloPose.Stand);
            yield return Wait(0.2f);
        }

        // ---- trouble -------------------------------------------------------------------------------------------------------------------------------------------
        internal void Fright()
        {
            if (level == 0 || home)
                return;
            Drop();
            New(Hide());
            scared = true;
        }

        /// <summary>Snapback: rolls up, rolls away and waits in its shell until the world has stopped turning.</summary>
        IEnumerator Hide()
        {
            Goal = Vector3.zero;
            Emote.Show(Emote.Kind.Bang, rig.Over, 0.3f, 0.9f, 0.5f);
            rig.Curl(true);
            yield return Wait(0.2f);
            var a = Flat(at);
            if (a.magnitude < 21)
            {
                a = Quaternion.AngleAxis(Random.Range(-20f, 20f), Vector3.up) * (a.sqrMagnitude < 1 ? Vector3.back : a.normalized);
                yield return Go(a * Random.Range(22f, 26f), 7.5f, 1, 6);
            }
            rig.shiver = 1;
            do yield return null;
            while (Tension.Snapping);
            rig.shiver = 0;
            yield return Wait(Random.Range(0.4f, 1.6f));
            scared = false;
            rig.Curl(false);
            rig.Pose(DilloPose.Rear, 9);
            yield return Wait(1.1f);
            rig.Pose(DilloPose.Stand);
            yield return Wait(0.3f);
        }

        /// <summary>Round things and explosions.</summary>
        internal void Blast(Vector3 from, float reach)
        {
            if (level == 0 || home || Flat(from - at).magnitude > reach || Mathf.Abs(from.y - at.y) > reach)
                return;
            Drop();
            New(Fly(from));
            scared = true;
        }

        IEnumerator Fly(Vector3 from)
        {
            rig.Curl(true);
            var d = Flat(at - from);
            d = d.sqrMagnitude < 0.05f ? Flat(at).normalized : d.normalized;
            var to = at + d * Random.Range(6f, 9f);
            to = Vector3.ClampMagnitude(to, 44);
            for (int i = 0; i < 9 && (!Way.Clear(to, 0.5f) || to.magnitude < 10); i++)
                to = Quaternion.AngleAxis(17, Vector3.up) * to * 1.04f;
            var a = at;
            heading = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            foreach (var (h, s) in new[] { (3.2f, 0.75f), (0.8f, 0.4f), (0.2f, 0.22f) })
            {
                var b = h > 3 ? to : at + d * h * 0.8f;
                if (h < 3 && !Way.Clear(b, 0.4f))
                    b = at;
                a = at;
                for (var t = 0f; t < s; t += dt)
                {
                    var k = t / s;
                    at = Vector3.Lerp(a, b, k) + Vector3.up * (4 * h * k * (1 - k));
                    roll += 800 * dt;
                    yield return null;
                }
                at = b;
                rig.Kick(0.3f);
                Sfx.Play("jump", at, 0.4f, 0.9f, 0.1f, 0, 26);
                Fx.Dust(at, Vector3.up, Dye.H("#E3B57E"), 5);
            }
            for (int i = 0; i < 4; i++)
            {
                Emote.Show(Emote.Kind.Star, rig.Over + Random.insideUnitSphere * 0.25f, 0.15f, 1.2f, 0.4f);
                yield return Wait(0.12f);
            }
            yield return Wait(0.5f);
            scared = false;
            rig.Curl(false);
            rig.kick = 0.6f;
            yield return Wait(0.8f);
            rig.kick = 0;
        }

        // ---- home ----------------------------------------------------------------------------------------------------------------------------------------------------
        static readonly (Vector3 at, float yaw)[] beds =
        {
            (new(1.60f, 0.05f, 0.12f), -12),
            (new(0, 0.05f, -0.16f), 6),
            (new(-1.58f, 0.05f, 0.02f), 14),
            (new(-1.95f, 0, 1.25f), 40),
        };
        static Transform House => Town.Find("ranch").go.transform;
        static bool Open => Town.Find("ranch").Open;

        void Bed()
        {
            var t = House;
            var (p, yaw) = beds[id];
            at = t.TransformPoint(p);
            if (id == 3)
                at.y = Way.Floor(at, 1.4f);
            heading = t.eulerAngles.y + yaw;
            roll = 0;
            pace = 0;
            home = true;
            Goal = Vector3.zero;
            Spot = null;
        }

        /// <summary>A new day (or a loaded game) starts in bed.</summary>
        internal void Morning()
        {
            Drop();
            New(level > 0 ? Life() : Doze());
            Bed();
            rig.Curl(true, true);
        }

        IEnumerator Doze()
        {
            if (!home)
                Bed();
            rig.Curl(true, true);
            rig.asleep = true;
            while (!Open)
            {
                Snore();
                yield return Wait(0.5f);
            }
            yield return Wait(0.6f + id * 0.4f);
            while (true)
            {
                rig.asleep = false;
                rig.Curl(false);
                rig.Pose(DilloPose.Rear, 9);
                yield return Wait(Random.Range(1f, 2f));
                rig.Pose(Random.value < 0.5f ? DilloPose.Flop : DilloPose.Stand, 6);
                yield return Wait(Random.Range(5f, 10f));
                if (Random.value < 0.3f)
                {
                    rig.Pose(DilloPose.Back, 7);
                    yield return Wait(0.5f);
                    rig.kick = 0.7f;
                    yield return Wait(3);
                    rig.kick = 0;
                    rig.Pose(DilloPose.Stand);
                    yield return Wait(0.5f);
                }
                rig.Curl(true);
                rig.asleep = true;
                for (var t = Random.Range(6f, 14f); t > 0; t -= 0.5f)
                {
                    Snore();
                    yield return Wait(0.5f);
                }
            }
        }

        IEnumerator Out()
        {
            var t = House;
            rig.asleep = true;
            for (var w = 0.4f + id * 1.1f; w > 0; w -= 0.4f)
            {
                Snore();
                yield return Wait(0.4f);
            }
            rig.asleep = false;
            rig.Curl(false);
            rig.Pose(DilloPose.Rear, 9);
            yield return Wait(0.8f);
            rig.Pose(DilloPose.Stand);
            yield return Gate(1.7f);
        }

        IEnumerator Gate(float speed)
        {
            var t = House;
            at.y = 0;
            yield return March(t.TransformPoint(new Vector3(Mathf.Clamp(beds[id].at.x, -1, 1) * 0.3f, 0, 1.2f + id * 0.1f)), speed);
            yield return March(t.TransformPoint(new Vector3((id - 1.5f) * 0.3f, 0, 3.8f)), speed);
            home = false;
        }

        IEnumerator Hire()
        {
            rig.asleep = false;
            yield return Wait(0.25f);
            rig.Curl(false);
            Emote.Show(Emote.Kind.Bang, rig.Over, 0.26f, 0.9f, 0.5f);
            rig.Pose(DilloPose.Stand);
            for (int i = 0; i < 2; i++)
            {
                var y = at.y;
                for (var t = 0f; t < 0.34f; t += dt)
                {
                    at.y = y + Mathf.Sin(t / 0.34f * Mathf.PI) * 0.38f;
                    heading += 360 / 0.34f * 0.5f * dt;
                    yield return null;
                }
                at.y = y;
                rig.Kick(0.25f);
                Sfx.Play("land", at, 0.3f, 1.4f, 0.05f, 0, 24);
            }
            if (home)
                yield return Gate(2.2f);
            rig.Pose(DilloPose.Rear, 10);
            Emote.Show(Emote.Kind.Heart, rig.Over, 0.2f, 1.4f);
            yield return Wait(0.8f);
            rig.Pose(DilloPose.Stand);
        }

        IEnumerator Promote()
        {
            rig.Kick(0.25f);
            for (var t = 0f; t < 0.5f; t += dt)
            {
                at.y = Mathf.Sin(t / 0.5f * Mathf.PI) * 0.7f;
                heading += 720 * dt;
                yield return null;
            }
            at.y = 0;
            rig.Kick(0.3f);
            Fx.Confetti(rig.Over, 16, 4.5f);
            Sfx.Play("plink_12", at, 0.6f, 1, 0, 0, 30);
            Emote.Show(Emote.Kind.Star, rig.Over, 0.26f, 1.5f);
            yield return Wait(0.4f);
        }
    }
}
