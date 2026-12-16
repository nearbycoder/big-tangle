#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The rules of the signs, one scenario for each: the mark holds still, a loose strap is the one thing that counts, nobody talks about yesterday, everything says the same, and it costs nothing.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterRules()
        {
            All["aims_steady"] = p => p.AimsSteady();
            All["aims_cost"] = p => p.AimsCost();
            All["aims_loose"] = p => p.AimsLoose();
            All["aims_talk"] = p => p.AimsTalk();
            All["aims_rules"] = p => p.AimsRules();
            All["aims_sweep"] = p => p.AimsSweep();
            All["aims_film"] = p => p.AimsFilm();
        }

        /// <summary>The strap that carries the loud line or, from afar, the line that shows the way.</summary>
        static Strap Marked => Ball.I.straps.Target ?? Ball.I.straps.Next;

        /// <summary>Counts how often the mark goes from one strap to another although the first one is still there to be snipped.</summary>
        sealed class Hops
        {
            public int hops,
                back;
            public float time,
                bare;
            public readonly List<string> list = new();
            Strap now,
                before;
            float since;
            bool reached; // it was the target, not just the way to go

            public void Look(float dt)
            {
                var s = Marked;
                time += dt;
                since += dt;
                if (s == null)
                    bare += dt;
                bool had = reached;
                reached = s != null && (Hands.I.Target == s || s == now && reached);
                if (s == null || s == now)
                    return;
                if (now is { on: true, cut: false })
                {
                    hops++;
                    if (s == before && since < 3)
                        back++;
                    list.Add(
                        $"{now.id} ({(had ? "target" : "way")}) to {s.id} ({(reached ? "target" : "way")}) after {since:0.00} s, {Hands.I.TargetAway:0} off, {Mathf.Max(0, new Vector2(P.Eye.x, P.Eye.z).magnitude - 7.5f):0.0} m to go"
                            + (had ? "" : $", {Vector3.Angle(Hands.I.NextAt - P.Eye, P.Look):0} away and {(Hands.I.NextAt - P.Eye).magnitude:0.0} m")
                    );
                }
                before = now;
                now = s;
                since = 0;
            }

            /// <summary>Somewhere else: whatever was marked before does not count.</summary>
            public void Anew()
            {
                now = before = null;
                since = 0;
            }

            public float PerMinute => hops / Mathf.Max(0.1f, time) * 60;
        }

        /// <summary>The head of somebody who thinks they hold still: a few degrees this way and that.</summary>
        static Vector2 Restless(float t, float much, float seed) =>
            new Vector2(Mathf.PerlinNoise(t * 0.8f, seed) - 0.5f, Mathf.PerlinNoise(t * 0.7f, seed + 40) - 0.5f) * (2 * much);

        IEnumerator AimsSteady()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            Hops come = new(),
                push = new(),
                stay = new(),
                along = new();
            int there = 0;
            const int places = 16;
            for (int i = 0; i < places; i++)
            {
                float angle = i * 22.5f + 4;
                Idle();
                var d = Quaternion.Euler(0, angle, 0) * Vector3.back;
                P.Place(d * 15.5f, Quaternion.LookRotation(-d).eulerAngles.y + i * 7 % 13 - 6);
                P.Pitch = -(i * 5 % 16);
                S.stats.straps = 9;
                yield return Wait(0.7f);
                S.stats.straps = i % 2 * 9; // newcomers and others
                come.Anew();
                push.Anew();
                stay.Anew();
                along.Anew();
                bool here = false;
                var was = Vector2.zero;
                for (float t = 0; t < 8; t += Time.deltaTime)
                {
                    var head = Restless(t, 3, i * 3.7f);
                    Controls.Bot.look = head - was;
                    was = head;
                    Controls.Bot.move = t < 3.2f ? Vector2.up : Vector2.zero;
                    yield return null;
                    here |= new Vector2(P.Eye.x, P.Eye.z).magnitude < 7.7f;
                    var part =
                        !here ? come
                        : t < 3.4f ? push
                        : stay;
                    part.Look(Time.deltaTime);
                }
                if (Hands.I.Target != null)
                    there++;
                for (float t = 0; t < 5; t += Time.deltaTime)
                {
                    var head = Restless(t, 3, i * 5.1f + 9);
                    Face(new Vector3(0, P.Eye.y + 0.6f, 0), 2);
                    Controls.Bot.look += (head - was) * 0.5f;
                    was = head;
                    Controls.Bot.move = new Vector2(i % 4 < 2 ? 0.45f : -0.45f, 0.2f);
                    yield return null;
                    along.Look(Time.deltaTime);
                }
                Idle();
            }
            foreach (
                var (h, what) in new[]
                {
                    (come, "walking up"),
                    (push, "there, but the key is still down"),
                    (stay, "standing, the head moves a little"),
                    (along, "walking along the ball"),
                }
            )
            {
                Log($"{what}: {h.hops} hops in {h.time:0} s, {h.PerMinute:0.0} a minute, {h.back} of them straight back, no mark for {h.bare:0.0} s");
                foreach (var l in h.list)
                    Log("    " + l);
            }
            Check(there == places, $"a target at {there} of {places} places");
            // whoever arrives and looks straight at another strap gets that one after a moment, and then it stays
            Check(come.hops < 2 && stay.hops <= places / 4 && stay.back == 0, $"the mark holds still: {come.hops} hops on the way, {stay.hops} while standing");
            Check(along.back == 0, $"and does not flicker along the ball: {along.PerMinute:0.0} changes a minute, {along.back} straight back");
            Game.Hush = false;
        }

        IEnumerator AimsRules()
        {
            yield return AimsSteady();
            yield return AimsLoose();
            yield return AimsTalk();
            yield return AimsSweep();
            yield return MixSigns();
            yield return AimsCost();
        }

        /// <summary>What the signs say that does not fit what the hands would do, or null. The picture at the strap, its word, the list, the mark on the ball and the touch buttons.</summary>
        static string Disagree()
        {
            var h = Hands.I;
            var aim = Hud.I.Part<HudAim>();
            string says = h.Says == Hands.Sign.Snip ? "snip"
                : h.Says == Hands.Sign.Pull ? "pull"
                : "",
                list = Hud.I.Part<HudChore>().Line,
                word = aim.Word;
            if (Ball.I.straps.Target != h.Target)
                return "the chalk is on another strap";
            if (says != "" && !h.AtPrey && aim.Picture != says)
                return $"{says}, but the picture says {aim.Picture}";
            if (says != "" && word != "" && !word.EndsWith(says))
                return $"{says}, but the word is {word}";
            if (says == "" && (word.EndsWith("snip") || word.EndsWith("pull")) && aim.Picture == "")
                return $"nothing to do, but the word is {word}";
            if (Game.I.Chores.Now?.id == "pull" && list != "")
            {
                bool pull = list.StartsWith("It's loose"),
                    snip = list.Contains("nip") && !list.StartsWith("Find");
                if (pull != (says == "pull") || snip != (says == "snip"))
                    return $"{says}, but the list says {list}";
            }
            return null;
        }

        /// <summary>Somebody who clicks on and on although the strap is loose, and later somebody who has understood.</summary>
        IEnumerator AimsLoose()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            int others = 0,
                wrong = 0,
                apart = 0,
                frames = 0,
                clicks = 0,
                nudges = 0;
            var hp = new float[BigTangle.Straps.Count];
            // an extra click or two, ten, or a button that is never let go
            foreach (var (place, way) in new[] { (0f, 0), (115f, 1), (215f, 2), (300f, 1), (60f, 0), (150f, 2) })
            {
                S.stats.straps = way == 1 && place > 200 ? 2 : 0;
                S.choreProgress = 0;
                yield return WalkUp(place, 3.2f, 6);
                var s = Hands.I.Target;
                if (s == null)
                {
                    Fail("no target at " + place);
                    continue;
                }
                for (int i = 0; i < 8 && !s.cut; i++)
                    yield return Press(true, 0.42f);
                Check(s.cut && Hands.I.Target == s, $"[{place}] the strap in hand is loose and the target");
                foreach (var k in Ball.I.straps.All)
                    hp[k.id] = k.hp;
                int before = Hands.I.Nudges;
                var was = Vector2.zero;
                for (float t = 0; t < 4; t += Time.deltaTime)
                {
                    var head = Restless(t, 5, place);
                    Controls.Bot.look = head - was;
                    was = head;
                    bool down =
                        way == 0 ? t < 1 && t % 0.4f < 0.1f
                        : way == 1 ? t % 0.3f < 0.1f
                        : t < 3.5f;
                    if (down && !Controls.Bot.cut)
                        clicks++;
                    Controls.Bot.cut = down;
                    yield return null;
                    frames++;
                    if (Hands.I.Target != s)
                        wrong++;
                    if (Disagree() is { } words && apart++ < 6)
                        Log("not the same: " + words);
                    if (place == 0 && t > 1.2f && t - Time.deltaTime <= 1.2f)
                        yield return Shot("rules_loose");
                }
                Idle();
                nudges += Hands.I.Nudges - before;
                foreach (var k in Ball.I.straps.All)
                    if (k.hp < hp[k.id])
                        others++;
                yield return Press(false, 0.1f);
                yield return Wait(0.6f);
                Check(!s.on, $"[{place}] one press of the other button takes it off");
            }
            Check(others == 0, $"{clicks} clicks too many: {others} other straps were cut");
            Check(nudges == clicks, $"each of them made the sign jump: {nudges}");
            Check(wrong == 0 && apart == 0, $"the loose one was the target in all but {wrong} of {frames} frames, the signs differed in {apart}");

            // after the lessons: a look at another strap is enough, a look away from it gives the loose one back
            S.stats.straps = 9;
            S.choreProgress = 4;
            int good = 0,
                returned = 0,
                patch = 0;
            apart = 0;
            for (int i = 0; i < 6; i++)
            {
                yield return WalkUp(i * 60 + 20, 3.2f, 6);
                var s = Hands.I.Target;
                for (int k = 0; k < 8 && s != null && !s.cut; k++)
                    yield return Press(true, 0.42f);
                yield return Wait(0.7f);
                bool kept = s != null && Hands.I.Target == s;
                var from = P.Look;
                Strap b = null;
                for (float t = 0; t < 2 && b == null; t += Time.deltaTime)
                {
                    Controls.Bot.look = new Vector2(i % 2 == 0 ? 30 : -30, 12) * Time.deltaTime;
                    yield return null;
                    if (Disagree() is { } words && apart++ < 6)
                        Log("not the same: " + words);
                    if (Hands.I.Target is { cut: false } x)
                        b = x;
                }
                Idle();
                yield return Wait(0.3f);
                if (kept && b != null && Hands.I.Seen.strap == b && Hands.I.Target == b)
                    good++;
                if (i == 0)
                    yield return Shot("rules_other");
                for (float t = 0; t < 1.5f; t += Time.deltaTime)
                {
                    Face(P.Eye + from * 2, 3);
                    yield return null;
                }
                Idle();
                if (Hands.I.Target == s)
                    returned++;
                yield return Press(false, 0.1f);
                yield return Wait(0.5f);
                if (s is { on: false })
                    patch++;
            }
            Check(good >= 5, $"a look at another strap makes that one the target: {good} of 6");
            Check(returned >= 5 && patch >= 5, $"looking back, the loose one is it again: {returned}, and comes off: {patch}");
            Check(apart == 0, $"the signs differed in {apart} frames");
            Game.Hush = false;
        }

        /// <summary>Plays the first four straps and looks at every line that Dot says: how long it stays, and whether it is still true.</summary>
        IEnumerator AimsTalk()
        {
            yield return Fresh();
            float longest = 0,
                stale = 0,
                banner = 0;
            var talk = Hud.I.Part<HudTalk>();
            var sign = Hud.I.Part<HudBanner>();
            string line = "";
            float held = 0;
            for (float t = 0; t < 45 && S.stats.straps < 5; t += Time.deltaTime)
            {
                yield return null;
                var h = Hands.I;
                Controls.Bot.move = Vector2.zero;
                Controls.Bot.cut = Controls.Bot.take = false;
                if (talk.Words != line)
                {
                    line = talk.Words;
                    Log($"{t:0.0} s, {S.stats.straps} pulled: {(line == "" ? "(quiet)" : line)}");
                }
                longest = Mathf.Max(longest, talk.Read);
                bool old =
                    line.StartsWith("That one's loose") && h.Says != Hands.Sign.Pull
                    || line.StartsWith("That's one") && S.stats.straps != 1
                    || line.StartsWith("See the marked") && h.Says == Hands.Sign.Pull
                    || line.Contains("Walk up to it") && h.Target != null;
                stale = old ? stale + Time.deltaTime : 0;
                if (stale > 0.5f && stale - Time.deltaTime <= 0.5f)
                    Fail("out of date for half a second: " + line);
                if (h.Target != null && sign.Up)
                    banner += Time.deltaTime;
                held += Time.deltaTime;
                if (h.Target == null)
                {
                    if (h.Next != null)
                    {
                        Face(h.NextAt, 2.2f);
                        Controls.Bot.move = (h.NextAt - P.Eye).magnitude > 2.6f ? Vector2.up : Vector2.zero;
                    }
                    held = 0;
                }
                else if (h.Target.cut)
                    Controls.Bot.take = held > 1.2f;
                else if (held > 0.9f)
                    Controls.Bot.cut = held % 0.45f < 0.1f;
                if (h.Target is { cut: true } && held > 1.6f)
                    held = 0;
            }
            Idle();
            Check(S.stats.straps >= 5, $"{S.stats.straps} straps in the lesson");
            Check(longest < 4.5f, $"no line stays longer than {longest:0.0} s after its last letter");
            Check(banner < 0.6f, $"the sign of the town is gone {banner:0.0} s after the player has arrived");
        }

        /// <summary>Somebody with a rake who holds the button down while the crosshair goes from a strap to bare yarn: the rake follows, whatever straps are near.</summary>
        IEnumerator AimsSweep()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            S.items.Add("rake_1");
            S.stats.straps = 20;
            S.choreProgress = 4;
            float held = 0,
                idle = 0;
            for (int i = 0; i < 6; i++)
            {
                yield return WalkUp(i * 60 + 10, 3.2f, 4);
                var first = Hands.I.Target;
                if (first == null)
                    continue;
                foreach (var s in Ball.I.straps.All) // bare yarn on its right
                    if (
                        s.on
                        && s != first
                        && Vector3.Dot((Vector3)s.at - (Vector3)first.at, P.transform.right) > 0.05f
                        && Vector3.Distance(s.at, first.at) < 0.5f
                    )
                        s.on = false;
                yield return Wait(0.6f);
                for (float t = 0; t < 3; t += Time.deltaTime)
                {
                    Controls.Bot.look = new Vector2(t < 1 ? 26 : Mathf.Sin(t * 5) * 20, Mathf.Cos(t * 4) * 12) * Time.deltaTime;
                    Controls.Bot.move = i % 2 == 0 ? Vector2.zero : new Vector2(0.4f, 0.3f);
                    Controls.Bot.cut = t > 0.2f;
                    Controls.Bot.take = Hands.I.Says == Hands.Sign.Pull;
                    yield return null;
                    var h = Hands.I;
                    bool yarn = h.HasSeen && h.Seen.strap == null && h.Seen.dist < 3 && t > 0.3f;
                    if (!yarn)
                        continue;
                    held += Time.deltaTime;
                    if (!h.Digging && h.Target is not { begun: true })
                        idle += Time.deltaTime;
                }
                Idle();
            }
            Check(held > 2 && idle < held * 0.15f, $"the rake goes on over bare yarn: {held:0.0} s of it, {idle:0.0} s without digging");
            Game.Hush = false;
        }

        /// <summary>A film of the one thing that newcomers get wrong: three clicks too many, a look around, and then the right button. By day and by night.</summary>
        IEnumerator AimsFilm()
        {
            foreach (var (name, hour, place) in new[] { ("rules", 9.5f, 0f), ("rules_night", 20.5f, 250f) })
            {
                yield return Fresh();
                Hour(hour);
                yield return WalkUp(place, 0.1f);
                Roll(name, true);
                for (float t = 0; t < 3.3f; t += Time.deltaTime)
                {
                    Controls.Bot.move = Vector2.up;
                    yield return null;
                }
                Idle();
                yield return Wait(0.5f);
                for (int i = 0; i < 6; i++) // three of them are too many
                    yield return Press(true, 0.5f);
                yield return Turn(14, 4, 0.5f);
                yield return Wait(0.3f);
                yield return Turn(-14, -4, 0.5f);
                yield return Press(true, 0.4f);
                yield return Press(false, 1.2f);
                for (int i = 0; i < 3; i++)
                    yield return Press(true, 0.6f);
                yield return Press(false, 1.4f);
                Cut();
            }
        }

        /// <summary>Milliseconds that choosing the target takes in a frame.</summary>
        IEnumerator CostOf(string what, float seconds, System.Action<float> each)
        {
            using var time = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Choose", 4096);
            using var waste = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 4096);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                each(t);
                yield return null;
            }
            Idle();
            var all = new List<double>();
            double sum = 0;
            for (int i = 0; i < time.Count; i++)
            {
                all.Add(time.GetSample(i).Value * 1e-6);
                sum += all[^1];
            }
            double bytes = 0;
            for (int i = 0; i < waste.Count; i++)
                bytes += waste.GetSample(i).Value;
            all.Sort();
            double At(float part) => all.Count == 0 ? 0 : all[Mathf.Min(all.Count - 1, (int)(all.Count * part))];
            Log(
                $"cost {what}: {sum / Mathf.Max(1, all.Count):0.000} ms on average, {At(0.99f):0.000} in the slowest hundredth, {At(1):0.000} at most, {all.Count} frames, {bytes / Mathf.Max(1, waste.Count):0} bytes of garbage in a frame of the whole game"
            );
            Check(At(0.99f) < 0.3, $"{what}: choosing stays below 0.3 ms");
        }

        IEnumerator AimsCost()
        {
            yield return Fresh();
            Game.Hush = true;
            Hour(10);
            yield return WalkUp(0, 3.4f);
            yield return CostOf("warming up", 1, _ => { });
            yield return CostOf("standing in front of it", 4, _ => { });
            yield return CostOf("looking around", 6, t => Controls.Bot.look = new Vector2(Mathf.Sin(t * 2) * 60, Mathf.Sin(t * 1.3f) * 25) * Time.deltaTime);
            yield return CostOf("walking along it", 6, t =>
            {
                Face(new Vector3(0, 2.2f, 0), 3);
                Controls.Bot.move = new Vector2(0.7f, 0.2f);
            });
            P.Place(new Vector3(-14, 0, -12), 50);
            yield return CostOf("walking in the yard", 8, t => Controls.Bot.move = new Vector2(Mathf.Sin(t), Mathf.Sin(t * 0.7f)));
            yield return WalkUp(90, 3.4f);
            foreach (var s in Ball.I.straps.All)
                if (s.id % 3 == 0 && Vector3.Distance((Vector3)(s.at * 9) + Ball.Centre, P.Eye) < 4)
                    Ball.I.Cut(s);
            yield return CostOf("between loose ones", 5, t => Controls.Bot.look = new Vector2(Mathf.Sin(t * 2) * 40, 0) * Time.deltaTime);
            Game.Hush = false;
        }
    }
}
#endif
