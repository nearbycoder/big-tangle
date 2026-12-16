#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    public sealed partial class Pilot
    {
        static Pilot()
        {
            All["look"] = p => p.Look();
            All["work"] = p => p.Work();
            All["holes"] = p => p.Holes();
            All["hands"] = p => p.HandsTour();
            All["places"] = p => p.PlacesTour();
        }

        /// <summary>The ball and the yard at different hours.</summary>
        IEnumerator Look()
        {
            yield return Fresh();
            Hour(10);
            yield return Shot("look_start");
            Film(new Vector3(-9, 5, -26), Ball.Centre);
            yield return Shot("look_ball");
            Film(new Vector3(0, 3, -13.5f), new Vector3(0, 6, 0));
            yield return Shot("look_close");
            Film(new Vector3(2.2f, 2.2f, -11f), new Vector3(1, 4, -6));
            yield return Shot("look_straps");
            Film(new Vector3(0.2f, 1.9f, -7.3f), new Vector3(0.4f, 3.2f, -6), 67);
            yield return Shot("look_nose");
            OpenUp(new Vector3(0.1f, -0.5f, -1), 0.9f);
            yield return Wait(0.3f);
            yield return Shot("look_nose_wool");
            Hour(18.2f);
            Film(new Vector3(-16, 7, -34), new Vector3(4, 7, 0));
            yield return Shot("look_gold");
            Hour(20.9f);
            yield return Shot("look_night");
            Film(new Vector3(-30, 24, -46), new Vector3(2, 4, 0));
            Hour(12);
            yield return Shot("look_air");
        }

        /// <summary>Digs through all layers and looks inside.</summary>
        IEnumerator Holes()
        {
            yield return Fresh();
            Hour(11);
            var from = new Vector3(0, 8.4f, -14);
            var b = Ball.I;
            foreach (var s in b.straps.All)
                if (Vector3.Dot((Vector3)s.at, Vector3.back) > 0.72f)
                {
                    s.on = false;
                    b.straps.Touch(s);
                }
            yield return Wait(0.5f);
            Film(new Vector3(-3, 9, -15), new Vector3(0, 8.4f, -7), 50);
            yield return Shot("hole_wool");
            for (float z = -8.8f; z < -1.2f; z += 0.35f)
            {
                float r = Mathf.Lerp(3.4f, 1.3f, (z + 8.8f) / 7.6f);
                for (int k = 0; k < 7; k++)
                {
                    var a = k / 7f * 6.283f;
                    b.Dig(Ball.Centre + new Vector3(Mathf.Cos(a) * r * 0.6f, Mathf.Sin(a) * r * 0.6f, z), r * 0.62f, 99, 5, from);
                }
                Loose.I.All.Clear();
                yield return null;
            }
            yield return Wait(0.6f);
            Film(new Vector3(-2.4f, 10.2f, -14.5f), new Vector3(0, 8.3f, -4), 55);
            yield return Shot("hole_all");
            Film(new Vector3(-0.5f, 8.6f, -8.2f), new Vector3(1.6f, 8.0f, -4), 70);
            yield return Shot("hole_in");
            Film(new Vector3(0, 8.4f, -5.2f), new Vector3(0.6f, 8.3f, -1), 70);
            yield return Shot("hole_deep");
            Player.I.Place(new Vector3(0, 0, -12.8f), 0);
            Give();
            for (int i = 0; i < 260; i++)
                Loose.I.Spawn((Mat)(i % 10), new Vector3(Random.Range(-5f, 5f), 2 + i * 0.02f, -11 + Random.Range(-1.5f, 1.5f)), Vector3.zero);
            yield return Wait(3);
            Player.I.Pitch = 20;
            yield return Shot("loose");
        }

        /// <summary>Every tool in hand.</summary>
        IEnumerator HandsTour()
        {
            yield return Fresh();
            Hour(10);
            P.Place(new Vector3(-6, 0, -16), 25);
            P.Pitch = 8;
            foreach (
                var n in new[]
                {
                    "shears_1",
                    "shears_2",
                    "shears_3",
                    "shears_4",
                    "rake_1",
                    "rake_2",
                    "rake_3",
                    "rake_4",
                    "grinder_1",
                    "grinder_2",
                    "basket_1",
                    "basket_2",
                    "basket_3",
                    "basket_4",
                    "can_1",
                    "can_2",
                    "rocket_1",
                    "rocket_2",
                    "rocket_3",
                    "pin_1",
                    "mothball_1",
                    "empty_hands",
                }
            )
            {
                if (!Lib.Has(n))
                {
                    Log("no model " + n);
                    continue;
                }
                Hands.Pose = n;
                Hands.PoseSwing = -1;
                S.basket[0] = 8;
                S.basket[1] = 6;
                S.basket[2] = 3;
                yield return Wait(0.6f);
                yield return Shot("hand_" + n, false);
                if (n.StartsWith("shears") || n.StartsWith("rake"))
                    foreach (var (at, tag) in new[] { (0.18f, "_up"), (0.35f, "_hit"), (0.62f, "_pull") })
                    {
                        Hands.PoseSwing = at;
                        yield return null;
                        yield return Shot("hand_" + n + tag, false);
                    }
            }
            Hands.Pose = null;
        }

        IEnumerator PlacesTour()
        {
            yield return Fresh();
            Hour(9.5f);
            foreach (var p in Town.Places)
                Game.I.Save.unlocked.Add(p.unlock ?? p.id);
            yield return Wait(0.3f);
            foreach (var p in Town.Places)
            {
                var f = p.go.transform;
                float d =
                    p.id is "tower" ? 26
                    : p.id is "motel" ? 17
                    : p.id is "striker" ? 8
                    : 12.5f;
                Film(f.position + f.forward * d + f.right * d * 0.35f + Vector3.up * d * 0.35f, f.position + Vector3.up * (p.id == "tower" ? 10 : 2));
                yield return Shot("place_" + p.id, false);
            }
        }
    }
}
#endif
