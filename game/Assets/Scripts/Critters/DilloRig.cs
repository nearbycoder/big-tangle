using UnityEngine;

namespace BigTangle
{
    /// <summary>How an armadillo holds itself, as offsets from standing straight.</summary>
    public struct DilloPose
    {
        public float y,
            pitch,
            roll,
            head,
            tail,
            front,
            back,
            tuck;

        public void To(in DilloPose o, float k)
        {
            y += (o.y - y) * k;
            pitch += (o.pitch - pitch) * k;
            roll += (o.roll - roll) * k;
            head += (o.head - head) * k;
            tail += (o.tail - tail) * k;
            front += (o.front - front) * k;
            back += (o.back - back) * k;
            tuck += (o.tuck - tuck) * k;
        }

        public static readonly DilloPose Stand = new(),
            Sniff =
                new()
                {
                    y = -0.012f,
                    pitch = 7,
                    head = 24,
                    tail = -10,
                    front = -8,
                },
            Dig =
                new()
                {
                    y = -0.015f,
                    pitch = 15,
                    head = 16,
                    tail = -24,
                    front = -38,
                    back = -10,
                },
            Rear =
                new()
                {
                    y = 0.075f,
                    pitch = -50,
                    head = 34,
                    tail = 46,
                    front = 34,
                    back = 50,
                    tuck = 0.01f,
                },
            Flop =
                new()
                {
                    y = -0.075f,
                    pitch = 1,
                    head = 10,
                    tail = -6,
                    front = -62,
                    back = 58,
                    tuck = 0.05f,
                },
            Back =
                new()
                {
                    y = 0.012f,
                    roll = 180,
                    head = -20,
                    front = 12,
                    back = -12,
                    tuck = -0.01f,
                },
            Crouch =
                new()
                {
                    y = -0.04f,
                    pitch = -3,
                    head = 16,
                    front = -14,
                    back = 14,
                    tuck = 0.03f,
                };
    }

    /// <summary>The two bodies of an armadillo, on its feet and rolled up, its colours, and every movement that is not a decision.</summary>
    public sealed class DilloRig
    {
        static readonly (Color shell, Color light, Color seam, Color hide, Color lace, float size)[] coats =
        {
            (Dye.H("#DB6C4B"), Dye.H("#EB8C5C"), Dye.H("#863D37"), Dye.H("#EEA975"), Dye.H("#FFF0D2"), 1.02f), // Roly, as nature made him
            (Dye.H("#F2B134"), Dye.H("#F9CE62"), Dye.H("#9A5A22"), Dye.H("#E8B488"), Dye.H("#FFFDF6"), 1.24f), // Dozer, a size up
            (Dye.H("#1F8F8E"), Dye.H("#37ABA2"), Dye.H("#14524F"), Dye.H("#E3BE98"), Dye.H("#F6D77A"), 0.84f), // Pill, small and quick
            (Dye.H("#E887A6"), Dye.H("#F6B3C6"), Dye.H("#8B4C86"), Dye.H("#F6D3BC"), Dye.H("#FFF0D2"), 1.06f), // Margaret, with a bow
        };
        public readonly int id;
        public readonly Transform root,
            walker,
            ball;
        readonly Transform body,
            head,
            tail;
        readonly Transform[] leg = new Transform[4];
        readonly Vector3[] legAt = new Vector3[4];
        readonly Vector3 bodyAt;
        public float Size { get; }

        /// <summary>Rolled up?</summary>
        public bool Curled { get; private set; }
        public DilloPose want;
        DilloPose now;
        float snap = 10;
        public float pace,
            dig,
            kick,
            shiver;
        public Vector3 look;
        public float interest;
        public bool asleep;
        float yaw,
            pitch,
            w,
            phase,
            breath,
            clock;
        Wobble squash;
        public Vector3 Over => Curled ? ball.position + Vector3.up * (0.75f * Size) : head.position + Vector3.up * (0.36f * Size);

        /// <summary>Radius of the rolled up shell.</summary>
        public float Shell => 0.42f * Size;

        public DilloRig(int id, Transform parent)
        {
            this.id = id;
            Size = coats[id].size * 1.06f;
            root = new GameObject(Content.DilloNames[id]).transform;
            root.SetParent(parent, false);
            walker = Lib.Make("armadillo", root).transform;
            ball = Lib.Make("armadillo_ball", root).transform;
            foreach (var t in new[] { walker, ball })
                Dye.Coat(t, "dillo" + id + t.name, Paint);
            clock = id * 5.1f;
            Transform P(string n) => Lib.Part(walker, n) ?? walker;
            body = P("body");
            head = P("head");
            tail = P("tail");
            bodyAt = body.localPosition;
            string[] n = { "leg_fl", "leg_fr", "leg_bl", "leg_br" };
            for (int i = 0; i < 4; i++)
            {
                leg[i] = P(n[i]);
                legAt[i] = leg[i].localPosition;
            }
            if (id == 3)
            {
                Bow(head, new Vector3(0, 0.104f, 0.02f), 1, Quaternion.Euler(-18, 0, 0));
                Bow(ball, new Vector3(-0.075f, 0.235f, 0.375f), 1.35f, Quaternion.Euler(52, 0, 0));
            }
            if (Game.Light)
                foreach (var r in walker.GetComponentsInChildren<Renderer>(true))
                    if (r.transform != body)
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ball.gameObject.SetActive(false);
        }

        static void Bow(Transform on, Vector3 at, float size, Quaternion turn)
        {
            Color c = Dye.H("#8B4C86"),
                l = Dye.H("#A866A0");
            var s = new Shape();
            foreach (var x in new[] { 1, -1 })
                s.Box(new(x * 0.045f, 0.012f, 0), new(0.052f, 0.072f, 0.030f), c, Quaternion.Euler(0, 0, x * 12), 1, Dye.Knit)
                    .Box(new(x * 0.072f, 0.018f, 0), new(0.016f, 0.092f, 0.036f), l, Quaternion.Euler(0, 0, x * 12), 1, Dye.Knit);
            s.Box(Vector3.zero, new(0.032f, 0.040f, 0.042f), l, null, 0.8f, Dye.Knit);
            var g = s.Put("bow", on, at);
            g.transform.localRotation = turn;
            g.transform.localScale = Vector3.one * size;
        }

        Color32 Paint(Color32 c, Vector3 v, string part)
        {
            var k = coats[id];
            if (Dye.Is(c, 219, 108, 75))
                return k.shell;
            if (Dye.Is(c, 235, 140, 92))
                return k.light;
            if (Dye.Is(c, 134, 61, 55))
                return k.seam;
            if (Dye.Is(c, 238, 169, 117, 12))
                return k.hide;
            if (Dye.Is(c, 246, 201, 159))
                return Color.Lerp(k.hide, Dye.H("#FFF0D2"), 0.45f);
            if (Dye.Is(c, 255, 240, 210, 4) && part == "body" && v.y > -0.05f)
                return k.lace;
            return Dye.Is(c, 213, 148, 117, 12) ? Color.Lerp(k.hide, new Color(0.1f, 0.05f, 0.12f), 0.18f) : c;
        }

        public void Pose(in DilloPose p, float speed = 10)
        {
            want = p;
            snap = speed;
        }

        public void Snap(in DilloPose p)
        {
            want = now = p;
        }

        public void Kick(float by) => squash.Kick(by * 13);

        /// <summary>Rolls up or unrolls, with a pop.</summary>
        public void Curl(bool curled, bool quiet = false)
        {
            if (Curled == curled)
                return;
            Curled = curled;
            walker.gameObject.SetActive(!curled);
            ball.gameObject.SetActive(curled);
            if (quiet)
                return;
            Kick(curled ? 0.42f : -0.42f);
            Sfx.Play("armadillo_pop", root.position, 0.55f, 1.12f / Size * (curled ? 1 : 1.2f), 0.06f, 0.03f, 30);
            Fx.Dust(root.position + Vector3.up * 0.15f, Vector3.up, Dye.H("#E3B57E"), 6);
        }

        /// <summary>at = where it touches the ground, roll = how the ball lies, high = distance from the ground to the middle of the ball.</summary>
        public void Tick(float dt, Vector3 at, float heading, Quaternion roll, float high)
        {
            clock += dt;
            float jolt = squash.Tick(dt, 170, 10);
            breath += dt * (asleep ? 1.7f : 2.8f);
            var air = Mathf.Sin(breath) * (asleep ? 0.028f : 0.012f);
            root.SetPositionAndRotation(at, Quaternion.identity);
            if (Curled)
            {
                ball.localPosition = Vector3.up * high + new Vector3(Mathf.Sin(clock * 61), 0, Mathf.Cos(clock * 53)) * (0.014f * shiver);
                ball.localRotation = roll;
                root.localScale = new Vector3(1 + jolt * 0.5f + air, 1 - jolt + air, 1 + jolt * 0.5f + air);
                ball.localScale = Vector3.one * Size;
                return;
            }
            now.To(want, 1 - Mathf.Exp(-snap * dt));
            float walk = Mathf.Clamp01(pace / 0.35f),
                run = Mathf.Clamp01((pace - 1.6f) / 1.2f);
            phase += pace / Size / 0.42f * 6.283f * dt;
            if (phase > 6283)
                phase -= 6283;
            float s = Mathf.Sin(phase),
                c = Mathf.Cos(phase),
                beat = dig * 6.283f,
                dug = dig > 0 ? 1 : 0;
            root.localRotation = Quaternion.Euler(0, heading, 0);
            root.localScale = Vector3.one;
            walker.localScale = new Vector3(1 + jolt * 0.5f + air, 1 - jolt + air, 1 + jolt * 0.5f) * Size;
            walker.localPosition = new Vector3(Mathf.Sin(clock * 57), 0, 0) * (0.012f * shiver);
            body.localPosition = bodyAt + new Vector3(0, now.y + walk * Mathf.Abs(c) * 0.016f, 0);
            body.localRotation = Quaternion.Euler(
                now.pitch + dug * Mathf.Sin(beat * 2) * 2.5f,
                walk * s * 5 + dug * Mathf.Sin(beat) * 6,
                now.roll + walk * s * 6 + kick * Mathf.Sin(clock * 7) * 8
            ); // a waddle
            for (int i = 0; i < 4; i++)
            {
                Gait.Leg(phase, i, run, out var sw, out var up);
                float a = (i < 2 ? now.front : now.back) + sw * 30 * walk,
                    y = now.tuck + up * walk * 0.035f;
                if (dug > 0 && i < 2)
                {
                    a += 42 * Mathf.Sin(beat + i * 3.14f);
                    y += Mathf.Max(0, Mathf.Cos(beat + i * 3.14f)) * 0.04f;
                }
                if (kick > 0)
                    a += Mathf.Sin(clock * 9 + i * 1.7f) * 24 * kick;
                leg[i].localPosition = legAt[i] + Vector3.up * y;
                leg[i].localRotation = Quaternion.Euler(a, 0, 0);
            }
            var d = Quaternion.Inverse(walker.rotation) * (look - head.position);
            float ty = 0,
                tp = 0;
            if (interest > 0 && d.sqrMagnitude > 0.01f)
            {
                ty = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(ty) > 115)
                    ty = 0;
                else
                {
                    ty = Mathf.Clamp(ty, -55, 55);
                    tp = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -32, 24);
                }
            }
            var k = 1 - Mathf.Exp(-7 * dt);
            w = Mathf.MoveTowards(w, interest, dt * 3);
            yaw += (ty - yaw) * k;
            pitch += (tp - pitch) * k;
            var nose = want.head > 20 && !asleep ? Mathf.Sin(clock * 15) * 3 * Mathf.Clamp01(Mathf.Sin(clock * 2.1f) * 3) : 0;
            head.localRotation = Quaternion.Euler(now.head + pitch * w + nose + Mathf.Sin(phase * 2) * 2.5f * walk, yaw * w, Mathf.Sin(clock * 1.3f) * 2);
            tail.localRotation = Quaternion.Euler(now.tail + Mathf.Sin(clock * 2.3f) * 4, Mathf.Sin(clock * 3.1f) * 9 + s * 16 * walk, 0);
        }
    }
}
