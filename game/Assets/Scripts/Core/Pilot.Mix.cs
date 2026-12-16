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
                last = 0;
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
                if (h.Target == null)
                {
                    on = null;
                    if (h.Next == null)
                    {
                        Controls.Bot.look = new Vector2(50, 0) * Time.deltaTime;
                        continue;
                    }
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
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
                yield return null;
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
            Game.I.Scene = true;
            yield return Settle();
            Check(Ball.I.straps.Target == null && !Outline.Drawn, "nothing is marked during a scene");
            Game.I.Scene = false;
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
                pips = 0;
            var g = new System.Random(3);
            for (int i = 0; i < 14; i++)
            {
                yield return WalkUp((float)g.NextDouble() * 360, 1.6f, (float)g.NextDouble() * 20);
                for (float t = 0; t < 5; t += Time.deltaTime)
                {
                    Controls.Bot.look = new Vector2(Mathf.Sin(t * 1.3f + i) * 14, Mathf.Sin(t * 0.8f) * 7) * Time.deltaTime;
                    Controls.Bot.cut = t % 0.5f < 0.1f && t % 2.5f < 1.7f;
                    Controls.Bot.take = t % 2.5f > 1.9f;
                    yield return null;
                    var h = Hands.I;
                    var s = Ball.I.straps;
                    frames++;
                    if (s.Target != h.Target || s.Next != h.Next || Guide.I.Strap != null && Guide.I.Strap != (h.Target ?? h.Next))
                        apart++;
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
            Check(off < frames / 100, $"the shears go where the chalk is: {off} frames of {frames} not");
            Check(pips == 0, "the crosshair counts the bites that are left");
            Game.Hush = false;
        }
    }
}
#endif
