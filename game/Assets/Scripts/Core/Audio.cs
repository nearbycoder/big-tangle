using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All sound. Sfx.Play("snip") finds sfx_snip, or one of sfx_snip_1, sfx_snip_2... at random.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        static Sfx me;
        readonly Dictionary<string, AudioClip[]> clips = new();
        readonly List<AudioSource> pool = new();
        readonly Dictionary<string, float> last = new();
        readonly Dictionary<string, AudioSource> loops = new();
        readonly Dictionary<string, (float vol, float pitch)> want = new();
        int next;
        AudioSource deckA,
            deckB,
            layer;
        string playing = "";
        float duck = 1,
            duckTo = 1;
        bool onA;
        float musicGain = 1;
        static Prefs P => Game.Prefs;

        /// <summary>For the film camera: every sound that starts (or goes on, for loops): clip, volume, pitch, place.</summary>
        public static event System.Action<string, float, float, Vector3?> Heard;

        void Awake()
        {
            me = this;
            foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
            {
                var n = c.name;
                if (!n.StartsWith("sfx_"))
                    continue;
                n = n[4..];
                var k = n.LastIndexOf('_');
                var root = k > 0 && k == n.Length - 2 && char.IsDigit(n[^1]) ? n[..k] : n; // _1, _2 are variants; _01, _02 are notes
                clips[root] = clips.TryGetValue(root, out var a) ? Add(a, c) : new[] { c };
                if (root != n)
                    clips[n] = new[] { c };
            }
            for (int i = 0; i < 28; i++)
                pool.Add(Make("Voice " + i));
            deckA = Make("Music A");
            deckB = Make("Music B");
            layer = Make("Music layer");
            deckA.loop = deckB.loop = layer.loop = true;
        }

        static AudioClip[] Add(AudioClip[] a, AudioClip c)
        {
            var b = new AudioClip[a.Length + 1];
            a.CopyTo(b, 0);
            b[^1] = c;
            return b;
        }

        AudioSource Make(string n)
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            var s = g.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0;
            return s;
        }

        /// <summary>at = null plays it "in the head". Pitch is varied a little unless you say otherwise.</summary>
        public static void Play(string name, Vector3? at = null, float volume = 1, float pitch = 1, float vary = 0.05f, float gap = 0.02f, float range = 45)
        {
            if (me == null || !me.clips.TryGetValue(name, out var set))
                return;
            var now = Time.unscaledTime;
            if (me.last.TryGetValue(name, out var t) && now - t < gap)
                return;
            me.last[name] = now;
            var v = me.pool[me.next];
            for (int i = 0; i < me.pool.Count && v.isPlaying; i++)
            {
                me.next = (me.next + 1) % me.pool.Count;
                v = me.pool[me.next];
            }
            me.next = (me.next + 1) % me.pool.Count;
            v.Stop();
            v.clip = set[Random.Range(0, set.Length)];
            v.volume = volume * P.sfx * P.master;
            v.pitch = pitch * (1 + Random.Range(-vary, vary));
            v.loop = false;
            v.spatialBlend = at.HasValue ? 0.92f : 0;
            v.rolloffMode = AudioRolloffMode.Linear;
            v.minDistance = 3;
            v.maxDistance = range;
            if (at.HasValue)
                v.transform.position = at.Value;
            v.Play();
            Heard?.Invoke(v.clip.name, volume, v.pitch, at);
        }

        /// <summary>A sound that keeps going as long as you call this every frame. It fades by itself when you stop.</summary>
        public static void Loop(string name, float volume, float pitch = 1, Vector3? at = null, float range = 40)
        {
            if (me == null || !me.clips.TryGetValue(name, out var set))
                return;
            if (!me.loops.TryGetValue(name, out var s))
            {
                s = me.Make("Loop " + name);
                s.clip = set[0];
                s.loop = true;
                s.volume = 0;
                me.loops[name] = s;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 3;
            }
            s.spatialBlend = at.HasValue ? 0.92f : 0;
            s.maxDistance = range;
            if (at.HasValue)
                s.transform.position = at.Value;
            Heard?.Invoke("~" + s.clip.name, volume, pitch, at);
            me.want[name] = (volume, pitch);
            if (!s.isPlaying && Here(s.clip))
            {
                s.pitch = pitch;
                s.time = Random.value * s.clip.length * 0.9f;
                s.Play();
            }
        }

        /// <summary>Has the sound arrived? Browsers unpack them one after the other, and until then a clip has no length.</summary>
        static bool Here(AudioClip c)
        {
            if (c.loadState == AudioDataLoadState.Unloaded)
                c.LoadAudioData();
            return c.loadState == AudioDataLoadState.Loaded && c.samples > 0;
        }

        public static void Music(string name, float gain = 1)
        {
            if (me == null)
                return;
            me.musicGain = gain;
            if (me.playing == name)
                return;
            me.playing = name;
            me.onA = !me.onA;
            var deck = me.onA ? me.deckA : me.deckB;
            deck.clip = string.IsNullOrEmpty(name) ? null : Resources.Load<AudioClip>("Audio/mus_" + name);
            deck.loop = !name.StartsWith("ending");
            deck.volume = 0;
            if (deck.clip)
                deck.Play();
            else
                deck.Stop();
        }

        /// <summary>0..1: how loud the tense layer plays over the day music.</summary>
        public static float Tense;

        public static void Duck(float to)
        {
            if (me)
                me.duckTo = to;
        }

        void LateUpdate()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            duck = Mathf.MoveTowards(duck, duckTo, dt * 1.5f);
            float m = P.music * P.master * duck * musicGain * 0.8f;
            deckA.volume = Mathf.MoveTowards(deckA.volume, onA ? m : 0, dt * 0.7f);
            deckB.volume = Mathf.MoveTowards(deckB.volume, onA ? 0 : m, dt * 0.7f);
            if (!onA && deckA.volume <= 0 && deckA.isPlaying)
                deckA.Stop();
            if (onA && deckB.volume <= 0 && deckB.isPlaying)
                deckB.Stop();
            var now = onA ? deckA : deckB;
            bool fits = playing == "day_1" && Tense > 0.01f;
            if (fits)
            {
                if (!layer.clip)
                    layer.clip = Resources.Load<AudioClip>("Audio/mus_tension");
                if (layer.clip && !layer.isPlaying && Here(layer.clip))
                {
                    layer.Play();
                    if (now.clip)
                        layer.timeSamples = now.timeSamples % layer.clip.samples;
                }
            }
            layer.volume = Mathf.MoveTowards(layer.volume, fits ? m * Tense : 0, dt * 0.5f);
            if (layer.volume <= 0 && layer.isPlaying)
                layer.Stop();
            foreach (var (n, s) in loops)
            {
                var w = want.TryGetValue(n, out var x) ? x : (0, 1);
                s.volume = Mathf.MoveTowards(s.volume, w.Item1 * P.sfx * P.master, dt * 3.5f);
                s.pitch = Mathf.Lerp(s.pitch, w.Item2, 1 - Mathf.Exp(-8 * dt));
                if (s.volume <= 0 && s.isPlaying)
                    s.Stop();
            }
            want.Clear();
        }
    }
}
