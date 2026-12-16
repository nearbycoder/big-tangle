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
