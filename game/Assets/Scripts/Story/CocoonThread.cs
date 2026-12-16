using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The cocoon and its eight bands. Each one comes off in three slow seconds, turns into a ribbon of light, and is one bar of Pearl's Tune.</summary>
    public sealed partial class Cocoon
    {
        /// <summary>Pearl's Tune, bar by bar: the number of the pluck sample (G major pentatonic from G3) and how much higher to play it.</summary>
        static readonly (int note, float up)[][] Tune =
        {
            new[] { (6, 1f), (9, 1f) },
            new[] { (8, 1.0595f), (8, 1f) },
            new[] { (7, 1f), (10, 1f) },
            new[] { (9, 1f) },
            new[] { (6, 1f), (9, 1f) },
            new[] { (10, 1f), (11, 1f) },
            new[] { (8, 1f), (7, 1f) },
            new[] { (6, 1f) },
        };
        static readonly Color[] Tints = { new(1, 0.84f, 0.62f), new(1, 0.64f, 0.30f), new(1, 0.62f, 0.50f), new(1, 0.74f, 0.46f) };

        sealed class Band
        {
            public Transform go;
            public Material mat;
            public float len;
            public Vector3[] line;
            public SilkRibbon ribbon,
                anchor;
            public float join,
                loose = -1,
                note;
            public Vector3 knot;
        }

        readonly Band[] bands = new Band[Bands];
        Transform cocoon,
            bud,
            budL,
            budR;
        Material strand;
        float strandLen;
        GameObject core;
        Light lamp,
            fill;
        float part,
            speed,
            gripTime = -9,
            grip,
            yaw,
            yawSpeed,
            tug,
            pulling,
            breathe,
            echo = -1;
        int echoBar;
        bool was;
        Vector3 hand,
            home;
        CapsuleCollider solid;
        const int Points = 44;
        static readonly int GlowId = Shader.PropertyToID("_Glow");

        bool Aimed
        {
            get
            {
                if (!Inside && (P.Body - C).sqrMagnitude > 16)
                    return false;
                var mid = home + Vector3.up * (1.15f * Size);
                var d = mid - P.Eye;
                var along = Vector3.Dot(d, P.Look);
                return along > 0.1f && d.magnitude < 3.9f && (d - P.Look * along).magnitude < 1.35f;
            }
        }

        void BuildCocoon()
        {
            home = new Vector3(0, C.y - 0.98f, 0);
            var g = Lib.Make("cocoon", transform);
            cocoon = g.transform;
            cocoon.position = home;
            cocoon.localScale = Vector3.one * Size;
            bud = Lib.Part(cocoon, "bud");
            budL = Lib.Part(cocoon, "bud_l");
            budR = Lib.Part(cocoon, "bud_r");
            var body = Lib.Part(cocoon, "body");
            strand = EndingKit.Silk(3, Color.white, 0.5f);
            strand.SetFloat("_Show", 0);
            if (body && body.TryGetComponent<MeshFilter>(out var mf))
                Split(body, mf);
            for (int i = 0; i < Bands; i++)
            {
                var b = bands[i] = new Band { go = Lib.Part(cocoon, "band_" + (i + 1)), mat = EndingKit.Silk(3, Color.white, 0.55f) };
                b.mat.SetFloat("_Show", 0);
                if (b.go)
                {
                    foreach (var r in b.go.GetComponentsInChildren<Renderer>())
                        r.sharedMaterial = b.mat;
                    Line(b);
                }
                b.ribbon = new SilkRibbon("Silk " + (i + 1), Points, 0.15f, Tints[i % 4], transform, 1.9f);
                b.ribbon.Show = 0;
                float a = i * 2.3999632f + 0.5f,
                    y = i % 2 == 0 ? 1.55f + i * 0.08f : -0.9f - i * 0.05f;
                b.knot = C + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Mathf.Sqrt(2.82f * 2.82f - y * y) + Vector3.up * y;
                b.anchor = new SilkRibbon("Anchor " + (i + 1), 10, 0.035f, Tints[i % 4], transform, 1.1f, 0.4f);
                for (int k = 0; k < 10; k++)
                    b.anchor.Wide[k] = 1;
            }
            solid = new GameObject("Cocoon body") { layer = Layers.Solid }.AddComponent<CapsuleCollider>();
            solid.transform.SetParent(transform, false);
            solid.transform.position = home + Vector3.up * (1.35f * Size);
            solid.radius = 0.95f;
            solid.height = 2.6f;
            Light L(string n, Vector3 at, float range)
            {
                var l = new GameObject(n).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.position = at;
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = Warm;
                l.range = range;
                l.enabled = false;
                return l;
            }
            lamp = L("Cocoon light", C - Vector3.up * 0.15f, 7);
            fill = L("Cocoon glow", C - Vector3.up * 1.5f, 6);
            fill.color = new Color(1, 0.62f, 0.42f);
        }

        /// <summary>The core is one endless strand with amber light between its turns. Takes the strand apart from the light, so that it can be unwound.</summary>
        void Split(Transform body, MeshFilter mf)
        {
            var m = mf.sharedMesh;
            var uv = m.uv;
            var tri = m.triangles;
            var a = new List<int>();
            var b = new List<int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                bool inner = uv[tri[i]].sqrMagnitude + uv[tri[i + 1]].sqrMagnitude + uv[tri[i + 2]].sqrMagnitude < 1e-6f;
                var to = inner ? b : a;
                to.Add(tri[i]);
                to.Add(tri[i + 1]);
                to.Add(tri[i + 2]);
            }
            foreach (var u in uv)
                strandLen = Mathf.Max(strandLen, u.y);
            var outer = Instantiate(m);
            outer.name = "Strand";
            outer.SetTriangles(a, 0);
            var r = body.GetComponent<Renderer>();
            core = new GameObject("Core");
            core.transform.SetParent(body, false);
            var light = Instantiate(m);
            light.name = "Core";
            light.SetTriangles(b, 0);
            core.AddComponent<MeshFilter>().sharedMesh = light;
            core.AddComponent<MeshRenderer>().sharedMaterial = EndingKit.Silk(3, new Color(0.85f, 0.46f, 0.24f), 0.1f);
            mf.sharedMesh = outer;
            r.sharedMaterial = strand;
        }

        /// <summary>The middle of a band every few centimetres, in the space of the cocoon.</summary>
        void Line(Band b)
        {
            var f = b.go.GetComponentInChildren<MeshFilter>();
            var v = f.sharedMesh.vertices;
            var uv = f.sharedMesh.uv;
            foreach (var u in uv)
                b.len = Mathf.Max(b.len, u.y);
            const int n = 48;
            b.line = new Vector3[n];
            var count = new int[n];
            for (int i = 0; i < v.Length; i++)
            {
                int k = Mathf.Clamp(Mathf.RoundToInt(uv[i].y / b.len * (n - 1)), 0, n - 1);
                b.line[k] += cocoon.InverseTransformPoint(f.transform.TransformPoint(v[i]));
                count[k]++;
            }
            int last = -1;
            for (int i = 0; i < n; i++)
            {
                if (count[i] == 0)
                    continue;
                b.line[i] /= count[i];
                for (int k = last + 1; k < i; k++)
                    b.line[k] = last < 0 ? b.line[i] : Vector3.Lerp(b.line[last], b.line[i], (k - last) / (float)(i - last));
                last = i;
            }
            for (int k = last + 1; k < n; k++)
                b.line[k] = b.line[last];
        }

        static Vector3 On(Band b, float run)
        {
            var x = Mathf.Clamp01(run / b.len) * (b.line.Length - 1);
            int i = Mathf.Min((int)x, b.line.Length - 2);
            return Vector3.Lerp(b.line[i], b.line[i + 1], x - i);
        }

        /// <summary>Puts everything where it belongs at this point of the story.</summary>
        void Dress()
        {
            bool there = Now != Step.Shut;
            cocoon.gameObject.SetActive(there);
            solid.enabled = there;
            bool bare = Now is Step.Held or Step.Film or Step.Gone;
            int done = there ? Mathf.Clamp(S.bands, 0, Bands) : 0;
            if (bare)
                done = Bands;
            for (int i = 0; i < Bands; i++)
            {
                var b = bands[i];
                bool off = i < done;
                if (b.go)
                    b.go.gameObject.SetActive(there && !off);
                b.mat.SetFloat("_Cut", 1000);
                b.join = off ? 1 : 0;
                b.ribbon.Show = there && off && Now != Step.Gone ? 1 : 0;
                b.loose = off || !there ? 2 : -1;
                b.note = 0;
            }
            part = Now == Step.Bands && done < Bands ? Mathf.Clamp(S.bandPart, 0, 0.97f) : 0;
            if (part > 0)
                bands[done].note =
                    part > 0.48f ? 2
                    : part > 0.10f ? 1
                    : 0;
            speed = 0;
            if (bare)
                Open(1);
            strand.SetFloat("_Cut", bare ? -1 : 1000);
            if (core)
                core.SetActive(!bare);
            solid.enabled = there && !bare;
        }

        void Open(float k)
        {
            if (budL)
                budL.localRotation = Quaternion.Euler(0, 80 * k, 0);
            if (budR)
                budR.localRotation = Quaternion.Euler(0, -80 * k, 0);
        }

        /// <summary>Right button held: true while nothing else should happen. The work itself is done in Thread.</summary>
        public bool TryPull(float dt)
        {
            if (!Hush)
                return false;
            if (Now == Step.Bands && Aimed)
            {
                if (Time.time - gripTime > 0.2f)
                {
                    tug = 1;
                    Sfx.Play("zip", hand, 0.16f, 0.55f);
                }
                gripTime = Time.time;
            }
            return true;
        }

        void Thread(float dt)
        {
            if (Now == Step.Shut || !cocoon.gameObject.activeSelf)
                return;
            var cam = P.Cam.transform;
            float time = Time.time;
            bool pull = Now == Step.Bands && Time.time - gripTime < 0.08f && S.bands < Bands;
            tug = Mathf.MoveTowards(tug, 0, dt * 3);
            grip = Mathf.Lerp(grip, pull ? 1 : 0, EndingKit.Follow(pull ? 9 : 4, dt));
            speed = Mathf.MoveTowards(speed, pull ? 1 : 0, dt * 3.2f);
            pulling = speed;
            // ---- the one in hand
            int now = S.bands;
            if (Now == Step.Bands && now < Bands)
            {
                var b = bands[now];
                if (speed > 0)
                {
                    part += speed * dt / 3;
                    S.bandPart = Mathf.Min(part, 1);
                    Sfx.Loop("knit_loop", 0.16f * speed, 0.7f + part * 0.25f);
                    var bar = Tune[now];
                    float first = 0.10f,
                        second = 0.48f;
                    if (b.note == 0 && part > first)
                    {
                        b.note = 1;
                        Play(bar[0], 0.75f);
                        Sfx.Play("pluck_" + Mathf.Max(1, bar[0].note - 5).ToString("00"), C, 0.35f, 1, 0);
                        Fx.Sparkle(hand, Warm, 4, 0.12f);
                    }
                    if (b.note == 1 && part > second && bar.Length > 1)
                    {
                        b.note = 2;
                        Play(bar[1], 0.8f);
                        Fx.Sparkle(hand, Warm, 4, 0.12f);
                    }
                }
                float cut = Mathf.Lerp(b.len + 0.02f, -0.02f, part);
                b.mat.SetFloat("_Cut", part > 0.001f ? cut : 1000);
                b.mat.SetFloat(
                    "_Show",
                    part > 0.001f ? 1
                        : Aimed && Inside ? 0.35f
                        : 0
                );
                if (part > 0.001f || grip > 0.01f)
                {
                    b.ribbon.Show = 1;
                    Live(b, cocoon.TransformPoint(On(b, cut)), cam, dt);
                }
                // the cocoon turns by itself, so that the thread always leaves towards the hand
                if (b.line != null)
                {
                    var l = On(b, cut);
                    var to = P.Eye - home;
                    float goal = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg;
                    if (grip > 0.05f || part > 0)
                        yaw = Mathf.SmoothDampAngle(yaw, goal, ref yawSpeed, 0.22f, 320, dt);
                    else
                        yaw += dt * 5;
                }
                if (part >= 1)
                    Done(now);
            }
            else if (Now != Step.Waking)
                yaw += dt * 4;
            breathe += dt * Mathf.Lerp(1.3f, 1.9f, S.bands / 8f);
            var br = Mathf.Sin(breathe);
            var squash = Mathf.Sin(tug * Mathf.PI) * 0.035f;
            if (Now != Step.Waking)
            {
                cocoon.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.7f) * 1.2f + tug * 2, yaw, Mathf.Cos(time * 0.6f) * 1.2f);
                cocoon.position = home + Vector3.up * (Mathf.Sin(time * 0.9f) * 0.03f) + (P.Eye - home).normalized * (speed * 0.035f);
            }
            cocoon.localScale = new Vector3(1 + br * 0.011f + squash, 1 + br * 0.016f - squash, 1 + br * 0.011f + squash) * Size;
            // ---- the ones that are free: they turn slowly around the hollow and never come down
            bool film = Now == Step.Film;
            for (int i = 0; i < Bands; i++)
            {
                var b = bands[i];
                if (i < S.bands && !film && Now != Step.Gone)
                {
                    b.join = Mathf.MoveTowards(b.join, 1, dt / 2.2f);
                    var k = EndingKit.Ease(b.join);
                    for (int n = 0; n < Points; n++)
                    {
                        var o = Orbit(i, n, time);
                        b.ribbon.At[n] = k >= 1 ? o : Vector3.Lerp(b.ribbon.At[n], o, EndingKit.Follow(0.4f + k * 9, dt));
                    }
                }
                if (film || Now == Step.Gone)
                    b.ribbon.Show = Mathf.MoveTowards(b.ribbon.Show, 0, dt * 0.5f);
                b.ribbon.Lay(cam.position, -time * 0.8f);
                Anchor(b, i, dt, cam.position);
            }
            if (echo >= 0 && (echo += dt) > 0.5f)
            {
                var bar = Tune[echoBar];
                if (echo - dt <= 0.5f)
                    Coo(0.55f, 0.9f + echoBar * 0.03f);
                if (echo > 0.75f && echo - dt <= 0.75f)
                    Sfx.Play("plink_" + Mathf.Min(16, bar[0].note + 5).ToString("00"), C, 0.22f, bar[0].up, 0);
                if (echo > 1.0f)
                {
                    if (bar.Length > 1)
                        Sfx.Play("plink_" + Mathf.Min(16, bar[1].note + 5).ToString("00"), C, 0.22f, bar[1].up, 0);
                    echo = -1;
                }
            }
        }

        static void Play((int note, float up) n, float volume) => Sfx.Play("pluck_" + n.note.ToString("00"), null, volume, n.up, 0);

        /// <summary>From the cocoon to the hand, past the shoulder and on around the hollow.</summary>
        void Live(Band b, Vector3 from, Transform cam, float dt)
        {
            var away = from - home;
            away.y = 0;
            away.Normalize();
            var rest = from + away * 0.34f + Vector3.down * 0.42f;
            var held = cam.TransformPoint(new Vector3(0.02f + Mathf.Sin(Time.time * 2.1f) * 0.02f, -0.24f, 0.55f));
            hand = Vector3.Lerp(rest, held, grip);
            var mid = (from + hand) / 2 + away * 0.1f + Vector3.down * (0.10f * (1 - grip));
            var side = cam.TransformPoint(new Vector3(0.62f, -0.12f, -0.15f));
            var back = cam.TransformPoint(new Vector3(0.5f, 0.25f, -0.95f));
            float shown = Mathf.Lerp(0.18f, 1, part);
            var time = Time.time;
            for (int n = 0; n < Points; n++)
            {
                float u = n / (Points - 1f) * shown;
                Vector3 p;
                if (u < 0.18f)
                {
                    var t = u / 0.18f;
                    p = (1 - t) * (1 - t) * from + 2 * t * (1 - t) * mid + t * t * hand;
                }
                else if (u < 0.42f)
                {
                    var t = (u - 0.18f) / 0.24f;
                    p = Vector3.Lerp(Vector3.Lerp(hand, side, t), Vector3.Lerp(side, back, t), t);
                }
                else
                {
                    var t = (u - 0.42f) / 0.58f;
                    var o = Orbit(System.Array.IndexOf(bands, b), (int)(t * (Points - 1)), time);
                    p = Vector3.Lerp(Vector3.Lerp(back, o, EndingKit.Ease(t * 3)), o, t);
                }
                var loose = Mathf.Clamp01((u - 0.12f) * 4) * (1 - grip);
                p +=
                    Vector3.down * (loose * 0.35f)
                    + new Vector3(Mathf.Sin(time * 1.7f + u * 9), Mathf.Sin(time * 1.3f + u * 12), Mathf.Cos(time * 1.5f + u * 10))
                        * (0.05f * Mathf.Clamp01(u * 4));
                b.ribbon.At[n] = Vector3.Lerp(b.ribbon.At[n].sqrMagnitude < 0.01f ? p : b.ribbon.At[n], p, n == 0 ? 1 : EndingKit.Follow(22, dt));
            }
            for (int pass = 0; pass < 5; pass++)
            for (int n = 1; n < Points - 1; n++)
                b.ribbon.At[n] = (b.ribbon.At[n - 1] + 2 * b.ribbon.At[n] + b.ribbon.At[n + 1]) / 4; // silk has no corners
        }

        static Vector3 Orbit(int i, int n, float time)
        {
            float s = n / (Points - 1f),
                a = i * 2.4f + time * (i % 2 == 0 ? 0.16f : -0.13f) + s * (2.5f + i * 0.13f) * (i % 2 == 0 ? 1 : -1),
                y = -0.95f + i * 0.37f + Mathf.Sin(a * 1.5f + i) * 0.35f + Mathf.Sin(time * 0.5f + i * 2 + s * 5) * 0.08f,
                r = Mathf.Sqrt(Mathf.Max(0.5f, 2.42f * 2.42f - y * y)) - 0.1f * (i % 3);
            return C + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        /// <summary>Eight thin threads hold the cocoon in the middle. One lets go with every band.</summary>
        void Anchor(Band b, int i, float dt, Vector3 eye)
        {
            if (b.loose > 1.2f)
            {
                b.anchor.Show = 0;
                b.anchor.Lay(eye);
                return;
            }
            if (b.loose >= 0)
                b.loose += dt;
            float k = Mathf.Max(0, b.loose),
                free = EndingKit.Ease(k / 0.9f);
            var a = cocoon.TransformPoint(new Vector3(0, i % 2 == 0 ? 2.5f : 0.35f, 0)) + (b.knot - C).normalized * (i % 2 == 0 ? 0.12f : 0.4f);
            a = Vector3.Lerp(a, b.knot, free);
            b.anchor.Show = 0.75f * (1 - free);
            for (int n = 0; n < 10; n++)
            {
                float t = n / 9f;
                b.anchor.At[n] =
                    Vector3.Lerp(a, b.knot, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.10f) + Vector3.up * (Mathf.Sin(t * 12 + k * 30) * 0.16f * free);
            }
            b.anchor.Lay(eye, 0, 0);
        }

        void Done(int i)
        {
            var b = bands[i];
            if (b.go)
                b.go.gameObject.SetActive(false);
            part = S.bandPart = 0;
            speed = 0.25f;
            b.join = 0;
            b.loose = 0;
            S.bands = i + 1;
            Pay(40, hand);
            Sfx.Play("twang_warning", b.knot, 0.16f, 2.1f);
            Sfx.Play("chord_10", null, 0.28f, 1, 0);
            Fx.Sparkle(hand, Warm, 16, 0.3f);
            Fx.Glow(cocoon.position + Vector3.up, Warm, 3.2f, 0.7f);
            ripple = 1;
            ring = 0.05f;
            touchAt = b.knot - C;
            echo = 0;
            echoBar = i;
            tug = 1;
            Wave(home, 0.8f);
            bands[i].note = 0;
            if (S.bands < Bands)
                Bus.Did(Deed.Unwind, null, S.bands);
            else
            {
                Now = Step.Waking;
                StartCoroutine(Wake());
            }
        }

        /// <summary>The fewer bands, the more light gets out.</summary>
        void Lamp(float dt)
        {
            float bare = Mathf.Clamp(S.bands, 0, Bands) / (float)Bands,
                hum = 0.85f + 0.15f * Mathf.Sin(Time.time * 1.7f);
            float want =
                Now is Step.Shut ? 0
                : Now == Step.Gone ? 0.5f
                : (2.0f + bare * 1.1f) * hum * glow;
            bool awake = Now is Step.Waking or Step.Held;
            var key = P.Eye - C;
            key.y = 0;
            lamp.transform.position = Vector3.Lerp(
                lamp.transform.position,
                awake ? C + key.normalized * 1.5f + Vector3.up * 1.7f : C - Vector3.up * 0.15f,
                EndingKit.Follow(1.2f, dt)
            );
            lamp.intensity = want * (awake ? 0.7f : 1) + ripple * 1.2f;
            fill.intensity = want * 0.4f + pulling * 0.5f;
            foreach (var b in bands)
                b.mat.SetFloat(GlowId, 0.55f + bare * 0.6f);
            strand.SetFloat(GlowId, 0.7f + bare * 0.8f);
            bool near = want > 0.02f && (P.Eye - C).sqrMagnitude < 400;
            lamp.enabled = near;
            fill.enabled = near && !Game.Light;
        }
    }
}
