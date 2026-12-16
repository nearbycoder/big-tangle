#if UNITY_EDITOR || BT_DEV
using System.Collections;
using Unity.Profiling;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Looks at the twine: from far to very near, at all hours, while it is cut and while it comes off.</summary>
    public sealed partial class Pilot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterStrands()
        {
            All["strands"] = p => p.Strands();
            All["strands_near"] = p => p.StrandsNear();
            All["strands_film"] = p => p.StrandsFilm();
            All["strands_cost"] = p => p.StrandsCost();
            All["strands_many"] = p => p.StrandsMany();
            All["strands_light"] = p => p.StrandsLight();
            All["strands_switch"] = p => p.StrandsSwitch();
        }

        /// <summary>Edges as smooth as in the game: four samples for every pixel.</summary>
        void Smooth()
        {
            cam.targetTexture = null;
            view.Release();
            view.antiAliasing = 4;
            view.Create();
            cam.targetTexture = view;
        }

        static Vector3 On(Strap s, float v = 0) => (Vector3)s.Point(0, v) + Ball.Centre;

        /// <summary>The whole strap closest to a direction from the centre of the ball.</summary>
        static Strap Toward(Vector3 dir)
        {
            Strap best = null;
            foreach (var s in Ball.I.straps.All)
                if (s.on && !s.cut && (best == null || Vector3.Dot((Vector3)s.at, dir) > Vector3.Dot((Vector3)best.at, dir)))
                    best = s;
            return best;
        }

        IEnumerator Strands()
        {
            yield return Fresh();
            Smooth();
            Hour(9.5f);
            var dir = new Vector3(0.25f, -0.45f, -1).normalized;
            var s = Toward(dir);
            var at = On(s);
            var o = (Vector3)s.at;
            foreach (var m in new[] { 30f, 10f, 4f, 2f, 1f, 0.5f })
            {
                var side = Vector3.Cross(o, Vector3.up).normalized;
                var from = at + (o + side * 0.35f).normalized * m;
                from.y = Mathf.Max(from.y, 1.2f);
                Film(from, m > 9 ? Ball.Centre : at, m > 9 ? 50 : 67);
                yield return Wait(0.6f);
                yield return Shot($"st_far_{m:00.0}", false);
            }
        }

        IEnumerator StrandsNear()
        {
            yield return Fresh();
            Smooth();
            Hands.I.enabled = false;
            foreach (var hour in new[] { 9f, 13f, 17.5f, 20.3f, 23f })
            {
                Hour(hour);
                var s = Toward(new Vector3(0.1f, -0.65f, -1).normalized);
                var at = On(s);
                var o = (Vector3)s.at;
                Film(at + o * 1.5f + Vector3.Cross(o, Vector3.up).normalized * 0.4f, at, 67);
                Ball.I.straps.Mark(s, 0.1f, null);
                yield return Wait(0.5f);
                yield return Shot($"st_h{hour:00}_1", false);
                Ball.I.Snip(s, 1.2f, at);
                yield return Wait(0.6f);
                yield return Shot($"st_h{hour:00}_2", false);
                Ball.I.Snip(s, 3, at);
                yield return Wait(1.6f);
                Ball.I.straps.Mark(null, 0, null);
                yield return Wait(0.3f);
                yield return Shot($"st_h{hour:00}_3", false);
                Ball.I.straps.Mark(s, 0.1f, Toward(new Vector3(0.5f, -0.6f, -1).normalized));
                yield return Wait(0.3f);
                yield return Shot($"st_h{hour:00}_4", false);
                yield return Wait(0.1f);
                Film(at + o * 9 - Vector3.up * 2.4f, at, 67);
                Ball.I.straps.Mark(null, 0, Toward(new Vector3(0.5f, -0.6f, -1).normalized));
                yield return Wait(0.5f);
                yield return Shot($"st_h{hour:00}_5", false);
            }
        }

        /// <summary>Through the player's eyes: up to the ball, six bites, a pull, and the next one.</summary>
        IEnumerator StrandsFilm()
        {
            yield return Fresh();
            Smooth();
            Hour(9.5f);
            yield return WalkUp(8, 2.6f, 4);
            Roll("strands", false);
            yield return Wait(0.4f);
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 8 && Hands.I.AimStrap is { cut: false }; k++)
                    yield return Press(true, 0.4f);
                yield return Wait(1.1f);
                yield return Press(false, 0.15f);
                yield return Wait(0.8f);
                yield return Turn(i % 2 == 0 ? 20 : -34, 8, 0.4f);
                yield return Wait(0.3f);
            }
            Cut();
        }

        /// <summary>What the twine costs: milliseconds of the main thread and bytes of garbage in a frame.</summary>
        IEnumerator Measure(string what, float seconds, System.Action<float> each = null)
        {
            using var time = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Straps", 1024);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                each?.Invoke(t);
                yield return null;
            }
            double sum = 0,
                most = 0;
            for (int i = 0; i < time.Count; i++)
            {
                var ms = time.GetSample(i).Value * 1e-6;
                sum += ms;
                most = System.Math.Max(most, ms);
            }
            Log($"cost {what}: {sum / Mathf.Max(1, time.Count):0.000} ms on average, {most:0.000} at most, {time.Count} frames");
        }

        /// <summary>Garbage: many updates in one go, with nothing else in between.</summary>
        static void Garbage(string what)
        {
            var was = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
                Ball.I.straps.Update(0.008f);
            Log($"garbage {what}: {System.GC.GetAllocatedBytesForCurrentThread() - was} bytes in 200 updates");
        }

        IEnumerator StrandsCost()
        {
            yield return Fresh();
            Hour(10);
            yield return WalkUp(0, 2.8f, 6);
            yield return Wait(1);
            yield return Measure("standing", 2);
            Garbage("standing");
            yield return Measure("walking along the ball", 4, _ => Controls.Bot.move = new Vector2(1, 0.25f));
            Idle();
            yield return WalkUp(0, 2.8f, 6);
            var near = new System.Collections.Generic.List<Strap>();
            Ball.I.straps.Near(P.Eye - Ball.Centre, 3.5f, near);
            int n = 0;
            foreach (var s in near)
                if (!s.cut && n++ < 6)
                    Ball.I.Cut(s);
            Garbage("six of them in the air");
            n = 0;
            foreach (var s in near)
                if (n++ < 6)
                    s.Mend();
            yield return Wait(0.5f);
            n = 0;
            foreach (var s in near)
                if (n++ < 6)
                    Ball.I.Cut(s);
            Check(n >= 6, "six straps in reach");
            yield return Measure("cutting six at once", 1);
            n = 0;
            foreach (var s in near)
                if (n++ < 6)
                    Ball.I.Pull(s, P.Eye, 0);
            yield return Measure("pulling six at once", 0.5f);
        }

        /// <summary>A rocket cuts two dozen straps, the gloves and others pull many from near and far.</summary>
        IEnumerator StrandsMany()
        {
            yield return Fresh();
            Smooth();
            Hour(11);
            Film(Ball.Centre + new Vector3(2, -2, -19), Ball.Centre + new Vector3(0, -1.5f, 0), 55);
            yield return Wait(0.5f);
            Roll("many", false);
            yield return Wait(0.2f);
            var near = new System.Collections.Generic.List<Strap>();
            Ball.I.straps.Near(new Vector3(0, -3.5f, -8), 4.2f, near);
            foreach (var s in near)
                Ball.I.Cut(s);
            yield return Wait(1.5f);
            yield return Shot("st_many_1", false);
            for (int i = 0; i < near.Count; i++)
            {
                Ball.I.Pull(near[i], new Vector3(0, 1.4f, -15), 0);
                if (i > 8)
                    yield return Wait(0.06f);
            }
            yield return Wait(1);
            Cut();
            Film(Ball.Centre + new Vector3(2, -5, -11), Ball.Centre + new Vector3(0, -3.5f, 0), 60);
            Ball.I.Regrow(1);
            yield return Wait(1.5f);
            yield return Shot("st_many_2", false);
            yield return Wait(4);
            yield return Shot("st_many_3", false);
            Check(Ball.I.straps.Left == BigTangle.Straps.Count, "everything has grown back");
        }

        /// <summary>The same on a phone.</summary>
        IEnumerator StrandsLight()
        {
            yield return Fresh();
            Game.Light = true;
            QualitySettings.SetQualityLevel(0, true);
            Hour(9.5f);
            yield return WalkUp(8, 2.6f, 4);
            yield return Wait(0.4f);
            yield return Shot("st_light_1");
            yield return Press(true, 0.8f);
            yield return Wait(0.5f);
            yield return Shot("st_light_2");
            yield return Press(true, 1.2f);
            yield return Wait(1);
            yield return Shot("st_light_3");
            yield return Press(false, 0.2f);
            yield return Shot("st_light_4");
            yield return Measure("light", 2);
            Game.Light = false;
            QualitySettings.SetQualityLevel(2, true);
        }

        /// <summary>The same straps as ribbons and as strands: nobody should find the difference. Then a walk towards the ball, in which nothing may jump.</summary>
        IEnumerator StrandsSwitch()
        {
            yield return Fresh();
            Smooth();
            Hour(10);
            foreach (var m in new[] { 2f, 4f, 7f })
            {
                Film(Ball.Centre + new Vector3(0.1f, -0.5f, -1).normalized * (9 + m), Ball.Centre + new Vector3(0.1f, -0.5f, -1).normalized * 9, 60);
                StrapStage.Flat = true;
                yield return Wait(0.5f);
                yield return Shot($"st_switch_{m}_a", false);
                StrapStage.Flat = false;
                yield return Wait(0.5f);
                yield return Shot($"st_switch_{m}_b", false);
            }
            Roll("switch", false);
            var o = new Vector3(0.1f, -0.55f, -1).normalized;
            yield return Dolly(Ball.Centre + o * 20, Ball.Centre + o * 9, Ball.Centre + o * 10.6f, Ball.Centre + o * 9, 4, 60, 60, false);
            Cut();
        }
    }
}
#endif
