#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The first two minutes as somebody sees them who has never played: walks up to the ball, presses the buttons and looks around for the next strap.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSnips()
        {
            All["snips"] = p => p.Snips();
            All["snips_film"] = p => p.SnipsFilm();
        }

        /// <summary>Straight at the ball until it stops the player, the way a person does it.</summary>
        IEnumerator WalkUp(float angle, float seconds = 3.2f, float up = 6)
        {
            Idle();
            var d = Quaternion.Euler(0, angle, 0) * Vector3.back;
            P.Place(d * 15.5f, Quaternion.LookRotation(-d).eulerAngles.y);
            P.Pitch = -up;
            yield return Wait(0.6f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Controls.Bot.move = Vector2.up;
                Controls.Bot.look = Vector2.zero;
                yield return null;
            }
            Idle();
            yield return Wait(0.5f);
        }

        IEnumerator Turn(float yaw, float up, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Controls.Bot.look = new Vector2(yaw, up) * (Time.deltaTime / seconds);
                yield return null;
            }
            Idle();
            yield return null;
        }

        IEnumerator Press(bool cut, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Controls.Bot.cut = cut;
                Controls.Bot.take = !cut;
                yield return null;
            }
            Idle();
            yield return null;
        }

        IEnumerator Snips()
        {
            yield return Fresh();
            int k = 0;
            foreach (var (angle, up, hour) in new[] { (0f, 6f, 9f), (115f, 14f, 13f), (215f, 2f, 17.5f), (300f, 18f, 20.3f) })
            {
                Hour(hour);
                var n = "snips_" + ++k;
                yield return WalkUp(angle, 2.1f, up);
                yield return Shot(n + "_a_near");
                yield return WalkUp(angle, 3.2f, up);
                yield return Shot(n + "_b_there");
                for (int i = 0; i < 4; i++)
                {
                    yield return Press(true, 0.42f);
                    yield return Shot($"{n}_c_snip{i + 1}");
                }
                yield return Wait(0.5f);
                yield return Shot(n + "_d_loose");
                yield return Press(false, 0.12f);
                yield return Shot(n + "_e_pull");
                yield return Wait(0.12f);
                yield return Shot(n + "_f_pulled");
                yield return Wait(1.2f);
                yield return Shot(n + "_g_next");
                yield return Turn(22, 4, 0.5f);
                yield return Wait(0.4f);
                yield return Shot(n + "_h_look");
            }
        }

        IEnumerator SnipsFilm()
        {
            yield return Fresh();
            Hour(9.5f);
            yield return WalkUp(0, 0.1f);
            Roll("snips", true);
            for (float t = 0; t < 3.3f; t += Time.deltaTime)
            {
                Controls.Bot.move = Vector2.up;
                yield return null;
            }
            Idle();
            yield return Wait(0.6f);
            for (int i = 0; i < 4; i++)
            {
                yield return Press(true, 1.5f);
                yield return Wait(0.45f);
                yield return Press(false, 0.5f);
                yield return Wait(0.6f);
                yield return Turn(i % 2 == 0 ? 16 : -10, i == 2 ? -9 : 5, 0.5f);
                yield return Wait(0.3f);
            }
            Cut();
        }
    }
}
#endif
