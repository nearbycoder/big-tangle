#if UNITY_EDITOR || BT_PILOT
using System.Collections;
using System.Linq;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The scenes of the trailer and of the website's clips. BT_FPS=60 tools/play.sh film_run,film_cats   then tools/film.py cut art/trailer.json</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterTrailer()
        {
            All["film_town"] = p => p.FilmTown();
            All["film_run"] = p => p.FilmRun();
            All["film_dig"] = p => p.FilmDig();
            All["film_sell"] = p => p.FilmSell();
            All["film_shop"] = p => p.FilmShop();
            All["film_cats"] = p => p.FilmCats();
            All["film_dillos"] = p => p.FilmDillos();
            All["film_boots"] = p => p.FilmBoots();
            All["film_blast"] = p => p.FilmBlast();
            All["film_snap"] = p => p.FilmSnap();
            All["film_night"] = p => p.FilmNight();
            All["film_deep"] = p => p.FilmDeep();
            All["film_title"] = p => p.FilmTitle();
        }

        /// <summary>Turns the head softly, like a hand on a mouse.</summary>
        void Gaze(Vector3 target, float quick = 7)
        {
            Face(target, 40);
            Controls.Bot.look *= 1 - Mathf.Exp(-quick * Time.deltaTime);
        }

        IEnumerator Gaze(Vector3 target, float seconds, float quick)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Gaze(target, quick);
                yield return null;
            }
            Controls.Bot.look = Vector2.zero;
        }

        void Equip(params string[] ids)
        {
            foreach (var i in ids)
                if (!S.items.Contains(i))
                    S.items.Add(i);
        }

        /// <summary>The HUD as it would be at this point of the game.</summary>
        void Job(string chore, float money, int day, float done = 0)
        {
            S.chore = System.Array.FindIndex(Content.Chores, c => c.id == chore);
            S.choreOpen = true;
            S.choreProgress = done;
            S.money = money;
            S.day = day;
            Bus.ChoreStart(Content.Chores[S.chore]);
        }

        Vector3 At(Strap s) => (Vector3)(s.at * 8.85f) + Ball.Centre;

        IEnumerator FilmTown()
        {
            yield return Scene(7.15f, 0.12f);
            yield return Wait(1);
            Film(new Vector3(-15, 2.2f, -52), new Vector3(0, 8, 0), 40);
            yield return Wait(0.5f);
            Roll("dawn", false);
            yield return Dolly(new Vector3(-17, 2.0f, -53), new Vector3(0, 9, 0), new Vector3(-6, 4.5f, -39), new Vector3(0, 8, 0), 7.5f, 42, 46);
            Cut();
            Hour(9.5f);
            yield return Wait(1);
            Roll("orbit", false);
            for (float t = 0; t < 8; t += Time.deltaTime)
            {
                var a = -2.2f + t * 0.16f;
                Film(new Vector3(Mathf.Cos(a) * 21, 3.2f + t * 0.35f, Mathf.Sin(a) * 21), Ball.Centre + Vector3.up * 0.2f, 52);
                yield return null;
            }
            Cut();
            Hour(18.1f);
            yield return Wait(1);
            Roll("hero", false);
            for (float t = 0; t < 12; t += Time.deltaTime)
            {
                var a = Mathf.Sin(t / 12 * Mathf.PI * 2) * 0.035f;
                var from = Quaternion.Euler(0, a * 57, 0) * new Vector3(-8, 3.2f, -31);
                Film(from, new Vector3(-9.5f, 8.3f, 0), 46);
                yield return null;
            }
            Cut();
            yield return Scene(10, 1);
            yield return Wait(1);
            Roll("cozy", false);
            yield return Dolly(new Vector3(20, 3, -44), new Vector3(4, 4, -10), new Vector3(-12, 4, -42), new Vector3(-8, 5, 0), 6, 55, 55);
            Cut();
        }

        IEnumerator FilmRun()
        {
            yield return Scene(10, 0.1f);
            Job("pull", 0, 1, 3);
            S.stats.straps = 3; // not the first strap, which is always the marked one
            P.Place(new Vector3(0, 0, -9.7f), 0);
            yield return Gaze(Ball.Centre - Vector3.forward * 9, 1.5f, 7); // to where somebody stands who walked up to it
            var front = Ball
                .I.straps.All.Where(s => s.on && At(s).y < 5.2f && At(s).y > 1.2f && s.at.z < -0.3f && Mathf.Abs(s.at.x) < 0.75f)
                .OrderBy(s => s.at.x)
                .ToList();
            var first = front.OrderBy(s => (At(s) - P.Eye).magnitude).First();
            yield return Gaze(At(first), 1.2f, 9);
            Roll("snip", true);
            yield return Gaze(At(first), 0.5f, 9);
            for (float t = 0; t < 4 && !first.cut; t += Time.deltaTime)
            {
                Gaze(At(first));
                Controls.Bot.cut = true;
                yield return null;
            }
            Controls.Bot.cut = false;
            yield return Gaze(At(first), 0.35f, 9);
            Controls.Bot.take = true;
            yield return Gaze(At(first), 0.2f, 9);
            Controls.Bot.take = false;
            yield return Gaze(At(first), 1.4f, 5);
            Cut();
            Equip("gloves_1", "shears_3", "basket_3");
            Job("run", 147, 2, 4);
            foreach (var s in front)
                if (s.on)
                    Ball.I.Cut(s);
            yield return Wait(0.6f);
            Roll("run", true);
            for (float t = 0; t < 11; t += Time.deltaTime)
            {
                Strap best = null;
                float bd = 1e9f;
                foreach (var s in front)
                {
                    if (!s.on)
                        continue;
                    var d = At(s) - P.Eye;
                    var c = d.magnitude + Vector3.Angle(P.Look, d) * 0.06f;
                    if (c < bd)
                    {
                        bd = c;
                        best = s;
                    }
                }
                if (best == null)
                    break;
                Gaze(At(best), 10);
                Controls.Bot.take = Hands.I.AimStrap != null;
                Controls.Bot.move = new Vector2(Mathf.Clamp(At(best).x - P.Feet.x, -1, 1) * 0.7f, bd > 3.6f ? 0.6f : 0);
                yield return null;
            }
            Idle();
            Cut();
        }

        IEnumerator FilmDig()
        {
            yield return Scene(10.5f, 0.1f);
            Job("braid", 1260, 5, 38);
            Equip("rake_1", "rake_2", "rake_3", "rake_4", "shears_4", "basket_4", "gloves_1", "lamp_1", "balloon_2");
            OpenUp(new Vector3(0, -0.45f, -1), 0.86f);
            P.Place(new Vector3(0, 0, -9.0f), 0);
            yield return Gaze(new Vector3(0, 4.2f, -7), 1.2f, 8);
            Roll("dig", true);
            for (float t = 0; t < 10; t += Time.deltaTime)
            {
                var a = t * 2.4f;
                Gaze(new Vector3(Mathf.Cos(a) * 1.3f, 4.4f + Mathf.Sin(a) * 1.0f, -5 + t * 0.2f), 6);
                Controls.Bot.cut = true;
                Controls.Bot.move = new Vector2(0, 0.25f);
                yield return null;
            }
            Idle();
            Cut();
        }

        IEnumerator FilmSell()
        {
            yield return Scene(11, 0.15f);
            Job("hose", 212, 2, 12);
            Equip("basket_3");
            var barn = Town.Find("barn").go.transform;
            var hopper = Lib.Part(barn, "hopper");
            var spot = hopper ? hopper.position : barn.position;
            S.basket[0] = 10;
            S.basket[1] = 25;
            S.basket[2] = 8;
            S.basket[3] = 12;
            var from = spot + (Vector3.zero - spot).normalized * 3.4f;
            from.y = 0;
            P.Place(from, Quaternion.LookRotation(spot - from).eulerAngles.y);
            yield return Gaze(spot + Vector3.up * 1.2f, 1.5f, 8);
            Roll("sell", true);
            yield return Gaze(spot + Vector3.up * 1.2f, 0.6f, 8);
            Controls.Bot.use = true;
            yield return null;
            yield return null;
            Controls.Bot.use = false;
            yield return Gaze(spot + Vector3.up * 1.6f, 5.4f, 3);
            Cut();
        }

        IEnumerator FilmShop()
        {
            yield return Scene(12, 0.2f);
            Job("curios", 640, 3, 1);
            Equip("rake_1", "shears_2");
            Ui.Open(Panel.Shop);
            yield return Wait(0.2f);
            Roll("shop", true);
            yield return Wait(7);
            Cut();
            Ui.Close();
        }

        IEnumerator FilmCats()
        {
            yield return Scene(10, 0.4f);
            Equip("rake_1");
            for (int i = 0; i < 6; i++)
                S.cats[i] = i + 1;
            S.tension = 10;
            yield return null;
            Cats.I.SendMessage("Morning");
            for (float t = 0; t < 45 && Cats.I.All.Count(c => c.OnBall) < 5; t += Time.deltaTime)
                yield return null;
            for (int k = 0; k < 3; k++)
            {
                var c = Cats.I.All[new[] { 0, 5, 2 }[k]];
                Roll("cat_" + k, false);
                Vector3 from = cam.transform.position;
                for (float t = 0; t < 6; t += Time.deltaTime)
                {
                    var n = (c.At - Ball.Centre).normalized;
                    var side = Vector3.Cross(n, Vector3.up).normalized;
                    var want = c.At + n * 2.0f + side * 1.7f + Vector3.up * 0.5f;
                    from = t == 0 ? want : Vector3.Lerp(from, want, 1 - Mathf.Exp(-2.2f * Time.deltaTime));
                    Film(from, c.At + n * 0.25f, 50);
                    yield return null;
                }
                Cut();
            }
        }

        IEnumerator FilmDillos()
        {
            yield return Scene(10, 0.4f);
            for (int i = 0; i < 4; i++)
                S.dillos[i] = 4;
            for (int i = 0; i < 320; i++)
                Loose.I.Spawn((Mat)(i % 4), new Vector3(Random.Range(-7f, 7f), 2 + i * 0.015f, -12 + Random.Range(-2.5f, 2.5f)), Vector3.zero);
            yield return Wait(9);
            for (int k = 0; k < 3; k++)
            {
                var d = Dillos.I.All[k];
                Roll("dillo_" + k, false);
                var from = d.Middle + new Vector3(2.4f, 1.2f, -3.2f);
                for (float t = 0; t < 6; t += Time.deltaTime)
                {
                    from = Vector3.Lerp(from, d.Middle + new Vector3(2.4f, 1.2f, -3.2f), 1 - Mathf.Exp(-2.5f * Time.deltaTime));
                    Film(from, d.Middle, 50);
                    yield return null;
                }
                Cut();
            }
        }

        IEnumerator FilmBoots()
        {
            yield return Scene(16.2f, 0.6f);
            S.stats.earned = 4800;
            S.ribbons.Add("rich");
            Job("top", 388, 4);
            Equip("boots_1", "rake_2", "shears_3", "basket_3", "gloves_1");
            P.Place(new Vector3(1.2f, 0, -9.2f), -6);
            for (float t = 0; t < 3 && !P.BootsOn; t += Time.deltaTime)
            {
                Controls.Bot.boots = t % 0.6f < 0.1f;
                Gaze(Ball.Centre, 9);
                Controls.Bot.move = Vector2.up * 0.6f;
                yield return null;
            }
            Idle();
            yield return Wait(0.8f);
            Check(P.BootsOn, "boots on");
            Roll("boots", true);
            for (float t = 0; t < 13; t += Time.deltaTime)
            {
                var up = Vector3.ProjectOnPlane(Ball.Centre + new Vector3(Mathf.Sin(t * 0.5f) * 3, 30, 6) - P.Body, P.Up).normalized;
                Gaze(P.Eye + up * 4 - P.Up * Mathf.Lerp(1.2f, 0.2f, t / 9), 5);
                Controls.Bot.move = Vector2.up;
                yield return null;
            }
            Idle();
            Cut();
        }

        IEnumerator FilmBlast()
        {
            yield return Scene(15, 0.3f);
            OpenUp(new Vector3(0.1f, -0.1f, -1), 0.93f);
            Film(new Vector3(-7.2f, 2.6f, -13.0f), new Vector3(0, 6.5f, -6), 60);
            var n = new Vector3(0.1f, -0.1f, -1).normalized;
            Rocket.Plant(2, Ball.Centre + n * 8.5f, n);
            Roll("blast", false);
            yield return Dolly(new Vector3(-7.2f, 2.6f, -13.0f), new Vector3(0, 7, -6), new Vector3(-6.4f, 2.8f, -12.6f), new Vector3(0, 7.5f, -6), 7, 60, 57);
            Cut();
        }

        IEnumerator FilmSnap()
        {
            yield return Scene(16.4f, 0.4f);
            Job("snap", 455, 4);
            OpenUp(new Vector3(0, 0, -1), 0.8f);
            for (float z = -8.6f; z < -4; z += 0.6f)
                Ball.I.Dig(Ball.Centre + new Vector3(0, -1, z), 1.6f, 99, 4, new Vector3(0, 4, -14));
            P.Place(new Vector3(-3, 0, -15.5f), 12);
            yield return Gaze(new Vector3(0, 7, 0), 1.5f, 8);
            S.tension = 92;
            Roll("snap", true);
            yield return Gaze(new Vector3(0, 7, 0), 1.2f, 4);
            Tension.I.Begin();
            for (float t = 0; t < 11; t += Time.deltaTime)
            {
                Gaze(new Vector3(Mathf.Sin(t * 0.8f) * 2, 8 + Mathf.Sin(t * 1.3f), 0), 3);
                Controls.Bot.move = new Vector2(0.2f, t < 3 ? -0.5f : 0);
                yield return null;
            }
            Idle();
            Cut();
            yield return Wait(3);
            Film(new Vector3(-15, 5, -22), Ball.Centre, 58);
            Roll("snap_far", false);
            Tension.I.Begin();
            yield return Dolly(new Vector3(-16, 4, -23), Ball.Centre, new Vector3(-8, 7, -24), Ball.Centre, 9, 58, 54);
            Cut();
        }

        IEnumerator FilmNight()
        {
            yield return Scene(20.4f, 0.7f);
            yield return Wait(1);
            Roll("night", false);
            yield return Dolly(new Vector3(-30, 5, -44), new Vector3(-6, 4, -16), new Vector3(-14, 4.5f, -46), new Vector3(4, 6, -10), 8, 50, 50);
            Cut();
            Film(new Vector3(6, 2.2f, -15), new Vector3(0, 6, -6), 55);
            Roll("moths", false);
            yield return Dolly(new Vector3(8, 2.0f, -16), new Vector3(0, 6.5f, -5), new Vector3(5, 2.6f, -14), new Vector3(-1, 7.5f, -5), 7, 55, 52);
            Cut();
        }

        IEnumerator FilmTitle()
        {
            Game.Hush = true;
            yield return Fresh(false);
            yield return Wait(3);
            var d = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>();
            foreach (var b in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(d.rootVisualElement).ToList())
                b.style.visibility = UnityEngine.UIElements.Visibility.Hidden;
            yield return Wait(0.3f);
            Roll("title", true);
            yield return Wait(7);
            Cut();
            yield return Shot("film_title");
        }

        IEnumerator FilmDeep()
        {
            yield return Scene(14, 0.5f);
            var c = Ball.Centre;
            OpenUp(Vector3.back, 0.9f);
            for (float z = -8.8f; z < -1.6f; z += 0.3f)
            {
                float r = Mathf.Lerp(1.9f, 1.15f, (z + 8.8f) / 7.2f);
                Ball.I.Dig(c + new Vector3(Mathf.Sin(z * 1.1f) * 0.35f, Mathf.Cos(z * 0.9f) * 0.25f, z), r, 99, 6, new Vector3(0, 5, -16));
                Loose.I.All.Clear();
            }
            yield return Wait(1.5f);
            Roll("deep", false);
            for (float t = 0; t < 9; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0, 1, t / 9);
                var z = Mathf.Lerp(-13, -3.2f, k);
                Vector3 Path(float q) => c + new Vector3(Mathf.Sin(q * 1.1f) * 0.3f, Mathf.Cos(q * 0.9f) * 0.2f, q);
                Film(Path(z), Path(z + 2.5f), 64);
                yield return null;
            }
            Cut();
        }
    }
}
#endif
