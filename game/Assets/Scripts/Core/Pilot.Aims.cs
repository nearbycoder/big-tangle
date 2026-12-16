#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Plays like somebody who has never seen the game and counts how often they would have to guess: is there a target, does it hold still, does the press work on it, is there a next one.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterAims()
        {
            All["aims_stand"] = p => p.AimsStand();
            All["aims_look"] = p => p.AimsLook();
            All["aims_work"] = p => p.AimsWork();
            All["aims_first"] = p => p.AimsFirst();
            All["aims_shots"] = p => p.AimsShots();
            All["aims_touch"] = p => p.AimsTouch();
            All["aims_boots"] = p => p.AimsBoots();
            All["aims"] = p => p.AimsAll();
        }

        IEnumerator AimsAll()
        {
            yield return AimsStand();
            yield return AimsLook();
            yield return AimsWork();
        }

        /// <summary>The interface lives by the real clock: for films of it the game must not run faster than that.</summary>
        IEnumerator RealTime()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                yield return null;
                var left = 1000f / Mathf.Max(1, Time.captureFramerate) - clock.ElapsedMilliseconds;
                if (left > 0)
                    System.Threading.Thread.Sleep((int)left);
                clock.Restart();
            }
        }

        static float Gap => (P.Eye - Ball.Centre).magnitude - 8.95f;

        /// <summary>Walks up at eight places and at several pitches, and measures how close the ball lets the eye come, and whether it trembles.</summary>
        IEnumerator AimsStand()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            float least = 9,
                most = 0,
                shake = 0;
            for (int i = 0; i < 8; i++)
            {
                var line = "";
                foreach (var up in new[] { -45f, -20f, 0f, 6f, 25f, 50f })
                {
                    yield return WalkUp(i * 45 + 10, 3.4f, up);
                    float lo = 9,
                        hi = -9;
                    for (float t = 0; t < 0.5f; t += Time.deltaTime)
                    {
                        Controls.Bot.move = Vector2.up;
                        lo = Mathf.Min(lo, Gap);
                        hi = Mathf.Max(hi, Gap);
                        yield return null;
                    }
                    Idle();
                    if (Physics.CheckSphere(P.Body, 0.6f, 1 << Layers.Solid))
                        line += " (solid)";
                    else if (up >= 0)
                    {
                        least = Mathf.Min(least, lo);
                        most = Mathf.Max(most, hi);
                        shake = Mathf.Max(shake, hi - lo);
                    }
                    line += $"  {up:0}: {Gap:0.00} ahead {(Hands.I.HasSeen ? Hands.I.Seen.dist : 0):0.00}";
                }
                Log($"stand at {i * 45 + 10}:{line}");
            }
            Check(least > 0.95f && most < 1.6f, $"the eye stays {least:0.00} to {most:0.00} m from the twine");
            Check(shake < 0.02f, $"and does not tremble: {shake:0.000}");
            // along the ball, pressing into it
            yield return WalkUp(20, 3.4f);
            float a = 9,
                b = 0,
                jerk = 0,
                last = Gap,
                lastV = 0;
            for (float t = 0; t < 5; t += Time.deltaTime)
            {
                Face(new Vector3(0, 1.8f, 0), 12);
                Controls.Bot.move = new Vector2(1, 0.4f);
                yield return null;
                a = Mathf.Min(a, Gap);
                b = Mathf.Max(b, Gap);
                var v = Gap - last;
                jerk = Mathf.Max(jerk, Mathf.Abs(v - lastV));
                last = Gap;
                lastV = v;
            }
            Idle();
            Log($"along the ball: {a:0.00} to {b:0.00}, jerk {jerk:0.000}");
            // a hole that was cut and dug has to let the player in
            yield return WalkUp(0, 3.4f);
            var mid = Quaternion.Euler(0, 0, 0) * new Vector3(0, -0.72f, -0.69f);
            foreach (var s in Ball.I.straps.All)
                if (Vector3.Dot(mid, (Vector3)s.at) > 0.96f || s.at.z < 0 && Mathf.Abs(s.at.x) < 0.22f && s.at.y < -0.7f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            for (int i = 0; i < 10; i++)
                Ball.I.Dig(Ball.Centre + new Vector3(0, -7.2f, -6.4f + i * 0.45f), 1.5f, 20, 5, P.Eye);
            foreach (var down in new[] { -15f, 0f, 10f, 20f, 25f, 30f, 45f })
            {
                yield return WalkUp(0, 4.6f, -down);
                Check(Ball.I.Depth(P.Eye) > 0.5f, $"walks into a hole looking {down:0} down: {Ball.I.Depth(P.Eye):0.00} m deep");
            }
            yield return WalkUp(0, 4.6f, 6);
            yield return Shot("aims_hole");
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                Controls.Bot.move = Vector2.down;
                yield return null;
            }
            Idle();
            Check(Gap > 0.5f, $"and out again: {Gap:0.00}");
            yield return RakedHole();
            // gathering under the ball
            yield return WalkUp(90, 3.4f);
            for (int i = 0; i < 12; i++)
                Loose.I.Spawn(Mat.Twine, new Vector3(-3.6f - i * 0.1f, 0.3f, Mathf.Sin(i) * 1.5f), Vector3.zero);
            yield return Wait(1.5f);
            int had = E.BasketCount;
            yield return Collect(8);
            Check(E.BasketCount - had >= 11, $"gathers from under the ball: {E.BasketCount - had} of 12");
            Game.Hush = false;
        }

        /// <summary>A hole that was dug with the first rake, as narrow as it gets, lets the player in too, whatever he looks at, also half a step beside its middle.</summary>
        IEnumerator RakedHole()
        {
            const float angle = 115;
            var turn = Quaternion.Euler(0, angle, 0);
            yield return WalkUp(angle, 3.4f);
            Hour(9);
            S.stats.straps = 20;
            foreach (var s in Ball.I.straps.All)
                if (Quaternion.Inverse(turn) * (Vector3)s.at is { z: < -0.4f, y: > -0.95f and < -0.45f, x: > -0.17f and < 0.17f })
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            S.items.Add("rake_1");
            float depth = 0;
            for (float t = 0; t < 40 && depth < 2.6f; t += Time.deltaTime)
            {
                // up and down over the mouth of it, always at what is nearest
                Face(turn * new Vector3(Mathf.Sin(t * 1.7f) * 0.35f, 1.35f + Mathf.Sin(t * 2.6f) * 0.75f, -5), 6);
                Controls.Bot.cut = true;
                Controls.Bot.move = Vector2.zero;
                S.tension = 0;
                if (Ball.I.Raycast(turn * new Vector3(0, 1.6f, -9), turn * Vector3.forward, 9, out var far))
                    depth = Ball.I.Depth(far.point);
                if (Hands.I.HasSeen && Hands.I.Seen.dist > 2.6f)
                    Controls.Bot.move = new Vector2(0, 0.5f);
                yield return null;
            }
            Idle();
            S.items.Remove("rake_1");
            Hour(10);
            yield return Shot("aims_raked");
            var deep = "";
            int inside = 0,
                tries = 0;
            foreach (var beside in new[] { 0f, 0.4f, -0.4f })
            foreach (var up in new[] { -30f, -15f, 0f, 6f, 20f })
            {
                Idle();
                P.Place(turn * new Vector3(beside, 0, -13), angle);
                P.Pitch = -up;
                yield return Wait(0.3f);
                for (float t = 0; t < 3.4f; t += Time.deltaTime)
                {
                    Controls.Bot.move = Vector2.up;
                    yield return null;
                }
                Idle();
                var d = Ball.I.Depth(P.Eye);
                tries++;
                if (d > 0.1f)
                    inside++;
                deep += $" {d:0.0}";
            }
            Check(inside == tries, $"walks into a hole that was raked {depth:0.0} m deep, {inside} of {tries} times:{deep}");
        }

        /// <summary>Forty places around the ball from where a person stands: is there a target, and does it hold still while the view turns?</summary>
        IEnumerator AimsLook()
        {
            foreach (var kit in new[] { "", "rake_1" })
            {
                yield return Fresh();
                Game.Hush = true;
                Hour(10);
                S.stats.straps = 3; // the first one has rules of its own, see MixLesson
                if (kit != "")
                    S.items.Add(kit);
                var g = new System.Random(7);
                int there = 0,
                    changes = 0,
                    flips = 0,
                    gone = 0,
                    frames = 0;
                // half of the ball has lost every second strap, as after a while of work
                foreach (var s in Ball.I.straps.All)
                    if (s.at.x > 0 && s.id % 2 == 0)
                    {
                        s.on = false;
                        Ball.I.straps.Touch(s);
                    }
                yield return null;
                for (int i = 0; i < 40; i++)
                {
                    var d = Quaternion.Euler(0, (float)g.NextDouble() * 360, 0) * Vector3.back;
                    P.Place(d * 7.6f, Quaternion.LookRotation(-d).eulerAngles.y + (float)g.NextDouble() * 40 - 20);
                    P.Pitch = (float)g.NextDouble() * 45 - 35;
                    yield return Wait(0.3f);
                    if (Hands.I.Target != null || Hands.I.Digging && kit != "")
                        there++;
                    else
                        Log(
                            $"nothing at {P.Feet} yaw {P.Yaw:0} pitch {P.Pitch:0}, seen {(Hands.I.HasSeen ? Hands.I.Seen.mat + " " + Hands.I.Seen.dist.ToString("0.0") : "-")}, next {Hands.I.Next?.id}"
                        );
                    Strap was = Hands.I.Target,
                        before = null;
                    for (float t = 0; t < 2; t += Time.deltaTime)
                    {
                        Controls.Bot.look = new Vector2(12, Mathf.Sin(t * 3) * 4) * Time.deltaTime;
                        yield return null;
                        frames++;
                        var now = Hands.I.Target;
                        if (now == null)
                            gone++;
                        if (now == was || now == null)
                            continue;
                        changes++;
                        if (now == before)
                            flips++;
                        before = was;
                        was = now;
                    }
                    Idle();
                }
                Check(there >= 38, $"[{kit}] a target at {there} of 40 places");
                Log($"[{kit}] turning slowly for 80 s: {changes} changes, {flips} back and forth, nothing in {gone} of {frames} frames");
                Check(flips <= 6, "the target does not flicker");
            }
            Game.Hush = false;
        }

        /// <summary>On the ball with Velcro boots: the same questions.</summary>
        IEnumerator AimsBoots()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(11);
            S.items.Add("boots_1");
            int there = 0,
                all = 0,
                far = 0;
            foreach (var dir in new[] { new Vector3(0, 0.3f, -1), new Vector3(0.3f, 1, -0.3f), new Vector3(1, 0.5f, 0.4f) })
            {
                yield return Climb(dir.normalized, 18);
                for (int i = 0; i < 8; i++)
                {
                    yield return Turn(45, 0, 0.3f);
                    P.Pitch = i % 2 == 0 ? 20 : 45;
                    yield return Wait(0.3f);
                    all++;
                    if (Hands.I.Target != null)
                        there++;
                    else if (Hands.I.Next != null && (Hands.I.NextAt - P.Eye).magnitude > 8)
                        far++;
                }
                yield return Shot("aims_boots_" + all);
            }
            // a strap that gives way stays the target, also far from the crosshair
            int cut = 0,
                kept = 0;
            foreach (var dir in new[] { new Vector3(0, 0.3f, -1), new Vector3(0.3f, 1, -0.3f), new Vector3(1, 0.5f, 0.4f), new Vector3(-1, 0.2f, 0.2f) })
            {
                yield return Climb(dir.normalized, 18);
                for (int i = 0; i < 6; i++)
                {
                    yield return Turn(60, 0, 0.3f);
                    P.Pitch = i % 2 == 0 ? 25 : 50;
                    yield return Wait(0.4f);
                    if (Hands.I.Target is not { cut: false } s)
                        continue;
                    var off = Vector2.right * (i % 3 * 14); // looks beside it
                    yield return Turn(off.x, 0, 0.2f);
                    for (int k = 0; k < 6 && !s.cut && Hands.I.Target == s; k++)
                        yield return Press(true, 0.42f);
                    if (!s.cut)
                        continue;
                    cut++;
                    bool same = true;
                    for (float t = 0; t < 1.2f; t += Time.deltaTime)
                    {
                        same &= Hands.I.Target == s;
                        yield return null;
                    }
                    if (!same)
                        Log($"lost {s.id}, target {Hands.I.Target?.id}, {(Hands.I.HasSeen ? Hands.I.Seen.mat : Mat.None)}");
                    yield return Press(false, 0.1f);
                    yield return Wait(0.3f);
                    if (same && !s.on)
                        kept++;
                }
            }
            Check(cut > 10 && kept == cut, $"and {kept} of {cut} straps stayed the target when they gave way, and came off");
            Check(there > all * 0.85f && far == 0, $"with boots: a target {there} of {all} times, bad advice {far}");
            Game.Hush = false;
        }

        /// <summary>Sixty straps in a row in one place, with every pair of shears, with and without a rake, only with what the screen says.</summary>
        IEnumerator AimsWork()
        {
            foreach (var kit in new[] { "", "shears_2", "shears_3", "shears_4", "rake_1" })
            {
                yield return Fresh();
                Game.Hush = true;
                Hour(10);
                if (kit != "")
                    S.items.Add(kit);
                int wrong = 0,
                    presses = 0,
                    lost = 0,
                    walks = 0;
                float idle = 0,
                    longest = 0,
                    time = 0;
                yield return WalkUp(30, 3.2f, 4);
                int start = S.stats.straps;
                while (S.stats.straps - start < 60 && time < 240)
                {
                    time += Time.deltaTime;
                    S.clock = 100;
                    S.choreProgress = Mathf.Min(S.choreProgress, 5);
                    S.tension = 0;
                    System.Array.Clear(S.basket, 0, S.basket.Length);
                    if (!Game.Playing)
                    {
                        yield return null;
                        continue;
                    }
                    var h = Hands.I;
                    if (h.Clearing && h.Target == null)
                    {
                        yield return null;
                        continue;
                    }
                    if (h.Target == null || kit == "rake_1" && h.Digging && h.Target is { cut: false })
                    {
                        if (idle < 4 && idle + Time.deltaTime >= 4)
                            Log(
                                $"stuck at {P.Feet} yaw {P.Yaw:0} pitch {P.Pitch:0} gap {Gap:0.00}, next {h.Next?.id} at {h.NextAt}, seen {(h.HasSeen ? h.Seen.mat + " " + h.Seen.strap?.id + " " + h.Seen.dist.ToString("0.0") : "-")}"
                            );
                        idle += Time.deltaTime;
                        longest = Mathf.Max(longest, idle);
                        if (h.Next != null)
                        {
                            var far = (h.NextAt - P.Eye).magnitude;
                            Face(h.NextAt, 8);
                            Controls.Bot.move = far > 2.9f ? Vector2.up : Vector2.zero;
                            walks++;
                        }
                        else
                        {
                            lost++;
                            Face(P.Eye + Quaternion.Euler(0, 40, 0) * P.Forward, 4);
                        }
                        yield return null;
                        Controls.Bot.move = default;
                        continue;
                    }
                    Idle();
                    if (idle > 0)
                    {
                        idle = 0;
                        yield return Wait(0.1f); // the view comes to rest
                        continue;
                    }
                    if (h.Target.cut)
                    {
                        var t = h.Target;
                        int n = S.stats.straps;
                        Controls.Bot.take = true;
                        yield return null;
                        yield return null;
                        Controls.Bot.take = false;
                        yield return Wait(0.2f);
                        presses++;
                        if (t.on || S.stats.straps == n)
                        {
                            wrong++;
                            Log(
                                $"pulled at {t.id}, and it stayed: on {t.on}, {S.stats.straps - n} others came off, target now {h.Target?.id}, says {h.Says}, {(h.TargetAt - P.Eye).magnitude:0.00} m"
                            );
                        }
                    }
                    else
                    {
                        var t = h.Target;
                        var hp = t.hp;
                        var under = h.Seen.strap; // a press right on another one may mean that one
                        var hp2 = under != null && !under.cut ? under.hp : 0;
                        float far = (h.TargetAt - P.Eye).magnitude,
                            away = h.TargetAway;
                        Controls.Bot.cut = true;
                        yield return null;
                        Controls.Bot.cut = false;
                        yield return Wait(0.4f);
                        presses++;
                        if (t.hp >= hp && !(under != null && under.hp < hp2))
                        {
                            wrong++;
                            Log(
                                $"pressed on {t.id} at {far:0.00} m, {away:0} off, nothing happened, target now {h.Target?.id}, speed {P.Velocity.magnitude:0.0}, far {(h.TargetAt - P.Eye).magnitude:0.00}, swing on {h.Seen.strap?.id}"
                            );
                        }
                    }
                }
                Idle();
                int got = S.stats.straps - start;
                Check(got >= 60, $"[{kit}] {got} straps in {time:0} s");
                Check(wrong == 0, $"[{kit}] {wrong} of {presses} presses did not work on what was marked");
                Check(lost < 10, $"[{kit}] no advice in {lost} frames, {walks} frames of walking, longest without a target {longest:0.0} s");
                yield return Shot("aims_work_" + kit);
            }
            Game.Hush = false;
        }

        /// <summary>The first minute from the gate, the way the signs tell it. A film.</summary>
        IEnumerator AimsFirst()
        {
            Width = 1280;
            Height = 720;
            yield return Fresh();
            var slow = StartCoroutine(RealTime());
            Roll("first", true);
            yield return Wait(1);
            int shots = 0;
            float held = 0;
            bool cut = false;
            for (float t = 0; t < 40 && S.stats.straps < 5; t += Time.deltaTime)
            {
                var h = Hands.I;
                Controls.Bot.move = default;
                if (h.Target == null && h.Next != null)
                {
                    Face(h.NextAt, 2.2f);
                    Controls.Bot.move = (h.NextAt - P.Eye).magnitude > 3f ? Vector2.up : Vector2.zero;
                    Controls.Bot.cut = Controls.Bot.take = false;
                    held = -0.7f;
                }
                else if (h.Target != null)
                {
                    held += Time.deltaTime;
                    if (cut != h.Target.cut)
                    {
                        cut = h.Target.cut;
                        held = cut ? -1.1f : -0.4f;
                    }
                    Controls.Bot.cut = !cut && held > 0 && held % 0.5f < 0.1f;
                    Controls.Bot.take = cut && held > 0 && held < 0.1f;
                }
                if (t > shots * 1.5f && shots < 16)
                    Log(
                        $"t {t:0.0} clock {Time.unscaledTime:0.0} step {Time.unscaledDeltaTime:0.000} target {h.Target?.id} next {h.Next?.id} | {Guide.I.Step} | {string.Join(" ", S.barked)}"
                    );
                if (t > shots * 1.5f)
                    shots++;
                yield return null;
            }
            Idle();
            yield return Wait(1);
            Cut();
            StopCoroutine(slow);
            Width = 1600;
            Height = 900;
        }

        /// <summary>The signs up close: whole, bitten, loose, off to the side, over bright and dark, with nothing left.</summary>
        IEnumerator AimsShots()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(9.5f);
            yield return Wait(4.5f);
            yield return Shot("aims_gate");
            yield return WalkUp(0, 1.2f);
            yield return Shot("aims_coming");
            yield return WalkUp(0, 3.2f);
            yield return Shot("aims_whole");
            for (int i = 1; i <= 3; i++)
            {
                yield return Press(true, 0.07f);
                yield return Wait(0.13f);
                yield return Shot("aims_bite" + i);
                yield return Wait(0.3f);
                yield return Shot("aims_bitten" + i);
            }
            yield return Press(false, 0.1f);
            yield return Wait(0.8f);
            yield return Shot("aims_after");
            foreach (var s in Ball.I.straps.All)
                if (Vector3.Distance((Vector3)(s.at * 9) + Ball.Centre, P.Eye + P.Look * 1.4f) < 2.2f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            yield return Wait(0.6f);
            yield return Shot("aims_aside");
            Log($"aside: target {Hands.I.Target?.id} away {Hands.I.TargetAway:0} next {Hands.I.Next?.id}");
            yield return Turn(180, 0, 0.6f);
            yield return Wait(0.8f);
            yield return Shot("aims_behind");
            yield return Turn(180, 0, 0.6f);
            foreach (var s in Ball.I.straps.All)
                if (Vector3.Distance((Vector3)(s.at * 9) + Ball.Centre, P.Eye) < 5.2f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            yield return Wait(0.8f);
            yield return Shot("aims_bare");
            Log($"bare: target {Hands.I.Target?.id} next {Hands.I.Next?.id}");
            S.items.Add("rake_1");
            yield return Wait(0.5f);
            yield return Shot("aims_rake");
            foreach (var (angle, hour) in new[] { (115f, 13f), (215f, 17.8f), (300f, 20.4f) })
            {
                Hour(hour);
                yield return WalkUp(angle, 3.2f, 12);
                yield return Shot("aims_at_" + angle + "_whole");
                if (Hands.I.Target == null)
                    continue;
                Ball.I.Cut(Hands.I.Target);
                yield return Wait(0.6f);
                yield return Shot("aims_at_" + angle + "_loose");
            }
            Game.Hush = false;
        }

        /// <summary>The same on a phone.</summary>
        IEnumerator AimsTouch()
        {
            yield return Fresh();
            Game.Hush = true;
            var set = UnityEngine.InputSystem.InputSystem.settings;
            set.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            glass = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
            yield return Resize(2340, 1080);
            yield return WalkUp(0, 1.6f);
            Controls.BotOn = false;
            var mid = new Vector2(HudFrame.W * 0.5f, HudFrame.H * 0.5f);
            Finger(1, UnityEngine.InputSystem.TouchPhase.Began, mid);
            yield return Wait(0.2f);
            Finger(1, UnityEngine.InputSystem.TouchPhase.Ended, mid);
            yield return Wait(0.5f);
            yield return Shot("aims_touch_coming");
            P.Place(new Vector3(0, 0, -7.6f), 0);
            P.Pitch = -8;
            yield return Wait(0.6f);
            yield return Shot("aims_touch_whole");
            if (Hands.I.Target != null)
                Ball.I.Cut(Hands.I.Target);
            yield return Wait(0.6f);
            yield return Shot("aims_touch_loose");
            Apart("phone");
            UnityEngine.InputSystem.InputSystem.RemoveDevice(glass);
            Game.Hush = false;
            yield return Resize(1600, 900);
        }
    }
}
#endif
