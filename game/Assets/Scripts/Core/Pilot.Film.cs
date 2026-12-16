#if UNITY_EDITOR || BT_DEV
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BigTangle
{
    /// <summary>
    /// The film camera. Records what the player (or a free camera) sees straight into video files, and writes down every sound with its time, so
    /// that tools/film.py can mix the sound afterwards, in step with the picture. Run it with BT_FPS=60.
    /// </summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterFilm()
        {
            All["film_test"] = p => p.FilmTest();
        }

        IEnumerator FilmTest()
        {
            yield return Fresh();
            Hour(10);
            P.Place(new Vector3(0, 0, -9.5f), 0);
            yield return Wait(1);
            Roll("test", true);
            yield return Straps(3, 5);
            yield return Gather(2);
            Cut();
        }

        Process ffmpeg;
        Stream pipe;
        StringBuilder heard;
        int frame;
        bool rolling;
        RenderTexture both;
        Material over;
        byte[] buffer;
        int waiting;

        /// <summary>Starts a clip: build/film/name.mp4 and name.csv. ui = with the HUD.</summary>
        void Roll(string name, bool ui)
        {
            var dir = Path.GetFullPath(Path.Combine(Dir, "../film"));
            Directory.CreateDirectory(dir);
            Blind(false);
            both = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            buffer = new byte[Width * Height * 4];
            frame = 0;
            heard = new StringBuilder();
            filmName = Path.Combine(dir, name);
            filmUi = ui;
            ffmpeg = Process.Start(
                new ProcessStartInfo(
                    "ffmpeg",
                    $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Width}x{Height} -r {Time.captureFramerate} -i - -vf vflip -c:v libx264 -preset medium -crf 14 -pix_fmt yuv420p \"{filmName}.mp4\""
                )
                {
                    RedirectStandardInput = true,
                    UseShellExecute = false,
                }
            );
            pipe = ffmpeg.StandardInput.BaseStream;
            rolling = true;
            Sfx.Heard += Hear;
            Log("rolling " + name);
            StartCoroutine(Film());
        }

        string filmName;
        bool filmUi;
        int take;

        void Hear(string clip, float volume, float pitch, Vector3? at)
        {
            var away = at.HasValue ? Vector3.Distance(cam.transform.position, at.Value) : 0;
            var side = at.HasValue ? Vector3.Dot((at.Value - cam.transform.position).normalized, cam.transform.right) : 0;
            heard.AppendLine(
                FormattableString.Invariant($"{frame / (float)Time.captureFramerate:0.000},{clip},{volume:0.000},{pitch:0.000},{away:0.0},{side:0.00}")
            );
        }

        IEnumerator Film()
        {
            int mine = ++take;
            while (rolling && take == mine)
            {
                yield return null;
                if (!rolling || take != mine)
                    break;
                frame++; // the textures hold the last finished frame
                var t = Grab(filmUi);
                var raw = t.GetRawTextureData<byte>();
                raw.CopyTo(buffer);
                pipe.Write(buffer, 0, buffer.Length);
            }
        }

        Texture2D still;

        Texture2D Grab(bool ui)
        {
            if (still && (still.width != Width || still.height != Height))
                Destroy(still); // another scenario changed the size of the screen
            if (!still || still.width != Width || still.height != Height)
                still = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            RenderTexture.active = view;
            if (ui)
            {
                Graphics.Blit(view, both);
                if (!over)
                    over = new Material(Shader.Find("Hidden/BigTangle/Over"));
                Graphics.Blit(panel, both, over);
                RenderTexture.active = both;
            }
            still.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            RenderTexture.active = null;
            return still;
        }

        void Cut()
        {
            rolling = false;
            Sfx.Heard -= Hear;
            pipe.Flush();
            pipe.Close();
            ffmpeg.WaitForExit();
            File.WriteAllText(filmName + ".csv", heard.ToString());
            Log($"cut {Path.GetFileName(filmName)}: {frame} frames");
        }

        /// <summary>A camera move: from one place and target to another, with a soft start and end.</summary>
        IEnumerator Dolly(Vector3 a, Vector3 lookA, Vector3 b, Vector3 lookB, float seconds, float fovA = 50, float fovB = 50, bool soft = true)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                var k = t / seconds;
                if (soft)
                    k = k * k * (3 - 2 * k);
                Film(Vector3.Lerp(a, b, k), Vector3.Lerp(lookA, lookB, k), Mathf.Lerp(fovA, fovB, k));
                yield return null;
            }
        }
    }
}
#endif
