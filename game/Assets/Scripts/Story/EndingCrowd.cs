using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>On the last night everybody comes out with a lantern and says nothing much.</summary>
    public sealed class EndingCrowd : MonoBehaviour
    {
        sealed class One
        {
            public Transform t,
                head,
                armL,
                armR,
                lantern;
            public Quaternion headRest,
                armLRest,
                armRRest;
            public Vector3 home,
                hand;
            public float yaw,
                phase,
                size,
                hx,
                hy,
                lift;
            public Light lamp;
            public Renderer glow;
            public int line;
        }

        readonly List<One> all = new();
        MaterialPropertyBlock block;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        float light = 1,
            quiet;

        /// <summary>What they look at. Null: Pearl when she is close, else the ball.</summary>
        public Vector3? Watch;

        /// <summary>How bright the lanterns burn, 0..1.</summary>
        public float Lanterns = 1;

        /// <summary>Everybody looks at their shoes.</summary>
        public float Sad;

        /// <summary>For close pictures: less light on the faces, at once.</summary>
        public float Soft = 1;
        static readonly (string who, float x, float z, string tint, float size, int line)[] Guests =
        {
            ("tourist_a", -4.8f, -17.2f, "#FFFFFF", 1, 0),
            ("tourist_b", -3.3f, -17.9f, "#FFFFFF", 1, -1),
            ("waitress", 2.4f, -17.9f, "#FFFFFF", 1, 1),
            ("tourist_c", 13.2f, 33.0f, "#FFFFFF", 1, 2),
            ("tourist_a", 3.2f, -26.5f, "#D8C8F0", 0.97f, 3),
            ("tourist_c", -11.6f, -16.4f, "#F6D3B0", 0.94f, -1),
            ("tourist_b", 9.4f, -15.6f, "#CFE6DA", 1.03f, -1),
            ("tourist_a", 15.6f, 31.4f, "#F2C7BE", 1.02f, -1),
            ("tourist_b", -17.4f, -7.6f, "#EBD6A8", 0.96f, -1),
            ("tourist_c", 17.6f, -4.2f, "#C9D2F0", 1, -1),
        };
        static readonly (Speaker who, string text)[] Lines =
        {
            (Speaker.None, "\"I had a whole speech. It's gone.\""),
            (Speaker.Waitress, "Whatever she eats, it's on the house."),
            (Speaker.None, "\"Thirty years I've been sending postcards of that ball.\""),
            (Speaker.None, "\"We only stopped for the restroom.\""),
        };

        public static EndingCrowd Make(Transform parent)
        {
            var g = new GameObject("People with lanterns");
            g.transform.SetParent(parent, false);
            return g.AddComponent<EndingCrowd>();
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            var lantern = Lantern();
            int n = Game.Light ? 6 : Guests.Length;
            for (int i = 0; i < n; i++)
            {
                var s = Guests[i];
                if (!Lib.Has(s.who))
                    continue;
                var g = Lib.Make(s.who, transform);
                var at = Room(new Vector3(s.x, 0, s.z));
                var o = new One
                {
                    t = g.transform,
                    home = at,
                    yaw = Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg + Random.Range(-14f, 14f),
                    phase = i * 1.7f,
                    size = s.size,
                    line = s.line,
                };
                o.t.SetPositionAndRotation(at, Quaternion.Euler(0, o.yaw, 0));
                o.t.localScale = Vector3.one * s.size;
                all.Add(o);
                if (s.tint != "#FFFFFF")
                {
                    block.SetColor(Tint, EndingKit.Hex(s.tint));
                    foreach (var r in g.GetComponentsInChildren<Renderer>())
                        r.SetPropertyBlock(block);
                }
                Transform Get(string p) => Lib.Part(o.t, p);
                o.head = Get("head");
                o.armL = Get("arm_l");
                o.armR = Get("arm_r");
                if (o.head)
                    o.headRest = o.head.localRotation;
                if (o.armL)
                    o.armLRest = o.armL.localRotation;
                if (o.armR)
                {
                    o.armRRest = o.armR.localRotation;
                    var f = o.armR.GetComponentInChildren<MeshFilter>();
                    if (f)
                    {
                        var b = f.sharedMesh.bounds;
                        o.hand = new Vector3(b.center.x, b.min.y + 0.05f, b.center.z);
                    }
                }
                var l = new GameObject("Lantern") { layer = Layers.Fx };
                o.lantern = l.transform;
                o.lantern.SetParent(transform, false);
                l.AddComponent<MeshFilter>().sharedMesh = lantern;
                o.glow = l.AddComponent<MeshRenderer>();
                o.glow.sharedMaterial = Lib.I.prop;
                if (i < (Game.Light ? 2 : 5))
                {
                    o.lamp = new GameObject("Lantern light").AddComponent<Light>();
                    o.lamp.transform.SetParent(o.lantern, false);
                    o.lamp.transform.localPosition = Vector3.down * 0.22f;
                    o.lamp.color = new Color(1, 0.74f, 0.40f);
                    o.lamp.range = 5.5f;
                    o.lamp.shadows = LightShadows.None;
                }
                var solid = new GameObject("Person") { layer = Layers.Solid }.AddComponent<CapsuleCollider>();
                solid.transform.SetParent(o.t, false);
                solid.center = Vector3.up * 0.8f;
                solid.radius = 0.25f;
                solid.height = 1.7f;
            }
        }

        /// <summary>A place to stand near this one, with nothing in the way.</summary>
        static Vector3 Room(Vector3 at)
        {
            for (int i = 0; i < 24; i++)
            {
                var p = at + Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (0.22f * Mathf.Sqrt(i) * 1.6f);
                if (!Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.34f, 1 << Layers.Solid, QueryTriggerInteraction.Ignore))
                    return p;
            }
            return at;
        }

        /// <summary>A paper lantern with a brass lid. It hangs from its handle.</summary>
        static Mesh Lantern()
        {
            var k = new EndingKit();
            var brass = EndingKit.Hex("#B98A3A");
            var paper = EndingKit.Hex("#FFC76B");
            k.Round(
                Vector3.down * 0.32f,
                new[] { (0.045f, 0f), (0.085f, 0.03f), (0.10f, 0.09f), (0.092f, 0.15f), (0.055f, 0.19f) },
                paper,
                EndingKit.Glass,
                1.0f,
                12
            );
            k.Round(Vector3.down * 0.34f, new[] { (0f, 0f), (0.052f, 0f), (0.052f, 0.022f), (0f, 0.022f) }, brass, EndingKit.Metal, 0, 10);
            k.Round(Vector3.down * 0.135f, new[] { (0f, 0f), (0.062f, 0f), (0.048f, 0.03f), (0f, 0.045f) }, brass, EndingKit.Metal, 0, 10);
            Vector3 last = new(-0.058f, -0.12f, 0);
            for (int i = 1; i <= 6; i++)
            {
                var a = Mathf.PI * i / 6;
                var p = new Vector3(-Mathf.Cos(a) * 0.058f, -0.12f + Mathf.Sin(a) * 0.12f, 0);
                k.Rod(last, p, 0.005f, brass, EndingKit.Metal, 0, 4);
                last = p;
            }
            return k.Make("Lantern");
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f),
                time = Time.time;
            if (dt <= 0)
                return;
            light = Mathf.MoveTowards(light, Lanterns, dt * 0.5f);
            quiet -= dt;
            var eye = Player.I.Cam.transform.position;
            var pearl = Pearl.I ? Pearl.I.transform.position : eye;
            int i = 0;
            foreach (var o in all)
            {
                i++;
                var d = eye - o.home;
                if (d.sqrMagnitude > 85 * 85)
                    continue;
                bool close = (pearl - o.home).sqrMagnitude < 11 * 11;
                var at = Watch ?? (close ? pearl : Ball.Centre + Vector3.up * 3);
                var l = o.t.InverseTransformPoint(at) - Vector3.up * 1.5f;
                float y = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg,
                    x = -Mathf.Atan2(l.y, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(y) > 60)
                    o.yaw += y * dt * 0.8f;
                float lag = EndingKit.Follow(2.2f + (o.phase % 1) * 1.5f, dt);
                o.hy = Mathf.Lerp(o.hy, Mathf.Clamp(y, -62, 62) * (1 - Sad), lag);
                o.hx = Mathf.Lerp(o.hx, Mathf.Lerp(Mathf.Clamp(x, -48, 22), 30, Sad), lag);
                o.lift = Mathf.Lerp(
                    o.lift,
                    (
                        Watch.HasValue ? 1
                        : close ? 0.75f
                        : 0.5f
                    ) * (1 - Sad),
                    EndingKit.Follow(1.5f, dt)
                );
                float b = Mathf.Sin(time * 1.5f + o.phase);
                o.t.localRotation = Quaternion.Euler(b * 0.5f, o.yaw + Mathf.Sin(time * 0.4f + o.phase) * 2, Mathf.Sin(time * 0.55f + o.phase * 2) * 1.2f);
                o.t.localScale = new Vector3(1, 1 + b * 0.005f, 1) * o.size;
                if (o.head)
                    o.head.localRotation = o.headRest * Quaternion.Euler(o.hx, o.hy, 0);
                if (o.armL)
                    o.armL.localRotation = o.armLRest * Quaternion.Euler(-4 + b * 2, 0, 0);
                if (o.armR)
                {
                    o.armR.localRotation = o.armRRest * Quaternion.Euler(Mathf.Lerp(-16, -78, o.lift) + b * 2, 0, 0);
                    var hand = o.armR.TransformPoint(o.hand);
                    o.lantern.SetPositionAndRotation(hand, Quaternion.Euler(Mathf.Sin(time * 2.1f + o.phase) * 6, o.yaw, Mathf.Sin(time * 1.7f + o.phase) * 7));
                }
                float flick = light * (0.9f + 0.1f * Mathf.Sin(time * 11 + o.phase * 5));
                if (o.lamp)
                {
                    o.lamp.intensity = 2.4f * flick * Soft;
                    o.lamp.enabled = flick > 0.02f && d.sqrMagnitude < 55 * 55;
                }
                if (light < 0.999f || dimmed)
                {
                    block.SetColor(Tint, Color.Lerp(new Color(0.14f, 0.12f, 0.16f), Color.white, light));
                    o.glow.SetPropertyBlock(block);
                }
                if (Game.Playing && o.line >= 0 && quiet < 0 && Hands.I.carried && Hands.I.carried.pearl && (Player.I.Feet - o.home).sqrMagnitude < 4.2f * 4.2f)
                {
                    var s = Lines[o.line];
                    o.line = -1;
                    quiet = 7;
                    Bus.Say(s.who, s.text);
                    Pearl.I.Gaze = o.home + Vector3.up * 1.5f;
                }
            }
            dimmed = light < 0.999f;
        }

        bool dimmed;

        /// <summary>Somebody to look at, for the camera.</summary>
        public (Vector3 face, Vector3 ahead) Face(int i)
        {
            if (all.Count == 0)
                return (new Vector3(0, 1.5f, -18), Vector3.forward);
            var o = all[i % all.Count];
            return (o.head ? o.head.position + Vector3.up * 0.15f * o.size : o.home + Vector3.up * 1.6f, Quaternion.Euler(0, o.yaw, 0) * Vector3.forward);
        }
    }
}
