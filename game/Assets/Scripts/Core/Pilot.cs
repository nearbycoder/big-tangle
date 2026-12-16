#if UNITY_EDITOR || BT_DEV
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The test pilot: walks, works and takes pictures without a person. Not part of release builds.
    /// tools/play.sh scenario[,scenario...]   pictures go to build/shots. Scenarios are the methods at the bottom of Pilot.*.cs.
    /// </summary>
    public sealed partial class Pilot : MonoBehaviour
    {
        public static Pilot I;
        public static bool Done;
        public static int Failures;
        public static string Scenarios = "look";
        public static string Dir = "../build/shots";
        public static int Width = 1600,
            Height = 900;
        RenderTexture view,
            panel;
        Camera cam;
        static readonly Dictionary<string, System.Func<Pilot, IEnumerator>> All = new();

        public static void Begin(string scenarios)
        {
            Scenarios = scenarios;
            Done = false;
            Failures = 0;
            SaveFile.Disabled = true;
            var g = new GameObject("Pilot");
            DontDestroyOnLoad(g);
            g.AddComponent<Pilot>();
        }

        IEnumerator Start()
        {
            I = this;
            Directory.CreateDirectory(Dir);
            view = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            panel = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Application.logMessageReceived += Heard;
            foreach (var s in Scenarios.Split(',', System.StringSplitOptions.RemoveEmptyEntries))
            {
                Log("scenario " + s);
                if (!All.TryGetValue(s, out var make))
                {
                    Fail("no scenario " + s);
                    continue;
                }
                Game.Hush = false; // the one before may have wanted silence, or played with fingers
                Controls.Reset();
                var run = make(this);
                while (true)
                {
                    object now;
                    try
                    {
                        if (!run.MoveNext())
                            break;
                        now = run.Current;
                    }
                    catch (System.Exception e)
                    {
                        Fail(s + ": " + e);
                        break;
                    }
                    yield return now;
                }
            }
            Application.logMessageReceived -= Heard;
            Log("finished, failures: " + Failures);
            Done = true;
        }

        void Heard(string text, string stack, LogType type)
        {
            if (type is LogType.Exception or LogType.Error or LogType.Assert)
            {
                Failures++;
                if (Failures < 40)
                    System.Console.WriteLine("[Pilot] HEARD " + type + ": " + text + "\n" + stack.Split('\n')[0]);
            }
        }

        public static void Log(string s) => Debug.Log("[Pilot] " + s);

        public static void Fail(string s)
        {
            Failures++;
            Debug.LogWarning("[Pilot] FAIL " + s);
        }

        public static void Check(bool ok, string what)
        {
            if (ok)
                Log("ok " + what);
            else
                Fail(what);
        }

        // ---- getting around ----------------------------------------------------------------------------------------------------------------
        /// <summary>Starts a game from nothing (or from a prepared save) and waits until it runs.</summary>
        public IEnumerator Fresh(bool play = true)
        {
            Game.Load(play ? Game.Begin.New : Game.Begin.Title);
            yield return null;
            yield return null;
            while (!Game.I || !Game.I.Ready)
                yield return null;
            Hook();
            Controls.BotOn = true;
            Controls.Bot = default;
            Ui.Fade(0, 0.1f);
            yield return Wait(0.5f);
        }

        void Hook()
        {
            cam = Camera.main;
            cam.targetTexture = view;
            var d = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>();
            if (d)
            {
                d.panelSettings = Instantiate(d.panelSettings);
                d.panelSettings.targetTexture = panel;
                d.panelSettings.clearColor = true;
                d.panelSettings.colorClearValue = Color.clear;
            }
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime > 0 ? Time.deltaTime : 1f / Mathf.Max(20, Time.captureFramerate))
                yield return null;
        }

        /// <summary>Takes the camera away from the player and puts it somewhere. Call Give() to hand it back.</summary>
        public void Film(Vector3 from, Vector3 at, float fov = 60)
        {
            Player.I.Frozen = true;
            Game.HideHands = true;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.fieldOfView = fov;
        }

        public void Give()
        {
            Player.I.Frozen = false;
            Game.HideHands = false;
        }

        public static void Hour(float h) => Game.I.Save.clock = (h - 7) / 14 * Game.I.Econ.DaySeconds;

        public IEnumerator Shot(string name, bool ui = true)
        {
            yield return null;
            yield return null;
            var t = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture.active = view;
            t.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            if (ui)
            {
                var u = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                RenderTexture.active = panel;
                u.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                var a = t.GetPixels32();
                var b = u.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    int k = 255 - b[i].a;
                    a[i] = new Color32(
                        (byte)Mathf.Min(255, b[i].r + a[i].r * k / 255),
                        (byte)Mathf.Min(255, b[i].g + a[i].g * k / 255),
                        (byte)Mathf.Min(255, b[i].b + a[i].b * k / 255),
                        255
                    );
                }
                t.SetPixels32(a);
                Destroy(u);
            }
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Dir, name + ".png"), t.EncodeToPNG());
            Destroy(t);
            Log("shot " + name);
        }
    }
}
#endif
