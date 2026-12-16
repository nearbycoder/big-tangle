using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Fireworks from the Don't Ask shelf. Planted on the yarn or thrown; four seconds of fuse, five for the Reverend.</summary>
    public sealed class Rocket : MonoBehaviour
    {
        int tier;
        float fuse,
            tick;
        Vector3 v;
        bool stuck;
        Transform wick;
        Light lamp;

        static Rocket Make(int tier, Vector3 at)
        {
            var g = Lib.Make("rocket_" + tier + "_prop", Game.I.transform);
            g.transform.position = at;
            var r = g.AddComponent<Rocket>();
            r.tier = tier;
            r.fuse = tier == 3 ? 5 : 4;
            r.wick = Lib.Part(g.transform, "fuse");
            r.lamp = new GameObject("Fuse light").AddComponent<Light>();
            r.lamp.transform.SetParent(g.transform, false);
            r.lamp.transform.localPosition = Vector3.up * 0.5f;
            r.lamp.color = new Color(1, 0.6f, 0.25f);
            r.lamp.range = 6;
            r.lamp.intensity = 3;
            Sfx.Play("spark", at);
            return r;
        }

        public static void Plant(int tier, Vector3 at, Vector3 normal)
        {
            var r = Make(tier, at - normal * 0.12f);
            r.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            r.stuck = true;
        }

        public static void Throw(int tier, Vector3 from, Vector3 v)
        {
            var r = Make(tier, from);
            r.v = v;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.034f);
            fuse -= dt;
            Sfx.Loop("firework_fuse", 0.8f, 1 + (4 - fuse) * 0.12f, transform.position, 30);
            var tip = wick ? wick.position : transform.TransformPoint(Vector3.up * 0.5f);
            if ((tick -= dt) < 0)
            {
                tick = 0.05f;
                Fx.Sparks(tip, Vector3.up, 2);
            }
            lamp.intensity = 2.2f + Mathf.Sin(Time.time * 40) * 1.2f + (fuse < 1 ? 3 : 0);
            transform.localScale = Vector3.one * (fuse < 1 ? 1 + Mathf.Abs(Mathf.Sin(fuse * 18)) * 0.12f : 1);
            if (!stuck)
            {
                v.y -= 13 * dt;
                var p = transform.position + v * dt;
                transform.Rotate(v.magnitude * 30 * dt, 0, 0, Space.Self);
                var s = Ball.I.Solid(p, out var n);
                if (s > -0.15f)
                {
                    stuck = true;
                    p += n * (s + 0.02f);
                    transform.rotation = Quaternion.FromToRotation(Vector3.up, n);
                    Sfx.Play("pin", p, 0.4f, 0.7f);
                }
                if (p.y < 0.05f)
                {
                    p.y = 0.05f;
                    v = new Vector3(v.x * 0.6f, -v.y * 0.3f, v.z * 0.6f);
                    if (v.sqrMagnitude < 0.4f)
                    {
                        stuck = true;
                        transform.rotation = Quaternion.identity;
                    }
                }
                transform.position = p;
            }
            if (fuse <= 0)
                Blow();
        }

        void Blow()
        {
            float r = Content.RocketRadius[tier] * Game.I.Econ.RocketSize;
            var at = transform.position + transform.up * 0.1f;
            var feet = Player.I.Body;
            var away = feet - at;
            bool yarn = Ball.I.Depth(at) > -r;
            var res = yarn
                ? Ball.I.Dig(at - transform.up * r * 0.35f, r, 99, Content.RocketTool[tier], at + transform.up * 4, 14 + tier * 8, Tension.Yield)
                : default;
            Fx.Boom(at, r);
            Sfx.Play("firework_" + tier, at, 1, 1, 0.04f, 0, 130);
            var near = new List<Strap>();
            Ball.I.straps.Near(at - Ball.Centre, r + 1.2f, near);
            foreach (var s in near)
                if (!s.cut && Vector3.Distance((Vector3)(s.at * 8.8f) + Ball.Centre, at) < r + 1)
                    Ball.I.Cut(s);
            Loose.I.Wake(at, r + 3);
            if (away.magnitude < r + 3.5f)
            {
                var k = 1 - away.magnitude / (r + 3.5f);
                Player.I.Velocity += (away.normalized + Vector3.up * 0.6f) * (12 * k + 4);
                Player.I.BootsOn &= k < 0.35f;
                Bus.Shake(k);
            }
            foreach (var h in Hittables.All.ToArray())
                if ((h.HitAt - at).magnitude < r + 1.5f && h.CanHit)
                    h.Hit(9, at + Vector3.up * 0.1f);
            if (res.balls >= 60)
                Game.I.Ribbon("rev");
            Bus.Did(Deed.Blast, tier.ToString(), Mathf.Max(1, res.balls > 0 ? 1 : 0));
            if (res.Has(Mat.Knot))
                Bus.Did(Deed.OldKnot);
            else if (res.blocked == Mat.Knot)
                Game.Bark("needknot");
            Destroy(gameObject);
        }
    }

    /// <summary>Giant safety pins that keep a tunnel open, and lit.</summary>
    public sealed class Pins : MonoBehaviour
    {
        public static Pins I { get; private set; }

        void Awake()
        {
            I = this;
            var s = Game.I.Save;
            for (int i = 0; i < s.pins.Count; i++)
                Show(s.pins[i], i < s.pinNormals.Count ? s.pinNormals[i] : (s.pins[i] - Ball.Centre).normalized, false);
        }

        public void Add(Vector3 at, Vector3 normal)
        {
            var s = Game.I.Save;
            s.pins.Add(at);
            s.pinNormals.Add(normal);
            Ball.I.pins.Add(at);
            Tension.Calm(3);
            Show(at, normal, true);
        }

        void Show(Vector3 at, Vector3 normal, bool now)
        {
            var g = Lib.Make("pin_prop", transform);
            g.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, normal));
            DayLight.AddLamp(g.transform, Vector3.up * 0.9f, new Color(1, 0.8f, 0.5f), 4, 5.5f, true);
            if (now)
            {
                Fx.Glow(at, new Color(1, 0.8f, 0.4f), 5, 0.5f);
                StartCoroutine(Stab(g.transform, normal));
            }
        }

        System.Collections.IEnumerator Stab(Transform t, Vector3 n)
        {
            var home = t.position;
            for (float k = 0; k < 1; k += Time.deltaTime * 5)
            {
                t.position = home + n * ((1 - k) * (1 - k) * 0.8f);
                yield return null;
            }
            t.position = home;
        }
    }

    /// <summary>Keeps moths away for a minute and calms the ball a little. Smells like a wardrobe.</summary>
    public sealed class Mothball : MonoBehaviour
    {
        public static readonly List<Mothball> All = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => All.Clear();

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        public const float Radius = 8f;
        Vector3 v;
        bool rest;
        float left = 60,
            puff;

        public static void Throw(Vector3 from, Vector3 v)
        {
            var g = Lib.Make("mothball_prop", Game.I.transform);
            g.transform.position = from;
            g.AddComponent<Mothball>().v = v;
        }

        /// <summary>Is this place protected?</summary>
        public static bool Covers(Vector3 p)
        {
            foreach (var m in All)
                if (m.rest && (m.transform.position - p).sqrMagnitude < Radius * Radius)
                    return true;
            return false;
        }

        void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.034f);
            if (!rest)
            {
                v.y -= 14 * dt;
                var p = transform.position + v * dt;
                var s = Ball.I.Solid(p, out var n);
                if (s > -0.12f || p.y < 0.12f)
                {
                    rest = true;
                    if (p.y < 0.12f)
                        p.y = 0.12f;
                    else
                        p += n * (s + 0.12f);
                    Fx.Puff(p, Color.white, 24, 0.9f, 5);
                    Sfx.Play("jump", p, 0.8f, 0.6f);
                    Tension.Calm(5);
                }
                transform.position = p;
                return;
            }
            left -= dt;
            if ((puff -= dt) < 0)
            {
                puff = 0.35f;
                Fx.Puff(transform.position, new Color(0.96f, 0.97f, 1f), 1, 0.5f, 1.2f);
            }
            transform.localScale = Vector3.one * Mathf.Clamp01(left / 4);
            if (left <= 0)
                Destroy(gameObject);
        }
    }
}
