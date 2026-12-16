#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Two minutes of somebody who only follows the signs: walks where they point, clicks slowly, then holds the button, then clicks far too often, pulls, gathers. For going through it frame by frame.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMix()
        {
            All["mix_first"] = p => p.MixFirst(105, 40);
            All["mix_short"] = p => p.MixFirst(24, 4);
            All["mix_hush"] = p => p.MixHush();
            All["mix_signs"] = p => p.MixSigns();
            All["mix_kits"] = p => p.MixKits();
            All["mix_lesson"] = p => p.MixLesson();
        }

        /// <summary>The same pull with everything that can be bought, with a basket that is full, at night on a small machine, and into a panel: one film.</summary>
        IEnumerator MixKits()
        {
            yield return Fresh();
            Game.Hush = true;
            S.stats.straps = 9;
            Hour(10.5f);
            Face(0, 2);
            yield return Wait(0.6f);
            Roll("kits", true);
            foreach (var (shears, gloves, full, light) in new[] { (4, 2, false, false), (3, 1, true, false), (2, 0, false, true) })
            {
                Pair(shears);
                S.items.RemoveAll(i => i.StartsWith("gloves_"));
                for (int g = 1; g <= gloves; g++)
                    S.items.Add("gloves_" + g);
                S.basket[0] = full ? E.BasketSize - 2 : 0;
                for (int i = 1; i < S.basket.Length; i++)
                    S.basket[i] = 0;
                Game.Light = light;
                if (light)
                    Hour(20.5f);
                var s = Face(90, 1.3f, shears);
                Aim((Vector3)s.Point(0, 0) + Ball.Centre);
                yield return Wait(0.5f);
                Log($"shears {shears}, gloves {gloves}, at frame {frame}");
                for (int i = 0; i < 5 && Hands.I.Target is { cut: false }; i++)
                    yield return Press(true, 0.35f);
                yield return Wait(0.5f);
                int had = S.stats.straps;
                yield return Press(false, 0.1f);
                yield return Wait(1.4f);
                Check(S.stats.straps >= had + (gloves >= 2 ? 2 : 1), $"{S.stats.straps - had} straps in one go");
                Check(!full || E.BasketCount == E.BasketSize, "no more than fits");
            }
            // a panel opens while the little balls are in the air
            foreach (var wait in new[] { 0.2f, 0.45f, 0.6f, 0.8f })
            {
                if (Hands.I.Slack == null)
                {
                    Hour(10.5f);
                    var s = Face(0, 1.3f, (int)(wait * 10));
                    Aim((Vector3)s.Point(0, 0) + Ball.Centre);
                    Ball.I.Cut(s);
                    yield return Wait(0.7f);
                }
                yield return Press(false, 0.1f);
                yield return Wait(wait);
                Ui.Open(Panel.Pause);
                yield return Settle();
                Check(!Outline.Drawn, "nothing is marked behind it");
                Ui.Close();
                yield return Wait(1);
            }
            Cut();
            Game.Light = Game.Hush = false;
        }

        IEnumerator MixFirst(float seconds, int straps)
        {
            yield return Fresh();
            var slow = StartCoroutine(RealTime());
            Roll("newcomer", true);
            yield return Wait(1.2f);
            Strap on = null;
            bool cut = false;
            float held = 0,
                gather = 0,
                last = 0,
                lost = 0;
            int done = 0,
                over = 0;
            for (float t = 0; t < seconds && done < straps; t += Time.deltaTime)
            {
                yield return null;
                Controls.Bot.move = default;
                Controls.Bot.cut = Controls.Bot.take = false;
                // nobody holds the mouse quite still
                Controls.Bot.look = new Vector2(Mathf.PerlinNoise(t * 0.9f, 1) - 0.5f, Mathf.PerlinNoise(t * 0.8f, 5) - 0.5f) * (Time.deltaTime * 5);
                if (!Game.Playing)
                    continue;
                var h = Hands.I;
                int way = done % 3; // 0: one click after the other, 1: holds the button, 2: clicks as fast as possible and does not stop in time
                if (S.stats.straps > done)
                {
                    Log($"pulled {on?.id} at {t:0.00}");
                    done = S.stats.straps;
                    gather = 1.3f;
                }
                if ((gather -= Time.deltaTime) > 0)
                {
                    Controls.Bot.take = h.Slack == null && gather < 0.9f;
                    continue;
                }
                if (over > 0)
                {
                    held += Time.deltaTime;
                    if (held > 0.17f)
                    {
                        held = 0;
                        over--;
                    }
                    Controls.Bot.cut = over > 0 && held < 0.07f;
                    if (over == 0)
                        held = -0.5f;
                    continue;
                }
                if (h.Clearing)
                    continue;
                if (h.Target == null)
                {
                    on = null;
                    if (h.Next == null)
                    {
                        if ((lost += Time.deltaTime) > 3)
                            break; // nothing left to snip from here: the list sends everybody to the barn now
                        Controls.Bot.look = new Vector2(50, 0) * Time.deltaTime;
                        continue;
                    }
                    lost = 0;
                    Face(h.NextAt, 2.4f);
                    Controls.Bot.move = (h.NextAt - P.Eye).magnitude > 2.4f ? Vector2.up : Vector2.zero;
                    continue;
                }
                held += Time.deltaTime;
                if (on != h.Target || cut != h.Target.cut)
                {
                    if (on == h.Target && h.Target.cut && way == 2)
                        over = 3;
                    on = h.Target;
                    cut = on.cut;
                    held =
                        over > 0 ? 0.1f
                        : cut ? -0.75f
                        : -0.45f;
                    Log($"{(cut ? "loose" : "target")} {on.id} at {t:0.00}, {h.TargetAway:0} off");
                }
                if (h.TargetAway > 4)
                    Face(h.TargetAt, 3);
                if (held < 0)
                    continue;
                var beat = way == 0 ? 0.6f : 0.19f;
                if (cut)
                    Controls.Bot.take = held % 0.5f < 0.09f;
                else if (way == 1)
                    Controls.Bot.cut = true;
                else
                    Controls.Bot.cut = held % beat < 0.08f;
                last = t;
            }
            Idle();
            yield return Wait(1);
            Log($"{done} straps in {last:0} s, basket {E.BasketCount}");
            Cut();
            StopCoroutine(slow);
        }

        /// <summary>Time for the chalk to fade, also while the clock of the game stands still and when a panel needs a moment to open.</summary>
        static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            for (float t = 0; t < 0.3f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                yield return null; // a frame that took long still counts as one
        }

        /// <summary>Nothing may be marked while the player is not in charge.</summary>
        IEnumerator MixHush()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            yield return WalkUp(0, 3.2f);
            Check(Hands.I.Target != null && Ball.I.straps.Target == Hands.I.Target, "a strap is marked");
            foreach (var panel in new[] { Panel.Shop, Panel.Book, Panel.Pause })
            {
                Ui.Open(panel);
                yield return Settle();
                Check(Ball.I.straps.Target == null && Ball.I.straps.Next == null && !Outline.Drawn, $"nothing is marked behind {panel}");
                Ui.Close();
                yield return Settle();
                Check(Ball.I.straps.Target != null && Outline.Drawn, "and it comes back");
            }
            // a pause in the middle of a bite: it goes on afterwards
            foreach (var frames in new[] { 2, 4, 6 })
            {
                yield return Wait(0.6f);
                var s = Hands.I.Target;
                float hp = s.hp;
                Controls.Bot.cut = true;
                for (int i = 0; i < frames; i++)
                    yield return null;
                Idle();
                Ui.Open(Panel.Pause);
                yield return Settle();
                Ui.Close();
                yield return Settle();
                yield return Wait(0.5f);
                Check(s.hp < hp && Hands.I.Target == s, $"a pause {frames} frames after the press: {hp:0.0} to {s.hp:0.0}");
            }
            Game.I.Scene = true;
            yield return Settle();
            Check(Ball.I.straps.Target == null && !Outline.Drawn, "nothing is marked during a scene");
            Game.I.Scene = false;
            // a full basket and an open barn: the list says sell, and nothing on the ball asks to be snipped until somebody does
            S.choreProgress = 12;
            Game.I.Chores.Finish();
            S.basket[0] = E.BasketSize;
            yield return WalkUp(160, 3.2f);
            yield return Wait(5);
            Check(Guide.I.Errand && Marked == null && Guide.I.Target != null, $"a full basket: {Guide.I.Step}, and no strap is marked (strap {Marked?.id})");
            var free = Hands.I.Seen.strap;
            yield return Press(true, 0.1f);
            yield return Wait(0.5f);
            Check(free != null && free.begun && Hands.I.Target == free, "but whoever presses snips what he looks at");
            yield return Shot("hush_errand");
            yield return Fresh(false);
            yield return Wait(1);
            Check(Ball.I.straps.Target == null && Ball.I.straps.Next == null && !Outline.Drawn, "nothing is marked on the title");
            Game.Hush = false;
        }

        /// <summary>Crosshair, marks on the ball, list, signpost and touch buttons talk about the same strap, frame by frame, while somebody walks, turns, cuts and pulls.</summary>
        IEnumerator MixSigns()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            int frames = 0,
                apart = 0,
                off = 0,
                pips = 0,
                said = 0;
            var bare = new Bare();
            var g = new System.Random(3);
            for (int i = 0; i < 14; i++)
            {
                S.choreProgress = Mathf.Min(S.choreProgress, 5); // the first chore lasts as long as this does
                yield return WalkUp((float)g.NextDouble() * 360, 1.6f, (float)g.NextDouble() * 20);
                bare.Anew();
                for (float t = 0; t < 5; t += Time.deltaTime)
                {
                    Controls.Bot.look = new Vector2(Mathf.Sin(t * 1.3f + i) * 14, Mathf.Sin(t * 0.8f) * 7) * Time.deltaTime;
                    Controls.Bot.cut = t % 0.5f < 0.1f && t % 2.5f < 1.7f;
                    Controls.Bot.take = t % 2.5f > 1.9f;
                    yield return null;
                    var h = Hands.I;
                    var s = Ball.I.straps;
                    frames++;
                    bare.Look(Time.deltaTime);
                    if (s.Target != h.Target || s.Next != h.Next || Guide.I.Strap != null && Guide.I.Strap != (h.Target ?? h.Next))
                        apart++;
                    if (Disagree() is { } words && said++ < 12)
                        Log("not the same: " + words);
                    if (h.Target == null)
                        continue;
                    var v = BigTangle.Straps.Along(h.Target, h.TargetAt - Ball.Centre);
                    var wound = (Vector3)h.Target.Point(0, s.TargetV) + Ball.Centre;
                    if (!h.Target.cut && Mathf.Abs(v - s.TargetV) * h.Target.len * 0.5f > 0.06f && (wound - P.Eye).magnitude < Hands.Reach - 0.5f)
                        off++; // if the wound is farther away than the shears get, they bite where they can
                    if (!h.Target.cut && h.Target.begun && Hands.Bites(h.Target) > 2)
                        pips++;
                }
                Idle();
            }
            Check(apart == 0, $"all signs speak of the same strap in {frames - apart} of {frames} frames");
            Check(said == 0, $"picture, word and list say the same: {said} frames not");
            Check(off < frames / 100, $"the shears go where the chalk is: {off} frames of {frames} not");
            Check(pips == 0, "the crosshair counts the bites that are left");
            Check(bare.longest <= 0.3f, $"something is always marked while a strap is in reach: nothing for {bare.longest:0.00} s at most");
            Game.Hush = false;
            yield return MixLesson();
        }

        /// <summary>For how long nothing is marked although a strap is in reach and before the player's eyes.</summary>
        sealed class Bare
        {
            public float longest,
                now;

            public void Anew() => now = 0;

            public void Look(float dt)
            {
                now = Marked == null && Game.Playing && Game.I.Chores.Now is { id: "pull" } && AtHand() ? now + dt : 0;
                if (now > 0.3f && now - dt <= 0.3f)
                    Log($"nothing is marked: {S.stats.straps} pulled, clearing {Hands.I.Clearing}, at {P.Feet} yaw {P.Yaw:0} pitch {P.Pitch:0}");
                longest = Mathf.Max(longest, now);
            }

            static bool AtHand()
            {
                foreach (var s in Ball.I.straps.All)
                    if (s.on && s.grow >= 1)
                        for (int k = -1; k < 2; k++)
                        {
                            var p = s.Point(0, k * 0.4f);
                            var to = (Vector3)p + Ball.Centre - P.Eye;
                            if (
                                to.magnitude < Hands.Reach - 0.3f
                                && Vector3.Angle(to, P.Look) < 35
                                && Vector3.Dot(to, (Vector3)p) < 0
                                && Ball.I.straps.At(p) == s
                            )
                                return true;
                        }
                return false;
            }
        }

        /// <summary>The first lesson at ten places: from the first look to the pull it is one strap that is marked, whatever the crosshair passes on the way. And after the pull the next one comes at once.</summary>
        IEnumerator MixLesson()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            int jumps = 0,
                pulled = 0;
            float late = 0;
            var bare = new Bare();
            for (int i = 0; i < 10; i++)
            {
                S.choreProgress = 0;
                Idle();
                var d = Quaternion.Euler(0, i * 36 + 4, 0) * Vector3.back;
                P.Place(d * 15.5f, Quaternion.LookRotation(-d).eulerAngles.y + i * 7 % 13 - 6);
                P.Pitch = -(i * 5 % 16);
                S.stats.straps = 1; // the mark comes along first
                yield return Wait(1);
                S.stats.straps = 0;
                bare.Anew();
                Strap one = null;
                var was = Vector2.zero;
                float loose = 0,
                    after = -1;
                for (float t = 0; t < 14 && after < 1.2f; t += Time.deltaTime)
                {
                    var h = Hands.I;
                    Vector3? mark =
                        h.Target != null ? h.TargetAt
                        : h.Next != null ? h.NextAt
                        : null;
                    if (S.stats.straps == 0)
                    { // walks up, looks at what lies around the strap, cuts with pauses, and takes a moment to find the other button
                        var head = Restless(t, t is > 3.6f and < 6 ? 24 : 5, i * 3.7f);
                        if (t is < 3.6f or > 6 && mark is { } to) // towards the mark, more or less
                            Face(to, 0.7f);
                        else
                            Controls.Bot.look = default;
                        Controls.Bot.look += head - was;
                        was = head;
                        Controls.Bot.move = t < 3.4f ? Vector2.up : Vector2.zero;
                        loose = h.Says == Hands.Sign.Pull ? loose + Time.deltaTime : 0;
                        Controls.Bot.cut = t > 6 && loose == 0 && t % 0.6f < 0.1f;
                        Controls.Bot.take = loose > 1;
                    }
                    else
                        Idle();
                    yield return null;
                    bare.Look(Time.deltaTime);
                    var m = Marked;
                    if (S.stats.straps > 0)
                    {
                        if (after < 0)
                        {
                            pulled++;
                            after = 0;
                            if (one is { on: true })
                                Fail($"[{i}] another strap than the marked one came off");
                            one = null;
                        }
                        after += Time.deltaTime;
                        if (one == null && m != null)
                        {
                            one = m;
                            late = Mathf.Max(late, after);
                        }
                        continue;
                    }
                    if (m == null || m == one)
                        continue;
                    if (one != null)
                    {
                        jumps++;
                        Log(
                            $"[{i}] {one.id} to {m.id} after {t:0.0} s, {(h.Target == m ? "target" : "way")}, {Vector3.Angle((Vector3)(one.at * 8.9f) + Ball.Centre - P.Eye, P.Look):0} off, {(one.cut ? "loose" : one.begun ? "begun" : "whole")}"
                        );
                    }
                    one = m;
                }
                Idle();
            }
            Check(pulled == 10, $"{pulled} of 10 first straps came off");
            Check(jumps == 0, $"one strap from the first look to the pull: the mark went to another one {jumps} times");
            Check(late <= 0.25f, $"the next one is marked {late:0.00} s after the pull at the latest");
            Check(bare.longest <= 0.3f, $"and there is always one: nothing for {bare.longest:0.00} s at most");
            // but whoever looks up, until the mark is out of the picture, and stays there means the strap he looks at
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            yield return WalkUp(0);
            var low = Marked;
            P.Pitch = -46;
            yield return Wait(2.2f);
            var seen = Hands.I.Seen.strap;
            Check(
                low != null && seen != null && seen != low && Marked == seen,
                $"a strap nobody can see does not stay marked: {low?.id}, then {Marked?.id}, seen is {seen?.id}"
            );
            // and who is not at the marked one yet and snips what he can reach from there means that
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            P.Place(new Vector3(0, 0, -9.7f), 0);
            yield return Wait(0.5f);
            var told = Marked;
            Strap mine = null;
            foreach (var s in Ball.I.straps.All)
                if (s.on && s != told && At(s).y > 1.2f && (mine == null || (At(s) - P.Eye).sqrMagnitude < (At(mine) - P.Eye).sqrMagnitude))
                    mine = s;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                Face(At(mine), 6);
                yield return null;
            }
            for (float t = 0; t < 3 && !mine.cut; t += Time.deltaTime)
            {
                Face(At(mine), 6);
                Controls.Bot.cut = true;
                yield return null;
            }
            Idle();
            Check(mine.cut, $"who snips a strap in reach before the marked one is in reach snips that one: marked was {told?.id}, snipped {mine.id}");
            Game.Hush = false;
        }
    }
}
#endif
