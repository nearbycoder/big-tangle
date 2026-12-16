using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// A tumbleweed that bounces across the yard. The golden one pays whoever touches it (or hits it) within 25 seconds.
    /// The plain one belongs to the first day: it only wants to be kicked.
    /// </summary>
    public sealed class GoldenWeed : Happening, IHittable
    {
        static readonly Color Gold = new(1f, 0.70f, 0.30f);
        const float R = 0.45f;
        public override string Title => golden && !caught ? "Golden tumbleweed! Catch it" : "";
        readonly bool golden;
        readonly Transform body,
            ball;
        readonly Transform[] coins = new Transform[7];
        readonly Vector3[] coinV = new Vector3[7];
        Vector3 at,
            v,
            axis = Vector3.right;
        float squash = 1,
            squashV,
            age,
            dodgeIn = 1,
            gust,
            gustIn,
            spark,
            side,
            gone,
            size,
            kicked;
        bool caught;
        int note,
            dodges;
        readonly Light shine;

        /// <summary>Where it is right now.</summary>
        public Vector3 At => at;

        public GoldenWeed(bool gold)
            : base(gold ? "Golden tumbleweed" : "Tumbleweed")
        {
            golden = gold;
            Left = gold ? 25 : 26;
            var p = Player.I;
            Vector3 best = default;
            float score = -99;
            for (int i = 0; i < 24; i++)
            {
                var a = Random.value * 6.283f;
                var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 47;
                if (!Free(q, 1))
                    continue;
                var d = q - p.Feet;
                var s = Random.value * 0.5f - Mathf.Abs(d.magnitude - 34) / 20 + (Mathf.Abs(q.z) < 40 ? 0.3f : 0) - (EventKit.Unseen(q, 200) ? 0 : 0.6f);
                if (s > score)
                {
                    score = s;
                    best = q;
                }
            }
            at = best + Vector3.up * 1.2f;
            side = Random.value < 0.5f ? -1 : 1;
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(Root, false);
            body = pivot;
            ball = Lib.Make("tumbleweed", pivot).transform;
            ball.localPosition = Vector3.zero;
            v = ((p.Feet - at).normalized + Vector3.up * 0.4f) * 5;
            if (gold)
            {
                foreach (var f in ball.GetComponentsInChildren<MeshFilter>())
                    if (f.sharedMesh && f.sharedMesh.isReadable)
                    {
                        var m = Own(EventShape.Dye(f.sharedMesh, (_, c) =>
                            {
                                var k = Mathf.Clamp(c.maxColorComponent * 1.35f, 0.35f, 1.1f);
                                return new Color(Mathf.Min(1, 1.1f * k), 0.63f * k, 0.13f * k, 1);
                            }));
                        var uv = new Vector2[m.vertexCount];
                        for (int i = 0; i < uv.Length; i++)
                            uv[i] = new Vector2(0.22f, 1.5f / 8);
                        m.uv2 = uv;
                        f.sharedMesh = m;
                    } // metal, and a little light of its own
                shine = new GameObject("Shine").AddComponent<Light>();
                shine.transform.SetParent(Root, false);
                shine.color = Gold;
                shine.range = 6;
                shine.intensity = 2.4f;
                shine.shadows = LightShadows.None;
                Game.Bark("weed");
                Sfx.Play("chord_10", null, 0.5f, 1.2f);
                for (int i = 0; i < coins.Length; i++)
                {
                    coins[i] = Lib.Make("coin", Root).transform;
                    coins[i].gameObject.SetActive(false);
                }
            }
            Hittables.All.Add(this);
            Pose(0);
        }

        public override void Clear()
        {
            Hittables.All.Remove(this);
            base.Clear();
        }

        // ---- being hit -------------------------------------------------------------------------------------------------------------------------------
        public Vector3 HitAt => at;
        public float HitSize => 0.75f;
        public bool CanHit => !Over && !caught && size > 0.5f;

        public void Hit(float power, Vector3 from)
        {
            if (golden)
                Catch();
            else
                Kick(from, 9 + power * 3);
        }

        void Kick(Vector3 from, float speed)
        {
            if (kicked > 0)
                return;
            kicked = 0.6f;
            var d = at - from;
            d.y = 0;
            v = d.normalized * speed + Vector3.up * 4.6f;
            squashV -= 9;
            Sfx.Play("plink_05", at, 0.5f, 0.7f);
            Sfx.Play("land", at, 0.4f, 1.5f);
            Fx.Dust(at, d, EventKit.Dust, 8);
            Fx.Strands(at, d + Vector3.up, new Color(0.8f, 0.62f, 0.36f), 6);
        }

        /// <summary>Got it: it bursts into everything it has rolled over.</summary>
        void Catch()
        {
            if (caught)
                return;
            caught = true;
            Live = false;
            gone = 0;
            var pay = EventKit.Pay(8, 6);
            Game.I.Econ.Earn(pay, "Golden tumbleweed", at);
            Game.I.Ribbon("weed");
            Bus.Did(Deed.Tumbleweed);
            Bus.Shake(0.35f);
            Sfx.Play("cash_big", at, 0.9f);
            Sfx.Play("chord_20", null, 0.7f, 1.1f);
            Sfx.Play("button_burst", at, 0.6f);
            var off = at - Player.I.Eye;
            off.y = 0;
            var there = at + off.normalized * 1.3f;
            Fx.Confetti(there, 64, 8);
            Fx.Sparkle(there, Gold, 40, 1.1f);
            Fx.Glow(at, Gold, 5, 0.22f);
            Fx.Glow(at, new Color(1, 0.95f, 0.8f), 2.4f, 0.12f);
            Fx.Strands(at, Vector3.up, Gold, 26);
            Fx.Sparks(at, Vector3.up, 18, Gold);
            for (int i = 0; i < coins.Length; i++)
            {
                coins[i].gameObject.SetActive(true);
                coins[i].position = at;
                var a = i * 0.9f + Random.value * 0.4f;
                coinV[i] =
                    new Vector3(Mathf.Cos(a) * Random.Range(1.2f, 2.4f), Random.Range(4.5f, 7f), Mathf.Sin(a) * Random.Range(1.2f, 2.4f))
                    + off.normalized * 2.6f;
            }
        }

        // ---- every frame -------------------------------------------------------------------------------------------------------------------------------
        public override void Tick(float dt)
        {
            age += dt;
            kicked -= dt;
            if (caught)
            {
                Shower(dt);
                return;
            }
            Left -= dt;
            var p = Player.I;
            var flat = new Vector3(at.x, 0, at.z);
            var me = p.Feet - flat;
            me.y = 0;
            size = Mathf.MoveTowards(size, Left < 0 ? 0 : 1, dt * (Left < 0 ? 0.6f : 2.5f));
            if (Left < 0 && size <= 0)
            {
                Over = true;
                Live = false;
                return;
            }
            if (Left < 0)
                Live = false;
            // gusts: fast, then a breath in which a person can catch up
            if ((gustIn -= dt) < 0)
            {
                gust = gust > 0.6f ? 0.28f : 1;
                gustIn = gust > 0.6f ? Random.Range(2.4f, 3.6f) : Random.Range(1.1f, 1.7f) + Mathf.Max(0, age - 10) * 0.06f;
                if (gust > 0.6f && Random.value < 0.4f)
                    side = -side;
            }
            float tired = Mathf.InverseLerp(10, 24, age),
                speed = (golden ? Mathf.Lerp(8.6f, 6.4f, tired) : 5.2f) * Mathf.Lerp(0.35f, 1, gust);
            if (Left < 0)
                speed = 13;
            var far = me.magnitude;
            var round = Vector3.Cross(Vector3.up, flat.normalized) * side;
            Vector3 want;
            if (Left < 0)
                want = flat.normalized;
            else if (age < 7 && far > 9)
                want = (me.normalized + Vector3.Cross(Vector3.up, me.normalized) * (side * 0.35f)).normalized;
            else
            {
                want = round;
                if (far < 6 && golden)
                    want = (want - me / Mathf.Max(far, 0.5f) * Mathf.Lerp(0.9f, 0.15f, tired)).normalized;
            }
            if (golden && Left > 0 && (dodgeIn -= dt) < 0 && dodges < 3 && far < 3.6f && age > 1.5f && Vector3.Dot(p.Velocity, me) < -2)
                Dodge(me / Mathf.Max(far, 0.1f));
            var r = flat.magnitude;
            if (Left > 0)
            {
                if (r > 40)
                    want -= flat / r * ((r - 40) * 0.4f);
                if (r < 19)
                    want += flat / r * ((19 - r) * 0.5f);
            }
            foreach (var o in EventKit.Walls)
            {
                var d = flat - new Vector3(o.x, 0, o.y);
                var m = d.magnitude;
                var room = o.z + R;
                if (m > room + 3.2f || m < 0.01f)
                    continue;
                d /= m;
                want += d * (Mathf.Clamp01((room + 3.2f - m) / 3.2f) * 1.6f);
                if (m < room && kicked <= 0)
                {
                    at += d * (room - m);
                    var into = Vector3.Dot(v, d);
                    if (into < 0)
                        v -= d * (into * 1.6f);
                }
            }
            want.y = 0;
            want = want.normalized * speed;
            var ground = at.y <= R + 0.02f;
            var grip = 1 - Mathf.Exp(-(ground ? 5 : 1.7f) * dt);
            if (kicked <= 0)
            {
                v.x = Mathf.Lerp(v.x, want.x, grip);
                v.z = Mathf.Lerp(v.z, want.z, grip);
            }
            v.y -= 13 * dt;
            at += v * dt;
            if (at.y < R && v.y < 0)
            {
                at.y = R;
                var hard = Mathf.Clamp01(-v.y / 6);
                v.y = gust > 0.6f ? Random.Range(3.4f, 5.6f) : Random.Range(1.4f, 2.6f);
                squashV -= 3 + hard * 7;
                Bounce(hard);
            }
            squashV += ((1 - squash) * 260 - squashV * 13) * dt;
            squash = Mathf.Clamp(squash + squashV * dt, 0.6f, 1.35f);
            var run = new Vector3(v.x, 0, v.z);
            if (run.sqrMagnitude > 0.1f)
                axis = Vector3.Lerp(axis, Vector3.Cross(Vector3.up, run.normalized), 1 - Mathf.Exp(-8 * dt)).normalized;
            ball.rotation = Quaternion.AngleAxis(run.magnitude / R * Mathf.Rad2Deg * dt * 0.8f, axis) * ball.rotation;
            Pose(dt);
            if (golden)
                Trail(dt);
            var near = p.Body - at;
            if (size > 0.6f && Left > -0.3f && new Vector2(near.x, near.z).magnitude < (golden ? 1.35f : 0.95f) && Mathf.Abs(near.y) < 1.7f)
            {
                if (golden)
                    Catch();
                else
                    Kick(p.Feet, Mathf.Max(6, p.Velocity.magnitude * 1.35f));
            }
        }

        /// <summary>Three times it jumps aside at the last moment. The fourth time it has had its fun.</summary>
        void Dodge(Vector3 me)
        {
            dodges++;
            dodgeIn = 1.5f + dodges * 0.9f;
            side = Vector3.Dot(Vector3.Cross(Vector3.up, me), v) > 0 ? 1 : -1;
            v = Vector3.Cross(Vector3.up, me) * (side * 7.5f) - me * 2.5f + Vector3.up * 5.4f;
            kicked = 0.3f;
            squashV -= 8;
            gust = 1;
            gustIn = 1.1f;
            Sfx.Play("jump", at, 0.6f, 1.7f, 0.05f, 0.1f, 50);
            Sfx.Play("plink_16", at, 0.5f, 1, 0, 0.05f, 50);
            Fx.Sparkle(at, Gold, 8, 0.4f);
        }

        void Bounce(float hard)
        {
            Fx.Dust(at - Vector3.up * 0.35f, Vector3.up * 0.4f - v * 0.1f, EventKit.Dust, 3 + (int)(hard * 4));
            if (!golden)
            {
                Sfx.Play("rake", at, 0.10f + hard * 0.1f, 1.5f, 0.15f, 0.1f, 24);
                return;
            }
            note = (note + 1) % 5;
            Sfx.Play(
                "plink_"
                    + (
                        6
                        + note switch
                        {
                            0 => 0,
                            1 => 2,
                            2 => 4,
                            3 => 7,
                            _ => 9,
                        }
                    ).ToString("00"),
                at,
                0.55f,
                1,
                0,
                0.05f,
                60
            );
            Fx.Sparkle(at, Gold, 4, 0.35f); // a tune you can follow with your ears
        }

        void Trail(float dt)
        {
            if ((spark -= dt) > 0)
                return;
            spark = 0.045f;
            Fx.Glow(at + Random.insideUnitSphere * 0.3f, Gold, Random.Range(0.10f, 0.26f), Random.Range(0.5f, 1.1f));
            if (Random.value < 0.3f)
                Fx.Sparkle(at, new Color(1, 0.93f, 0.7f), 1, 0.4f);
        }

        void Pose(float dt)
        {
            var wide = size / Mathf.Sqrt(squash);
            body.SetPositionAndRotation(at + Vector3.up * ((squash - 1) * R * 0.8f), Quaternion.identity);
            body.localScale = new Vector3(wide, size * squash, wide) * 1.12f;
            if (shine)
            {
                shine.transform.position = at + Vector3.up * 0.3f;
                shine.intensity = (2.2f + Mathf.Sin(age * 9) * 0.6f) * size;
            }
        }

        /// <summary>The coins that were in it jump into the player's pocket.</summary>
        void Shower(float dt)
        {
            gone += dt;
            var k = Mathf.Clamp01(1 - gone * 7);
            body.localScale = Vector3.one * (gone < 0.06f ? 1 + gone * 9 : k * 1.5f);
            if (shine)
                shine.intensity = Mathf.Max(0, 6 - gone * 12);
            int left = 0;
            for (int i = 0; i < coins.Length; i++)
            {
                var c = coins[i];
                if (!c || !c.gameObject.activeSelf)
                    continue;
                left++;
                var t = gone - 0.35f - i * 0.07f;
                var q = c.position;
                if (t > 0)
                {
                    var to = Player.I.Body + Vector3.up * 0.2f - q;
                    var d = to.magnitude;
                    coinV[i] = Vector3.Lerp(coinV[i], to / Mathf.Max(d, 0.01f) * (7 + t * 30), 1 - Mathf.Exp(-12 * dt));
                    if (d < 0.5f || t > 1.5f)
                    {
                        c.gameObject.SetActive(false);
                        Sfx.Play("coin", null, 0.35f, 0.9f + i * 0.07f, 0, 0.01f);
                        continue;
                    }
                }
                else
                    coinV[i] += Vector3.down * (13 * dt);
                q += coinV[i] * dt;
                if (q.y < 0.1f)
                {
                    q.y = 0.1f;
                    coinV[i].y = Mathf.Abs(coinV[i].y) * 0.4f;
                }
                c.SetPositionAndRotation(q, Quaternion.Euler(gone * 500 + i * 40, gone * 700, 0));
                c.localScale = Vector3.one * 0.85f;
            }
            if (left == 0 && gone > 0.6f)
                Over = true;
        }

        static bool Free(Vector3 p, float room)
        {
            foreach (var o in EventKit.Walls)
                if (new Vector2(p.x - o.x, p.z - o.y).magnitude < o.z + room)
                    return false;
            return true;
        }
    }
}
