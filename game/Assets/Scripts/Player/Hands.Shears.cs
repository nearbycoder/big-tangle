using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// How the shears move. At rest they hang at the lower right. With a whole strap in reach they lean towards it, a little open. On a press they
    /// open wide, go to the spot the next bite takes, lie down across the strap, snap shut when Strike comes, stay for a moment and spring back.
    /// Held down, one bite grows out of the last one.
    /// </summary>
    public sealed partial class Hands
    {
        /// <summary>What a pair of shears is like in the hand: metres in the space of the tool, degrees.</summary>
        sealed class Grip
        {
            /// <summary>The spot between the blades, seen from where the hand holds.</summary>
            public Vector3 mouth;

            /// <summary>Where the blades point on the screen when the wrist is at ease (left of up), how far it turns from there at most, and how steeply they go into the twine.</summary>
            public float ease,
                twist,
                dig;

            /// <summary>How far the blades are turned from how they were modelled: hanging, ready, wide open, shut.</summary>
            public float calm = 4,
                ready = -3,
                wide = -12,
                shut = 14;

            /// <summary>How far from the eye the blades bite, and how quickly everything swings (heavy shears: slower).</summary>
            public float near,
                far,
                quick;
        }

        static readonly Grip[] Grips =
        {
            new()
            {
                mouth = new Vector3(-0.004f, 0.004f, 0.335f),
                ease = 30,
                twist = 55,
                dig = 36,
                near = 0.56f,
                far = 0.74f,
                quick = 21,
            },
            new()
            {
                mouth = new Vector3(-0.004f, 0.004f, 0.405f),
                ease = 28,
                twist = 55,
                dig = 38,
                near = 0.60f,
                far = 0.78f,
                quick = 20,
            },
            new()
            {
                mouth = new Vector3(-0.2f, 0.06f, 0.71f),
                ease = 6,
                twist = 42,
                dig = 50,
                wide = -13,
                shut = 15.5f,
                near = 0.80f,
                far = 0.95f,
                quick = 17,
            },
            new()
            {
                mouth = new Vector3(-0.014f, -0.012f, 0.745f),
                ease = 12,
                twist = 34,
                dig = 60,
                wide = -12,
                shut = 14,
                near = 0.80f,
                far = 0.95f,
                quick = 15,
            },
        };

        Tool held;
        Transform fingers;
        Vector3 fingersAt;
        Grip grip;
        Strap bitten,
            sided;
        bool hit;
        float lastT = 1,
            hpWas,
            side = 1;

        // 0 = hanging, 1 = at the cut. How fast that changes, how far the blades are open, the jolt of the bite
        float reach,
            reachV,
            jaws = 4,
            jawsV,
            jolt,
            joltV;
        float reachFrom,
            jawsFrom,
            slant,
            slantNow,
            tilt,
            tiltNow,
            slide;
        Vector3 biteAt;
        Vector2 spot,
            spotNow;
        float depth = 0.6f;

        /// <summary>t: how far into the swing, 0..1 (Strike comes at 0.36). pos and rot are where the tool hangs in front of the camera.</summary>
        void Bite(float t, float dt, ref Vector3 pos, ref Vector3 rot)
        {
            if (held != now)
                Take();
            bool whole = Target is { cut: false } && Game.Playing && raise > 0.5f;
            if (whole)
                Look();
            if (swing >= 0 && t < lastT)
                Begin(whole);
            lastT = swing >= 0 ? t : 1;

            bool more = whole && Controls.Cut && want == now.name;
            float goal =
                    more ? 0.68f
                    : whole ? 0.30f
                    : 0,
                open =
                    more ? Mathf.Lerp(grip.ready, grip.wide, 0.7f)
                    : whole ? grip.ready
                    : grip.calm;
            float there = bitten != null ? 1 : 0.5f;
            if (swing >= 0 && t < 0.5f)
            {
                float go = Mathf.Clamp01(t / 0.27f),
                    part = Mathf.Clamp01(t / 0.2f),
                    snap = Mathf.Clamp01((t - 0.26f) / 0.1f);
                go = 1 - (1 - go) * (1 - go) * (1 - go);
                var old = reach;
                reach = Mathf.LerpUnclamped(reachFrom, there, go) + 0.05f * snap * snap;
                reachV = dt > 0 ? Mathf.Clamp((reach - old) / dt, -4, 4) * 0.2f : 0;
                jaws = Mathf.Lerp(Mathf.Lerp(jawsFrom, grip.wide, part * (2 - part)), grip.shut, snap * snap);
                jawsV = 0;
                if (t >= 0.36f && !hit)
                    Land();
            }
            else
            {
                Spring(ref reach, ref reachV, goal, grip.quick * 0.82f, 0.52f, dt);
                Spring(ref jaws, ref jawsV, open, grip.quick * 1.25f, 0.6f, dt);
            }
            Spring(ref jolt, ref joltV, 0, grip.quick * 2.6f, 0.28f, dt);

            // where the cut is moves with the head: follow it closely, but do not jump from one strap to the next
            var soft = 1 - Mathf.Exp(-(swing >= 0 ? 34 : 13) * dt);
            spotNow = Vector2.Lerp(spotNow, spot, soft);
            slantNow = Mathf.Lerp(slantNow, slant, soft);
            tiltNow = Mathf.Lerp(tiltNow, tilt, soft);

            float a = (slantNow + tiltNow) * Mathf.Deg2Rad,
                d = grip.dig * Mathf.Deg2Rad;
            var across = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0);
            var ahead = across * Mathf.Cos(d) + Vector3.forward * Mathf.Sin(d);
            var lie = Quaternion.LookRotation(ahead, across * Mathf.Sin(d) - Vector3.forward * Mathf.Cos(d));
            var at = new Vector3(spotNow.x, spotNow.y, 1) * depth + across * slide - lie * grip.mouth + ahead * (jolt * 0.03f);
            var hang = Quaternion.Euler(rot);
            pos = Vector3.LerpUnclamped(pos, at, reach);
            rot = (Quaternion.SlerpUnclamped(hang, lie, reach) * Quaternion.Euler(jolt * 5, 0, jolt * side * 4)).eulerAngles;
            if (now.a)
                now.a.localRotation = Quaternion.Euler(0, jaws, 0);
            if (now.b)
                now.b.localRotation = Quaternion.Euler(0, -jaws, 0);
            if (fingers)
            { // a hand opens and closes only so far: from there on the handle slides through the fingers
                var stay = Quaternion.Euler(0, Mathf.Min(0, jaws - 2) * 1.15f + Mathf.Max(0, jaws - 5) * 1.6f, 0);
                fingers.localRotation = stay;
                fingers.localPosition = stay * fingersAt;
            }
        }

        /// <summary>Another pair in the hand.</summary>
        void Take()
        {
            held = now;
            grip = Grips[Mathf.Clamp(now.name[^1] - '1', 0, Grips.Length - 1)];
            reach = reachV = jolt = joltV = jawsV = 0;
            jaws = grip.calm;
            spot = spotNow = Vector2.zero;
            slant = slantNow = grip.ease;
            fingers = Lib.Part(now.go.transform, "fingers_r");
            if (fingers)
                fingersAt = -now.b.localPosition; // they hang on the blade but were modelled around the holding point
            Sleeve.Dress(now.go.transform);
        }

        /// <summary>Where the next bite goes: on the chalk line, between the spot the player looks at and the strands that are next. So the shears work their way through the strap.</summary>
        Vector3 Front()
        {
            float v = Straps.Along(Target, TargetAt - Ball.Centre),
                most = 0.5f * Mathf.Min(1, 1 / Target.HalfWidth(Mathf.Clamp(v, -1, 1))),
                u = Mathf.Clamp(Side(Target, TargetAt - Ball.Centre, v), -1, 1),
                next = Mathf.Lerp(-most, most, Mathf.Clamp01(Target.Damage + 0.5f / AllBites)) * (sided == Target ? side : 1);
            return (Vector3)Target.Point(Mathf.Lerp(u, next, 0.5f), v) + Ball.Centre;
        }

        /// <summary>Where the cut is on the screen, and how the shears must lie to go across the strap: of the two ways the one that is easier on the wrist.</summary>
        void Look()
        {
            var eye = P.Cam.transform;
            biteAt = Front();
            var p = eye.InverseTransformPoint(biteAt);
            if (p.z > 0.05f)
                spot = new Vector2(Mathf.Clamp(p.x / p.z, -0.4f, 0.4f), Mathf.Clamp(p.y / p.z, -0.3f, 0.3f));
            depth = Mathf.Lerp(depth, Mathf.Clamp(p.magnitude * 0.6f, grip.near, grip.far), 1 - Mathf.Exp(-12 * Time.deltaTime));
            var c = eye.InverseTransformDirection((Vector3)Target.across);
            if (new Vector2(c.x, c.y).sqrMagnitude < 0.05f)
                return;
            var off = Mathf.DeltaAngle(grip.ease, Mathf.Atan2(-c.x, c.y) * Mathf.Rad2Deg);
            // keep to the side that was chosen for this strap until the other one is clearly better
            if (sided != Target)
            {
                sided = Target;
                side = Mathf.Abs(off) <= 90 ? 1 : -1;
            }
            var mine = side > 0 ? off : Mathf.DeltaAngle(0, off + 180);
            if (Mathf.Abs(mine) > 105)
            {
                side = -side;
                mine = Mathf.DeltaAngle(0, mine + 180);
            }
            slant = grip.ease + Mathf.Clamp(mine, -grip.twist, grip.twist);
        }

        void Begin(bool whole)
        {
            bitten = whole ? Target : null;
            hpWas = whole ? Target.hp : 0;
            hit = false;
            reachFrom = reach;
            jawsFrom = jaws;
            // no two bites alike
            tilt = (tilt > 0 ? -1 : 1) * Random.Range(2f, 8f);
            slide = Random.Range(-0.012f, 0.012f);
        }

        /// <summary>The blades have met.</summary>
        void Land()
        {
            hit = true;
            bool bit = bitten != null && bitten.hp < hpWas,
                gave = bit && bitten.cut;
            joltV =
                gave ? -27
                : bit ? 20
                : 6;
            if (!bit)
                return;
            reachV = gave ? -3.4f : 0;
            Bus.Shake(gave ? 0.26f : 0.13f);
        }

        /// <summary>A weight on a spring, the same at every frame rate. slack below 1 swings past its goal.</summary>
        static void Spring(ref float x, ref float v, float goal, float fast, float slack, float dt)
        {
            for (int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.006f), 1, 12), i = 0; i < n; i++)
            {
                var h = Mathf.Min(dt, 0.07f) / n;
                v += ((goal - x) * fast * fast - v * 2 * slack * fast) * h;
                x += v * h;
            }
        }
    }
}
