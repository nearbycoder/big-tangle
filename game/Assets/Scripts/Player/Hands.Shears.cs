using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BigTangle
{
    /// <summary>
    /// How the shears move. At rest they hang at the lower right. With a whole strap in reach they lean towards it, a little open. On a press they
    /// open wide, dart to the strands that go next, lie down flat across them and snap shut when Strike comes; everything holds still for three
    /// frames, then they spring back far enough for the player to see what they did. Held down, one bite grows out of the last one.
    /// The view of the cut is sacred: only the blades get there. The joint and everything behind it stay below or to the right of the crosshair.
    /// </summary>
    public sealed partial class Hands
    {
        /// <summary>What a pair of shears is like in the hand: metres in the space of the tool, degrees.</summary>
        sealed class Grip
        {
            /// <summary>The joint of the blades, seen from where the hand holds.</summary>
            public Vector3 joint;

            /// <summary>How much farther out of the way they hang than the other tools.</summary>
            public Vector3 aside;

            /// <summary>How far from the joint they cut best, and how far out the tips still cut.</summary>
            public float bite,
                tip;

            /// <summary>How much longer the blades are than they were modelled, and how far each was turned there.</summary>
            public float longer = 1,
                drawn;

            /// <summary>How steeply they go into the twine.</summary>
            public float dig = 13;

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
                joint = new Vector3(-0.004f, 0.004f, 0.140f),
                bite = 0.205f,
                tip = 0.288f,
                longer = 1.30f,
                drawn = 13,
                near = 0.37f,
                far = 0.54f,
                quick = 21,
            },
            new()
            {
                joint = new Vector3(-0.004f, 0.004f, 0.165f),
                bite = 0.235f,
                tip = 0.315f,
                longer = 1.18f,
                drawn = 13,
                near = 0.45f,
                far = 0.62f,
                quick = 20,
            },
            new()
            {
                joint = new Vector3(-0.2f, 0.06f, 0.33f),
                aside = new Vector3(0.20f, -0.10f, 0.02f),
                bite = 0.31f,
                tip = 0.42f,
                wide = -13,
                shut = 15.5f,
                near = 0.60f,
                far = 0.82f,
                quick = 17,
            },
            new()
            {
                joint = new Vector3(-0.014f, -0.012f, 0.40f),
                aside = new Vector3(0.16f, -0.07f, 0.02f),
                bite = 0.29f,
                tip = 0.37f,
                dig = 20,
                shut = 16.5f,
                near = 0.58f,
                far = 0.78f,
                quick = 15,
            },
        };

        /// <summary>In pictures of height 1.32 (the eye sees 67 degrees): the joint keeps that far from the crosshair, a little more than a quarter of the height.</summary>
        const float Clear = 0.39f;

        /// <summary>The blades point up (5 degrees left of it) or to the left (95) or anything between: the arm always comes from the lower right corner.</summary>
        const float Steep = 5,
            Flat = 95;

        Tool held;
        Transform fingers;
        Vector3 fingersAt;
        Grip grip;
        Strap bitten,
            sided;
        bool hit = true,
            both; // these shears need two hands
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
            slant = 30,
            slantNow = 30,
            tilt,
            tiltNow,
            slide,
            stay;
        Vector3 biteAt;
        Vector2 spot,
            spotNow;
        float depth = 0.6f,
            depthTo = 0.6f,
            blade = 0.2f,
            bladeTo = 0.2f;

        /// <summary>t: how far into the swing, 0..1 (Strike comes at 0.36). pos and rot are where the tool hangs in front of the camera.</summary>
        void Bite(float t, float dt, ref Vector3 pos, ref Vector3 rot)
        {
            if (held != now)
                Take();
            bool whole = Target is { cut: false } && Game.Playing && raise > 0.5f;
            if (whole && stay <= 0 && (hit || t < 0.36f))
                Look(); // not while they are shut: what comes next lies elsewhere
            if (swing >= 0 && t < lastT)
                Begin(whole);
            lastT = swing >= 0 ? t : 1;

            bool more = whole && Controls.Cut && want == now.name;
            float goal = more ? 0.38f
                : whole ? 0.28f * (1 - Mathf.Clamp01(low))
                : 0,
                open = more ? Mathf.Lerp(grip.ready, grip.wide, 0.7f)
                : whole ? grip.ready
                : grip.calm;
            float there = bitten != null ? 1 : 0.5f;
            if (swing >= 0 && t < 0.36f)
            {
                float go = Mathf.Clamp01(t / 0.28f),
                    part = Mathf.Clamp01(t / 0.2f),
                    snap = Mathf.Clamp01((t - 0.26f) / 0.1f);
                go = 1 - (1 - go) * (1 - go) * (1 - go);
                reach = Mathf.LerpUnclamped(reachFrom, there, go);
                jaws = Mathf.Lerp(Mathf.Lerp(jawsFrom, grip.wide, part * (2 - part)), grip.shut, snap * snap);
                reachV = jawsV = 0;
            }
            else
            {
                if (!hit)
                    Land(there);
                if (stay > 0)
                {
                    stay -= dt;
                    if (stay <= 0)
                        Off();
                }
                else
                {
                    Spring(ref reach, ref reachV, goal, grip.quick * 0.8f, 0.62f, dt);
                    Spring(ref jaws, ref jawsV, open, grip.quick * 1.25f, 0.6f, dt);
                }
            }
            Spring(ref jolt, ref joltV, 0, grip.quick * 2.6f, 0.28f, dt);

            // where the cut is moves with the head: follow it closely, but do not jump from one strap to the next
            var soft = 1 - Mathf.Exp(-(hit ? 13 : 34) * dt);
            spotNow = Vector2.Lerp(spotNow, spot, soft);
            slantNow = Mathf.Lerp(slantNow, slant, soft);
            tiltNow = Mathf.Lerp(tiltNow, tilt, soft);

            depth = Mathf.Lerp(depth, depthTo, soft);
            blade = Mathf.Lerp(blade, bladeTo, soft);

            float a = (slantNow + tiltNow) * Mathf.Deg2Rad,
                d = grip.dig * Mathf.Deg2Rad;
            var across = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0);
            var ahead = across * Mathf.Cos(d) + Vector3.forward * Mathf.Sin(d);
            var lie = Quaternion.LookRotation(ahead, across * Mathf.Sin(d) - Vector3.forward * Mathf.Cos(d));
            var at = new Vector3(spotNow.x, spotNow.y, 1) * depth - ahead * (blade + slide - jolt * 0.03f);
            // it is the joint that goes there on a straight line, not the hand: so it never swings through the middle of the picture
            var hang = Quaternion.Euler(rot);
            // a hand is needed for the rope: one that held the long shears lets them sink out of the picture, nose down
            var down = both ? new Vector3(0.06f, -0.52f, 0.02f) : new Vector3(0.10f, -0.30f, -0.04f);
            if (both)
                hang = Quaternion.Euler(50 * low, 0, 0) * hang;
            var turn = Quaternion.SlerpUnclamped(hang, lie, reach) * Quaternion.Euler(jolt * 5, 0, jolt * side * 4);
            pos = Vector3.LerpUnclamped(pos + grip.aside + down * low + hang * grip.joint, at, reach) - turn * grip.joint;
            rot = turn.eulerAngles;
            if (now.a)
                now.a.localRotation = Quaternion.Euler(0, jaws, 0);
            if (now.b)
                now.b.localRotation = Quaternion.Euler(0, -jaws, 0);
            if (fingers)
            { // a hand opens and closes only so far: from there on the handle slides through the fingers
                var bend = Quaternion.Euler(0, Mathf.Min(0, jaws - 2) * 1.15f + Mathf.Max(0, jaws - 5) * 1.6f, 0);
                fingers.localRotation = bend;
                fingers.localPosition = bend * fingersAt;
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
            slant = slantNow = 35;
            depth = depthTo = grip.far;
            blade = bladeTo = grip.bite;
            fingers = Lib.Part(now.go.transform, "fingers_r");
            if (fingers)
                fingersAt = -now.b.localPosition; // they hang on the blade but were modelled around the holding point
            Sleeve.Dress(now.go.transform);
            both = Lib.Part(now.go.transform, "hand_l");
            Gloves();
            if (grip.longer > 1)
            {
                Stretch(now.a, grip.drawn);
                Stretch(now.b, -grip.drawn);
            }
        }

        /// <summary>Makes one blade longer, from the joint on, once. drawn: how far it was turned when it was modelled.</summary>
        void Stretch(Transform part, float drawn)
        {
            var f = part ? part.GetComponent<MeshFilter>() : null;
            if (!f || f.mesh.name == "Longer")
                return;
            var m = f.mesh;
            m.name = "Longer";
            // from the mesh to the blade as it lies straight ahead of the joint
            var to = Matrix4x4.Rotate(Quaternion.Euler(0, drawn, 0)) * part.parent.worldToLocalMatrix * part.localToWorldMatrix;
            Vector3 hinge = to.GetColumn(3);
            var back = to.inverse;
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                var p = to.MultiplyPoint3x4(v[i]);
                var z = p.z - hinge.z;
                if (z <= 0)
                    continue;
                p.z = hinge.z + z * Mathf.Lerp(1, grip.longer, Mathf.Clamp01(z / 0.03f));
                v[i] = back.MultiplyPoint3x4(p);
            }
            m.vertices = v;
            m.RecalculateBounds();
        }

        /// <summary>Where the strands are that the next bite takes, and how the shears get there without hiding them.</summary>
        void Look()
        {
            var eye = P.Cam.transform;
            float3 aim = TargetAt - Ball.Centre;
            if (!Target.begun)
                Target.flip = side < 0;
            float v = math.clamp(Straps.Along(Target, aim), -1, 1),
                u = Straps.NextU(Target, E.Snip, math.clamp(Straps.Beside(Target, aim), -1, 1));
            biteAt = (Vector3)Target.Point(u, v) + Ball.Centre;
            var p = eye.InverseTransformPoint(biteAt);
            if (p.z < 0.05f)
                return;
            spot = new Vector2(Mathf.Clamp(p.x / p.z, -0.5f, 0.6f), Mathf.Clamp(p.y / p.z, -0.45f, 0.45f));
            var c = eye.InverseTransformDirection((Vector3)Target.across);
            var line = new Vector2(c.x - spot.x * c.z, c.y - spot.y * c.z); // the cut as the eye sees it
            if (line.sqrMagnitude > 0.03f)
                Pick(Mathf.Atan2(-line.x, line.y) * Mathf.Rad2Deg);
            Lie();
        }

        float cross = 35;

        /// <summary>Along the cut, but from which end? From the one that is easier on the wrist. It stays the same for this strap until the other one is clearly better.</summary>
        void Pick(float way)
        {
            const float mid = (Steep + Flat) / 2;
            float off = Mathf.DeltaAngle(mid, way),
                other = Mathf.DeltaAngle(mid, way + 180);
            if (sided != Target)
            {
                sided = Target;
                side =
                    Target.begun ? (Target.flip ? -1 : 1)
                    : Mathf.Abs(off) <= Mathf.Abs(other) ? 1
                    : -1;
            }
            if (side > 0 ? Mathf.Abs(off) > Mathf.Abs(other) + 40 : Mathf.Abs(other) > Mathf.Abs(off) + 40)
                side = -side;
            cross = Mathf.Clamp(mid + (side > 0 ? off : other), Steep, Flat);
        }

        /// <summary>
        /// Finds the angle and the distance from the eye at which the blades reach the spot while the joint stays away from the crosshair, as close to
        /// straight across the strands as possible. Nearer to the eye the shears are longer in the picture.
        /// </summary>
        void Lie()
        {
            float sin = Mathf.Sin(grip.dig * Mathf.Deg2Rad),
                cos = Mathf.Cos(grip.dig * Mathf.Deg2Rad),
                shortest = Long(grip.bite, grip.far),
                longest = Long(grip.tip, grip.near),
                clear = Clear * Mathf.Clamp(Mathf.Tan(P.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.66f, 1, 1.35f),
                best = 999,
                length = shortest;
            var far = spot * 1.16f; // the joint is nearer to the eye than the tips, so what is off the middle is farther off there
            for (int i = 0; i < 13; i++)
            {
                float a = Mathf.Lerp(Steep, Flat, i / 12f),
                    r = a * Mathf.Deg2Rad,
                    back = -far.x * Mathf.Sin(r) + far.y * Mathf.Cos(r), // how far the spot lies beyond the crosshair, as the blades point
                    need = shortest,
                    disc = back * back - far.sqrMagnitude + clear * clear;
                if (disc > 0)
                    need = Mathf.Max(need, back + Mathf.Sqrt(disc));
                need = Mathf.Max(need, (0.05f - far.x) / Mathf.Sin(r)); // never to the left of it
                var cost = Mathf.Abs(a - cross) / 50 + need * 0.5f + Mathf.Max(0, need - longest) * 9 + Mathf.Abs(a - slant) / 250;
                if (cost >= best)
                    continue;
                best = cost;
                length = Mathf.Min(need, longest);
                slant = a;
            }
            depthTo = Mathf.Clamp(grip.bite * (cos / length + sin), grip.near, grip.far);
            bladeTo = Mathf.Clamp(length * depthTo / (cos + length * sin), grip.bite, grip.tip);

            float Long(float blade, float depth) => blade * cos / (depth - blade * sin);
        }

        void Begin(bool whole)
        {
            bitten = whole ? Target : null;
            hpWas = whole ? Target.hp : 0;
            hit = false;
            stay = 0;
            reachFrom = reach;
            jawsFrom = jaws;
            // no two bites alike
            tilt = (tilt > 0 ? -1 : 1) * Random.Range(1.5f, 5f);
            slide = Random.Range(-0.008f, 0.008f);
        }

        /// <summary>The blades have met. Everything holds its breath.</summary>
        void Land(float there)
        {
            hit = true;
            reach = there;
            jaws = grip.shut;
            reachV = jawsV = 0;
            if (bitten != null && bitten.hp < hpWas)
                stay = 0.05f;
            else
                joltV = 6;
            if (stay > 0)
                Bus.Shake(bitten.cut ? 0.26f : 0.13f);
        }

        /// <summary>And back, with a kick.</summary>
        void Off()
        {
            joltV = bitten is { cut: true } ? -26 : -15;
            reachV = bitten is { cut: true } ? -7 : -5;
            jawsV = -60;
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
