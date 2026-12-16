#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The bite of the shears from the player's eyes: every pair, three directions, three distances. Run it with BT_FPS=60.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterShears()
        {
            for (int pair = 1; pair < 5; pair++)
            {
                var one = pair;
                All["shears_" + one] = p => p.ShearsFilm(new[] { one }, new[] { 0f, 90f, 45f }, new[] { 0.8f, 1.2f, 2.5f });
            }
            for (int pair = 1; pair < 5; pair++)
            {
                var one = pair;
                All["shears_view_" + one] = p => p.ShearsView(one);
            }
            All["shears_yank"] = p => p.ShearsYank(1);
            All["shears_yank_3"] = p => p.ShearsYank(3);
            All["shears_quick"] = p => p.ShearsFilm(new[] { 1, 3 }, new[] { 0f, 90f }, new[] { 1.2f });
            All["shears_rest"] = p => p.ShearsRest();
            All["shears_fx"] = p => p.FxNear();
        }

        /// <summary>Stands in front of a strap that runs as asked on the screen (0: across, 90: up) and looks at it from this far.</summary>
        Strap Face(float angle, float away, int nth = 0)
        {
            Strap best = null;
            var high = (1.75f + away * 0.6f - Ball.Centre.y) / 8.86f; // look up at it, square to the twine
            float bd = 999;
            foreach (var s in Ball.I.straps.All)
            {
                if (!s.on || s.cut || s.hp < 3 || Mathf.Abs(s.at.y - high) > 0.08f)
                    continue;
                var flat = new Vector3(s.at.x, 0, s.at.z).normalized;
                var right = Vector3.Cross(Vector3.up, -flat);
                var up = Vector3.Cross(-(Vector3)s.at, right).normalized;
                var v = Mathf.Atan2(Vector3.Dot((Vector3)s.along, up), Vector3.Dot((Vector3)s.along, right)) * Mathf.Rad2Deg;
                var off = Mathf.Abs(Mathf.DeltaAngle(v * 2, angle * 2)) / 2 + Mathf.Abs(s.at.y - high) * 60 + (Ball.I.straps.At(s.at * 8.9f) == s ? 0 : 60);
                off += Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 180 + nth * 70)) * 0.05f;
                if (off < bd)
                {
                    bd = off;
                    best = s;
                }
            }
            var at = (Vector3)(best.at * 8.86f) + Ball.Centre;
            var outward = new Vector3(best.at.x, 0, best.at.z).normalized;
            float drop = 1.7f - at.y,
                step = Mathf.Sqrt(Mathf.Max(0.16f, away * away - drop * drop));
            P.Place(at + outward * step - Vector3.up * at.y, 0);
            Aim(at);
            Log($"strap {best.id} runs at {angle}, off by {bd:0}, eye {(P.Eye - at).magnitude:0.00}");
            return best;
        }

        void Aim(Vector3 at)
        {
            var d = at - P.Eye;
            P.Place(P.Feet, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            P.Pitch = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg;
        }

        void Pair(int tier)
        {
            S.items.RemoveAll(i => i.StartsWith("shears_"));
            if (tier > 1)
                S.items.Add("shears_" + tier);
        }

        IEnumerator ShearsFilm(int[] pairs, float[] angles, float[] far)
        {
            yield return Fresh();
            Hour(10.5f);
            foreach (var pair in pairs)
            {
                Pair(pair);
                for (int d = 0; d < far.Length; d++)
                {
                    Idle();
                    Face(0, 2, d);
                    yield return Wait(0.6f);
                    Roll($"shears_{pair}_{(int)(far[d] * 10):00}", Env("BT_HUD") != "");
                    foreach (var angle in angles)
                    {
                        Idle();
                        var s = Face(angle, far[d], d);
                        s.hp = 3 + (pair < 3 ? 0 : E.Snip * 3);
                        yield return Wait(0.5f);
                        Aim((Vector3)(s.at * 8.86f) + Ball.Centre);
                        yield return Wait(0.2f);
                        yield return Press(true, 1.75f);
                        yield return Wait(0.45f);
                        yield return Press(false, 0.2f);
                        yield return Wait(0.4f);
                    }
                    Cut();
                }
            }
        }

        /// <summary>
        /// Is the view of the cut free? At the distance where the ball stops the player: straps that run across, up and both ways between, then with the cut
        /// left, right, above and below the crosshair, and high up and low down. Three bites each with the button held down.
        /// </summary>
        IEnumerator ShearsView(int pair)
        {
            yield return Fresh();
            Hour(10.5f);
            Pair(pair);
            Idle();
            Face(0, 2, 0);
            yield return Wait(0.6f);
            Roll("view_" + pair, Env("BT_HUD") != "");
            foreach (
                var (angle, yaw, pitch, far) in new[]
                {
                    (0f, 0f, 0f, 1.15f),
                    (45, 0, 0, 1.15f),
                    (90, 0, 0, 1.15f),
                    (135, 0, 0, 1.15f),
                    (0, 14, 0, 1.15f),
                    (90, 14, 0, 1.15f),
                    (0, -14, 0, 1.15f),
                    (0, 0, 12, 1.15f),
                    (90, 0, -12, 1.15f),
                    (0, 0, 0, 2.4f),
                    (90, 0, 0, -1),
                }
            )
            {
                Idle();
                var s = far > 0 ? Face(angle, far) : Feet();
                s.hp = 3;
                yield return Wait(0.5f);
                Aim((Vector3)s.Point(0, 0) + Ball.Centre);
                var up = P.Pitch + pitch;
                P.Place(P.Feet, P.Yaw + yaw);
                P.Pitch = up;
                yield return Wait(0.3f);
                float nearest = 9,
                    leftmost = 9,
                    off = 9;
                int when = 0;
                var lines = "";
                for (float t = 0; t < 1.3f; t += Time.deltaTime)
                {
                    Controls.Bot.cut = t < 1.2f && s is { on: true, cut: false };
                    var hp = s.hp;
                    yield return null;
                    Spy(pair, ref nearest, ref leftmost, ref when);
                    if (s.hp < hp)
                        lines += $" {frame}";
                }
                off = (P.Eye - (Vector3)s.Point(0, s.cutV) - Ball.Centre).magnitude;
                Check(
                    nearest > 0.25f && leftmost > -0.04f,
                    $"{pair}: strap at {angle}, turned {yaw} {pitch}, {off:0.00} m: joint and glove {nearest:0.00} of the height from the crosshair (frame {when}), {leftmost:0.00} to its right, bites at frames{lines}"
                );
                yield return Wait(0.35f);
                yield return Press(false, 0.2f);
                yield return Wait(0.4f);
            }
            Cut();
        }

        /// <summary>The hand that pulls: one strap alone, ahead, high and low, then six of them as fast as the game allows.</summary>
        IEnumerator ShearsYank(int pair)
        {
            yield return Fresh();
            Hour(10.5f);
            Pair(pair);
            Face(0, 2, 0);
            yield return Wait(0.6f);
            Roll("yank_" + pair, Env("BT_HUD") != "");
            foreach (var angle in new[] { 0f, 90f, 45f, -1 })
            {
                var s = angle < 0 ? Feet() : Face(angle, 1.2f);
                yield return Wait(0.3f);
                Aim((Vector3)s.Point(0, 0) + Ball.Centre);
                Ball.I.Cut(s);
                yield return Wait(0.9f);
                Log($"pull at frame {frame}");
                yield return Press(false, 0.1f);
                yield return Wait(0.9f);
            }
            var mid = Face(0, 1.5f, 1);
            foreach (var k in Ball.I.straps.All)
                if (k.on && (k.at * 9 - mid.at * 9 is var d) && (d.x * d.x + d.y * d.y + d.z * d.z) < 5)
                    Ball.I.Cut(k);
            yield return Wait(1);
            Log($"series at frame {frame}");
            yield return Press(false, 1.3f);
            yield return Wait(0.8f);
            Cut();
        }

        /// <summary>A strap low on the ball, close to the ground, seen from above.</summary>
        Strap Feet()
        {
            Strap best = null;
            foreach (var s in Ball.I.straps.All)
                if (s.on && !s.cut && s.at.y is < -0.82f and > -0.9f && Ball.I.straps.At(s.at * 8.9f) == s && (best == null || s.at.z < best.at.z))
                    best = s;
            var flat = new Vector3(best.at.x, 0, best.at.z).normalized;
            var at = (Vector3)(best.at * 8.86f) + Ball.Centre;
            P.Place(at + flat * 1.7f - Vector3.up * at.y, 0);
            Aim(at);
            return best;
        }

        /// <summary>How near to the crosshair the joint of the shears and the gloves are in the picture, as a share of its height, and how far left the joint is.</summary>
        void Spy(int pair, ref float nearest, ref float leftmost, ref int when)
        {
            var tool = P.Cam.transform.Find("Hands/shears_" + pair);
            if (!tool)
                return;
            foreach (var n in new[] { "blade_l", "hand_r", "hand_l" })
            {
                var part = Lib.Part(tool, n);
                if (!part)
                    continue;
                var q = P.Cam.WorldToViewportPoint(n == "blade_l" ? part.position : part.GetComponentInChildren<Renderer>().bounds.center);
                float x = (q.x - 0.5f) * Width / Height,
                    y = q.y - 0.5f;
                var d = Mathf.Sqrt(x * x + y * y);
                if (d < nearest)
                    when = frame;
                nearest = Mathf.Min(nearest, d);
                if (n == "blade_l" && y > -0.5f)
                    leftmost = Mathf.Min(leftmost, x);
            }
        }

        IEnumerator ShearsRest()
        {
            yield return Fresh();
            Hour(10.5f);
            for (int pair = 1; pair < 5; pair++)
            {
                Pair(pair);
                P.Place(new Vector3(0, 0, -20), 0);
                yield return Wait(1);
                yield return Shot($"rest_{pair}_far", false);
                foreach (var angle in new[] { 0f, 90f, 45f, 135f })
                {
                    Face(angle, 1.2f, pair);
                    yield return Wait(0.8f);
                    yield return Shot($"rest_{pair}_{angle:000}", false);
                }
            }
        }

        /// <summary>Every effect right before the eyes: nothing may cover the picture.</summary>
        IEnumerator FxNear()
        {
            yield return Fresh();
            Hour(15);
            P.Place(new Vector3(0, 0, -30), 160);
            yield return Wait(0.5f);
            Game.HideHands = true;
            Roll("fx_near", false);
            foreach (var d in new[] { 0.35f, 0.7f, 1.5f, 4f })
            {
                var at = P.Eye + P.Look * d;
                Fx.Strands(at, -P.Look, Loose.ColorOf(Mat.Wool, 0), 18);
                yield return Wait(0.8f);
                Fx.Dust(at, -P.Look, new Color(0.9f, 0.75f, 0.5f), 10);
                yield return Wait(0.6f);
                Fx.Snip(at, -P.Look, Ball.I.straps.All[3], false);
                yield return Wait(0.6f);
                Fx.Snip(at, -P.Look, Ball.I.straps.All[3], true);
                yield return Wait(1);
                Fx.Sparks(at, -P.Look, 12);
                Fx.Confetti(at, 12, 3);
                yield return Wait(0.8f);
            }
            Cut();
            Game.HideHands = false;
        }
    }
}
#endif
