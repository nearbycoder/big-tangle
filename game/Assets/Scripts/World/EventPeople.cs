using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Somebody who came to look: waddles where you send them, around everything solid, looks at things, cheers, takes pictures.</summary>
    public sealed class Walker : MonoBehaviour
    {
        static readonly Color Sky = EventShape.Hex("#8FD0E0"),
            Mustard = EventShape.Hex("#F2B134"),
            Teal = EventShape.Hex("#1F8F8E"),
            Tomato = EventShape.Hex("#E2482E"),
            Cream = EventShape.Hex("#FFF0D2"),
            Sand = Color.Lerp(EventShape.Hex("#EBC183"), Cream, 0.25f),
            Sage = Color.Lerp(EventShape.Hex("#93A876"), EventShape.Hex("#4F9160"), 0.35f),
            Coral = EventShape.Hex("#F47F5C"),
            Straw = EventShape.Hex("#F6E2B8");

        /// <summary>Other shirts for the same people. The first set is how they come out of the box.</summary>
        static readonly Dictionary<string, (Color from, string to)[][]> Wardrobe = new()
        {
            ["tourist_a"] = new[]
            {
                null,
                new[] { (Sky, "#F47F5C"), (Sand, "#14605F"), (Sage, "#FFF0D2"), (Teal, "#8B4C86") },
                new[] { (Sky, "#F2B134"), (Sand, "#5E2C50"), (Sage, "#1F8F8E"), (Teal, "#E2482E") },
                new[] { (Sky, "#F29BB4"), (Sand, "#A66B43"), (Sage, "#8B4C86"), (Teal, "#FFF0D2") },
            },
            ["tourist_b"] = new[]
            {
                null,
                new[] { (Mustard, "#1F8F8E"), (Tomato, "#F2B134"), (Coral, "#9AD8BC"), (Teal, "#E2482E") },
                new[] { (Mustard, "#F29BB4"), (Tomato, "#8B4C86"), (Coral, "#8B4C86"), (Teal, "#F2B134") },
            },
            ["tourist_c"] = new[]
            {
                null,
                new[] { (Teal, "#F2B134"), (Tomato, "#14605F"), (Mustard, "#E2482E") },
                new[] { (Teal, "#F47F5C"), (Tomato, "#5E2C50"), (Mustard, "#9AD8BC") },
            },
        };
        static readonly Dictionary<(Mesh, int), Mesh> dyed = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            dyed.Clear();
            Crowd.Clear();
        }

        static readonly List<Walker> Crowd = new();

        public Transform Body,
            Head,
            Jaw,
            ArmL,
            ArmR;
        Transform balloon;
        Quaternion balloonHome;
        Vector3 headHome,
            velocity;
        float phase,
            seed,
            step,
            talk,
            hop,
            squash = 1,
            squashV,
            look,
            lookSide,
            armL,
            armR,
            armOut,
            tilt,
            size = 1;
        readonly Dictionary<Transform, Quaternion> home = new();

        /// <summary>Where this one is going, and how fast (metres per second).</summary>
        public Vector3 To;
        public float Pace = 1.35f;

        /// <summary>True when there.</summary>
        public bool Here { get; private set; } = true;

        /// <summary>What the eyes and, once standing, the feet turn to.</summary>
        public Vector3? Eyes;

        /// <summary>0..1: both hands up, the camera before the eyes, a slow shake of the head, a nod.</summary>
        public float Arms,
            Photo,
            No,
            Yes;
        public bool Ghost;
        public float Voice = 1.4f;
        float arms,
            cam,
            no,
            yes;
        public string Kind { get; private set; }
        public Vector3 Face => Head ? Head.position + Vector3.up * (0.22f * transform.lossyScale.y) : transform.position + Vector3.up * 1.3f;
        public float Yaw => transform.eulerAngles.y;

        /// <summary>Makes somebody. kind is the model, clothes picks from the wardrobe.</summary>
        public static Walker Make(string kind, int clothes, Transform parent, Vector3 at, float yaw)
        {
            var g = Lib.Make(kind, parent);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var w = g.AddComponent<Walker>();
            w.Kind = kind;
            w.To = at;
            w.Find();
            if (Wardrobe.TryGetValue(kind, out var sets) && sets[clothes % sets.Length] is { } set)
                foreach (var f in g.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!f.sharedMesh || !f.sharedMesh.isReadable)
                        continue;
                    var key = (f.sharedMesh, clothes % sets.Length);
                    if (!dyed.TryGetValue(key, out var m) || !m)
                        dyed[key] = m = EventShape.Dye(f.sharedMesh, (p, c) =>
                        {
                            foreach (var (from, to) in set)
                                if (EventShape.Same(c, from) && c.maxColorComponent > from.maxColorComponent * 0.66f)
                                    return EventShape.Swap(c, from, EventShape.Hex(to));
                            return c;
                        });
                    f.sharedMesh = m;
                }
            return w;
        }

        void Find()
        {
            seed = Random.value * 50;
            Transform P(string n)
            {
                var t = Lib.Part(transform, n);
                if (t)
                    home[t] = t.localRotation;
                return t;
            }
            Body = P("body");
            Head = P("head");
            Jaw = P("jaw");
            ArmL = P("arm_l");
            ArmR = P("arm_r");
            balloon = P("balloon");
            if (Jaw && Head && Jaw.parent != Head)
            {
                Jaw.SetParent(Head, true);
                home[Jaw] = Jaw.localRotation;
            }
            if (Head)
                headHome = Head.localPosition;
            if (balloon)
                balloonHome = balloon.localRotation;
        }

        void OnEnable() => Crowd.Add(this);

        void OnDisable() => Crowd.Remove(this);

        // ---- doing things ------------------------------------------------------------------------------------------------------------------------
        public void Go(Vector3 to, float pace = 1.35f)
        {
            to.y = 0;
            To = to;
            Pace = pace;
            Here = false;
        }

        /// <summary>A little jump for joy.</summary>
        public void Hop(float high = 1)
        {
            if (hop <= 0)
            {
                hop = 0.42f;
                squashV += 5 * high;
            }
        }

        /// <summary>Says something in no known language.</summary>
        public void Babble(float seconds = 0.8f) => talk = Mathf.Max(talk, seconds);

        /// <summary>Squash and stretch: negative squats.</summary>
        public void Squash(float v) => squashV += v;

        public bool Talking => talk > 0;

        // ---- every frame -------------------------------------------------------------------------------------------------------------------------
        void Update()
        {
            if (!Game.Playing && !Always)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f),
                t = Time.time + seed;
            Walk(dt);
            float S(float a, float b, float k = 7) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-k * dt));
            arms = S(arms, Arms, 9);
            cam = S(cam, Photo, 8);
            no = S(no, No);
            yes = S(yes, Yes);
            var v = velocity.magnitude;
            phase += v * dt * 4.6f / Mathf.Max(size, 0.5f);
            var go = Mathf.Clamp01(v / 0.9f);
            if (go > 0.3f && Mathf.Floor(phase / Mathf.PI) != step)
            {
                step = Mathf.Floor(phase / Mathf.PI);
                Sfx.Play("step_dirt", transform.position, 0.16f, 1.2f, 0.1f, 0.05f, 14);
            }
            float sway = Mathf.Sin(phase),
                up = Mathf.Abs(Mathf.Cos(phase)) * 0.055f * go,
                breath = Mathf.Sin(t * 1.9f) * 0.012f;
            hop = Mathf.Max(0, hop - dt);
            var air = hop > 0 ? Mathf.Sin((1 - hop / 0.42f) * Mathf.PI) * 0.32f : 0;
            squashV += ((1 - squash) * 180 - squashV * 11) * dt;
            squash += squashV * dt;
            squash = Mathf.Clamp(squash, 0.6f, 1.4f);
            transform.localScale = new Vector3(size / Mathf.Sqrt(squash), size * squash, size / Mathf.Sqrt(squash));
            var p = transform.position;
            p.y = Ground + (up + air) * size;
            transform.position = p;
            var r = transform.eulerAngles;
            tilt = S(tilt, go * sway * 6.5f, 14);
            transform.rotation = Quaternion.Euler(go * 2.5f, r.y, tilt);
            if (Head)
            {
                float want = 0,
                    side = 0;
                if (Eyes is { } e)
                {
                    var d = transform.InverseTransformPoint(e) - transform.InverseTransformPoint(Face);
                    side = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -62, 62);
                    want = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -42, 34);
                }
                look = S(look, want, 6);
                lookSide = S(lookSide, side, 6);
                var chat = talk > 0 ? Mathf.Sin(t * 13) * 3 : 0;
                Turn(
                    Head,
                    Quaternion.Euler(
                        look + chat + Mathf.Sin(t * 7) * 11 * yes,
                        lookSide + Mathf.Sin(t * 6.4f) * 24 * no,
                        -tilt * 0.6f + Mathf.Sin(t * 0.8f) * 2
                    )
                );
                Head.localPosition = headHome + Vector3.up * (breath + up * 0.15f);
            }
            if (Jaw)
            {
                var open = talk > 0 ? Mathf.Abs(Mathf.Sin(t * 17)) * 14 : Mathf.Max(arms * 15, look < -22 ? 8 : 0);
                Turn(Jaw, Quaternion.Euler(open, 0, 0));
            }
            if (talk > 0)
            {
                talk -= dt;
                if (Mathf.Repeat(t, 0.13f) < dt)
                    Sfx.Play("hank_blip", Face, 0.20f, Voice, 0.14f, 0.05f, 16);
            }
            var wave = Mathf.Sin(t * 11) * 14 * arms;
            bool both = Kind == "tourist_a" && !Clerk;
            armL = S(armL, Mathf.Lerp(-sway * 20 * go, -128 + wave, arms), 12);
            armR = S(armR, Mathf.Lerp(sway * 20 * go, -128 + (both ? wave : -wave), arms), 12);
            float lift = -52 * cam,
                other = Kind == "tourist_a" ? lift : 0;
            if (both)
                armL = armR = Mathf.Lerp((armL + armR) / 2, armL, arms) * (1 - cam);
            armOut = S(armOut, arms * 16);
            if (ArmL)
                Turn(ArmL, Quaternion.Euler(armL + lift, 0, (both ? 0 : armOut) + breath * 120));
            if (ArmR)
                Turn(ArmR, Quaternion.Euler(armR + other, 0, (both ? 0 : -armOut) - breath * 120));
            if (balloon)
                balloon.rotation =
                    Quaternion.Euler(Mathf.Sin(t * 1.3f) * 5 - velocity.z * 5, transform.eulerAngles.y, Mathf.Cos(t * 1.1f) * 5 + velocity.x * 5) * balloonHome;
            Extra?.Invoke(this, dt);
        }

        /// <summary>For those who bring something along: runs after the pose, every frame.</summary>
        public System.Action<Walker, float> Extra;

        /// <summary>Uses the two hands one by one, although he is made from the man with the camera.</summary>
        public bool Clerk;

        /// <summary>The height of the floor, for stairs.</summary>
        public float Ground;

        /// <summary>Also moves while the player is not in charge.</summary>
        public bool Always;

        void Turn(Transform part, Quaternion by) => part.localRotation = home[part] * by;

        public float Size
        {
            set
            {
                size = value;
                transform.localScale = Vector3.one * value;
            }
            get => size;
        }

        void Walk(float dt)
        {
            var p = transform.position;
            var d = To - p;
            d.y = 0;
            var m = d.magnitude;
            var wish = Vector3.zero;
            if (!Here)
            {
                if (m < 0.22f)
                {
                    Here = true;
                }
                else
                    wish = d / m * Mathf.Min(Pace, 0.35f + m * 1.6f);
            }
            if (!Ghost && !Here)
            {
                wish = Round(p, wish);
                foreach (var o in Crowd)
                {
                    if (o == this || o.Ghost)
                        continue;
                    var a = p - o.transform.position;
                    a.y = 0;
                    var r = a.magnitude;
                    if (r > 0.01f && r < 0.85f)
                        wish += (a / r + Vector3.Cross(Vector3.up, a / r) * 0.6f) * ((0.85f - r) * 2.2f);
                }
            }
            if (Player.I && !Ghost)
            {
                var a = p - Player.I.Feet;
                if (Mathf.Abs(a.y) < 1.2f)
                {
                    a.y = 0;
                    var r = a.magnitude;
                    if (r > 0.01f && r < 0.95f)
                        wish += a / r * ((0.95f - r) * 5) + Vector3.Cross(Vector3.up, a / r) * ((0.95f - r) * (Here ? 0 : 2));
                }
            } // everybody makes room for the one with the shears
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(wish, Mathf.Max(Pace, 2) * 1.2f), 1 - Mathf.Exp(-7 * dt));
            if (velocity.sqrMagnitude < 0.0025f && wish == Vector3.zero)
                velocity = Vector3.zero;
            p += velocity * dt;
            transform.position = p;
            var face = Yaw;
            float turn = 0;
            if (velocity.sqrMagnitude > 0.09f && !Here)
            {
                face = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
                turn = 260;
            }
            else if (Eyes is { } e)
            {
                var to = e - p;
                var far = Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(far) > 24 || Here && Mathf.Abs(far) > 2)
                {
                    face = Yaw + far;
                    turn = 150;
                }
            }
            if (turn > 0)
                transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(Yaw, face, turn * dt), 0);
        }

        /// <summary>Bends a wish to walk around the dish and everything else that stands in the way.</summary>
        static Vector3 Round(Vector3 p, Vector3 wish)
        {
            var speed = wish.magnitude;
            if (speed < 0.01f)
                return wish;
            foreach (var o in EventKit.Walls)
            {
                var a = new Vector3(p.x - o.x, 0, p.z - o.y);
                var r = a.magnitude;
                var room = o.z + 0.45f;
                if (r > room + 1.4f || r < 0.01f)
                    continue;
                var n = a / r;
                var into = -Vector3.Dot(wish, n);
                if (into <= 0 && r > room)
                    continue;
                var k = Mathf.Clamp01((room + 1.4f - r) / 1.4f);
                var side = Vector3.Cross(Vector3.up, n);
                if (Vector3.Dot(side, wish) < 0)
                    side = -side;
                wish += n * (Mathf.Max(into, 0) * k) + side * (speed * 0.7f * k);
                if (r < room)
                    wish += n * ((room - r) * 4);
            }
            return Vector3.ClampMagnitude(wish, speed * 1.15f);
        }
    }

    /// <summary>Things that all the events need.</summary>
    public static class EventKit
    {
        /// <summary>The colour of the yard when it flies.</summary>
        public static readonly Color Dust = new(0.97f, 0.86f, 0.67f);
        static readonly Dictionary<string, float> Wide = new()
        {
            ["booth"] = 1.6f,
            ["striker"] = 1,
            ["hank"] = 3.2f,
            ["barn"] = 4.6f,
            ["slack"] = 2.2f,
            ["gift"] = 4.2f,
            ["cattery"] = 2.6f,
            ["ranch"] = 3.2f,
            ["diner"] = 4.6f,
            ["tower"] = 3.4f,
            ["motel"] = 5.5f,
        };
        static readonly List<Vector3> walls = new();

        /// <summary>Round things that nobody walks through: x, z and radius. The dish, the feet of the arch and whatever Town has built.</summary>
        public static IReadOnlyList<Vector3> Walls
        {
            get
            {
                if (walls.Count > 0)
                    return walls;
                walls.Add(new(0, 0, 13.3f));
                walls.Add(new(5.06f, -38, 0.9f));
                walls.Add(new(-5.06f, -38, 0.9f));
                foreach (var p in Town.Places)
                    if (Wide.TryGetValue(p.id, out var r))
                        walls.Add(new(p.x, p.z, r));
                return walls;
            }
        }

        /// <summary>Is this spot out of the player's sight (behind, or too far away to notice)?</summary>
        public static bool Unseen(Vector3 at, float far = 60)
        {
            if (!Player.I)
                return true;
            var d = at + Vector3.up - Player.I.Eye;
            return d.magnitude > far || Vector3.Dot(d.normalized, Player.I.Look) < 0.25f;
        }

        public static float Pay(float start, float perDay) => Mathf.Round((start + perDay * Game.I.Save.day) * Game.I.Econ.Legacy);

        /// <summary>Runs from 0 to 1 and a bit too far before it settles.</summary>
        public static float Overshoot(float t)
        {
            t = Mathf.Clamp01(t) - 1;
            return 1 + t * t * (2.7f * t + 1.7f);
        }

        public static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>A flash of somebody's camera.</summary>
        public static void Flash(Vector3 at)
        {
            Fx.Glow(at, new Color(1, 0.98f, 0.92f), 1.5f, 0.10f);
            Fx.Glow(at, new Color(0.85f, 0.93f, 1), 0.5f, 0.28f);
            Sfx.Play("ui_tick", at, 0.35f, 1.9f, 0.06f, 0.03f, 20);
        }
    }
}
