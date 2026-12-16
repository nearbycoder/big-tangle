using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BigTangle
{
    /// <summary>What moves without anybody asking: clouds, a hot air balloon, buzzards, the small birds on the wires and tumbleweeds.</summary>
    public sealed class SkyThings : MonoBehaviour
    {
        sealed class Cloud
        {
            public Transform t;
            public float angle,
                r,
                speed,
                size,
                phase;
        }

        sealed class Bird
        {
            public bool small;
            public Vector3 home,
                p,
                from,
                way,
                side;
            public float phase,
                r,
                h,
                speed,
                t,
                wait,
                face;
            public int state;
            public Color back,
                belly;
        } // state 0 sits, 1 flies away, 2 comes back

        /// <summary>A tumbleweed on its way through. It can be kicked and hit, and does not mind.</summary>
        sealed class Weed : IHittable
        {
            public Transform t;
            public Vector3 p,
                v;
            public float wait,
                spin,
                r = 0.47f;
            public bool on;
            Vector3 axis = Vector3.forward;
            public Vector3 HitAt => p;
            public float HitSize => 0.55f;
            public bool CanHit => on;

            public void Hit(float power, Vector3 from)
            {
                var d = p - from;
                d.y = 0;
                v = d.normalized * (6 + 7 * power) + Vector3.up * (4 + 3 * power);
                Sfx.Play("rake", p, 0.7f, 1.3f);
                Fx.Strands(p, d + Vector3.up, new Color(0.85f, 0.66f, 0.36f), 16);
                Fx.Dust(p, Vector3.up, new Color(0.93f, 0.76f, 0.52f), 8);
            }

            public void Move(float dt)
            {
                var want = new Vector3(3.6f + 1.3f * Mathf.Sin(Time.time * 0.7f + spin), 0, 1.3f + 0.8f * Mathf.Sin(Time.time * 0.43f + spin * 2));
                var flat = new Vector3(v.x, 0, v.z);
                flat = Vector3.MoveTowards(flat, want, dt * 3); // it goes where the wind goes, but not through the ball or through houses
                var out2 = new Vector3(p.x, 0, p.z);
                if (out2.magnitude < 20 && Vector3.Dot(flat, out2) < 0)
                    flat += out2.normalized * (dt * 22);
                foreach (var o in Town.Obstacles)
                {
                    float dx = p.x - o.x,
                        dz = p.z - o.y,
                        m = dx * dx + dz * dz,
                        far = o.z + 1.1f;
                    if (m > far * far || m < 0.0001f)
                        continue;
                    m = Mathf.Sqrt(m);
                    var n = new Vector3(dx / m, 0, dz / m);
                    var into = Vector3.Dot(flat, n);
                    flat += n * (dt * 16 * (1 - (m - o.z) / 1.1f));
                    if (m < o.z + r * 0.8f)
                    {
                        p += n * (o.z + r * 0.8f - m);
                        if (into < 0)
                            flat -= n * (into * 1.6f);
                    }
                }
                if (Player.I && (Player.I.Body - p).magnitude < 0.95f)
                {
                    var d = p - Player.I.Body;
                    d.y = 0;
                    flat = d.normalized * Mathf.Max(5, Player.I.Velocity.magnitude * 1.2f);
                    v.y = 3.2f;
                    p += d.normalized * 0.1f;
                    Sfx.Play("step_dirt", p, 0.6f, 1.4f, 0.1f, 0.2f);
                    Fx.Strands(p, d + Vector3.up, new Color(0.85f, 0.66f, 0.36f), 5);
                }
                v = new(flat.x, v.y - 11 * dt, flat.z);
                p += v * dt;
                if (p.y < r)
                {
                    p.y = r;
                    if (v.y < -1.2f)
                        Fx.Dust(p + Vector3.down * 0.4f, Vector3.up, new Color(0.93f, 0.76f, 0.52f), 2);
                    v.y =
                        v.y < -0.8f ? -v.y * 0.5f + 0.4f
                        : Random.value < dt * 1.1f ? Random.Range(1.5f, 3.4f)
                        : 0;
                }
                if (flat.sqrMagnitude > 0.01f)
                    axis = Vector3.Cross(Vector3.up, flat).normalized;
                t.position = p;
                t.rotation = Quaternion.AngleAxis(flat.magnitude / r * Mathf.Rad2Deg * dt, axis) * t.rotation;
            }
        }

        readonly List<Cloud> clouds = new();
        readonly List<Bird> birds = new();
        readonly List<Weed> weeds = new();
        readonly Shaper feathers = new();
        Mesh flock;
        Transform balloon;
        Renderer silk;
        MaterialPropertyBlock shine;
        float burn,
            nextBurn = 6,
            scare,
            around = 2.02f;
        static readonly int Lift = Shader.PropertyToID("_Lift"),
            Tint = Shader.PropertyToID("_Tint");

        void Start()
        {
            var dice = new System.Random(7);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            int n = Game.Light ? 5 : 10;
            for (int i = 0; i < n; i++)
            {
                var g = Lib.Make(
                    i % 3 == 0 ? "cloud_c"
                        : i % 3 == 1 ? "cloud_a"
                        : "cloud_b",
                    transform
                );
                foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    var f = r.GetComponent<MeshFilter>();
                    f.sharedMesh = Shaper.Thin(f.sharedMesh, 0.8f);
                }
                clouds.Add(
                    new Cloud
                    {
                        t = g.transform,
                        angle = i / (float)n * 6.2832f + R(-0.2f, 0.2f),
                        r = R(230, 470),
                        speed = R(0.8f, 1.7f),
                        size = R(1.7f, 3.0f),
                        phase = R(0, 100),
                    }
                );
                g.transform.position = new(0, R(74, 130), 0);
            }
            var b = Lib.Make("hot_air_balloon", transform);
            balloon = b.transform;
            balloon.localScale = Vector3.one * 2.1f;
            silk = b.GetComponentInChildren<Renderer>();
            shine = new MaterialPropertyBlock();
            foreach (var r in b.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.Off;
            balloon.position = new Vector3(-72, 37, 148);
            for (int i = 0; i < 4; i++)
                birds.Add(
                    new Bird
                    {
                        home = new(R(-26, 26), 0, R(-10, 40)),
                        r = R(17, 36),
                        h = R(36, 62),
                        speed = R(5.5f, 8),
                        phase = R(0, 6.28f),
                        back = Shaper.Hex("#3B2A36"),
                        belly = Shaper.Hex("#6C4330"),
                    }
                );
            var colors = new[] { "#8FD0E0", "#F2B134", "#FFF0D2", "#F47F5C" };
            var wires = Scenery.I ? Scenery.I.Wires : null;
            if (wires != null && wires.Count > 0)
                for (int i = 0; i < 11; i++)
                {
                    var (a, c, sag) = wires[(i * 3 / 4) % wires.Count];
                    var t = R(0.16f, 0.84f);
                    var home = Vector3.Lerp(a, c, t) + Vector3.down * (4 * t * (1 - t) * sag) + Vector3.up * 0.09f;
                    birds.Add(
                        new Bird
                        {
                            small = true,
                            home = home,
                            p = home,
                            side = Vector3.Cross(Vector3.up, c - a).normalized,
                            wait = R(1, 6),
                            phase = R(0, 6),
                            face = dice.Next(2) * 2 - 1,
                            back = Shaper.Hex(colors[i % 4]),
                            belly = Shaper.Hex("#FFF0D2"),
                        }
                    );
                }
            var o = new GameObject("Birds");
            o.transform.SetParent(transform, false);
            flock = new Mesh { name = "Birds" };
            flock.MarkDynamic();
            flock.bounds = new Bounds(Vector3.up * 30, Vector3.one * 260);
            o.AddComponent<MeshFilter>().sharedMesh = flock;
            var br = o.AddComponent<MeshRenderer>();
            br.sharedMaterial = Lib.I.wind;
            br.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < (Game.Light ? 1 : 2); i++)
            {
                var w = Lib.Make("tumbleweed", transform);
                w.SetActive(false);
                var weed = new Weed
                {
                    t = w.transform,
                    wait = 9 + i * 26,
                    spin = i * 3,
                };
                weeds.Add(weed);
                Hittables.All.Add(weed);
            }
        }

        void OnEnable()
        {
            Bus.OnSnapback += Scare;
        }

        void OnDisable()
        {
            Bus.OnSnapback -= Scare;
            foreach (var w in weeds)
                Hittables.All.Remove(w);
        }

        void Scare(bool start)
        {
            if (start)
                scare = 1;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            foreach (var c in clouds)
            {
                c.angle += c.speed / c.r * dt;
                var y = c.t.position.y;
                c.t.SetPositionAndRotation(
                    new(Mathf.Cos(c.angle) * c.r, y, Mathf.Sin(c.angle) * c.r),
                    Quaternion.Euler(0, -c.angle * Mathf.Rad2Deg + 90 + 12 * Mathf.Sin(c.phase), 0)
                );
                var s = c.size * (1 + 0.03f * Mathf.Sin(Time.time * 0.11f + c.phase));
                c.t.localScale = new(s, s * 0.9f, s);
            }
            Balloon(dt);
            Birds(dt);
            foreach (var w in weeds)
                Roll(w, dt);
        }

        void Balloon(float dt)
        {
            around += dt * 0.0055f;
            var r = 165 + 22 * Mathf.Sin(around * 3);
            burn = Mathf.MoveTowards(burn, 0, dt * 0.9f);
            if ((nextBurn -= dt) < 0)
            {
                nextBurn = Random.Range(8f, 17f);
                burn = 1.7f;
                Sfx.Play("firework_fuse", balloon.position, 0.35f, 0.6f, 0.05f, 0, 330);
            }
            var h = 37 + 7 * Mathf.Sin(Time.time * 0.05f) + 3 * Mathf.Sin(Time.time * 0.21f);
            balloon.SetPositionAndRotation(
                Vector3.Lerp(balloon.position, new(Mathf.Cos(around) * r, h, Mathf.Sin(around) * r), 1 - Mathf.Exp(-dt)),
                Quaternion.Euler(Mathf.Sin(Time.time * 0.4f) * 2.2f, Time.time * 2.2f, Mathf.Cos(Time.time * 0.33f) * 2.2f)
            );
            var k = Mathf.Clamp01(burn) * (0.85f + 0.15f * Mathf.Sin(Time.time * 31));
            shine.SetColor(Tint, Color.white);
            shine.SetFloat(Lift, 0.10f + DayLight.Night * 0.32f + k * Mathf.Lerp(0.25f, 1.3f, DayLight.Night));
            if (silk)
                silk.SetPropertyBlock(shine);
        }

        // ---- birds ---------------------------------------------------------------------------------------------------------------------------------------------------
        void Birds(float dt)
        {
            feathers.Clear();
            var eye = Player.I ? Player.I.Eye : Vector3.one * 999;
            scare = Mathf.MoveTowards(scare, 0, dt);
            bool dark = DayLight.Night > 0.7f;
            foreach (var b in birds)
            {
                if (!b.small)
                {
                    if (dark)
                        continue;
                    b.phase += b.speed / b.r * dt;
                    var c = b.home;
                    var p = new Vector3(c.x + Mathf.Cos(b.phase) * b.r, b.h + 4 * Mathf.Sin(b.phase * 0.7f + b.r), c.z + Mathf.Sin(b.phase) * b.r);
                    var dir = new Vector3(-Mathf.Sin(b.phase), 0.05f * Mathf.Cos(b.phase * 0.7f), Mathf.Cos(b.phase));
                    var flap =
                        Mathf.Max(0, Mathf.Sin(Time.time * 0.6f + b.r)) > 0.8f
                            ? Mathf.Sin(Time.time * 7) * 0.45f
                            : 0.10f + 0.05f * Mathf.Sin(Time.time * 1.3f + b.r);
                    Fowl(p, Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, 16), 1.5f, flap, b.back, b.belly, 1);
                    continue;
                }
                b.phase += dt;
                if (b.state == 0)
                {
                    b.wait -= dt;
                    if (b.wait < 0)
                    {
                        b.wait = Random.Range(1.5f, 6f);
                        if (Random.value < 0.5f)
                            b.face = -b.face;
                        b.t = 0.3f;
                    }
                    b.t = Mathf.Max(0, b.t - dt);
                    var hop = Mathf.Sin(b.t / 0.3f * Mathf.PI) * 0.07f;
                    Fowl(
                        b.home + Vector3.up * hop,
                        Quaternion.LookRotation(b.side * b.face)
                            * Quaternion.Euler(8 * Mathf.Sin(b.phase * 1.7f), 22 * Mathf.Round(Mathf.Sin(b.phase * 0.9f) * 1.4f), 0),
                        0.30f,
                        hop > 0.01f ? 0.8f * Mathf.Sin(Time.time * 60) : -1.25f,
                        b.back,
                        b.belly,
                        0
                    );
                    if (scare > 0 && Random.value < dt * 9 || (b.home - eye).sqrMagnitude < 62 || dark && Random.value < dt * 0.3f)
                    {
                        b.state = 1;
                        b.t = 0;
                        b.from = b.home;
                        var away = b.home - eye;
                        away.y = 0;
                        b.way = (away.normalized + Random.insideUnitSphere * 0.7f).normalized;
                        b.way.y = 0.55f + Random.value * 0.3f;
                        b.speed = Random.Range(8f, 11f);
                        Sfx.Play("page", b.home, 0.45f, 1.9f, 0.15f, 0.05f, 30);
                        Sfx.Play("plink_1" + Random.Range(2, 6), b.home, 0.18f, 2.2f, 0.1f, 0.04f, 30);
                    }
                }
                else if (b.state == 1)
                {
                    b.t += dt;
                    var p = b.from + b.way * (b.speed * b.t) + Vector3.up * (Mathf.Sin(b.t * 5 + b.phase) * 0.25f);
                    if (b.t < 5)
                        Fowl(p, Quaternion.LookRotation(b.way), 0.30f, 0.9f * Mathf.Sin(Time.time * 34 + b.phase), b.back, b.belly, 1);
                    else if (b.t > 24 && !dark && (b.home - eye).sqrMagnitude > 200 && scare <= 0)
                    {
                        b.state = 2;
                        b.t = 0;
                        b.from = b.home + new Vector3(Random.Range(-34f, 34f), 17, Random.Range(-34f, 34f));
                    }
                }
                else
                {
                    b.t += dt / 3.4f;
                    var k = 1 - Mathf.Pow(1 - Mathf.Clamp01(b.t), 2);
                    var p = Vector3.Lerp(b.from, b.home, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 2);
                    var d = b.home - b.from;
                    d.y *= 1 - k;
                    Fowl(p, Quaternion.LookRotation(d), 0.30f, 0.8f * Mathf.Sin(Time.time * 30 + b.phase), b.back, b.belly, 1);
                    if (b.t >= 1)
                    {
                        b.state = 0;
                        b.wait = 1;
                        b.t = 0.3f;
                    }
                }
            }
            var bounds = flock.bounds;
            feathers.Make("Birds", flock);
            flock.bounds = bounds;
        }

        /// <summary>One bird: a round body, a tail, a beak and two wings. flap = angle of the wings (-1.25 folded).</summary>
        void Fowl(Vector3 at, Quaternion q, float size, float flap, Color back, Color belly, float stretch)
        {
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x * size, y * size, z * size);
            float l = 0.42f + 0.16f * stretch,
                w = 0.26f - 0.06f * stretch,
                h = 0.30f - 0.10f * stretch;
            Vector3 nose = P(0, 0.03f, l),
                tail = P(0, 0.02f, -l),
                top = P(0, h, -0.02f),
                low = P(0, -h * 0.8f, 0.02f),
                left = P(-w, 0, 0),
                right = P(w, 0, 0);
            feathers.Quad(nose, right, top, top, back);
            feathers.Quad(nose, top, left, left, back);
            feathers.Quad(tail, top, right, right, back);
            feathers.Quad(tail, left, top, top, back);
            feathers.Quad(nose, low, right, right, belly);
            feathers.Quad(nose, left, low, low, belly);
            feathers.Quad(tail, right, low, low, belly);
            feathers.Quad(tail, low, left, left, belly);
            feathers.Quad(
                P(-0.10f, 0.04f, -l * 0.7f),
                P(-0.15f, 0.06f, -l - 0.3f),
                P(0.15f, 0.06f, -l - 0.3f),
                P(0.10f, 0.04f, -l * 0.7f),
                back,
                Shaper.Paint,
                true
            );
            feathers.Quad(
                P(-0.05f, 0.04f, l * 0.86f),
                P(0, 0.02f, l + 0.16f),
                P(0.05f, 0.04f, l * 0.86f),
                P(0, 0.09f, l * 0.86f),
                Shaper.Hex("#F2B134"),
                Shaper.Paint,
                true
            );
            for (int s = -1; s <= 1; s += 2)
            {
                float c = Mathf.Cos(flap),
                    n = Mathf.Sin(flap),
                    c2 = Mathf.Cos(flap * 1.5f),
                    n2 = Mathf.Sin(flap * 1.5f);
                float a = 0.52f,
                    b = flap < -1.1f ? 0.1f : 0.50f;
                Vector3 r0 = P(s * w * 0.7f, 0.08f, 0.20f),
                    r1 = P(s * w * 0.7f, 0.08f, -0.18f),
                    m0 = P(s * (w * 0.7f + a * c), 0.08f + a * n, 0.16f),
                    m1 = P(s * (w * 0.7f + a * c), 0.08f + a * n, -0.22f),
                    t0 = P(s * (w * 0.7f + a * c + b * c2), 0.08f + a * n + b * n2, -0.02f),
                    t1 = P(s * (w * 0.7f + a * c + b * c2 * 0.9f), 0.08f + a * n + b * n2 * 0.9f, -0.26f);
                feathers.Quad(r0, m0, m1, r1, back, Shaper.Paint, true);
                feathers.Quad(m0, t0, t1, m1, Color.Lerp(back, Color.black, 0.25f), Shaper.Paint, true);
            }
        }

        // ---- tumbleweeds ---------------------------------------------------------------------------------------------------------------------------------------------------
        void Roll(Weed w, float dt)
        {
            if (!w.on)
            {
                if ((w.wait -= dt) > 0)
                    return;
                w.on = true;
                w.p = new(-56.5f, w.r + 0.4f, Random.Range(-34f, 22f));
                w.v = new(3, 0, 1);
                w.t.gameObject.SetActive(true);
                w.t.position = w.p;
                return;
            }
            w.Move(dt);
            if (new Vector2(w.p.x, w.p.z).magnitude > 59)
            {
                w.on = false;
                w.t.gameObject.SetActive(false);
                w.wait = Random.Range(22f, 55f);
            }
        }
    }
}
