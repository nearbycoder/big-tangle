using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Something the player can use with E. Label returns the prompt, or null when it cannot be used right now.</summary>
    public sealed class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new();
        public Func<string> Label;
        public Action Use;
        public float Reach = 3.2f,
            Hold;
        public Vector3 Offset;
        public bool KeepHolding;
        public float Size = 0.6f;
        public Vector3 Point => transform.TransformPoint(Offset);

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        public static Interactable On(GameObject g, Vector3 offset, Func<string> label, Action use, float reach = 3.2f, float hold = 0)
        {
            var i = g.AddComponent<Interactable>();
            i.Offset = offset;
            i.Label = label;
            i.Use = use;
            i.Reach = reach;
            i.Hold = hold;
            return i;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            All.Clear();
            Current = null;
            Progress = 0;
        }

        /// <summary>What E would do now, its prompt, and how far a hold has got (0..1). The HUD shows these.</summary>
        public static Interactable Current;
        public static string Prompt;
        public static float Progress;
        static bool fired;

        public static void Tick(float dt)
        {
            Interactable best = null;
            string text = null;
            if (Game.Playing && Player.I && !Player.I.Frozen)
            {
                float bs = 0.35f;
                var eye = Player.I.Eye;
                var look = Player.I.Look;
                foreach (var i in All)
                {
                    var d = i.Point - eye;
                    var m = d.magnitude;
                    if (m > i.Reach + i.Size)
                        continue;
                    var cos = m < 0.7f ? 1 : Vector3.Dot(d / m, look);
                    var wide = Mathf.Cos(Mathf.Atan2(i.Size + 0.25f, Mathf.Max(m, 0.3f)));
                    var score = cos - wide + 0.35f + (1 - m / (i.Reach + i.Size)) * 0.12f;
                    if (cos < wide || score <= bs)
                        continue;
                    var l = i.Label?.Invoke();
                    if (l == null)
                        continue;
                    best = i;
                    bs = score;
                    text = l;
                }
            }
            if (best != Current)
            {
                Progress = 0;
                fired = false;
            }
            Current = best;
            Prompt = text;
            if (!best)
                return;
            if (best.Hold <= 0)
            {
                if (Controls.UseDown)
                    best.Use();
                return;
            }
            if (Controls.Use && !fired)
            {
                Progress += dt / best.Hold;
                if (Progress >= 1)
                {
                    Progress = 0;
                    fired = !best.KeepHolding;
                    best.Use();
                }
            }
            else
            {
                if (!Controls.Use)
                    fired = false;
                Progress = Mathf.Max(0, Progress - dt * 4);
            }
        }
    }

    /// <summary>Something a swing can hit: moths, tins, tumbleweeds, the pad of the high striker.</summary>
    public interface IHittable
    {
        Vector3 HitAt { get; }
        float HitSize { get; }
        bool CanHit { get; }
        void Hit(float power, Vector3 from);
    }

    public static class Hittables
    {
        public static readonly List<IHittable> All = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => All.Clear();

        public static IHittable Aim(Vector3 eye, Vector3 look, float reach)
        {
            IHittable best = null;
            float bd = 99;
            foreach (var h in All)
            {
                if (!h.CanHit)
                    continue;
                var d = h.HitAt - eye;
                var along = Vector3.Dot(d, look);
                if (along < -0.2f || along > reach + h.HitSize)
                    continue;
                var off = (d - look * along).magnitude;
                if (off > h.HitSize + along * 0.06f || along > bd)
                    continue;
                bd = along;
                best = h;
            }
            return best;
        }
    }
}
