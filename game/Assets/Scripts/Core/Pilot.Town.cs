#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Looks at the town: every hour, every place tied and open, the covers, the cards and the people, and counts what it costs to draw.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterTown()
        {
            All["town"] = p => p.TownViews();
            All["cost"] = p => p.TownCost();
            All["ropes"] = p => p.TownRopes();
            All["walk"] = p => p.TownWalk();
            All["thin"] = p => p.TownThin();
            All["townlogic"] = p => p.TownLogic();
            All["towncards"] = p => p.TownCards();
            All["townclose"] = p => p.TownClose();
            All["townsun"] = p => p.TownSun();
            All["townpose"] = p => p.TownPose();
            All["townfuzz"] = p => p.TownFuzz();
        }

        /// <summary>What a picture costs, with the town and without. The limits leave a little room for what the stations add.</summary>
        IEnumerator TownCost()
        {
            yield return Fresh();
            Hour(10);
            yield return Wait(1);
            using var calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            void Parts()
            {
                var sum = new Dictionary<string, (int n, long t)>();
                foreach (var f in Town.I.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = f.GetComponent<Renderer>();
                    var k = f.transform;
                    while (k.parent != Town.I.transform)
                        k = k.parent;
                    var key =
                        k.name == "Scenery"
                            ? f.name.StartsWith("Block")
                                ? f.name.EndsWith("far")
                                    ? "far blocks"
                                    : f.name.EndsWith("grass")
                                        ? "grass blocks"
                                        : f.name.EndsWith("wind")
                                            ? "wind blocks"
                                            : "near blocks"
                                : f.name
                            : k.name;
                    if (!f.gameObject.activeInHierarchy)
                        key += " (off)";
                    sum.TryGetValue(key, out var s);
                    sum[key] = (s.n + 1, s.t + f.sharedMesh.GetIndexCount(0) / 3);
                }
                foreach (var (k, s) in sum)
                    Log($"mesh {k}: {s.n} parts, {s.t} triangles");
            }
            var sun = System.Array.Find(FindObjectsByType<Light>(), l => l.type == LightType.Directional);
            var old = Game.Prefs.quality;
            foreach (int quality in new[] { 2, 0 })
            {
                Game.Prefs.quality = quality;
                Game.Quality();
                if (quality == 0)
                    yield return Again();
                yield return Wait(0.5f);
                Parts();
                foreach (
                    var (name, from, at) in new[]
                    {
                        ("gate", new Vector3(0, 1.7f, -36), new Vector3(0, 5, 0)),
                        ("dish", new Vector3(0, 1.7f, -14), new Vector3(0, 5, 0)),
                        ("out", new Vector3(0, 1.7f, -14), new Vector3(0, 2, -60)),
                        ("edge", new Vector3(-36, 1.7f, 33), new Vector3(0, 3, 0)),
                        ("barn", new Vector3(14, 1.7f, 2), new Vector3(27, 3, 2)),
                    }
                )
                {
                    Film(from, at, 74);
                    yield return Wait(0.6f);
                    yield return Shot($"cost_{name}_{quality}", false);
                    yield return null;
                    long c1 = calls.LastValue,
                        t1 = tris.LastValue;
                    var cast = sun.shadows;
                    sun.shadows = LightShadows.None;
                    yield return Wait(0.3f);
                    long c2 = calls.LastValue,
                        t2 = tris.LastValue;
                    Town.I.gameObject.SetActive(false);
                    yield return Wait(0.4f);
                    long c3 = calls.LastValue,
                        t3 = tris.LastValue;
                    sun.shadows = cast;
                    Town.I.gameObject.SetActive(true);
                    yield return Wait(0.2f);
                    Log(
                        $"cost {name} at quality {quality}: {c1} calls, {t1 / 1000}k triangles with shadows, {c2} and {t2 / 1000}k without; the town alone {c2 - c3} and {(t2 - t3) / 1000}k"
                    );
                    Check(
                        c2 - c3 < (quality == 0 ? 190 : 250) && t2 - t3 < (quality == 0 ? 300000 : 440000),
                        $"the town is cheap enough at the {name}, quality {quality}"
                    );
                }
            }
            Game.Prefs.quality = old;
            Game.Quality();
            Give();
        }

        /// <summary>Every place tied up, then opening.</summary>
        IEnumerator TownRopes()
        {
            yield return Fresh();
            Hour(10);
            yield return Wait(0.3f);
            foreach (var p in Town.Places)
            {
                if (p.unlock == null)
                    continue;
                var f = p.go.transform;
                Film(f.position + f.forward * 8.5f + f.right * 2.6f + Vector3.up * 2.4f, f.position + Vector3.up * 1.7f, 60);
                yield return Shot("tied_" + p.id, false);
            }
            int left = Tied.Left;
            Check(left == 8, "places tied up: " + left);
            var b = Town.Find("barn");
            var g = b.go.transform;
            Film(g.position + g.forward * 12 + g.right * 4 + Vector3.up * 2.2f, g.position + Vector3.up * 2.6f, 60);
            Game.I.Save.unlocked.Add("barn");
            Bus.Unlock("barn");
            for (int i = 0; i < 12; i++)
            {
                yield return Wait(i == 0 ? 0.45f : 0.14f);
                yield return Shot("open_" + i.ToString("00"), false);
            }
            yield return Wait(2);
            Check(Tied.Left == left - 1, "ropes gone");
            yield return Shot("open_done", false);
            Hour(20.5f);
            foreach (var id in new[] { "gift", "striker" })
            {
                var p = Town.Find(id);
                var f = p.go.transform;
                Film(f.position + f.forward * 10 + f.right * 3 + Vector3.up * 2.2f, f.position + Vector3.up * 2.4f, 60);
                Game.I.Save.unlocked.Add(id);
                Bus.Unlock(id);
                yield return Wait(1.15f);
                yield return Shot("night_" + id + "_0", false);
                yield return Wait(0.25f);
                yield return Shot("night_" + id + "_1", false);
                yield return Wait(0.35f);
                yield return Shot("night_" + id + "_2", false);
                yield return Wait(3);
                yield return Shot("night_" + id + "_3", false);
            }
            Give();
        }

        /// <summary>What somebody sees who walks round, in the morning, in the evening and at night.</summary>
        IEnumerator TownWalk()
        {
            yield return Fresh();
            foreach (var p in Town.Places)
                if (p.unlock != null)
                {
                    Game.I.Save.unlocked.Add(p.unlock);
                }
            yield return Wait(5);
            var spots = new[]
            {
                ("dot", new Vector3(-5.6f, 1.6f, -27.6f), new Vector3(-8.5f, 1.2f, -25.9f)),
                ("diner", new Vector3(-20.5f, 1.7f, -24), new Vector3(-29, 2.2f, -31)),
                ("motel", new Vector3(21, 1.7f, -27), new Vector3(32, 2.2f, -36)),
                ("picnic", new Vector3(-22, 1.7f, -14), new Vector3(-32, 1, -17)),
                ("pumps", new Vector3(-9, 1.7f, -43.5f), new Vector3(-22, 1.2f, -40)),
                ("boom", new Vector3(22.5f, 1.7f, -9.5f), new Vector3(31, 1.6f, -12)),
                ("cats", new Vector3(-14.5f, 1.7f, 12.5f), new Vector3(-21, 1.5f, 19)),
                ("ranch", new Vector3(-4.5f, 1.7f, 23), new Vector3(-7.5f, 1, 32)),
                ("mill", new Vector3(-27, 1.7f, 27), new Vector3(-39, 3, 27)),
                ("tower", new Vector3(8, 1.7f, 33), new Vector3(12, 9, 44)),
            };
            foreach (var (h, tag) in new[] { (8.2f, "a"), (18.5f, "b"), (20.8f, "c") })
            {
                Hour(h);
                yield return Wait(1.2f);
                foreach (var (name, from, at) in spots)
                {
                    Film(from, at, 74);
                    yield return Wait(0.7f);
                    yield return Shot("walk_" + name + "_" + tag, false);
                }
            }
            Give();
        }

        const float Cell = 0.3f;

        static (int, int) At(Vector3 p) => (Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));

        /// <summary>Every spot on the ground that somebody can walk to from the gate.</summary>
        static HashSet<(int, int)> Reach(bool pockets = false)
        {
            Physics.SyncTransforms();
            int mask = 1 << Layers.Solid,
                n = Mathf.FloorToInt(53 / Cell);
            bool Free(int x, int z)
            {
                var p = new Vector3(x * Cell, 0.37f, z * Cell);
                var r = new Vector2(p.x, p.z).magnitude;
                return r < 53 && r > 8 && !Physics.CheckCapsule(p + Vector3.up * 0.34f, p + Vector3.up * 1.3f, 0.33f, mask, QueryTriggerInteraction.Ignore);
            }
            var free = new HashSet<(int, int)>();
            for (int x = -n; x <= n; x++)
            for (int z = -n; z <= n; z++)
                if (Free(x, z))
                    free.Add((x, z));
            HashSet<(int, int)> Fill((int, int) from)
            {
                var seen = new HashSet<(int, int)> { from };
                var todo = new Queue<(int, int)>();
                todo.Enqueue(from);
                while (todo.Count > 0)
                {
                    var (x, z) = todo.Dequeue();
                    foreach (var q in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                        if (free.Contains(q) && seen.Add(q))
                            todo.Enqueue(q);
                }
                return seen;
            }
            var all = Fill(At(Town.Gate));
            if (pockets)
            {
                free.ExceptWith(all);
                while (free.Count > 0)
                {
                    (int, int) one = default;
                    foreach (var q in free)
                    {
                        one = q;
                        break;
                    }
                    var hole = Fill(one);
                    free.ExceptWith(hole);
                    if (hole.Count < 5)
                        continue;
                    var mid = Vector3.zero;
                    foreach (var (x, z) in hole)
                        mid += new Vector3(x, 0, z) * Cell / hole.Count;
                    Log($"closed off: {hole.Count * Cell * Cell:0.0} square metres round {mid.x:0.0}, {mid.z:0.0}");
                }
            }
            return all;
        }

        static float Nearest(HashSet<(int, int)> map, Vector3 to, out Vector3 at)
        {
            float best = 1e9f;
            at = default;
            foreach (var (x, z) in map)
            {
                var p = new Vector3(x * Cell, 0, z * Cell);
                var d = Flat(p, to);
                if (d < best)
                {
                    best = d;
                    at = p;
                }
            }
            return best;
        }

        /// <summary>Walks straight on and says whether it got there.</summary>
        IEnumerator March(string what, params Vector3[] way)
        {
            P.Place(way[0], 0);
            for (int i = 1; i < way.Length; i++)
            {
                float t = 0,
                    limit = Flat(way[i], P.Feet) / 3 + 1.2f;
                while (Flat(P.Feet, way[i]) > 0.35f && t < limit)
                {
                    Face(way[i] + Vector3.up * 1.5f, 25);
                    Controls.Bot.move = Vector2.up;
                    t += Time.deltaTime;
                    yield return null;
                }
                Idle();
                if (t >= limit)
                {
                    Fail($"{what}: stuck at {P.Feet} on the way to {way[i]}");
                    yield return Shot("stuck_" + what.Replace(' ', '_'));
                    yield break;
                }
            }
            Log("ok " + what);
            yield return null;
        }

        static void OpenAll()
        {
            foreach (var p in Town.Places)
                if (p.unlock != null && !Game.I.Save.unlocked.Contains(p.unlock))
                    Game.I.Save.unlocked.Add(p.unlock);
        }

        /// <summary>The town as it is after loading this save.</summary>
        IEnumerator Again()
        {
            var up = Town.I.transform.parent;
            Destroy(Town.I.gameObject);
            yield return null;
            var g = new GameObject("Town");
            g.transform.SetParent(up, false);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            g.AddComponent<Town>();
            var awake = clock.ElapsedMilliseconds;
            yield return null;
            yield return null;
            Log($"the town was built in {awake} ms, first pictures {clock.ElapsedMilliseconds - awake} ms");
        }

        /// <summary>Who gets in where, what is tied, what opens, what is knitted, and who talks.</summary>
        IEnumerator TownLogic()
        {
            yield return Fresh();
            Hour(9);
            yield return Wait(0.3f);
            Check(Tied.Left == 8, "eight places are tied up");
            var map = Reach();
            Log("walkable: " + map.Count * Cell * Cell + " square metres");
            foreach (var p in Town.Places)
            {
                var inside =
                    p.id is "barn" ? p.World(new(0, 0, 1.6f))
                    : p.id == "gift" ? p.World(new(0, 0, -0.6f))
                    : p.go.transform.TransformPoint(0, 0, 0.2f);
                if (p.unlock != null)
                    Check(!map.Contains(At(inside)), p.id + " keeps people out while it is tied");
                else
                    Check(Nearest(map, p.Spot, out _) < 1.2f, p.id + " can be reached");
            }
            var tag = Interactable.All.Find(i => i && i.Label?.Invoke() == "Look at the tag");
            Check(tag, "the tag can be read");
            tag.Use();
            tag.Use();
            yield return Wait(0.5f);
            // opening: once, stopped in the middle, twice, all at once, without being told
            S.unlocked.Add("hank");
            Bus.Unlock("hank");
            Bus.Unlock("hank");
            yield return Wait(0.6f);
            Time.timeScale = 0;
            for (int i = 0; i < 20; i++)
                yield return null;
            Time.timeScale = 1;
            yield return Wait(4);
            Check(Tied.Left == 7, "Hank's ropes are gone");
            Check(People.I.Of(Speaker.Hank).gameObject.activeSelf, "Hank is there");
            foreach (var id in new[] { "barn", "slack", "gift" })
            {
                S.unlocked.Add(id);
                Bus.Unlock(id);
            }
            S.unlocked.Add("lift");
            yield return Wait(5);
            Check(Tied.Left == 3, "four more are open, left " + Tied.Left);
            OpenAll();
            foreach (var id in new[] { "cattery", "ranch", "striker" })
                Bus.Unlock(id);
            yield return Wait(5);
            Check(Tied.Left == 0, "all open");
            Check(!GameObject.Find("Keep out"), "nothing stands in the way any more");
            map = Reach(true);
            foreach (var p in Town.Places)
                Check(Nearest(map, p.Spot, out _) < 1.2f, p.id + " can be reached when open");
            Vector3 W(string id, float x, float z) => Town.Find(id).World(new(x, 0, z));
            yield return March("the arch", new(0, 0, -45), new(0, 0, -30));
            yield return March("the arch at the side", new(3.5f, 0, -44), new(3.5f, 0, -32));
            yield return March("the barn", W("barn", 0, 8), W("barn", 0.9f, 4.5f), W("barn", 0.9f, 1.7f), W("barn", 0.9f, 8));
            yield return March("the gift shop", W("gift", -2.8f, 6), W("gift", -2.8f, 1.6f), W("gift", 0, 0.2f), W("gift", -2.7f, 1.2f), W("gift", -2.8f, 6));
            yield return March("the motel lounge", W("motel", -6.7f, 6), W("motel", -6.7f, -1.5f), W("motel", -6.7f, 6));
            yield return March("the ranch", W("ranch", 0, 6), W("ranch", 0, 0.5f), W("ranch", 0, 6));
            yield return March("the diner steps", W("diner", 1.72f, 5), W("diner", 1.72f, 1.9f), W("diner", 1.72f, 5));
            yield return March("under the tower", W("tower", 1.8f, 7), W("tower", 1.2f, 0), W("tower", 1.2f, -6));
            yield return March("the straight way to the ball", Town.Gate, new(0, 0, -13));
            foreach (var id in new[] { "barn", "hank", "gift" })
            {
                var s = Town.Find(id).Spot;
                s.y = 0;
                var go = s.normalized * (s.magnitude - 1.2f);
                yield return March("from the ball to " + id, s.normalized * 14, go);
            }
            // loading with things open
            yield return Again();
            Check(Tied.Left == 0 && !FindAnyObjectByType<Tied>(), "open places are simply open after loading");
            S.unlocked.Remove("ranch");
            yield return Again();
            Check(Tied.Left == 1, "only the ranch is tied");
            S.unlocked.Add("ranch");
            S.stats.earned = 700;
            yield return Again();
            int on = Cozy.On;
            Check(on > 20 && on < Cozy.Count, $"covers after loading: {on} of {Cozy.Count}");
            yield return Wait(0.5f);
            Check(Cozy.On == on, "and no more come by themselves");
            S.stats.earned = 800;
            yield return Wait(4);
            Check(Cozy.On > on, "more wool with more money: " + Cozy.On);
            S.stats.earned = 1e6f;
            yield return Wait(Cozy.Count * 0.32f + 6);
            Check(Cozy.On == Cozy.Count, "everything is knitted in the end: " + Cozy.On);
            // who is there, who talks
            int said = 0;
            void Heard2(Speaker w, string t)
            {
                if (w == Speaker.Dot)
                    said++;
            }
            Bus.OnSay += Heard2;
            P.Place(People.DotAt + new Vector3(1.8f, 0, -1.6f), 0);
            for (int i = 0; i < 40; i++)
            {
                Face(People.DotAt + Vector3.up * 1.15f);
                yield return null;
            }
            Check(Interactable.Prompt == "Talk to Dot", "Dot can be asked: " + Interactable.Prompt);
            for (int i = 0; i < 4; i++)
            {
                Controls.Bot.use = true;
                yield return null;
                yield return null;
                Controls.Bot.use = false;
                yield return Wait(0.4f);
            }
            Check(said == 1 && People.I.Talking(Speaker.Dot), "she says one thing at a time: " + said);
            yield return Shot("talk_dot");
            yield return Wait(9);
            Check(Interactable.Prompt == "Talk to Dot", "and can be asked again");
            Idle();
            Bus.OnSay -= Heard2;
            Hour(8);
            yield return Wait(1);
            Check(People.I.Of(Speaker.Waitress).gameObject.activeSelf, "the waitress is there in the morning");
            Hour(13);
            yield return Wait(1);
            Check(!People.I.Of(Speaker.Waitress).gameObject.activeSelf, "and not after lunch");
            // lamps
            Hour(20.8f);
            foreach (
                var at in new[]
                {
                    new Vector3(0, 0, -34),
                    new Vector3(-13, 0, -8),
                    new Vector3(16, 0, -14),
                    new Vector3(24, 0, -27),
                    new Vector3(-22, 0, -24),
                    new Vector3(0, 0, 14),
                }
            )
            {
                P.Place(at, 0);
                yield return Wait(1.2f);
                int lit = 0;
                foreach (var l in FindObjectsByType<Light>())
                    if (l.isActiveAndEnabled && l.type != LightType.Directional && l.intensity > 0.01f && l != P.Lamp)
                        lit++;
                Check(lit is > 0 and <= 8, $"{lit} lamps are lit at {at}");
            }
            // leaving in the middle of a show, and an empty town again
            S.unlocked.Clear();
            yield return Again();
            S.unlocked.Add("barn");
            Bus.Unlock("barn");
            yield return Wait(0.7f);
            for (int i = 0; i < 3; i++)
            {
                yield return Fresh();
                Check(Tied.Left == 8 && Cozy.On == 0, $"a new game starts tied up and bare: {Tied.Left}, {Cozy.On}");
                S.unlocked.Add("gift");
                Bus.Unlock("gift");
                yield return Wait(0.3f + i * 0.4f);
            }
        }

        /// <summary>Finds every postcard that is not inside the ball and reads it.</summary>
        IEnumerator TownCards()
        {
            yield return Fresh();
            Hour(9);
            var cards = FindAnyObjectByType<Cards>();
            HashSet<string> Now()
            {
                var s = new HashSet<string>();
                foreach (var (id, _) in cards.Here)
                    s.Add(id);
                return s;
            }
            Check(!Now().Contains("p11") && !Now().Contains("p5"), "no mail on the first day: " + string.Join(" ", Now()));
            Hour(10);
            yield return Wait(0.2f);
            foreach (var (id, at) in new List<(string, Vector3)>(cards.Here))
            {
                var t = cards.Of(id);
                Film(at + t.forward * 1.1f + Vector3.up * 0.25f, at, 60);
                yield return Wait(0.3f);
                yield return Shot("card_" + id, false);
            }
            Give();
            OpenAll();
            S.day = 3;
            yield return Again();
            cards = FindAnyObjectByType<Cards>();
            yield return Wait(0.3f);
            Check(Now().Count == 7, "seven cards on the third day: " + string.Join(" ", Now()));
            foreach (var id in new[] { "p5", "p11" })
            {
                var t = cards.Of(id);
                Film(t.position + t.forward * 1.1f + Vector3.up * 0.25f, t.position, 60);
                yield return Wait(0.3f);
                yield return Shot("card_" + id, false);
            }
            Give();
            var map = Reach();
            foreach (var (id, at) in new List<(string, Vector3)>(cards.Here))
            {
                var deck = id == "p6" ? Town.Find("tower").World(new(0, 14.02f, -3.15f)) : default;
                if (id != "p6")
                {
                    float best = 1e9f;
                    Vector3 spot = default;
                    foreach (var (x, z) in map)
                    {
                        var q = new Vector3(x * Cell, 0, z * Cell);
                        var d =
                            Mathf.Abs(Flat(q, at) - 1.3f)
                            + (
                                Vector3.Dot((q - at).normalized, cards.Of(id).forward) < 0 && Mathf.Abs(cards.Of(id).forward.y) < 0.6f
                                || Physics.Linecast(q + Vector3.up * 1.6f, at + cards.Of(id).forward * 0.12f, 1 << Layers.Solid)
                                    ? 2
                                    : 0
                            );
                        if (d < best)
                        {
                            best = d;
                            spot = q;
                        }
                    }
                    P.Place(spot, 0);
                    Check(best < 1.2f, $"{id} can be reached ({best:0.00})");
                }
                for (int i = 0; i < 30; i++)
                {
                    if (id == "p6")
                    {
                        P.Feet = deck;
                        P.Velocity = default;
                    }
                    Face(at, 25);
                    yield return null;
                }
                Check(Interactable.Prompt == "Read the postcard", id + ": " + Interactable.Prompt);
                if (id != "p6")
                    yield return Shot("find_" + id);
                if (id == "p6")
                {
                    P.Feet = deck;
                    P.Velocity = default;
                }
                Controls.Bot.use = true;
                yield return null;
                yield return null;
                Idle();
                yield return Wait(0.5f);
                Check(S.cards.Contains(id) && !Now().Contains(id), id + " is read and gone");
                Ui.Close();
                Time.timeScale = 1;
                yield return Wait(0.5f);
            }
            yield return Again();
            cards = FindAnyObjectByType<Cards>();
            Check(Now().Count == 0, "and they stay gone");
        }

        /// <summary>Runs and jumps into everything and looks whether it can always get away again.</summary>
        IEnumerator TownFuzz()
        {
            yield return Fresh();
            Hour(10);
            OpenAll();
            yield return Again();
            yield return Wait(0.5f);
            var dice = new System.Random(5);
            int bad2 = 0,
                tries = 0;
            for (int i = 0; i < Town.Obstacles.Count; i += 1 + Town.Obstacles.Count / 150)
            {
                var o = Town.Obstacles[i];
                var mid = new Vector3(o.x, 0, o.y);
                if (mid.magnitude > 52)
                    continue;
                tries++;
                var a = (float)dice.NextDouble() * 6.283f;
                var from = mid + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (o.z + 1.6f);
                if (Ball.I.Depth(from + Vector3.up) > -0.6f)
                    continue;
                P.Place(from, 0);
                for (float t = 0; t < 1.1f; t += Time.deltaTime)
                {
                    Face(mid + Vector3.up * 1.6f, 40);
                    Controls.Bot.move = Vector2.up;
                    Controls.Bot.sprint = true;
                    Controls.Bot.jump = t is > 0.1f and < 0.2f or > 0.6f and < 0.7f;
                    yield return null;
                }
                Idle();
                var was = P.Feet;
                bool free = false;
                for (int k = 0; k < 8 && !free; k++)
                {
                    P.Forward = Quaternion.Euler(0, k * 135, 0) * Vector3.forward;
                    for (float t = 0; t < 0.55f; t += Time.deltaTime)
                    {
                        Controls.Bot.move = Vector2.up;
                        Controls.Bot.jump = k > 3 && t is > 0.05f and < 0.15f;
                        yield return null;
                    }
                    free = Flat(P.Feet, was) > 1.2f;
                }
                Idle();
                if (!free)
                {
                    bad2++;
                    Fail($"stuck at {P.Feet} near {mid}");
                    yield return Shot("stuck_" + bad2);
                }
            }
            Check(bad2 == 0, $"got away from all {tries} things");
        }

        /// <summary>The people and the small things, from close by.</summary>
        IEnumerator TownClose()
        {
            yield return Fresh();
            OpenAll();
            S.stats.earned = 400;
            yield return Again();
            Hour(7);
            yield return Wait(1);
            Film(new(0, 1.7f, -36), new(0, 6, 0), 74);
            yield return Wait(0.8f);
            yield return Shot("hour_07", false);
            Hour(8.4f);
            yield return Wait(0.4f);
            var d = People.DotAt;
            var f = Quaternion.Euler(0, 126, 0);
            Film(d + f * new Vector3(0.35f, 1.45f, 1.7f), d + new Vector3(0, 1.1f, 0), 50);
            yield return Wait(1);
            yield return Shot("dot_0", false);
            Bus.Say(Speaker.Dot, "Morning. You're the new hire. That's the ball. Start at the outside and work your way in.");
            for (int i = 1; i < 5; i++)
            {
                yield return Wait(0.23f);
                yield return Shot("dot_" + i, false);
            }
            yield return Wait(5);
            Bus.ChoreDone(Content.Chores[0]);
            yield return Wait(0.6f);
            yield return Shot("dot_5", false);
            var h = Town.Find("hank");
            Film(h.World(new(1.2f, 1.75f, 3.1f)), h.World(new(1.75f, 1.4f, 0.5f)), 55);
            yield return Wait(0.8f);
            yield return Shot("hank_0", false);
            Bus.Say(Speaker.Hank, "Everything on this truck fell off a better truck.");
            yield return Wait(0.5f);
            yield return Shot("hank_1", false);
            yield return Wait(0.4f);
            yield return Shot("hank_2", false);
            var w = Town.Find("diner");
            Film(w.World(new(-1.0f, 1.9f, 3.6f)), w.World(new(-1.38f, 1.9f, 0.6f)), 55);
            yield return Wait(0.5f);
            yield return Shot("girl_0", false);
            Bus.Say(Speaker.Waitress, "Coffee's fresh. Fresher than yesterday's, anyhow.");
            yield return Wait(0.6f);
            yield return Shot("girl_1", false);
            S.stats.earned = 900;
            Film(w.World(new(3, 2.4f, 10)), w.World(new(0, 2.2f, 0)), 60);
            var big = Lib.Part(w.go.transform, "cozy");
            for (float t = 0; t < 25 && !big.gameObject.activeInHierarchy; t += Time.deltaTime)
                yield return null;
            for (int i = 0; i < 6; i++)
            {
                yield return Shot("wool_" + i, i == 3);
                yield return Wait(0.2f);
            }
            yield return Wait(1.5f);
            yield return Shot("wool_9", false);
            S.stats.earned = 1e5f;
            yield return Again();
            yield return Wait(0.6f);
            foreach (
                var (name, from, at) in new[]
                {
                    ("arch", new Vector3(2, 1.7f, -52), new Vector3(0, 3.5f, -38)),
                    ("tower", new Vector3(10, 2, 27), new Vector3(12, 11, 44)),
                    ("poles", new Vector3(5, 1.7f, -24), new Vector3(16, 1.5f, -8)),
                    ("cactus", new Vector3(-14, 1.7f, -18), new Vector3(-26, 1, -10)),
                }
            )
            {
                Film(from, at, 70);
                yield return Wait(0.5f);
                yield return Shot("wool_" + name, false);
            }
            Film(new(0, 1.7f, -20), new(20, 14, -60), 60);
            yield return Wait(0.3f);
            yield return Shot("birds", false);
            Hour(20.8f);
            yield return Wait(1);
            Film(new(8, 1.7f, -30), new(60, 40, 60), 70);
            yield return Wait(0.4f);
            yield return Shot("moon", false);
            Give();
        }

        /// <summary>The same two pictures at every hour: towards the sun and towards the ball.</summary>
        IEnumerator TownSun()
        {
            yield return Fresh();
            foreach (var h in new[] { 7f, 9.5f, 15, 18, 19f, 19.4f, 19.6f, 19.72f, 19.9f })
            {
                Hour(h);
                yield return Wait(0.3f);
                var d = DayLight.Sun.transform.forward;
                d.y = 0;
                d.Normalize();
                Film(new Vector3(0, 2, -30), new Vector3(0, 2, -30) - d * 10 + Vector3.up * 2.4f, 74);
                yield return Wait(0.3f);
                yield return Shot("sun_" + h.ToString("00.0"), false);
                Film(new Vector3(4, 1.7f, -38), new Vector3(0, 6, 0), 74);
                yield return Wait(0.3f);
                yield return Shot("to_" + h.ToString("00.0"), false);
            }
            Give();
        }

        /// <summary>Dot close by and from far away: the megaphone comes up.</summary>
        IEnumerator TownPose()
        {
            yield return Fresh();
            Hour(9);
            yield return Wait(0.5f);
            var d = People.DotAt;
            var f = Quaternion.Euler(0, 126, 0);
            int n = 0;
            foreach (var (from, name) in new[] { (new Vector3(0.2f, 0, 2), "near"), (new Vector3(-3, 0, 9), "far"), (new Vector3(9, 0, 1), "side") })
            {
                P.Place(d + f * from, 0);
                yield return Wait(1.5f);
                Bus.Say(Speaker.Dot, "That's the ball. Start at the outside and work your way in.");
                Film(d + f * new Vector3(0.7f, 1.35f, 1.9f), d + new Vector3(0, 1.1f, 0), 46);
                for (int i = 0; i < 4; i++)
                {
                    yield return Wait(0.2f + i * 0.1f);
                    yield return Shot($"pose_{n++:00}_{name}", false);
                }
                yield return Wait(4);
                Give();
            }
        }

        /// <summary>How much the coarse meshes save.</summary>
        IEnumerator TownThin()
        {
            yield return Fresh();
            foreach (
                var name in new[]
                {
                    "street_lamp",
                    "string_light_pole",
                    "telephone_pole",
                    "cactus_a",
                    "cactus_b",
                    "cactus_c",
                    "joshua_tree",
                    "rock_a",
                    "rock_b",
                    "rock_c",
                    "shrub_a",
                    "shrub_b",
                    "dry_grass",
                    "fence_wood",
                    "hay_bale",
                    "barrel",
                    "crate",
                    "picnic_table",
                    "trash_can",
                    "gas_pump",
                    "phone_booth",
                    "porch_speaker",
                    "boom_shed",
                    "bus_stop",
                    "billboard",
                    "windmill",
                    "mesa_a",
                }
            )
            {
                var m = Lib.MeshOf(name);
                var b = m.bounds.size.magnitude;
                Log(
                    $"thin {name}: {m.triangles.Length / 3} {Shaper.Thin(m, Mathf.Clamp(b * 0.0065f, 0.012f, 0.03f)).triangles.Length / 3} {Shaper.Thin(m, Mathf.Clamp(b * 0.03f, 0.06f, 1.4f)).triangles.Length / 3} {Shaper.Thin(m, b * 0.05f).triangles.Length / 3}"
                );
            }
        }

        /// <summary>The yard from above, the way in, and the horizon.</summary>
        IEnumerator TownViews()
        {
            yield return Fresh();
            Hour(10);
            yield return Wait(0.5f);
            yield return Shot("town_gate", false);
            Film(new Vector3(0, 95, -8), new Vector3(0, 0, 0), 62);
            yield return Shot("town_top", false);
            Film(new Vector3(-34, 26, -50), new Vector3(0, 4, 0));
            yield return Shot("town_air", false);
            Film(new Vector3(0, 1.7f, -18), new Vector3(0, 3, -60));
            yield return Shot("town_south", false);
            Film(new Vector3(-16, 1.7f, 3), new Vector3(-40, 4, 10));
            yield return Shot("town_west", false);
            Film(new Vector3(16, 1.7f, 8), new Vector3(50, 4, 14));
            yield return Shot("town_east", false);
            Hour(18.2f);
            Film(new Vector3(-16, 3, -34), new Vector3(4, 7, 0));
            yield return Shot("town_gold", false);
            Hour(20.8f);
            yield return Wait(1);
            yield return Shot("town_night", false);
            Film(new Vector3(0, 1.7f, -36), new Vector3(0, 6, 0), 74);
            yield return Wait(1);
            yield return Shot("town_gate_night", false);
            Give();
        }
    }
}
#endif
