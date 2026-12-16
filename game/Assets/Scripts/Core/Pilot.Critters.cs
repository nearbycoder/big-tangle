#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Tests of the animals.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CritterScenarios()
        {
            All["coats"] = p => p.CatCoats();
            All["cathome"] = p => p.CatHome();
            All["cattrouble"] = p => p.CatTrouble();
            All["zoo"] = p => p.Zoo();
            All["dillocoats"] = p => p.DilloCoats();
            All["dillohome"] = p => p.DilloHome();
            All["dillowork"] = p => p.DilloWork();
            All["dillotrouble"] = p => p.DilloTrouble();
            All["moths"] = p => p.MothNight();
            All["mothstars"] = p => p.MothStars();
            All["catwork"] = p => p.CatWork();
        }

        /// <summary>All six cats side by side in every pose.</summary>
        IEnumerator CatCoats()
        {
            yield return Fresh();
            Hour(10);
            var rigs = new List<CatRig>();
            var stage = new Vector3(0, 0, -24);
            for (int i = 0; i < 6; i++)
            {
                var r = new CatRig(i, null);
                r.Wear(i + 1, false);
                r.root.SetPositionAndRotation(stage + new Vector3((i - 2.5f) * 0.95f, 0, 0), Quaternion.Euler(0, 180 - 38 + i * 4, 0));
                rigs.Add(r);
            }
            Film(stage + new Vector3(0, 1.0f, -4.6f), stage + new Vector3(0, 0.25f, 0), 46);
            var eye = stage + new Vector3(0, 1, -4.6f);
            foreach (
                var (name, pose, set) in new (string, CatPose, System.Action<CatRig>)[]
                {
                    ("stand", CatPose.Stand, null),
                    ("walk", CatPose.Stand, r => r.pace = 1.2f),
                    ("run", CatPose.Stand, r => r.pace = 5),
                    ("sit", CatPose.Sit, null),
                    ("loaf", CatPose.Loaf, null),
                    ("curl", CatPose.Curl, r => r.asleep = true),
                    ("dig", CatPose.Dig, r => r.dig = 0.2f + Time.time * 3),
                    ("stretch", CatPose.Stretch, r => r.happy = true),
                    ("crouch", CatPose.Crouch, r => r.wiggle = 1),
                    ("fly", CatPose.Fly, null),
                    ("arch", CatPose.Arch, r => r.puff = 1),
                    ("wash", CatPose.Wash, r => r.lick = 1),
                    ("beg", CatPose.Beg, r => r.happy = true),
                    ("bite", CatPose.Bite, null),
                }
            )
            {
                for (float t = 0; t < 1.2f; t += Time.deltaTime)
                {
                    foreach (var r in rigs)
                    {
                        r.pace = r.dig = r.lick = r.wiggle = r.puff = 0;
                        r.happy = r.asleep = false;
                        r.interest = name is "sit" or "stand" or "loaf" ? 1 : 0;
                        r.look = eye;
                        set?.Invoke(r);
                        r.Pose(pose);
                        r.Tick(Time.deltaTime);
                    }
                    yield return null;
                }
                yield return Shot("coat_" + name, false);
            }
            foreach (var r in rigs)
                Destroy(r.root.gameObject);
        }

        static void CatFilm(Pilot p, Cat c, float far = 2.6f, float side = 0.6f, float high = 0.5f)
        {
            var r = c.rig.root;
            var at = r.position + r.up * 0.3f;
            var from = at + r.up * (far * high) + r.right * (far * side) + r.forward * (far * 0.75f);
            if (from.y < 0.3f)
                from.y = 0.3f;
            if ((from - Ball.Centre).magnitude < 9.4f)
                from = Ball.Centre + (from - Ball.Centre).normalized * 9.6f;
            p.Film(from, at, 50);
        }

        /// <summary>Residents of the Cattery, before and after it opens, and the way to work.</summary>
        IEnumerator CatHome()
        {
            yield return Fresh();
            Hour(9);
            var t = Town.Find("cattery").go.transform;
            void Front(float d = 6.5f) => Film(t.TransformPoint(new Vector3(1.2f, 2.1f, d + 1.5f)), t.TransformPoint(new Vector3(0, 1.5f, 1)), 52);
            Front();
            yield return Wait(1.5f);
            yield return Shot("home_closed", false);
            Check(Cats.I.All[0].Asleep, "asleep before opening");
            S.unlocked.Add("cattery");
            Bus.Unlock("cattery");
            for (int i = 0; i < 5; i++)
            {
                yield return Wait(0.9f);
                yield return Shot("home_open_" + i, false);
            }
            Front(4.2f);
            yield return Wait(6);
            yield return Shot("home_near", false);
            Front();
            yield return Wait(8);
            yield return Shot("home_later", false);
            for (int i = 0; i < 6; i++)
            {
                S.cats[i] = 1;
                var c = Cats.I.All[i];
                yield return Wait(0.7f);
                yield return Shot("hire_" + i + "_a", false);
                float left = 28;
                bool mid = false;
                while (!c.OnBall && left > 0)
                {
                    left -= Time.deltaTime;
                    if (!mid && left < 23)
                    {
                        mid = true;
                        CatFilm(this, c);
                        yield return Shot("hire_" + i + "_b", false);
                    }
                    yield return null;
                }
                Check(c.OnBall, c.Name + " reaches the ball in " + (28 - left).ToString("0.0"));
                yield return Wait(0.6f);
                CatFilm(this, c);
                yield return Shot("hire_" + i + "_c", false);
                Front();
            }
        }

        /// <summary>Six cats on the ball: do they dig what they promise, where are they, what does it look like?</summary>
        IEnumerator CatWork()
        {
            yield return Fresh();
            Hour(8);
            S.unlocked.Add("cattery");
            S.unlocked.Add("barn");
            for (int i = 0; i < 6; i++)
                S.cats[i] = 1 + i % 4;
            Cats.I.SendMessage("Morning");
            foreach (var s in Ball.I.straps.All)
                if (s.at.y < 0.2f && Vector3.Dot((Vector3)s.at, Vector3.back) > 0.35f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            yield return Wait(1);
            float rate = 0;
            foreach (var l in S.cats)
                rate += Content.CatRate(l);
            int before = S.stats.catBalls,
                all = Loose.I.All.Count;
            float time = 0,
                tension = 0;
            for (int i = 0; i < 12; i++)
            {
                var c = Cats.I.All[i % 6];
                CatFilm(this, c, 2.2f);
                yield return Wait(1.5f);
                CatFilm(this, c, 2.2f);
                time += 1.5f;
                tension = Mathf.Max(tension, S.tension);
                yield return Shot("work_cat_" + i, false);
            }
            Film(new Vector3(-3, 2.4f, -15), new Vector3(0, 5, 0), 55);
            for (int i = 0; i < 8; i++)
            {
                yield return Wait(5);
                time += 5;
                tension = Mathf.Max(tension, S.tension);
                yield return Shot("work_all_" + i, false);
            }
            Log(
                $"cats dug {S.stats.catBalls - before} in {time:0} s, promised {rate * time:0}, loose {all} -> {Loose.I.All.Count}, most tension {tension:0.000}"
            );
            Check(S.stats.catBalls - before > rate * time * 0.6f && S.stats.catBalls - before < rate * time * 1.3f, "they dig what they promise");
            foreach (var c in Cats.I.All)
            {
                for (float t = 0; t < 2 && !c.OnBall && c.At.y >= 1; t += Time.deltaTime)
                    yield return null; // in the middle of a jump
                Check(c.OnBall || c.At.y < 1, c.Name + " is somewhere sensible " + c.At);
            }
        }

        IEnumerator DilloCoats()
        {
            yield return Fresh();
            Hour(10);
            var rigs = new List<DilloRig>();
            var stage = new Vector3(0, 0, -24);
            for (int i = 0; i < 4; i++)
                rigs.Add(new DilloRig(i, null));
            Film(stage + new Vector3(0, 1.0f, -3.9f), stage + new Vector3(0, 0.25f, 0), 40);
            var eye = stage + new Vector3(0, 1, -4);
            foreach (
                var (name, pose, set) in new (string, DilloPose, System.Action<DilloRig>)[]
                {
                    ("stand", DilloPose.Stand, null),
                    ("walk", DilloPose.Stand, r => r.pace = 1.2f),
                    ("sniff", DilloPose.Sniff, null),
                    ("dig", DilloPose.Dig, r => r.dig = 0.2f + Time.time * 3),
                    ("rear", DilloPose.Rear, null),
                    ("flop", DilloPose.Flop, null),
                    ("back", DilloPose.Back, r => r.kick = 1),
                    ("ball", DilloPose.Stand, null),
                }
            )
            {
                for (float t = 0; t < 1.1f; t += Time.deltaTime)
                {
                    foreach (var r in rigs)
                    {
                        r.pace = r.dig = r.kick = 0;
                        r.interest = name is "stand" ? 1 : 0;
                        r.look = eye;
                        set?.Invoke(r);
                        r.Pose(pose);
                        r.Curl(name == "ball");
                        r.Tick(
                            Time.deltaTime,
                            stage + new Vector3((r.id - 1.5f) * 1.15f, 0, 0),
                            140 + r.id * 6,
                            Quaternion.Euler(0, 180 - 20 + r.id * 10, 0),
                            r.Shell
                        );
                    }
                    yield return null;
                }
                yield return Shot("dillo_" + name, false);
            }
            foreach (var r in rigs)
                Destroy(r.root.gameObject);
        }

        void RanchFilm(float d)
        {
            var t = Town.Find("ranch").go.transform;
            Film(t.TransformPoint(new Vector3(1.0f, 2.3f, d)), t.TransformPoint(new Vector3(0, 0.6f, 0.6f)), 55);
        }

        static void Heaps(int n, int heaps = 3)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i % heaps * 2.1f + 0.4f + Random.Range(-0.12f, 0.12f),
                    r = Random.Range(8.2f, 12f);
                Loose.I.Spawn((Mat)(i % 4 == 3 ? 2 : 1), new Vector3(Mathf.Cos(a) * r, 1 + Random.value, Mathf.Sin(a) * r), Vector3.zero);
            }
        }

        static int Yarn()
        {
            int n = 0;
            foreach (var a in Loose.I.All)
                if (a.state != Loose.State.Pour)
                    n += a.n;
            return n;
        }

        static int Sold()
        {
            int n = 0;
            foreach (var k in S.soldMat)
                n += k;
            return n;
        }

        IEnumerator DilloHome()
        {
            yield return Fresh();
            Hour(9);
            RanchFilm(7.5f);
            yield return Wait(1.5f);
            yield return Shot("ranch_closed", false);
            S.unlocked.Add("barn");
            S.unlocked.Add("ranch");
            Bus.Unlock("ranch");
            for (int i = 0; i < 3; i++)
            {
                yield return Wait(1.3f);
                yield return Shot("ranch_open_" + i, false);
            }
            RanchFilm(5);
            yield return Wait(6);
            yield return Shot("ranch_near", false);
            yield return Wait(6);
            yield return Shot("ranch_later", false);
            RanchFilm(8.5f);
            for (int i = 0; i < 4; i++)
            {
                S.dillos[i] = 1;
                var d = Dillos.I.All[i];
                yield return Wait(0.55f);
                yield return Shot("dhire_" + i + "_a", false);
                yield return Wait(2.6f);
                yield return Shot("dhire_" + i + "_b", false);
                float left = 10;
                while (left > 0 && (d.At - Town.Find("ranch").At).magnitude < 4)
                {
                    left -= Time.deltaTime;
                    yield return null;
                }
                Check(left > 0, d.Name + " leaves the ranch");
            }
            for (int i = 0; i < 12; i++)
            {
                yield return Wait(2.2f);
                var d = Dillos.I.All[i % 4];
                Film(d.At + new Vector3(1.4f, 1.2f, -2.4f), d.At + Vector3.up * 0.25f, 50);
                yield return Shot("didle_" + i, false);
            }
        }

        /// <summary>Four armadillos carry heaps to the barn. Counts every ball and every cent.</summary>
        IEnumerator DilloWork()
        {
            yield return Fresh();
            Hour(8);
            S.unlocked.Add("ranch");
            S.unlocked.Add("barn");
            for (int i = 0; i < 4; i++)
                S.dillos[i] = 1 + i;
            Heaps(90);
            yield return Wait(2);
            Bus.DayStart();
            int all = Yarn() + Sold();
            float money = S.money,
                time = 0;
            int shots = 0;
            Film(new Vector3(6, 9, -24), new Vector3(8, 1, 0), 60);
            while (time < 75)
            {
                yield return Wait(1);
                time += 1;
                var d = Dillos.I.All[(int)(time / 4) % 4];
                if ((int)time % 4 == 1)
                {
                    Film(d.Middle + new Vector3(2.4f, 1.6f, -2.8f), d.Middle, 50);
                    yield return null;
                    yield return Shot("dwork_" + shots++, false);
                }
                int found = S.soldMat[(int)Mat.Button];
                foreach (var a in Loose.I.All)
                    if (a.mat == Mat.Button && a.state != Loose.State.Pour)
                        found += a.n;
                if (Yarn() + Sold() - found != all)
                {
                    Fail("yarn count " + Yarn() + " + " + Sold() + " - " + found + " buttons they dug up, but there were " + all + " at " + time);
                    all = Yarn() + Sold() - found;
                }
            }
            float worth = 0;
            for (int i = 0; i < 10; i++)
                worth += S.soldMat[i] * E.Price((Mat)i);
            Log("sold " + Sold() + " in " + time + " s, trips " + S.stats.dilloTrips + ", money " + (S.money - money) + " worth " + worth);
            Check(S.stats.dilloTrips >= 4, "trips " + S.stats.dilloTrips);
            Check(Mathf.Abs(S.money - money - worth) < 0.1f, "paid exactly");
            foreach (var d in Dillos.I.All)
                Check(d.At.magnitude < 50 && d.At.y < 2, d.Name + " is somewhere sensible " + d.At + " load " + d.Load);
        }

        /// <summary>Snapback, rocket, night and saving while they carry something.</summary>
        IEnumerator DilloTrouble()
        {
            yield return Fresh();
            Hour(8);
            S.unlocked.Add("ranch");
            S.unlocked.Add("barn");
            for (int i = 0; i < 4; i++)
                S.dillos[i] = 2;
            Heaps(80);
            yield return Wait(2);
            Bus.DayStart();
            IEnumerator Loaded()
            {
                for (float t = 0; t < 40; t += Time.deltaTime)
                {
                    int n = 0;
                    foreach (var d in Dillos.I.All)
                        if (d.Load > 3)
                            n++;
                    if (n >= 2)
                        yield break;
                    yield return null;
                }
                Fail("nobody carries anything");
            }
            yield return Loaded();
            int all = Yarn() + Sold();
            Film(new Vector3(0, 7, -30), new Vector3(0, 2, 0), 60);
            Game.I.Store();
            int kept = 0;
            foreach (var k in S.loose)
                kept += k;
            Check(kept == Yarn(), "saving keeps what they carry: " + kept + " of " + Yarn());
            Tension.I.Begin();
            yield return null;
            yield return null;
            int load = 0;
            foreach (var d in Dillos.I.All)
                load += d.Load;
            Check(load == 0, "snapback: they drop everything");
            for (int i = 0; i < 4; i++)
            {
                yield return Wait(1.4f);
                yield return Shot("dsnap_" + i, false);
            }
            yield return Wait(9);
            Check(!Tension.Snapping, "snapback over");
            int now = Yarn() + Sold();
            Log("after snapback " + now + " of " + all);
            yield return Loaded();
            all = Yarn() + Sold();
            var v = Dillos.I.All[0];
            foreach (var d in Dillos.I.All)
                if (d.Load > v.Load)
                    v = d;
            Film(v.At + new Vector3(5, 5, -9), v.At, 60);
            Rocket.Throw(2, v.At + Vector3.up * 0.5f + Vector3.right, Vector3.zero);
            S.stats.rockets++;
            for (int i = 0; i < 8; i++)
            {
                yield return Wait(0.8f);
                yield return Shot("drocket_" + i, false);
            }
            yield return Loaded();
            all = Yarn() + Sold();
            Game.I.Scene = true;
            Bus.DayEnd();
            yield return null;
            yield return null;
            load = 0;
            foreach (var d in Dillos.I.All)
                load += d.Load;
            Check(load == 0, "night: they drop everything");
            Check(all == Yarn() + Sold(), "nothing lost at night");
            Game.I.Scene = false;
            Bus.DayStart();
            yield return Wait(0.5f);
            foreach (var d in Dillos.I.All)
                Check((d.At - Town.Find("ranch").At).magnitude < 4, d.Name + " starts the day in bed");
        }

        static Moth AMoth(System.Func<Moth, bool> ok)
        {
            foreach (var m in Moths.I.All)
                if (m.Alive && ok(m))
                    return m;
            return null;
        }

        void MothFilm(Moth m, float far = 1.7f)
        {
            var d = m.Turn * Vector3.forward;
            d.y = 0;
            d = Quaternion.Euler(0, 35, 0) * (d.sqrMagnitude < 0.01f ? Vector3.back : d.normalized);
            var from = m.p + d * far + Vector3.up * 0.7f;
            if ((from - Ball.Centre).magnitude < 9.6f)
                from = Ball.Centre + (from - Ball.Centre).normalized * 9.8f;
            Film(from, m.p, 46);
        }

        /// <summary>An evening with moths: they come, dance, eat, get slapped, and stay away from what stinks.</summary>
        IEnumerator MothNight()
        {
            yield return Fresh();
            S.day = 4;
            Hour(18.45f);
            P.Place(new Vector3(0, 0, -30), 0);
            Heaps(70);
            Check(Moths.I.Count == 0, "no moths before dusk");
            yield return Wait(3);
            Hour(18.52f);
            for (float t = 0; t < 30 && AMoth(m => m.mood == Moth.Mood.Eat) == null; t += Time.deltaTime)
                yield return null;
            Check(Moths.I.Count >= 2, "moths at dusk: " + Moths.I.Count);
            int yarn = Yarn();
            for (int i = 0; i < 6; i++)
            {
                Moth a = null;
                for (
                    float t = 0;
                    t < 12 && (a = AMoth(m => i % 2 == 0 ? m.mood == Moth.Mood.Eat : m.mood is Moth.Mood.Lamp or Moth.Mood.Seek)) == null;
                    t += Time.deltaTime
                )
                    yield return null;
                if (a == null)
                    continue;
                for (float t = 0; t < 0.5f; t += Time.deltaTime)
                {
                    MothFilm(a);
                    yield return null;
                }
                MothFilm(a);
                yield return Shot("moth_" + i, false);
            }
            yield return Wait(14);
            Log("yarn " + yarn + " -> " + Yarn());
            Check(Yarn() < yarn, "they eat");
            Give();
            Hour(19.9f);
            Moth v = null;
            for (float t = 0; t < 20 && (v = AMoth(m => m.mood == Moth.Mood.Eat)) == null; t += Time.deltaTime)
                yield return null;
            if (v == null)
            {
                Fail("nobody eats");
                yield break;
            }
            var off = Flat(v.p, Vector3.zero) < 9 ? v.p.normalized * 2 : -v.p.normalized * 2;
            off.y = 0;
            P.Place(Way.Flat(v.p) + (Flat(v.p, Vector3.zero) < 12 ? Way.Flat(v.p).normalized * 3.6f : Vector3.back * 3.6f), 0);
            yield return null;
            for (int i = 0; i < 5; i++)
            {
                for (float t = 0; t < 0.55f; t += Time.deltaTime)
                {
                    Face(v.p, 25);
                    Controls.Bot.move = (v.p - P.Eye).magnitude > 2.6f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                yield return Shot("moth_player_" + i);
            }
            Idle();
            int hits = S.stats.moths;
            float money = S.money;
            yarn = Yarn();
            v = AMoth(m => m.CanHit);
            v.Hit(1, P.Eye);
            Check(S.stats.moths == hits + 1 && Mathf.Abs(S.money - money - 6) < 0.01f, "bounty " + (S.money - money));
            Check(!v.CanHit, "one slap is enough");
            for (int i = 0; i < 4; i++)
            {
                Face(v.p, 25);
                yield return Wait(0.2f);
                yield return Shot("moth_hit_" + i);
            }
            hits = S.stats.moths;
            for (float t = 0; t < 25 && S.stats.moths < hits + 2; t += Time.deltaTime)
            {
                var m = Moths.I.Nearest(P.Eye);
                if (m == null)
                    break;
                Face(m.Value, 25);
                var far = (m.Value - P.Eye).magnitude;
                Controls.Bot.move = far > 2.2f ? Vector2.up : Vector2.zero;
                Controls.Bot.sprint = far > 6;
                Controls.Bot.cut = far < 3.2f;
                yield return null;
            }
            Idle();
            Log("slapped by hand: " + (S.stats.moths - hits));
            Check(S.stats.moths > hits, "the shears reach them");
            S.items.Add("zapper");
            P.Place(new Vector3(9, 0, -18), 0);
            P.Pitch = -5;
            for (int i = 0; i < 4; i++)
            {
                Face(new Vector3(7.9f, 1.9f, -11.2f));
                yield return Wait(0.45f);
                yield return Shot("zapper_" + i, false);
            }
            Film(new Vector3(6.2f, 1.9f, -14), new Vector3(7.9f, 1.6f, -11.2f), 40);
            yield return Shot("zapper_near", false);
            float worst = 99;
            for (float t = 0; t < 14; t += Time.deltaTime)
            {
                if (t > 6)
                    foreach (var m in Moths.I.All)
                        if (m.Alive && m.mood is not Moth.Mood.Dizzy and not Moth.Mood.Leave)
                            foreach (var z in Zapper.All)
                                worst = Mathf.Min(worst, (z.Light - m.p).magnitude);
                yield return null;
            }
            Check(worst > 7.5f, "zapper keeps them away: " + worst.ToString("0.0"));
            var bz = Town.Find("barn").go.transform;
            Film(bz.TransformPoint(new Vector3(2, 4, 16)), bz.TransformPoint(new Vector3(1, 2, 2)), 55);
            yield return Shot("zapper_barn", false);
            Give();
            P.Place(new Vector3(-9, 0, -16), 0);
            Mothball.Throw(P.Eye, new Vector3(0.5f, 2, 6));
            yield return Wait(5);
            var ball = Mothball.All[0].transform.position;
            worst = 99;
            for (float t = 0; t < 8; t += Time.deltaTime)
            {
                foreach (var m in Moths.I.All)
                    if (m.Alive && m.mood is not Moth.Mood.Dizzy and not Moth.Mood.Leave and not Moth.Mood.Shy)
                        worst = Mathf.Min(worst, (ball - m.p).magnitude);
                yield return null;
            }
            Check(worst > 5.5f, "moth ball keeps them away: " + worst.ToString("0.0"));
            Bus.DayStart();
            yield return null;
            Check(Moths.I.Count == 0, "gone in the morning");
        }

        /// <summary>The last night: they circle.</summary>
        IEnumerator MothStars()
        {
            yield return Fresh();
            Hour(21);
            S.day = 12;
            int n = System.Array.FindIndex(Content.Chores, c => c.id == "silk");
            S.chore = n;
            DayLight.Stars = 1;
            Film(new Vector3(-14, 4, -34), new Vector3(0, 9, 0), 60);
            yield return Wait(14);
            yield return Shot("stars_ball", false);
            Check(Moths.I.Count > 12, "stars: " + Moths.I.Count);
            Check(Moths.I.Nearest(Vector3.zero) == null, "stars cannot be hit");
            S.chore = n + 2;
            Film(new Vector3(-8, 6, 14), new Vector3(12, 14, 44), 60);
            yield return Wait(16);
            yield return Shot("stars_tower", false);
            Film(new Vector3(4, 12, 30), new Vector3(12, 15, 44), 50);
            yield return Shot("stars_near", false);
        }

        /// <summary>Petting, training, snapback, rockets, bedtime.</summary>
        IEnumerator CatTrouble()
        {
            yield return Fresh();
            Hour(9);
            S.unlocked.Add("cattery");
            S.unlocked.Add("barn");
            for (int i = 0; i < 6; i++)
                S.cats[i] = 2;
            Cats.I.SendMessage("Morning");
            S.tension = 30;
            Cat low = null;
            for (float t = 0; t < 40 && low == null; t += Time.deltaTime)
            {
                foreach (var c in Cats.I.All)
                    if (c.OnBall && c.At.y < 2.9f && !c.Asleep && c.rig.pace < 0.1f)
                        low = c;
                yield return null;
            }
            if (low == null)
            {
                Fail("no cat low enough to pet");
                low = Cats.I.All[0];
            }
            P.Place(Way.Flat(low.At).normalized * (Flat(low.At, Vector3.zero) + 1.5f), 0);
            for (float t = 0; t < 1.5f && Interactable.Prompt == null; t += Time.deltaTime)
            {
                Face(low.rig.Head, 30);
                yield return null;
            }
            yield return Shot("pet_before");
            Check(Interactable.Prompt == "Pet " + low.Name, "prompt: " + Interactable.Prompt);
            float tight = S.tension;
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Controls.Bot.use = false;
            Check(S.stats.pets == 1 && S.tension < tight - 3, "petted, tension " + tight + " -> " + S.tension);
            for (int i = 0; i < 5; i++)
            {
                for (float t = 0; t < 0.55f; t += Time.deltaTime)
                {
                    Face(low.rig.Head, 25);
                    yield return null;
                }
                yield return Shot("pet_" + i);
            }
            Check(Interactable.Prompt != "Pet " + low.Name, "once is enough for now");
            float close = 99;
            string who = "";
            for (float t = 0; t < 24; t += Time.deltaTime)
            {
                Face(Ball.Centre + Vector3.down * 4, 20);
                if (t > 2)
                    foreach (var c in Cats.I.All)
                    {
                        var m = (c.At - P.Eye).magnitude;
                        if (m < close)
                        {
                            close = m;
                            who = c.Name;
                        }
                    }
                if ((int)(t / 4) > (int)((t - Time.deltaTime) / 4))
                    yield return Shot("near_" + (int)(t / 4), false);
                yield return null;
            }
            Check(close > 1.2f, "nobody in the player's face: " + who + " " + close.ToString("0.00"));
            for (int l = 3; l <= 6; l++)
            {
                var c = Cats.I.All[l - 2];
                S.cats[l - 2] = l;
                for (int i = 0; i < 3; i++)
                {
                    yield return Wait(0.5f);
                    CatFilm(this, c, 2.4f);
                    yield return Shot("train_" + l + "_" + i, false);
                }
                Check(c.Level == l && c.rig.Hatted, c.Name + " has a hat");
            }
            Film(new Vector3(-10, 5, -30), new Vector3(0, 6, 0), 60);
            Tension.I.Begin();
            for (int i = 0; i < 5; i++)
            {
                yield return Wait(i < 2 ? 0.5f : 2f);
                var c = Cats.I.All[i];
                CatFilm(this, c, 3);
                yield return Shot("csnap_" + i, false);
            }
            yield return Wait(9);
            Check(!Tension.Snapping, "over");
            yield return Wait(26);
            int up = 0;
            foreach (var c in Cats.I.All)
                if (c.OnBall)
                    up++;
            Check(up >= 5, "back at work after a snapback: " + up);
            var v = Cats.I.All[2];
            for (float t = 0; t < 30 && !v.OnBall; t += Time.deltaTime)
                yield return null;
            var n = (v.At - Ball.Centre).normalized;
            Film(Ball.Centre + n * 17 + Vector3.up * 2, v.At, 55);
            Rocket.Plant(2, v.At + v.rig.root.right * 1.2f, n);
            S.stats.rockets++;
            for (int i = 0; i < 4; i++)
            {
                yield return Wait(0.5f);
                yield return Shot("crocket_" + i, false);
            }
            v.rig.root.position.ToString();
            Rocket.Plant(2, v.At + Vector3.up * 0.3f, n);
            v.Blast(v.At - n, 9);
            for (int i = 0; i < 4; i++)
            {
                yield return Wait(0.45f);
                CatFilm(this, v, 4);
                yield return Shot("cfly_" + i, false);
            }
            yield return Wait(25);
            Hour(20.4f);
            Film(new Vector3(-3, 21, -6), new Vector3(0, 17.6f, 0), 60);
            for (float t = 0; t < 32; t += Time.deltaTime)
            {
                if (Game.I.Hour > 20.7f)
                    Hour(20.5f);
                yield return null;
            }
            int top = 0,
                snoring = 0;
            foreach (var c in Cats.I.All)
            {
                if (c.At.y > 16.3f)
                    top++;
                if (c.Asleep)
                    snoring++;
            }
            Check(top == 6 && snoring == 6, "asleep on top: " + top + ", " + snoring);
            yield return Shot("sleep_a", false);
            Film(new Vector3(-1.6f, 18.9f, -3.4f), new Vector3(0, 17.3f, 0), 50);
            yield return Wait(1);
            yield return Shot("sleep_c", false);
            Film(new Vector3(-12, 12, -26), new Vector3(0, 13, 0), 55);
            yield return Shot("sleep_b", false);
        }

        /// <summary>A long and busy day with everybody at the highest level, while the ball gets full of holes.</summary>
        IEnumerator Zoo()
        {
            yield return Fresh();
            Hour(8);
            S.day = 8;
            foreach (var u in new[] { "cattery", "ranch", "barn" })
                S.unlocked.Add(u);
            for (int i = 0; i < 6; i++)
                S.cats[i] = 6;
            for (int i = 0; i < 4; i++)
                S.dillos[i] = 6;
            Bus.DayStart();
            foreach (var s in Ball.I.straps.All)
                if (s.at.y < 0.1f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            float rate = 6 * Content.CatRate(6),
                start = S.stats.catBalls,
                all = 0;
            int air = 0;
            for (int k = 0; k < 12; k++)
            {
                for (int h = 0; h < 5; h++)
                {
                    var d = Random.onUnitSphere;
                    d.y = -Mathf.Abs(d.y) * 0.8f;
                    d.Normalize();
                    for (float r = 8.4f; r > 4; r -= 0.8f)
                        Ball.I.Dig(Ball.Centre + d * r, 1.3f, 99, 5, Ball.Centre + d * 14, 0);
                }
                yield return Wait(15);
                all += 15;
                foreach (var c in Cats.I.All)
                {
                    var r = (c.At - Ball.Centre).magnitude;
                    if (!c.OnBall)
                        air++;
                    if (c.OnBall && Mathf.Abs(r - Surf.Height((c.At - Ball.Centre).normalized)) > 1.1f)
                        Log(c.Name + " floats " + r + " vs " + Surf.Height((c.At - Ball.Centre).normalized));
                    Check(c.At.magnitude < 60 && c.At.y > -0.5f, c.Name + " " + c.At);
                }
                foreach (var d in Dillos.I.All)
                    if (!(d.At.magnitude < 56 && Flat(d.At, Vector3.zero) > 4.6f && d.At.y < 3))
                        Fail(d.Name + " is at " + d.At);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 50; i++)
                    Cats.I.SendMessage("Update");
                var a = watch.Elapsed.TotalMilliseconds / 50;
                watch.Restart();
                for (int i = 0; i < 50; i++)
                    Dillos.I.SendMessage("Update");
                var b = watch.Elapsed.TotalMilliseconds / 50;
                watch.Restart();
                for (int i = 0; i < 50; i++)
                    Moths.I.SendMessage("Update");
                Log(
                    $"{k}: cats {a:0.000} ms, armadillos {b:0.000} ms, moths {watch.Elapsed.TotalMilliseconds / 50:0.000} ms, loose {Loose.I.All.Count}, trips {S.stats.dilloTrips}, cat balls {S.stats.catBalls - start:0} of {rate * all:0}, hour {Game.I.Hour:0.0}"
                );
                Film(new Vector3(-14, 5, -20), new Vector3(2, 4, 0), 60);
                yield return Shot("zoo_" + k, false);
            }
            Check(S.stats.dilloTrips > 12, "trips " + S.stats.dilloTrips);
            Log("cats on the ground when looked at: " + air + " of 72");
        }
    }
}
#endif
