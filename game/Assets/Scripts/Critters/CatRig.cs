using UnityEngine;

namespace BigTangle
{
    /// <summary>How a cat holds itself. Everything is an offset from standing straight, so poses can be mixed.</summary>
    public struct CatPose
    {
        public struct Leg
        {
            public float swing,
                lift,
                slide,
                spread;

            public Leg(float swing, float lift = 0, float slide = 0, float spread = 0)
            {
                this.swing = swing;
                this.lift = lift;
                this.slide = slide;
                this.spread = spread;
            }

            public void To(in Leg o, float k)
            {
                swing += (o.swing - swing) * k;
                lift += (o.lift - lift) * k;
                slide += (o.slide - slide) * k;
                spread += (o.spread - spread) * k;
            }
        }

        public float y,
            z,
            pitch,
            roll,
            head,
            headTilt,
            headY,
            tail,
            tailYaw,
            bend,
            curl,
            ears;
        public Leg fl,
            fr,
            bl,
            br;

        public void To(in CatPose o, float k)
        {
            y += (o.y - y) * k;
            z += (o.z - z) * k;
            pitch += (o.pitch - pitch) * k;
            roll += (o.roll - roll) * k;
            head += (o.head - head) * k;
            headTilt += (o.headTilt - headTilt) * k;
            headY += (o.headY - headY) * k;
            tail += (o.tail - tail) * k;
            tailYaw += (o.tailYaw - tailYaw) * k;
            bend += (o.bend - bend) * k;
            curl += (o.curl - curl) * k;
            ears += (o.ears - ears) * k;
            fl.To(o.fl, k);
            fr.To(o.fr, k);
            bl.To(o.bl, k);
            br.To(o.br, k);
        }

        public static readonly CatPose Stand = new() { },
            Prowl =
                new()
                {
                    y = -0.045f,
                    pitch = 3,
                    head = 6,
                    headY = -0.03f,
                    tail = -34,
                    bend = -30,
                    ears = 0.1f,
                    fl = new(0, 0.03f),
                    fr = new(0, 0.03f),
                    bl = new(0, 0.045f),
                    br = new(0, 0.045f),
                },
            Sit =
                new()
                {
                    y = -0.065f,
                    pitch = -43,
                    head = 41,
                    tail = -22,
                    tailYaw = 40,
                    bend = -8,
                    curl = 38,
                    fl = new(43, -0.114f, -0.065f, -4),
                    fr = new(43, -0.114f, -0.065f, -4),
                    bl = new(43, -0.01f, 0.114f, 9),
                    br = new(43, -0.01f, 0.114f, 9),
                },
            Loaf =
                new()
                {
                    y = -0.098f,
                    head = 6,
                    headY = -0.02f,
                    tail = -66,
                    tailYaw = 34,
                    bend = 6,
                    curl = 62,
                    fl = new(-52, 0.085f, 0.0f),
                    fr = new(-52, 0.085f, 0.0f),
                    bl = new(-20, 0.095f),
                    br = new(-20, 0.095f),
                },
            Curl =
                new()
                {
                    y = -0.104f,
                    roll = 7,
                    head = 24,
                    headTilt = 16,
                    headY = -0.075f,
                    tail = -70,
                    tailYaw = 48,
                    bend = 4,
                    curl = 74,
                    ears = 0.25f,
                    fl = new(-62, 0.085f, 0.02f),
                    fr = new(-62, 0.085f, 0.02f),
                    bl = new(-30, 0.095f),
                    br = new(-30, 0.095f),
                },
            Dig =
                new()
                {
                    y = -0.03f,
                    pitch = 15,
                    head = 2,
                    headY = -0.01f,
                    tail = 12,
                    bend = -14,
                    ears = 0.12f,
                    fl = new(-52, 0.03f, 0.03f),
                    fr = new(-52, 0.03f, 0.03f),
                    bl = new(-13, -0.005f),
                    br = new(-13, -0.005f),
                },
            Bite =
                new()
                {
                    y = -0.05f,
                    z = -0.05f,
                    pitch = 20,
                    head = 14,
                    headY = -0.03f,
                    tail = 22,
                    bend = 10,
                    ears = 0.8f,
                    fl = new(-66, 0.03f, 0.05f),
                    fr = new(-66, 0.03f, 0.05f),
                    bl = new(-34, 0.0f),
                    br = new(-34, 0.0f),
                },
            Stretch =
                new()
                {
                    y = 0.012f,
                    z = -0.03f,
                    pitch = 25,
                    head = -24,
                    headY = -0.01f,
                    tail = 30,
                    bend = 16,
                    ears = 0.4f,
                    fl = new(-82, 0.035f, 0.08f, 4),
                    fr = new(-82, 0.035f, 0.08f, 4),
                    bl = new(-20, -0.01f),
                    br = new(-20, -0.01f),
                },
            Crouch =
                new()
                {
                    y = -0.085f,
                    pitch = 5,
                    head = -8,
                    headY = -0.03f,
                    tail = -50,
                    bend = -34,
                    ears = 0.15f,
                    fl = new(-18, 0.07f, 0.02f),
                    fr = new(-18, 0.07f, 0.02f),
                    bl = new(16, 0.08f, 0.03f),
                    br = new(16, 0.08f, 0.03f),
                },
            Fly =
                new()
                {
                    pitch = -6,
                    head = -8,
                    tail = -44,
                    bend = -46,
                    ears = 0.5f,
                    fl = new(-72),
                    fr = new(-66),
                    bl = new(64),
                    br = new(70),
                },
            Arch =
                new()
                {
                    y = 0.05f,
                    pitch = -4,
                    head = 16,
                    tail = 16,
                    bend = 4,
                    ears = 1,
                    fl = new(14, -0.045f),
                    fr = new(14, -0.045f),
                    bl = new(-16, -0.045f),
                    br = new(-16, -0.045f),
                },
            Beg =
                new()
                {
                    y = -0.035f,
                    pitch = -62,
                    head = 14,
                    tail = -8,
                    tailYaw = 30,
                    bend = -8,
                    curl = 30,
                    fl = new(26, -0.03f, 0.0f, -2),
                    fr = new(14, -0.03f, 0.0f, -2),
                    bl = new(62, -0.03f, 0.115f, 9),
                    br = new(62, -0.03f, 0.115f, 9),
                },
            Wash =
                new()
                {
                    y = -0.065f,
                    pitch = -43,
                    roll = 3,
                    head = 58,
                    headTilt = -10,
                    tail = -22,
                    tailYaw = 40,
                    bend = -8,
                    curl = 38,
                    fl = new(43, -0.114f, -0.065f, -4),
                    fr = new(-66, -0.02f, 0.0f, 24),
                    bl = new(43, -0.01f, 0.114f, 9),
                    br = new(43, -0.01f, 0.114f, 9),
                };
    }

    /// <summary>The body of a cat: model, coat, hat, and every movement that is not a decision. Gait, breathing, blinking, tail and ears run by themselves.</summary>
    public sealed class CatRig
    {
        sealed class Coat
        {
            public Color main,
                stripe,
                other,
                belly,
                paw,
                iris,
                collar;
            public float size = 1,
                fat = 1,
                tail = 1;
            public bool points,
                calico,
                knit;
        }

        static readonly Coat[] coats =
        {
            new()
            {
                main = Dye.H("#F29A45"),
                stripe = Dye.H("#D2612B"),
                belly = Dye.H("#FFDDA8"),
                paw = Dye.H("#FFF2DC"),
                iris = Dye.H("#7FB24A"),
                collar = Dye.H("#1F8F8E"),
            }, // Bobbin, a marmalade tabby
            new()
            {
                main = Dye.H("#F3E4CB"),
                stripe = Dye.H("#5E4038"),
                belly = Dye.H("#FFF8EA"),
                paw = Dye.H("#5E4038"),
                iris = Dye.H("#58AEE6"),
                collar = Dye.H("#F29BB4"),
                size = 0.95f,
                fat = 0.92f,
                points = true,
            }, // Purl, cream with dark points
            new()
            {
                main = Dye.H("#8E9DBB"),
                stripe = Dye.H("#5D6B92"),
                belly = Dye.H("#C9D3E6"),
                paw = Dye.H("#F4F6FB"),
                iris = Dye.H("#F5A93B"),
                collar = Dye.H("#E2482E"),
                size = 1.04f,
                fat = 1.16f,
                tail = 1.6f,
            }, // Tuft, blue and mostly fluff
            new()
            {
                main = Dye.H("#37303F"),
                stripe = Dye.H("#241E2C"),
                belly = Dye.H("#4A4152"),
                paw = Dye.H("#FFF8EC"),
                iris = Dye.H("#B8E04C"),
                collar = Dye.H("#F2B134"),
                size = 1.0f,
                fat = 0.94f,
            }, // Selvedge, dressed for the opera
            new()
            {
                main = Dye.H("#FFF3E0"),
                stripe = Dye.H("#E8873A"),
                other = Dye.H("#453A48"),
                belly = Dye.H("#FFFBF2"),
                paw = Dye.H("#FFFDF6"),
                iris = Dye.H("#4FB39C"),
                collar = Dye.H("#8B4C86"),
                size = 0.97f,
                calico = true,
            }, // Moxie, a calico of a certain age
            new()
            {
                main = Dye.H("#F4BFA8"),
                stripe = Dye.H("#E09C88"),
                other = Dye.H("#1F8F8E"),
                belly = Dye.H("#FFF0D2"),
                paw = Dye.H("#FAD3C0"),
                iris = Dye.H("#6E9BD6"),
                collar = Dye.H("#FFF0D2"),
                size = 1.3f,
                fat = 1.1f,
                tail = 0.72f,
                knit = true,
            }, // Gus. No fur, one sweater
        };

        public readonly int id;
        public readonly Transform root;
        readonly Transform body,
            head,
            earL,
            earR,
            eyes,
            shut,
            t1,
            t2,
            t3;
        readonly Transform[] leg = new Transform[4];
        readonly Vector3[] legAt = new Vector3[4];
        readonly Vector3 bodyAt,
            headAt;
        Transform hat;
        int hatNow;
        float hatPop = 1;
        Vector3 hatTop;
        readonly Coat coat;

        /// <summary>Where the pose is going.</summary>
        public CatPose want;
        CatPose now;
        public float Size { get; }

        /// <summary>Metres per second over the ground, drives the legs.</summary>
        public float pace;

        /// <summary>Scratching: counts strokes while above zero. Licking and wagging the rump: 0..1.</summary>
        public float dig,
            lick,
            wiggle;

        /// <summary>0..1: a tail like a bottle brush; eyes closed with pleasure; fast asleep.</summary>
        public float puff;
        public bool happy,
            asleep;
        float puffed,
            happyFor;

        /// <summary>World position the head turns to, and how much it wants to (0..1).</summary>
        public Vector3 look;
        public float interest;
        float lookYaw,
            lookPitch,
            lookW,
            phase,
            run,
            breath,
            blink = 2,
            blinkT,
            ear = 3,
            earT,
            earSide,
            tailA,
            tailB,
            tailC,
            tailX,
            tailY,
            clock,
            snap = 11;
        Quaternion was = Quaternion.identity;
        Wobble squash,
            nod;

        public CatRig(int id, Transform parent)
        {
            this.id = id;
            coat = coats[id];
            Size = coat.size * 1.12f;
            root = Lib.Make("cat", parent).transform;
            root.name = Content.CatNames[id];
            clock = id * 3.7f;
            Dye.Coat(
                root,
                "cat" + id,
                Paint,
                coat.knit
                    ? p =>
                        p is "body" ? Dye.Knit
                        : p.StartsWith("leg") || p.StartsWith("tail") ? Dye.Paint
                        : -1
                    : null
            );
            Transform P(string n) => Lib.Part(root, n) ?? root;
            body = P("body");
            head = P("head");
            earL = P("ear_l");
            earR = P("ear_r");
            eyes = P("eyes");
            shut = P("eyes_shut");
            t1 = P("tail_1");
            t2 = P("tail_2");
            t3 = P("tail_3");
            bodyAt = body.localPosition;
            headAt = head.localPosition;
            shut.gameObject.SetActive(false);
            string[] n = { "leg_fl", "leg_fr", "leg_bl", "leg_br" };
            for (int i = 0; i < 4; i++)
            {
                leg[i] = P(n[i]);
                legAt[i] = leg[i].localPosition;
            }
            hatTop = new Vector3(0, 0.25f, 0.09f);
            if (head.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
            {
                float top = 0;
                foreach (var v in f.sharedMesh.vertices)
                    if (Mathf.Abs(v.x) < 0.03f && Mathf.Abs(v.z - 0.09f) < 0.05f && v.y > top)
                        top = v.y;
                if (top > 0.1f)
                    hatTop.y = top;
            }
            if (Game.Light)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.transform != body && r.transform != head && r.transform != t2)
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var e in new[] { eyes, shut })
                if (e.TryGetComponent<Renderer>(out var er))
                    er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            want = now = CatPose.Stand;
        }

        Color32 Paint(Color32 c, Vector3 v, string part)
        {
            var k = coat;
            bool grey = Mathf.Abs(c.r - c.g) < 6 && Mathf.Abs(c.g - c.b) < 6;
            bool tail = part.StartsWith("tail"),
                limb = part.StartsWith("leg"),
                ear = part.StartsWith("ear");
            if (grey && c.r is > 220 and < 247) // plain fur
            {
                if (k.knit)
                    return part == "body" ? k.other : k.main;
                if (k.calico && (part == "ear_r" || part == "leg_bl"))
                    return k.stripe;
                if (k.calico && part is "tail_3")
                    return k.other;
                if (k.points)
                {
                    if (limb || tail || ear)
                        return k.stripe;
                    if (part == "head")
                        return Color.Lerp(
                            k.stripe,
                            k.main,
                            Mathf.SmoothStep(0, 1, (new Vector2(v.x * 0.9f, (v.y - 0.04f) * 1.1f).magnitude - 0.035f) / 0.10f + (v.z < 0.17f ? 1 : 0))
                        );
                }
                if (part == "body")
                    return Color.Lerp(k.belly, k.main, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.10f, 0.06f, v.y)));
                return k.main;
            }
            if (grey && c.r is > 100 and < 160) // stripes and patches
            {
                if (k.knit)
                    return part == "body" ? k.belly : k.stripe;
                if (k.points)
                    return part is "body" ? Color.Lerp(k.main, k.stripe, 0.16f)
                        : part == "head" ? Color.Lerp(k.main, k.stripe, v.y > 0.12f ? 0.25f : 0.75f)
                        : k.stripe;
                if (k.calico)
                    return
                        part == "ear_l"
                        || part is "tail_1" or "tail_3"
                        || part == "body" && Mathf.Repeat(v.z * 4.7f + 0.16f, 1) > 0.5f
                        || part == "head" && v.x < 0 && v.y < 0.13f
                        ? k.other
                        : k.stripe;
                return k.stripe;
            }
            if (Dye.Is(c, 255, 245, 223))
                return k.knit && part == "body" ? Dye.H("#E2482E")
                    : k.points && part == "head" ? k.stripe
                    : k.points && part == "body" ? k.belly
                    : k.paw;
            if (Dye.Is(c, 205, 174, 62))
                return k.iris;
            if (Dye.Is(c, 219, 197, 116))
                return Color.Lerp(k.iris, Color.white, 0.3f);
            if (part == "collar" && Dye.Is(c, 226, 72, 46))
                return k.collar;
            return c;
        }

        /// <summary>The hat of a level (3 to 6), popping on when fresh.</summary>
        public void Wear(int level, bool fresh)
        {
            int n = Mathf.Clamp(level - 2, 0, 4);
            if (n == hatNow)
                return;
            hatNow = n;
            if (hat)
            {
                Object.Destroy(hat.gameObject);
                hat = null;
            }
            if (n == 0 || !Lib.Has("cat_hat_" + n))
                return;
            hat = Lib.Make("cat_hat_" + n, head).transform;
            hat.localPosition = hatTop;
            hat.localRotation = Quaternion.Euler(
                -6,
                0,
                n == 1 ? 9
                    : n == 4 ? -7
                    : 4
            );
            hatPop = fresh ? 0 : 1;
            Hat();
        }

        void Hat()
        {
            if (!hat)
                return;
            var k = hatPop;
            var drop = k < 0.5f ? 1 - k * 2 : 0;
            var s = k < 0.5f ? 1 : 1 + 0.35f * Mathf.Exp(-(k - 0.5f) * 9) * Mathf.Sin((k - 0.5f) * 40);
            hat.localPosition = hatTop - Vector3.up * 0.012f + Vector3.up * (drop * drop * 0.9f);
            hat.localScale = new Vector3(1.04f * (2 - s), s, 1.04f * (2 - s)) * Mathf.Min(1, k * 6 + 0.01f);
        }

        public void Kick(float by) => squash.Kick(by * 13);

        public void Nod(float by) => nod.Kick(by * 13);

        /// <summary>How fast the next pose is reached: 11 is lively, 4 lazy, 25 a fright.</summary>
        public void Pose(in CatPose p, float speed = 11)
        {
            want = p;
            snap = speed;
        }

        public void Snap(in CatPose p)
        {
            want = now = p;
        }

        public Vector3 Head => head.position + root.up * (0.1f * Size);
        public Vector3 Nose => head.TransformPoint(new Vector3(0, 0.06f, 0.32f));
        public Vector3 Over => head.position + root.up * (0.42f * Size);
        public bool Hatted => hatNow > 0;

        public void Tick(float dt)
        {
            if (dt <= 0)
                return;
            clock += dt;
            now.To(want, 1 - Mathf.Exp(-snap * dt));
            float walk = Mathf.Clamp01(pace / 0.45f),
                quick = Mathf.Clamp01((pace - 2.6f) / 1.4f);
            run = Mathf.MoveTowards(run, quick, dt * 5);
            phase += pace / Size / Mathf.Lerp(0.46f, 1.25f, Mathf.Clamp01(pace / 5)) * 6.283f * dt;
            if (phase > 6283)
                phase -= 6283;
            float s = Mathf.Sin(phase),
                c = Mathf.Cos(phase);
            // the body: bobbing, breathing, leaning into turns
            breath +=
                dt
                * (
                    asleep ? 1.6f
                    : pace > 2 ? 9
                    : 2.6f
                );
            var air = Mathf.Sin(breath) * (asleep ? 0.022f : 0.010f);
            float jolt = squash.Tick(dt),
                nodding = nod.Tick(dt, 160, 13);
            float dug = dig > 0 ? 1 : 0,
                beat = dig * 6.283f,
                rub = happy ? 1 : 0;
            float turned = dt > 0 ? Mathf.DeltaAngle(0, (Quaternion.Inverse(was) * root.rotation).eulerAngles.y) / dt : 0;
            was = root.rotation;
            turned = Mathf.Clamp(turned, -300, 300);
            var at =
                bodyAt
                + new Vector3(
                    Mathf.Sin(clock * 21) * 0.016f * wiggle,
                    now.y + walk * (Mathf.Abs(c) * 0.018f * (1 - run) + (c * 0.045f + 0.02f) * run) + dug * Mathf.Abs(Mathf.Sin(beat)) * 0.012f,
                    now.z
                );
            body.localPosition = at;
            body.localRotation = Quaternion.Euler(
                now.pitch + walk * run * s * 9 - dug * Mathf.Sin(beat * 2) * 1.6f,
                Mathf.Sin(clock * 21) * 5 * wiggle + walk * (1 - run) * s * 3 + dug * Mathf.Sin(beat) * 3.5f,
                now.roll + walk * (1 - run) * s * 2.4f - turned * 0.02f + rub * Mathf.Sin(clock * 3.2f) * 5
            );
            root.localScale = Vector3.Scale(
                new Vector3(coat.fat, 1, 1) * Size,
                new Vector3(1 + jolt * 0.55f + air * 0.6f + puffed * 0.05f, 1 - jolt + air + puffed * 0.05f, 1 + jolt * 0.45f)
            );
            for (int i = 0; i < 4; i++)
            {
                ref var L = ref now.fl;
                if (i == 1)
                    L = ref now.fr;
                else if (i == 2)
                    L = ref now.bl;
                else if (i == 3)
                    L = ref now.br;
                Gait.Leg(phase, i, run, out var sw, out var up);
                float amp = walk * Mathf.Lerp(26, 52, Mathf.Clamp01(pace / 5)),
                    a = L.swing + sw * amp,
                    y = L.lift + up * walk * 0.05f,
                    z = L.slide;
                if (dug > 0 && i < 2)
                {
                    var b = Mathf.Sin(beat + i * 3.1416f);
                    a += 34 * b;
                    y += Mathf.Max(0, Mathf.Cos(beat + i * 3.1416f)) * 0.05f;
                    z += -b * 0.02f;
                }
                if (lick > 0 && i == 1)
                {
                    a += Mathf.Sin(clock * 9) * 9 * lick;
                    y += Mathf.Sin(clock * 9) * 0.012f * lick;
                }
                int side = i % 2 == 0 ? -1 : 1;
                leg[i].localPosition = legAt[i] + new Vector3(side * L.spread * 0.0032f, y, z);
                leg[i].localRotation = Quaternion.Euler(a, 0, side * L.spread);
            }
            Face(dt, walk, s, nodding);
            Tail(dt, walk, turned);
            if (hat && hatPop < 2)
            {
                hatPop += dt * 2.2f;
                Hat();
            }
        }

        void Face(float dt, float walk, float s, float nodding)
        {
            // the head is aimed in the cat's own space, not the body's, so that it stays level however the body sits
            var d = Quaternion.Inverse(root.rotation) * (look - head.position);
            float rest = now.head + now.pitch,
                yaw = 0,
                pitch = rest;
            if (interest > 0 && d.sqrMagnitude > 0.01f)
            {
                yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) < 125)
                {
                    yaw = Mathf.Clamp(yaw, -74, 74);
                    pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, rest - 42, rest + 38);
                }
                else
                    yaw = 0;
            }
            lookW = Mathf.MoveTowards(lookW, interest, dt * 4);
            var k = 1 - Mathf.Exp(-9 * dt);
            lookYaw += (yaw - lookYaw) * k;
            lookPitch += (pitch - rest - lookPitch) * k;
            head.localPosition = headAt + new Vector3(0, now.headY + nodding * 0.12f, 0);
            var still = Quaternion.Slerp(Quaternion.Euler(now.pitch, 0, 0), body.localRotation, 0.4f); // most of the bobbing stays below the neck
            head.localRotation =
                Quaternion.Inverse(still)
                * Quaternion.Euler(
                    rest
                        + lookPitch * lookW
                        + nodding * 60
                        - run * walk * s * 5
                        + lick * Mathf.Sin(clock * 9) * 8
                        + (dig > 0 ? Mathf.Sin(dig * 12.57f) * 2.5f : 0),
                    lookYaw * lookW + (dig > 0 ? Mathf.Sin(dig * 6.283f) * 5 : 0),
                    now.headTilt - lookYaw * lookW * 0.08f + (happy ? Mathf.Sin(clock * 3.2f + 0.8f) * 9 : 0)
                );
            blink -= dt;
            if (blink < 0)
            {
                blink = Random.Range(1.6f, 5.5f);
                blinkT = Random.value < 0.2f ? 0.34f : 0.13f;
            }
            blinkT -= dt;
            happyFor = happy ? 0.5f : happyFor - dt;
            bool closed = asleep || happyFor > 0 || blinkT > 0 || lick > 0.5f && Mathf.Sin(clock * 1.1f) > -0.2f;
            if (closed == eyes.gameObject.activeSelf)
            {
                eyes.gameObject.SetActive(!closed);
                shut.gameObject.SetActive(closed);
            }
            ear -= dt;
            if (ear < 0)
            {
                ear = Random.Range(1.2f, 4.5f);
                earT = 0.28f;
                earSide = Random.value < 0.5f ? -1 : 1;
            }
            earT = Mathf.Max(0, earT - dt);
            var tw = Mathf.Sin(earT / 0.28f * 9.4f) * 16 * Mathf.Clamp01(earT * 9);
            float back = now.ears;
            earL.localRotation = Quaternion.Euler(-back * 34 - (earSide < 0 ? tw : 0), -back * 24, back * 42);
            earR.localRotation = Quaternion.Euler(-back * 34 - (earSide > 0 ? tw : 0), back * 24, -back * 42);
        }

        /// <summary>Three links, each following the one before it a little late.</summary>
        void Tail(float dt, float walk, float turned)
        {
            puffed = Mathf.MoveTowards(puffed, puff, dt * (puff > puffed ? 9 : 0.55f));
            float lazy = asleep ? 0.15f : 1,
                sway =
                    (Mathf.Sin(clock * 1.5f) * 13 + Mathf.Sin(clock * 0.63f + id) * 9) * lazy * (1 - puffed)
                    + (happy ? Mathf.Sin(clock * 4) * 12 : 0)
                    + wiggle * Mathf.Sin(clock * 13) * 16
                    + walk * Mathf.Sin(phase) * 6,
                lift = now.tail + puffed * 12 - run * 38 + Mathf.Sin(clock * 1.1f + 1) * 4 * lazy;
            var k = 1 - Mathf.Exp(-12 * dt);
            var slow = 1 - Mathf.Exp(-7 * dt);
            tailA += (Mathf.Clamp(sway - turned * 0.10f, -55, 55) - tailA) * k;
            tailB += (tailA * 1.1f - tailB) * slow;
            tailC += (tailB * 1.2f - tailC) * slow;
            tailX += (lift - tailX) * k;
            tailY += ((lift - now.tail) * 0.5f - tailY) * slow;
            var curl = now.curl;
            var still = 1 - Mathf.Clamp01(curl / 50) * 0.75f;
            t1.localRotation = Quaternion.Euler(tailX, now.tailYaw + tailA * still, 0);
            t2.localRotation = Quaternion.Euler(now.bend + tailY * 0.7f - run * 26 + Mathf.Sin(clock * 1.3f) * 5 * lazy, 0, curl - tailB * 0.55f * still);
            t3.localRotation = Quaternion.Euler(now.bend * 0.5f + Mathf.Sin(clock * 1.7f + 0.6f) * 9 * lazy, 0, curl * 0.8f - tailC * 0.7f * still);
            var w = coat.tail * (1 + puffed * 1.05f);
            t1.localScale = new Vector3(w, 1, w);
            t2.localScale = new Vector3(1, 1, 1);
            t3.localScale = Vector3.one; // the rest inherits the width
        }
    }
}
