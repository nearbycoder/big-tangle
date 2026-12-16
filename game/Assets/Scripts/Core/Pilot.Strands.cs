#if UNITY_EDITOR || BT_DEV
using System.Collections;
using Unity.Profiling;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Looks at the twine: from far to very near, at all hours, while it is cut and while it comes off.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterStrands()
        {
            All["strands"] = p => p.Strands();
            All["strands_near"] = p => p.StrandsNear();
            All["strands_film"] = p => p.StrandsFilm();
            All["strands_cost"] = p => p.StrandsCost();
            All["strands_many"] = p => p.StrandsMany();
            All["strands_light"] = p => p.StrandsLight();
            All["strands_switch"] = p => p.StrandsSwitch();
            for (int kind = 0; kind < BigTangle.Straps.Kinds; kind++)
            {
                var one = kind;
                All["strands_kind" + one] = p => p.StrandsKind("kind" + one, one, 9.5f, 1.15f, 0);
            }
            All["strands_gpu"] = p => p.StrandsGpu();
            All["strands_balls"] = p => p.StrandsBalls();
            All["strands_ends"] = p => p.StrandsEnds();
            All["strands_signs"] = p => p.StrandsSigns();
            All["strands_state"] = p => p.StrandsState();
            All["strands_bend"] = p => p.StrandsBend();
            All["strands_over"] = p => p.StrandsKind("over", -1, 9.5f, 1.15f, 34);
            All["strands_low"] = p => p.StrandsKind("low", -1, 9.5f, 1.15f, -30);
            All["strands_dusk"] = p => p.StrandsKind("dusk", -1, 20.3f, 1.15f, 0);
            All["strands_night"] = p => p.StrandsKind("night", -1, 23, 1.15f, 0);
        }

        /// <summary>Edges as smooth as in the game: four samples for every pixel.</summary>
        void Smooth()
        {
            cam.targetTexture = null;
            view.Release();
            view.antiAliasing = 4;
            view.Create();
            cam.targetTexture = view;
        }

        static Vector3 On(Strap s, float v = 0) => (Vector3)s.Point(0, v) + Ball.Centre;

        /// <summary>The whole strap closest to a direction from the centre of the ball.</summary>
        static Strap Toward(Vector3 dir)
        {
            Strap best = null;
            foreach (var s in Ball.I.straps.All)
                if (s.on && !s.cut && (best == null || Vector3.Dot((Vector3)s.at, dir) > Vector3.Dot((Vector3)best.at, dir)))
                    best = s;
            return best;
        }

        IEnumerator Strands()
        {
            yield return Fresh();
            Smooth();
            Hour(9.5f);
            var dir = new Vector3(0.25f, -0.45f, -1).normalized;
            var s = Toward(dir);
            var at = On(s);
            var o = (Vector3)s.at;
            foreach (var m in new[] { 30f, 10f, 4f, 2f, 1f, 0.5f })
            {
                var side = Vector3.Cross(o, Vector3.up).normalized;
                var from = at + (o + side * 0.35f).normalized * m;
                from.y = Mathf.Max(from.y, 1.2f);
                Film(from, m > 9 ? Ball.Centre : at, m > 9 ? 50 : 67);
                yield return Wait(0.6f);
                yield return Shot($"st_far_{m:00.0}", false);
            }
        }

        IEnumerator StrandsNear()
        {
            yield return Fresh();
            Smooth();
            Hands.I.enabled = false;
            foreach (var hour in new[] { 9f, 13f, 17.5f, 20.3f, 23f })
            {
                Hour(hour);
                var s = Toward(new Vector3(0.1f, -0.65f, -1).normalized);
                var at = On(s);
                var o = (Vector3)s.at;
                Film(at + o * 1.5f + Vector3.Cross(o, Vector3.up).normalized * 0.4f, at, 67);
                Ball.I.straps.Mark(s, 0.1f, null);
                yield return Wait(0.5f);
                yield return Shot($"st_h{hour:00}_1", false);
                Ball.I.Snip(s, 1.2f, at);
                yield return Wait(0.6f);
                yield return Shot($"st_h{hour:00}_2", false);
                Ball.I.Snip(s, 3, at);
                yield return Wait(1.6f);
                Ball.I.straps.Mark(null, 0, null);
                yield return Wait(0.3f);
                yield return Shot($"st_h{hour:00}_3", false);
                Ball.I.straps.Mark(s, 0.1f, Toward(new Vector3(0.5f, -0.6f, -1).normalized));
                yield return Wait(0.3f);
                yield return Shot($"st_h{hour:00}_4", false);
                yield return Wait(0.1f);
                Film(at + o * 9 - Vector3.up * 2.4f, at, 67);
                Ball.I.straps.Mark(null, 0, Toward(new Vector3(0.5f, -0.6f, -1).normalized));
                yield return Wait(0.5f);
                yield return Shot($"st_h{hour:00}_5", false);
            }
        }

        /// <summary>Through the player's eyes: up to the ball, six bites, a pull, and the next one.</summary>
        IEnumerator StrandsFilm()
        {
            yield return Fresh();
            Smooth();
            Hour(9.5f);
            yield return WalkUp(8, 2.6f, 4);
            Roll("strands", false);
            yield return Wait(0.4f);
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 8 && Hands.I.AimStrap is { cut: false }; k++)
                    yield return Press(true, 0.4f);
                yield return Wait(1.1f);
                yield return Press(false, 0.15f);
                yield return Wait(0.8f);
                yield return Turn(i % 2 == 0 ? 20 : -34, 8, 0.4f);
                yield return Wait(0.3f);
            }
            Cut();
        }

        /// <summary>A whole strap that lies on top at the height at which somebody looks at it at this angle (0: at the height of the eyes, above 0: overhead), and stands before it.</summary>
        Strap Before(int kind, float away, float angle, int nth)
        {
            Strap best = null;
            float bd = 999,
                high = (1.65f + away * Mathf.Sin(angle * Mathf.Deg2Rad) + 0.3f - Ball.Centre.y) / 8.86f;
            foreach (var s in Ball.I.straps.All)
            {
                if (!s.on || s.cut || s.hp < 3 || kind >= 0 && s.kind != kind)
                    continue;
                var off = Mathf.Abs(s.at.y - high) * 40 + (Ball.I.straps.At(s.at * 8.9f) == s ? 0 : 30);
                off += Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(s.at.x, s.at.z) * Mathf.Rad2Deg, 180 + nth * 75)) * 0.04f;
                if (off < bd)
                    (best, bd) = (s, off);
            }
            var at = (Vector3)(best.at * 8.9f) + Ball.Centre;
            var outward = new Vector3(best.at.x, 0, best.at.z).normalized;
            for (float step = 0.2f; step < 4; step += 0.02f)
            { // back until the twine is as far from the eyes as it should be
                P.Place(at + outward * step - Vector3.up * at.y, 0);
                if ((P.Eye - Ball.Centre).magnitude > 8.9f + away && (P.Eye - at).magnitude > away)
                    break;
            }
            Aim(at);
            return best;
        }

        /// <summary>The first cut and the pull of a strap or two, for going through it frame by frame with BT_FPS=60.</summary>
        IEnumerator StrandsKind(string name, int kind, float hour, float away, float angle)
        {
            yield return Fresh();
            Game.Hush = true;
            Smooth();
            Hour(hour);
            S.stats.straps = 9; // no lesson, or only the first strap would do
            bool first = true;
            for (int i = 0; i < 2; i++)
            {
                var s = Before(kind, away, angle, i);
                bool closed = hour > 21; // then nobody may work any more: without the hands
                Hands.I.enabled = !closed;
                if (closed)
                    Ball.I.straps.Mark(s, 0.1f, null);
                yield return Wait(0.6f);
                if (first)
                    Roll(name, false);
                first = false;
                yield return Wait(0.2f);
                for (int k = 0; k < 6 && !s.cut; k++)
                {
                    if (closed)
                        Ball.I.Snip(s, 1.1f, (Vector3)s.Point(0, 0.1f) + Ball.Centre);
                    else
                        yield return Press(true, 0.1f);
                    yield return Wait(0.4f);
                }
                Check(s.cut, $"strap {s.id} of kind {s.kind} gives way");
                yield return Wait(1.4f);
                if (closed)
                {
                    var eye = P.Eye - Ball.Centre;
                    Ball.I.Pull(s, P.Eye + P.Look * 0.3f - P.Up * 0.45f, 0);
                    Ball.I.straps.Mark(Ball.I.straps.At(eye), 0, null);
                }
                else
                    yield return Press(false, 0.1f);
                yield return Wait(0.9f);
            }
            Hands.I.enabled = true;
            Cut();
            Game.Hush = false;
        }

        /// <summary>One strap of every kind, loose, from close by: the halves from the player's side and from aside, a frayed end from the side, from the front and end-on.</summary>
        IEnumerator StrandsEnds()
        {
            yield return Fresh();
            Game.Hush = true;
            Smooth();
            Hour(10);
            for (int kind = 0; kind < 6; kind++)
            {
                var s = Before(kind, 1.15f, kind % 3 * 14 - 8, kind);
                yield return Wait(0.3f);
                Ball.I.Snip(s, 0.45f, (Vector3)s.Point(0, 0.1f) + Ball.Centre, true);
                yield return Wait(1);
                var eye = P.Eye;
                Vector3 cut = (Vector3)s.Point(s.cutV, 0) + Ball.Centre,
                    up = (cut - Ball.Centre).normalized;
                Film(cut + up * 1.05f + (Vector3)s.along * 0.3f, cut, 36);
                yield return Wait(0.2f);
                yield return Shot($"st_ends_{kind}_bitten", false);
                Give();
                Ball.I.Snip(s, 3, default);
                yield return Wait(1.6f);
                yield return Shot($"st_ends_{kind}_eye", false);
                var view = Ball.I.straps.View(s);
                for (int h = 0; h < 2; h++)
                {
                    var (tip, way) = view.End(h);
                    tip += Ball.Centre;
                    var side = Vector3.Cross(way, up).normalized;
                    Film(tip + side * 1.05f + up * 0.35f - way * 0.2f, tip - way * 0.2f, 40);
                    yield return Wait(0.2f);
                    yield return Shot($"st_ends_{kind}_{h}_side", false);
                    Film(tip + way * 1.05f + up * 0.2f, tip, 30);
                    yield return Wait(0.2f);
                    yield return Shot($"st_ends_{kind}_{h}_on", false);
                }
                Give();
            }
            Game.Hush = false;
        }

        /// <summary>What the straps become: little balls in a row, in a heap, from a hand's breadth to across the yard, by day and by night.</summary>
        IEnumerator StrandsBalls()
        {
            yield return Fresh();
            Game.Hush = true;
            Smooth();
            var mid = new Vector3(0, 0.16f, -16);
            for (int k = 0; k < 6; k++)
            {
                int i = k;
                Loose.I.Spawn(Ball.I.straps.All.Find(s => s.kind == i), mid + new Vector3(i * 0.36f - 0.9f, 0, 0), Vector3.zero, false);
                Loose.I.Spawn(Mat.Wool, mid + new Vector3(i * 0.36f - 0.9f, 0, 0.4f), Vector3.zero);
            }
            for (int i = 2; i < 10; i++)
                Loose.I.Spawn((Mat)i, mid + new Vector3(i * 0.36f - 2, 0, 0.8f), Vector3.zero);
            for (int k = 0; k < 90; k++)
            {
                int i = k;
                Loose.I.Spawn(
                    Ball.I.straps.All.Find(s => s.kind == i % 6),
                    mid + new Vector3(Random.Range(-1.2f, 1.2f), 0.3f + i * 0.02f, 2.2f + Random.Range(-0.6f, 0.6f)),
                    Vector3.zero,
                    false
                );
            }
            yield return Wait(2.5f);
            foreach (var hour in new[] { 9.5f, 18.3f, 22f })
            {
                Hour(hour);
                Film(mid + new Vector3(0, 0.75f, -1.1f), mid + new Vector3(0, 0, 0.3f), 60);
                yield return Wait(0.3f);
                yield return Shot($"st_balls_{hour:00}_near", false);
                Film(mid + new Vector3(0.2f, 0.4f, -0.6f), mid, 40);
                yield return Wait(0.1f);
                yield return Shot($"st_balls_{hour:00}_nose", false);
                Film(mid + new Vector3(0, 1.7f, -5), mid + new Vector3(0, 0, 1), 60);
                yield return Wait(0.1f);
                yield return Shot($"st_balls_{hour:00}_far", false);
            }
            Give();
            Game.Hush = false;
        }

        static readonly System.Collections.Generic.List<Vector3> points = new();

        /// <summary>Goes through all strands that are drawn: how tightly the tightest bend is, in strand radii, and how near the twine comes to the eye.</summary>
        static void Bends(ref float tight, ref float near, ref string where)
        {
            var skein = Vector3.zero; // on the little ball it may be bent as tightly as it likes
            foreach (var f in Ball.I.GetComponentsInChildren<MeshFilter>())
                if (f.name == "Ball of twine")
                    skein = f.transform.localPosition;
            foreach (var f in Ball.I.GetComponentsInChildren<MeshFilter>())
            {
                if (f.name != "Strands")
                    continue;
                var m = f.sharedMesh;
                m.GetVertices(points);
                var along = new System.Collections.Generic.List<Vector4>();
                m.GetUVs(0, along);
                var way = new System.Collections.Generic.List<Vector3>();
                m.GetNormals(way);
                int half = Twines.Most * 2,
                    sides = points.Count > 2000 ? StrandJob.Sides : 6,
                    rings = points.Count / half / sides,
                    strands = (int)m.GetIndexCount(0) / ((rings - 1) * sides * 6 + (sides - 2) * 6) / 2;
                for (int i = 0; i < strands * 2; i++)
                for (int r = 2; r < rings - 1; r++)
                {
                    int At(int ring) => (ring * half + i) * sides;
                    var (a, b, c) = (points[At(r - 1)], points[At(r)], points[At(r + 1)]);
                    if (along[At(r)].y <= 0 || (b - skein).sqrMagnitude < 0.05f)
                        continue;
                    near = Mathf.Min(near, (b + Ball.Centre - P.Eye).magnitude);
                    float d = Mathf.Min((b - a).magnitude, (c - b).magnitude),
                        turn = Vector3.Angle(b - a, c - b) * Mathf.Deg2Rad;
                    if (d < 0.02f || turn < 0.01f || d / turn / 0.065f > tight)
                        continue;
                    tight = d / turn / 0.065f;
                    where = $"strand {i / 2}, half {i % 2}, ring {r} of {rings}, {along[At(r)].x:0.00} m, free {along[At(r)].y:0.00}";
                }
            }
        }

        /// <summary>Cuts straps all around the ball and watches every strand in every frame: no bend may be tighter than the twine allows, and none of it may come into the player's face.</summary>
        IEnumerator StrandsBend()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            string[] when = { "bitten", "falling", "hanging", "coming off" };
            var worst = new[] { 99f, 99f, 99f, 99f };
            var close = new[] { 99f, 99f, 99f, 99f };
            for (int i = 0; i < 18; i++)
            {
                var s = Before(-1, 1.15f, i % 3 * 14 - 8, i);
                yield return Wait(0.2f);
                Hands.I.enabled = false;
                for (int step = 0; step < 4; step++)
                {
                    if (step == 0)
                        Ball.I.Snip(s, 1.1f, (Vector3)s.Point(0.2f, 0.1f) + Ball.Centre, i % 2 == 0);
                    if (step == 1)
                        Ball.I.Snip(s, 3, default);
                    if (step == 3)
                        Ball.I.Pull(s, P.Eye + P.Look * 0.3f - P.Up * 0.45f, 0);
                    float tight = 99,
                        near = 99;
                    string where = "";
                    for (
                        float t = 0;
                        t
                            < (
                                step == 0 ? 0.5f
                                : step == 1 ? 1
                                : step == 2 ? 0.3f
                                : 0.45f
                            );
                        t += Time.deltaTime
                    )
                    {
                        yield return null;
                        Bends(ref tight, ref near, ref where);
                    }
                    worst[step] = Mathf.Min(worst[step], tight);
                    close[step] = Mathf.Min(close[step], near);
                    if (tight < 2)
                        Log($"strap {s.id} {when[step]}: bent to {tight:0.0} radii, {where}; {near:0.00} m from the eye");
                    if (tight < 1 && step == 2)
                        yield return Shot("st_bend_" + s.id, false);
                }
                Hands.I.enabled = true;
            }
            for (int i = 0; i < 4; i++)
                Log($"{when[i]}: tightest bend {worst[i]:0.0} radii, {close[i]:0.00} m from the eye");
            Check(Mathf.Min(worst[0], worst[1], worst[2]) > 2, "no strand bends tighter than it is thick");
            Check(Mathf.Min(close[1], close[2]) > 0.55f, "nothing hangs in the face");
            Game.Hush = false;
        }

        /// <summary>What must stay true when straps are worn, grow back or are put back in the middle of a pull.</summary>
        IEnumerator StrandsState()
        {
            yield return Fresh();
            Hour(10);
            yield return WalkUp(0, 2.6f, 4);
            yield return Wait(1);
            var ball = Ball.I;
            var near = new System.Collections.Generic.List<Strap>();
            ball.straps.Near(P.Eye - Ball.Centre, 2.5f, near);

            // worn by the gloves at one place, snipped at another: the wound stays
            var s = near[0];
            ball.Wear(s, 1.1f, On(s, 0.3f));
            yield return Wait(0.3f);
            var (v, u) = (s.cutV, s.cutU);
            int through = s.Through;
            ball.Snip(s, 1, On(s, -0.3f));
            Check(
                s.begun && Mathf.Abs(v - 0.3f) < 0.02f && v == s.cutV && u == s.cutU && s.Through > through,
                $"the wound stays where it was first hurt: {v:0.00}, then {s.cutV:0.00}"
            );

            // put back in the middle of a pull: drawn once, not twice
            s = near[1];
            var kept = ball.straps.Pack();
            ball.Cut(s);
            yield return Wait(1);
            ball.Pull(s, P.Eye, 0);
            yield return Wait(0.1f);
            ball.straps.Unpack(kept);
            int twice = 0;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                yield return null;
                foreach (var x in ball.straps.All)
                    if (x.shown != (ball.straps.View(x) != null))
                        twice++;
            }
            Check(twice == 0, $"every strap is drawn either as strands or as a ribbon ({twice} were not)");

            // pulled and grown back: the same light as if everything were drawn anew
            for (int i = 0; i < ball.straps.All.Count; i += 3)
            {
                ball.Cut(ball.straps.All[i]);
                ball.Pull(ball.straps.All[i], P.Eye, 0);
            }
            yield return Wait(2);
            for (int i = 0; i < ball.straps.All.Count; i += 3)
            {
                var x = ball.straps.All[i];
                x.Mend();
                x.on = true;
                x.grow = 0;
                ball.straps.Touch(x);
            }
            yield return Wait(5);
            var lit = Lit();
            foreach (var x in ball.straps.All)
                ball.straps.Touch(x);
            yield return Wait(1);
            var anew = Lit();
            float off = 0;
            for (int i = 0; i < lit.Count; i++)
                off = Mathf.Max(off, Mathf.Abs(lit[i] - anew[i]));
            Check(lit.Count > 1000 && off < 0.02f, $"after growing back the light is right, at most {off:0.000} off at {lit.Count} places");
        }

        /// <summary>The light on all ribbons.</summary>
        static System.Collections.Generic.List<float> Lit()
        {
            var sum = new System.Collections.Generic.List<float>();
            foreach (var f in Ball.I.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh && f.sharedMesh.name.StartsWith("Straps "))
                {
                    using var data = Mesh.AcquireReadOnlyMeshData(f.sharedMesh);
                    foreach (var x in data[0].GetVertexData<RibbonJob.Vert>())
                        sum.Add(x.normal.w);
                }
            return sum;
        }

        const float Dear = 0.6f, // milliseconds of the main thread that the twine may cost on average, and in the worst frame
            Dearest = 1.2f;
        double mean,
            worst;

        /// <summary>What the twine costs: milliseconds of the main thread in a frame.</summary>
        IEnumerator Measure(string what, float seconds, System.Action<float> each = null)
        {
            using var time = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Straps", 8192);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                each?.Invoke(t);
                yield return null;
            }
            double sum = 0;
            worst = 0;
            for (int i = 0; i < time.Count; i++)
            {
                var ms = time.GetSample(i).Value * 1e-6;
                sum += ms;
                worst = System.Math.Max(worst, ms);
            }
            mean = sum / Mathf.Max(1, time.Count);
            Log($"cost {what}: {mean:0.000} ms on average, {worst:0.000} at most, {time.Count} frames");
        }

        /// <summary>Garbage: many updates in one go, with nothing else in between. each: what happens before every one of them.</summary>
        void Garbage(string what, System.Action<int> each = null)
        {
            var eyes = cam.transform;
            var (at, look) = (eyes.position, eyes.rotation);
            long sum = 0;
            for (int i = 0; i < 200; i++)
            {
                each?.Invoke(i);
                var was = System.GC.GetAllocatedBytesForCurrentThread();
                Ball.I.straps.Update(0.008f);
                sum += System.GC.GetAllocatedBytesForCurrentThread() - was;
            }
            eyes.SetPositionAndRotation(at, look);
            Check(sum == 0, $"no garbage {what}: {sum} bytes in 200 updates");
        }

        /// <summary>The speed of the twine, as a test: six straps that are cut at once and then pulled, standing, walking. The machine may be busy with something else, so every part has three tries.</summary>
        IEnumerator StrandsCost()
        {
            yield return Fresh();
            Hour(10);
            yield return WalkUp(0, 2.8f, 6);
            yield return Wait(1);
            var near = new System.Collections.Generic.List<Strap>();
            void Near()
            {
                Ball.I.straps.Near(P.Eye - Ball.Centre, 3.5f, near);
                near.RemoveRange(6, near.Count - 6);
            }
            var stand = P.Feet;
            void Heal()
            {
                P.Place(stand, 0);
                foreach (var s in near)
                {
                    s.Mend();
                    s.on = true;
                    Ball.I.straps.Touch(s);
                }
            }
            Near();
            Check(near.Count == 6, "six straps in reach");
            var cases = new (string what, float seconds, System.Action begin, System.Action<float> each)[]
            {
                ("standing", 2, null, null),
                (
                    "cutting six at once",
                    1,
                    () =>
                    {
                        Near();
                        foreach (var s in near)
                            Ball.I.Cut(s);
                    },
                    null
                ),
                (
                    "pulling six at once",
                    0.6f,
                    () =>
                    {
                        foreach (var s in near)
                            Ball.I.Pull(s, P.Eye, 0);
                    },
                    null
                ),
                ("walking around the ball", 4, null, t => P.Place(Quaternion.Euler(0, t * 24, 0) * stand, t * 24)),
            };
            var good = new bool[cases.Length];
            for (int go = 0; go < 3; go++)
            {
                for (int i = 0; i < cases.Length; i++)
                {
                    var (what, seconds, begin, each) = cases[i];
                    begin?.Invoke();
                    yield return Measure(what, seconds, each);
                    Idle();
                    good[i] |= mean <= Dear && worst <= Dearest;
                }
                Heal();
                yield return Wait(1.5f);
            }
            for (int i = 0; i < cases.Length; i++)
                Check(good[i], $"{cases[i].what}: at most {Dear} ms on average and {Dearest} ms in the worst frame");

            Garbage("standing");
            var from = cam.transform.position - Ball.Centre;
            Garbage("walking", i => cam.transform.position = Ball.Centre + Quaternion.Euler(0, i * 0.4f, 0) * from);
            Near();
            Garbage("cutting", i =>
            {
                if (i % 10 != 0 || i / 10 >= near.Count)
                    return;
                var s = near[i / 10];
                s.hp = 0;
                s.cut = true;
                Ball.I.straps.Touch(s);
            });
            Garbage("pulling", i =>
            {
                if (i % 10 == 0 && i / 10 < near.Count)
                    Ball.I.straps.Pull(near[i / 10], P.Eye - Ball.Centre, 0.5f);
            });
        }

        /// <summary>What a picture costs the graphics chip, from where the player works and with the nose at the twine: only ribbons, strands the cheap way, as in the game, all of them the dear way.</summary>
        IEnumerator StrandsGpu()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            var one = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            foreach (bool nose in new[] { false, true })
            {
                yield return WalkUp(0, 2.8f, 6);
                if (nose)
                    Film(P.Eye + P.Look * 0.55f, P.Eye + P.Look * 3, 67);
                yield return Wait(0.5f);
                foreach (var (w, h) in new[] { (1600, 900), (3200, 1800) })
                {
                    var big = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                    var line = "";
                    foreach (
                        var (what, flat, deep) in new[] { ("ribbons", true, 0), ("none dear", false, 0), ("as played", false, -1), ("all dear", false, 99) }
                    )
                    {
                        (StrapStage.Flat, StrapStage.Deep) = (flat, deep);
                        cam.targetTexture = big;
                        yield return Wait(0.7f);
                        double best = 99;
                        for (int go = 0; go < 4; go++)
                        {
                            var watch = System.Diagnostics.Stopwatch.StartNew();
                            for (int i = 0; i < 24; i++)
                            {
                                cam.Render();
                                if (i % 4 != 3)
                                    continue;
                                RenderTexture.active = big;
                                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the chip
                                RenderTexture.active = null;
                            }
                            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds / 24);
                        }
                        line += $" {what} {best:0.00},";
                    }
                    (StrapStage.Flat, StrapStage.Deep) = (false, -1);
                    cam.targetTexture = view;
                    Log($"gpu {(nose ? "nose at it" : "standing")} {w}x{h}, ms:{line}");
                    big.Release();
                    Destroy(big);
                }
                Give();
            }
            Destroy(one);
            Game.Hush = false;
        }

        /// <summary>The signs while somebody works: the old line has to be gone, and the new one there, at once, and no line may stay around a strap that is coming off.</summary>
        IEnumerator StrandsSigns()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            yield return WalkUp(8, 2.6f, 4);
            yield return Wait(0.5f);
            float since = 0,
                old = 0,
                fresh = 0;
            Strap was = null;
            bool wasCut = false,
                reached = true;
            int changes = 0,
                wrong = 0;
            for (float t = 0; t < 9; t += Time.deltaTime)
            {
                var aim = Hands.I.Target;
                Controls.Bot.cut = aim is { cut: false } && t % 0.3f < 0.15f;
                Controls.Bot.take = aim is { cut: true } && t % 0.9f > 0.75f;
                yield return null;
                var now = Ball.I.straps.Target ?? Ball.I.straps.Next;
                if (now != was || now != null && now.cut != wasCut)
                    (was, wasCut, since, reached, changes) = (now, now is { cut: true }, 0, false, changes + 1);
                since += Time.deltaTime;
                if (Outline.Around is { on: false })
                    wrong++;
                if (Outline.Around != now && Outline.Around != null)
                    old = Mathf.Max(old, since);
                if (!reached && now != null && Outline.Around == now && Outline.Strength > 0.95f)
                    (reached, fresh) = (true, Mathf.Max(fresh, since));
            }
            Idle();
            Log($"{changes} changes: the old line is gone after {old:0.000} s at most, the new one there after {fresh:0.000} s");
            Check(changes >= 4, "it goes from strap to strap");
            Check(wrong == 0, $"no line around a strap that has gone ({wrong} frames)");
            Check(old <= 0.07f && fresh <= 0.17f, "the signs change at once");
            Game.Hush = false;
        }

        /// <summary>A rocket cuts two dozen straps, the gloves and others pull many from near and far.</summary>
        IEnumerator StrandsMany()
        {
            yield return Fresh();
            Smooth();
            Hour(11);
            Film(Ball.Centre + new Vector3(2, -2, -19), Ball.Centre + new Vector3(0, -1.5f, 0), 55);
            yield return Wait(0.5f);
            Roll("many", false);
            yield return Wait(0.2f);
            var near = new System.Collections.Generic.List<Strap>();
            Ball.I.straps.Near(new Vector3(0, -3.5f, -8), 4.2f, near);
            foreach (var s in near)
                Ball.I.Cut(s);
            yield return Wait(1.5f);
            yield return Shot("st_many_1", false);
            for (int i = 0; i < near.Count; i++)
            {
                Ball.I.Pull(near[i], new Vector3(0, 1.4f, -15), 0);
                if (i > 8)
                    yield return Wait(0.06f);
            }
            yield return Wait(1);
            Cut();
            Film(Ball.Centre + new Vector3(2, -5, -11), Ball.Centre + new Vector3(0, -3.5f, 0), 60);
            Ball.I.Regrow(1);
            yield return Wait(1.5f);
            yield return Shot("st_many_2", false);
            yield return Wait(4);
            yield return Shot("st_many_3", false);
            Check(Ball.I.straps.Left == BigTangle.Straps.Count, "everything has grown back");
        }

        /// <summary>The same on a phone.</summary>
        IEnumerator StrandsLight()
        {
            yield return Fresh();
            Game.Light = true;
            QualitySettings.SetQualityLevel(0, true);
            Hour(9.5f);
            yield return WalkUp(8, 2.6f, 4);
            yield return Wait(0.4f);
            yield return Shot("st_light_1");
            yield return Press(true, 0.8f);
            yield return Wait(0.5f);
            yield return Shot("st_light_2");
            yield return Press(true, 1.2f);
            yield return Wait(1);
            yield return Shot("st_light_3");
            yield return Press(false, 0.2f);
            yield return Shot("st_light_4");
            yield return Measure("light", 2);
            Game.Light = false;
            QualitySettings.SetQualityLevel(2, true);
        }

        /// <summary>The same straps as ribbons and as strands: nobody should find the difference. Then a walk towards the ball, in which nothing may jump.</summary>
        IEnumerator StrandsSwitch()
        {
            yield return Fresh();
            Smooth();
            Hour(10);
            foreach (var m in new[] { 2f, 4f, 7f })
            {
                Film(Ball.Centre + new Vector3(0.1f, -0.5f, -1).normalized * (9 + m), Ball.Centre + new Vector3(0.1f, -0.5f, -1).normalized * 9, 60);
                StrapStage.Flat = true;
                yield return Wait(0.5f);
                yield return Shot($"st_switch_{m}_a", false);
                StrapStage.Flat = false;
                yield return Wait(0.5f);
                yield return Shot($"st_switch_{m}_b", false);
            }
            Roll("switch", false);
            var o = new Vector3(0.1f, -0.55f, -1).normalized;
            yield return Dolly(Ball.Centre + o * 20, Ball.Centre + o * 9, Ball.Centre + o * 10.6f, Ball.Centre + o * 9, 4, 60, 60, false);
            Cut();
        }
    }
}
#endif
