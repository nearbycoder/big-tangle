using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BigTangle.EditorTools
{
    /// <summary>Runs the test pilot in play mode without a window: tools/play.sh look,holes</summary>
    public static class PlayTest
    {
        static double started;
        static bool begun;

        [MenuItem("Tools/Big Tangle/Run test pilot")]
        public static void Run()
        {
            Setup.Library();
            EditorSceneManager.OpenScene("Assets/Main.unity");
            started = EditorApplication.timeSinceStartup;
            begun = false;
            EditorApplication.update += Tick;
            Pilot.Dir = Environment.GetEnvironmentVariable("BT_SHOTS") ?? System.IO.Path.GetFullPath("../build/shots");
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if (EditorApplication.isPlaying && !begun && Time.frameCount > 2)
            {
                begun = true;
                var fps = Environment.GetEnvironmentVariable("BT_FPS");
                Time.captureFramerate = fps == null ? 30 : int.Parse(fps);
                AudioListener.volume = 0;
                Pilot.Begin(Environment.GetEnvironmentVariable("BT_SCENARIO") ?? "look");
                return;
            }
            double limit = double.Parse(Environment.GetEnvironmentVariable("BT_LIMIT") ?? "900");
            bool late = EditorApplication.timeSinceStartup - started > limit;
            if (!begun || !Pilot.Done && !late)
                return;
            EditorApplication.update -= Tick;
            if (late && !Pilot.Done)
                Debug.LogWarning("[Pilot] FAIL out of time");
            EditorApplication.ExitPlaymode();
            if (Application.isBatchMode)
                EditorApplication.Exit(Pilot.Failures > 0 || late ? 1 : 0);
        }
    }
}
