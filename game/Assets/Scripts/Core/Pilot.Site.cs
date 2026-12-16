#if UNITY_EDITOR || BT_PILOT
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Pictures for the website and the README: tools/play.sh site, then tools/pictures.sh.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSite()
        {
            All["site"] = p => p.Site();
            All["cut"] = p => p.CutInHalf();
        }

        IEnumerator Scene(float hour, float cozy, params string[] open)
        {
            Game.Hush = true;
            yield return Fresh();
            Game.I.StopAllCoroutines();
            var s = Game.I.Save;
            foreach (Mat m in System.Enum.GetValues(typeof(Mat)))
                s.knownMats.Add(m.ToString());
            s.ribbons.Add("first");
            foreach (var p in Town.Places)
                s.unlocked.Add(p.unlock ?? p.id);
            for (int i = 0; i < 6; i++)
                s.unlocked.Add("shelf_" + i);
            s.stats.earned = cozy * 9000;
            Knit();
            Hour(hour);
            yield return Wait(1.5f);
        }

        static void Knit()
        {
            foreach (var m in FindObjectsByType<MonoBehaviour>())
                if (m.GetType().Name == "Cozy")
                    m.SendMessage("Restore");
        }

        void OpenUp(Vector3 side, float wide)
        {
            foreach (var s in Ball.I.straps.All)
                if (Vector3.Dot((Vector3)s.at, side.normalized) > wide)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
        }

        IEnumerator Site()
        {
            yield return Scene(18.1f, 0.2f);
            OpenUp(new Vector3(-0.5f, 0.1f, -1), 0.95f);
            Film(new Vector3(-8, 3.2f, -31), new Vector3(-9.5f, 8.3f, 0), 46);
            yield return Shot("site_hero", false);
            Film(new Vector3(0, 3.0f, -33), new Vector3(0, 8.6f, 0), 44);
            yield return Shot("site_trailer", false);
            Hour(10);
            yield return Wait(0.5f);
            Film(new Vector3(6, 6, -30), new Vector3(-2, 7.5f, 0), 50);
            yield return Shot("site_postcard", false);
            Film(new Vector3(-4, 12, -15), new Vector3(0, 8.4f, 0), 60);
            yield return Shot("site_letters", false);
            void Look() => Film(new Vector3(-9.5f, 2.2f, -45), new Vector3(0.5f, 5.6f, -10), 60);
            yield return Scene(10, 0);
            yield return Wait(7);
            Look();
            yield return Shot("site_bare", false);
            Game.I.Save.stats.earned = 9000;
            Knit();
            yield return Wait(3);
            Look();
            yield return Shot("site_cozy", false);
            Hour(16.6f);
            yield return Wait(1);
            Film(new Vector3(-11.5f, 2.2f, -48), new Vector3(0.5f, 6.4f, -10), 54);
            yield return Shot("site_share", false);
        }

        /// <summary>The ball with its front half gone, alone in the picture.</summary>
        IEnumerator CutInHalf()
        {
            yield return Fresh();
            Hour(11);
            var f = Ball.I.field;
            for (int i = 0; i < f.d.Length; i++)
            {
                var p = BallField.Pos(i % BallField.N, i / BallField.N % BallField.N, i / (BallField.N * BallField.N));
                f.d[i] = Mathf.Min(f.d[i], p.z);
            }
            f.AllDirty();
            foreach (var s in Ball.I.straps.All)
                if (s.at.z < 0.02f)
                {
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            yield return Wait(2);
            foreach (var r in FindObjectsByType<Renderer>())
                if (!r.transform.IsChildOf(Ball.I.transform))
                    r.enabled = false;
            RenderSettings.fog = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            Film(Ball.Centre + new Vector3(0, 0, -15), Ball.Centre, 2 * Mathf.Atan(10f / 15) * Mathf.Rad2Deg);
            yield return Shot("site_cut", false);
        }
    }
}
#endif
