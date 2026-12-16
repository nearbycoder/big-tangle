using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>A place that is not open yet: fat ropes round it, a crooked tag, dead lamps, nobody gets in. When it opens, the ropes pull tight, snap and whip away, and the lamps come on one after the other.</summary>
    public sealed class Tied : MonoBehaviour
    {
        const int Points = 46;
        const float Fat = 0.105f;

        /// <summary>For every model: height of each rope and how crooked it hangs. The second one carries the tag.</summary>
        static readonly Dictionary<string, Vector2[]> Loops = new()
        {
            ["yarn_barn"] = new Vector2[] { new(1.15f, 0.35f), new(2.45f, -0.4f), new(3.5f, 0.45f) },
            ["hank_truck"] = new Vector2[] { new(0.85f, 0.2f), new(1.75f, -0.3f), new(2.1f, 0.3f) },
            ["slack_shack"] = new Vector2[] { new(0.9f, 0.3f), new(2.05f, -0.35f), new(2.9f, 0.4f) },
            ["gift_shop"] = new Vector2[] { new(1.0f, -0.3f), new(2.2f, 0.4f), new(2.9f, -0.35f) },
            ["cherry_picker"] = new Vector2[] { new(0.75f, 0.12f), new(1.12f, -0.16f), new(1.45f, -0.25f) },
            ["cattery"] = new Vector2[] { new(0.8f, 0.25f), new(2.0f, -0.35f), new(2.8f, 0.3f) },
            ["ranch"] = new Vector2[] { new(0.5f, 0.12f), new(1.05f, -0.14f) },
            ["high_striker"] = new Vector2[] { new(0.9f, 0.2f), new(2.0f, -0.3f), new(3.3f, 0.3f) },
        };
        static readonly Color[] Twines = { Shaper.Hex("#CFA468"), Shaper.Hex("#E2482E"), Shaper.Hex("#E8C88E"), Shaper.Hex("#F2B134") };

        sealed class Rope
        {
            public Vector3[] p,
                old;
            public float radius;
            public Color color;
            public Mesh mesh;
            public GameObject go;
            public float gap;
        }

        sealed class Dark
        {
            public MeshFilter on;
            public Mesh was,
                now;
            public Vector2[] fx0,
                fx;
            public Color32[] c0,
                c;
            public int[] island;
            public float[] when;
            public sbyte[] state;
        }

        readonly List<Rope> ropes = new();
        readonly List<Dark> darks = new();
        readonly Shaper make = new();
        Town.Place place;
        Transform board,
            stuff;
        GameObject wall;
        Vector3 front;
        float wiggle,
            tight,
            look;
        bool going;

        /// <summary>How many places are still showing their ropes (for the pilot).</summary>
        public static int Left { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Left = 0;

        public static Tied Up(Town.Place p)
        {
            var t = p.go.AddComponent<Tied>();
            t.place = p;
            t.Wrap();
            return t;
        }

        void OnEnable()
        {
            Bus.OnUnlock += Unlocked;
            Left++;
        }

        void OnDisable()
        {
            Bus.OnUnlock -= Unlocked;
            Left--;
        }

        void Unlocked(string id)
        {
            if (id == place.unlock && !going)
                StartCoroutine(Open());
        }

        // ---- tying up -------------------------------------------------------------------------------------------------------------------------------
        void Wrap()
        {
            stuff = new GameObject("Ropes").transform;
            stuff.SetParent(transform, false);
            var all = new List<Vector3>();
            var pts = new List<Vector3>();
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (f.name == "cozy")
                    continue;
                var to = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                pts.Clear();
                foreach (var v in f.sharedMesh.vertices)
                    pts.Add(to.MultiplyPoint3x4(v));
                foreach (var i in f.sharedMesh.triangles)
                    all.Add(pts[i]);
                Blacken(f);
            }
            var loops = Loops[place.model];
            float seed = place.x * 0.37f + place.z;
            var min = new Vector2(99, 99);
            var max = -min;
            for (int i = 0; i < loops.Length; i++)
            {
                var (h, tilt) = (loops[i].x, loops[i].y);
                var r = new Rope
                {
                    radius = Fat * (1 - 0.08f * i),
                    color = Twines[(i + (int)Mathf.Abs(seed)) % Twines.Length],
                    p = Round(i == 1 && place.model == "cherry_picker" ? Platform() : all, h, tilt, seed + i * 2.1f, Fat),
                };
                foreach (var q in r.p)
                {
                    min = Vector2.Min(min, new(q.x, q.z));
                    max = Vector2.Max(max, new(q.x, q.z));
                }
                r.go = new GameObject("Rope");
                r.go.transform.SetParent(stuff, false);
                r.mesh = new Mesh { name = "Rope" };
                r.mesh.MarkDynamic();
                r.go.AddComponent<MeshFilter>().sharedMesh = r.mesh;
                r.go.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
                ropes.Add(r);
                Draw(r, true);
            }
            front = ropes[1].p[0];
            foreach (var r in ropes)
                Knot(r);
            Tag();
            wall = new GameObject("Keep out") { layer = Layers.Solid };
            wall.transform.SetParent(transform, false);
            var b = wall.AddComponent<BoxCollider>();
            b.center = new((min.x + max.x) / 2, 1.3f, (min.y + max.y) / 2);
            b.size = new(max.x - min.x - 0.1f, 2.6f, max.y - min.y - 0.1f);
            var ask = Interactable.On(board.gameObject, new(0, -0.35f, 0.1f), () => going ? null : "Look at the tag", Knock, 3.4f);
            ask.Size = 0.7f;
        }

        /// <summary>The lift parks its platform in front of the truck, so one rope goes round that.</summary>
        static List<Vector3> Platform()
        {
            var t = new List<Vector3>();
            Vector3 P(int k, float y) => new(k is 0 or 3 ? -1.05f : 1.05f, y, k < 2 ? Lift.Ring - 14.3f - 1.05f : Lift.Ring - 14.3f + 1.05f);
            for (int k = 0; k < 4; k++)
            {
                var (a, b) = (k, (k + 1) % 4);
                t.AddRange(new[] { P(a, 0), P(b, 0), P(b, 2.5f), P(a, 0), P(b, 2.5f), P(a, 2.5f) });
            }
            return t;
        }

        /// <summary>A loop round everything the model has at this height (all = its triangles), pulled tight like a real rope would be. Starts in the middle of the front.</summary>
        static Vector3[] Round(List<Vector3> all, float h, float tilt, float turn, float out2)
        {
            var band = new List<Vector2>();
            for (int cut = -1; cut <= 1; cut++)
            {
                var y = Mathf.Max(0.1f, h + cut * (0.1f + Mathf.Abs(tilt)));
                for (int i = 0; i < all.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = all[i + e],
                        b = all[i + (e + 1) % 3];
                    if (a.y < y == b.y < y)
                        continue;
                    var q = Vector3.Lerp(a, b, (y - a.y) / (b.y - a.y));
                    band.Add(new(q.x, q.z));
                }
            }
            band.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            var hull = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int from = hull.Count;
                foreach (var v in band)
                {
                    while (hull.Count >= from + 2 && Cross(hull[^2], hull[^1], v) <= 0)
                        hull.RemoveAt(hull.Count - 1);
                    hull.Add(v);
                }
                hull.RemoveAt(hull.Count - 1);
                band.Reverse();
            }
            var way = new List<Vector2>();
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[(i + hull.Count - 1) % hull.Count],
                    b = hull[i],
                    c = hull[(i + 1) % hull.Count];
                float w0 = Mathf.Atan2(-(b - a).x, (b - a).y),
                    w1 = Mathf.Atan2(-(c - b).x, (c - b).y);
                float d = Mathf.DeltaAngle(w0 * Mathf.Rad2Deg, w1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(d) / 0.45f));
                for (int k = 0; k <= n; k++)
                {
                    var w = w0 + d * k / n;
                    way.Add(b + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * out2);
                }
            }
            var mid = Vector2.zero;
            foreach (var v in hull)
                mid += v / hull.Count;
            float total = 0;
            for (int i = 0; i < way.Count; i++)
                total += (way[(i + 1) % way.Count] - way[i]).magnitude;
            int first = 0;
            float best = -99;
            for (int i = 0; i < way.Count; i++)
            {
                var c = (way[i] + way[(i + 1) % way.Count]) / 2;
                var s = c.y * 2 - Mathf.Abs(c.x) * 0.5f + (way[(i + 1) % way.Count] - way[i]).magnitude * 0.3f;
                if (s > best)
                {
                    best = s;
                    first = i;
                }
            }
            var p = new Vector3[Points];
            float step = total / Points,
                run = (way[(first + 1) % way.Count] - way[first]).magnitude / 2;
            int at = first;
            for (int i = 0; i < Points; i++)
            {
                Vector2 a = way[at % way.Count],
                    b = way[(at + 1) % way.Count];
                while (run > (b - a).magnitude)
                {
                    run -= (b - a).magnitude;
                    at++;
                    a = way[at % way.Count];
                    b = way[(at + 1) % way.Count];
                }
                var q = Vector2.Lerp(a, b, run / Mathf.Max((b - a).magnitude, 0.001f));
                run += step;
                var ang = Mathf.Atan2(q.y - mid.y, q.x - mid.x);
                p[i] = new(q.x, Mathf.Max(0.12f, h + tilt * Mathf.Sin(ang + turn) + 0.03f * Mathf.Sin(ang * 5 + turn)), q.y);
            }
            return p;
        }

        void Draw(Rope r, bool closed)
        {
            make.Clear();
            make.Tube(r.p, r.radius, r.color, Shaper.Rope, 7, closed, !closed);
            make.Make("Rope", r.mesh);
        }

        /// <summary>A real knot (a trefoil) and two loose ends where the rope was tied.</summary>
        void Knot(Rope r)
        {
            make.Clear();
            var way = new Vector3[22];
            var at = r.p[0];
            for (int i = 0; i < way.Length; i++)
            {
                var a = i * Mathf.PI * 2 / way.Length;
                way[i] =
                    at + new Vector3(Mathf.Sin(a) + 2 * Mathf.Sin(2 * a), Mathf.Cos(a) - 2 * Mathf.Cos(2 * a), -Mathf.Sin(3 * a) + 0.6f) * (r.radius * 0.85f);
            }
            make.Tube(way, r.radius * 0.9f, r.color, Shaper.Rope, 6, true);
            for (int e = -1; e <= 1; e += 2)
                make.Tube(
                    new[]
                    {
                        at + new Vector3(0, 0, 0.08f),
                        at + new Vector3(e * 0.13f, -0.14f, 0.16f),
                        at + new Vector3(e * 0.19f, -0.36f, 0.13f),
                        at + new Vector3(e * 0.16f, -0.52f - 0.08f * e, 0.14f),
                    },
                    r.radius * 0.62f,
                    r.color,
                    Shaper.Rope,
                    6,
                    false,
                    true,
                    false,
                    t => t > 0.9f ? 1.5f : 1
                );
            var g = new GameObject("Knot");
            g.transform.SetParent(r.go.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = make.Make("Knot");
            g.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
        }

        void Tag()
        {
            make.Clear();
            var wood = Shaper.Hex("#F6E2B8");
            var dark = Shaper.Hex("#CB9360");
            var size = place.model is "cherry_picker" or "ranch" or "high_striker" ? 0.8f : 1f;
            make.Box(new(0, -0.42f, 0), new(1.30f, 0.48f, 0.05f), Quaternion.identity, wood);
            make.Box(new(0, -0.42f, -0.004f), new(1.38f, 0.56f, 0.04f), Quaternion.identity, dark);
            make.Write("CLOSED", new(0, -0.42f, 0.045f), Vector3.left, Vector3.up, 0.30f, Shaper.Hex("#E2482E"), 0.17f, true, Shaper.Rope, 0.07f);
            for (int s = -1; s <= 1; s += 2)
                make.Tube(
                    new[] { new Vector3(s * 0.5f, -0.2f, 0.03f), new(s * 0.36f, -0.06f, 0.04f), new(s * 0.1f, 0.06f, 0.03f), new(0, 0.1f, 0) },
                    0.016f,
                    Shaper.Hex("#9E7442"),
                    Shaper.Rope,
                    5,
                    false,
                    true
                );
            var g = new GameObject("Tag");
            g.AddComponent<MeshFilter>().sharedMesh = make.Make("Tag");
            g.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
            board = g.transform;
            board.SetParent(stuff, false);
            board.localPosition = front + new Vector3(0.75f, -0.02f, Fat + 0.07f);
            board.localScale = Vector3.one * size;
            board.localRotation = Quaternion.Euler(0, 0, Crooked);
        }

        float Crooked => 7 + Mathf.Repeat(place.x * 3.7f, 6);

        // ---- dead lamps -------------------------------------------------------------------------------------------------------------------------------------
        void Blacken(MeshFilter f)
        {
            var m = f.sharedMesh;
            var fx = m.uv2;
            if (fx.Length == 0)
                return;
            bool any = false;
            foreach (var x in fx)
                if (x.x > 0.02f || Code(x) == Shaper.Neon)
                {
                    any = true;
                    break;
                }
            if (!any)
                return;
            var d = new Dark
            {
                on = f,
                was = m,
                fx0 = fx,
                fx = (Vector2[])fx.Clone(),
                c0 = m.colors32,
                now = Instantiate(m),
            };
            d.c = (Color32[])d.c0.Clone();
            for (int i = 0; i < fx.Length; i++)
                if (Glows(d, i))
                    Off(d, i);
            d.now.uv2 = d.fx;
            d.now.colors32 = d.c;
            f.sharedMesh = d.now;
            darks.Add(d);
        }

        static int Code(Vector2 x) => (int)(x.y * 8);

        static bool Glows(Dark d, int i) => d.fx0[i].x > 0.02f || Code(d.fx0[i]) == Shaper.Neon;

        static void Off(Dark d, int i)
        {
            var c = d.c0[i];
            d.c[i] = new Color32((byte)(c.r * 0.36f + 14), (byte)(c.g * 0.34f + 12), (byte)(c.b * 0.36f + 18), c.a);
            d.fx[i] = new Vector2(0, Code(d.fx0[i]) == Shaper.Neon ? 4.5f / 8 : d.fx0[i].y);
        }

        /// <summary>Finds the separate bulbs and tubes and gives each a moment to come on, from one side to the other.</summary>
        static void Order(Dark d, float span)
        {
            int n = d.fx0.Length;
            var root = new int[n];
            for (int i = 0; i < n; i++)
                root[i] = i;
            int Find(int i)
            {
                while (root[i] != i)
                    i = root[i] = root[root[i]];
                return i;
            }
            var p = d.was.vertices;
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
                if (Glows(d, i))
                {
                    var k = Vector3Int.RoundToInt(p[i] * 500);
                    if (same.TryGetValue(k, out var j))
                        root[Find(i)] = Find(j);
                    else
                        same[k] = i;
                }
            var t = d.was.triangles;
            for (int i = 0; i < t.Length; i += 3)
                if (Glows(d, t[i]))
                {
                    root[Find(t[i + 1])] = Find(t[i]);
                    root[Find(t[i + 2])] = Find(t[i]);
                }
            d.island = new int[n];
            var name = new Dictionary<int, int>();
            var x = new List<float>();
            float lo = 99,
                hi = -99;
            for (int i = 0; i < n; i++)
            {
                d.island[i] = -1;
                if (!Glows(d, i))
                    continue;
                var r = Find(i);
                if (!name.TryGetValue(r, out var k))
                {
                    k = name[r] = x.Count;
                    x.Add(p[i].x + p[i].y * 0.35f);
                    lo = Mathf.Min(lo, x[k]);
                    hi = Mathf.Max(hi, x[k]);
                }
                d.island[i] = k;
            }
            d.when = new float[x.Count];
            d.state = new sbyte[x.Count];
            for (int k = 0; k < x.Count; k++)
                d.when[k] = Mathf.Lerp(span, 0, Mathf.InverseLerp(lo, hi, x[k])) + Mathf.Repeat(k * 0.618f, 1) * 0.14f;
        }

        /// <summary>Lights every bulb whose moment has come. A new one stutters a little first.</summary>
        void Flicker(float t)
        {
            foreach (var d in darks)
            {
                bool change = false;
                for (int k = 0; k < d.when.Length; k++)
                {
                    var s = t - d.when[k];
                    sbyte on = (sbyte)(
                        s < 0 ? 0
                        : s > 0.34f || s % 0.12f < 0.055f ? 1
                        : 0
                    );
                    if (on == d.state[k])
                        continue;
                    d.state[k] = on;
                    change = true;
                }
                if (!change)
                    continue;
                for (int i = 0; i < d.island.Length; i++)
                {
                    var k = d.island[i];
                    if (k < 0)
                        continue;
                    if (d.state[k] == 1)
                    {
                        d.fx[i] = d.fx0[i];
                        d.c[i] = d.c0[i];
                    }
                    else
                        Off(d, i);
                }
                d.now.uv2 = d.fx;
                d.now.colors32 = d.c;
            }
        }

        // ---- before ---------------------------------------------------------------------------------------------------------------------------------------------
        /// <summary>Somebody pulls at the tag.</summary>
        void Knock()
        {
            wiggle = 1;
            tight = 0.35f;
            Sfx.Play("creak", board.position, 0.5f, 1.4f);
            Sfx.Play("pluck_03", board.position, 0.5f);
            Fx.Strands(board.position, transform.forward, ropes[1].color, 5);
            Bus.Note(
                place.unlock switch
                {
                    "slack" => "Tied shut. The Slack Shack opens when the ball gets nervous",
                    "barn" => "Tied shut. The Yarn Barn opens when there is something to sell",
                    "hank" => "Tied shut. Hank opens for people with money",
                    _ => "Tied shut. Dot unties things for people who finish her chores",
                }
            );
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (board && !going)
            {
                wiggle = Mathf.MoveTowards(wiggle, 0, dt * 0.7f);
                board.localRotation = Quaternion.Euler(
                    Mathf.Sin(Time.time * 1.1f + place.x) * 2 - wiggle * 12 * Mathf.Abs(Mathf.Sin(Time.time * 9)),
                    0,
                    Crooked + Mathf.Sin(Time.time * 1.5f + place.z) * 1.6f + wiggle * wiggle * 22 * Mathf.Sin(Time.time * 17)
                );
            }
            if (!going && tight > 0)
            {
                tight = Mathf.Max(0, tight - dt);
                stuff.localScale = Squeeze(Mathf.Sin(tight / 0.35f * Mathf.PI) * 0.012f);
            }
            if (!going && (look -= dt) < 0)
            {
                look = 0.5f;
                if (place.Open)
                    StartCoroutine(Open());
            } // opened behind our back (an old save, a test)
        }

        static Vector3 Squeeze(float k) => new(1 - k, 1, 1 - k);

        // ---- the show --------------------------------------------------------------------------------------------------------------------------------------------------
        IEnumerator Open()
        {
            going = true;
            Town.I.Refresh(place, true);
            var at = transform.TransformPoint(front);
            var up = Vector3.up;
            var base2 = new Color(0.93f, 0.74f, 0.5f);
            // it pulls itself tight, twice
            Sfx.Play("creak", at, 1, 0.9f, 0.05f, 0, 90);
            Destroy(wall);
            for (float t = 0; t < 0.62f; t += Time.deltaTime)
            {
                var k = t / 0.62f;
                var pull = k < 0.4f ? Mathf.Sin(k / 0.4f * Mathf.PI) * 0.6f : Mathf.Pow((k - 0.4f) / 0.6f, 2);
                stuff.localScale = Squeeze(pull * 0.045f);
                var shake = pull * 0.02f;
                stuff.localPosition = new(Mathf.Sin(t * 90) * shake, Mathf.Sin(t * 71) * shake, 0);
                transform.localScale = new(1 - pull * 0.018f, 1 + pull * 0.02f, 1 - pull * 0.018f);
                if (board)
                    board.localRotation = Quaternion.Euler(-pull * 18, 0, Crooked + Mathf.Sin(t * 60) * 9 * pull);
                if (k > 0.4f && k - Time.deltaTime / 0.62f <= 0.4f)
                    Sfx.Play("creak", at, 1, 1.25f, 0.05f, 0, 90);
                yield return null;
            }
            stuff.localScale = Vector3.one;
            stuff.localPosition = Vector3.zero;
            foreach (var d in darks)
                Order(d, 1.15f);
            Sfx.Play("unlock", at, 1, 1, 0, 0, 130);
            Sfx.Play("snip_cut", at, 0.9f, 0.8f);
            Bus.Shake(Player.I && (Player.I.Feet - transform.position).sqrMagnitude < 900 ? 0.35f : 0.12f);
            foreach (var r in ropes)
            {
                var q = transform.TransformPoint(r.p[0]);
                Fx.Strands(q, transform.forward + up * 0.4f, r.color, 22);
                Fx.Puff(q, r.color, 7, 0.35f, 3);
                Fx.Glow(q, new Color(1, 0.85f, 0.55f), 1.6f, 0.18f);
                Whip(r);
            }
            for (int i = 0; i < ropes[0].p.Length; i += 4)
            {
                var q = transform.TransformPoint(ropes[0].p[i]);
                q.y = 0.1f;
                Fx.Dust(q, up + (q - transform.position).normalized, base2, 3);
            }
            StartCoroutine(Throw(board));
            Fx.Confetti(at + up * 1.2f, 50, 9);
            bool second = false,
                third = false;
            // the ropes whip away, the house stretches, the lamps come on
            for (float t = 0; t < 2.6f; t += Time.deltaTime)
            {
                var dt = Mathf.Min(Time.deltaTime, 0.033f);
                foreach (var r in ropes)
                    Fly(r, dt, t);
                var s = Mathf.Exp(-t * 4.2f) * Mathf.Sin(t * 15) * 0.055f;
                transform.localScale = new(1 - s * 0.6f, 1 + s, 1 - s * 0.6f);
                Flicker(t - 0.28f);
                if (!second && t > 0.45f)
                {
                    second = true;
                    Fx.Confetti(transform.TransformPoint(new(-2.5f, 1, front.z)), 26, 8);
                    Fx.Confetti(transform.TransformPoint(new(2.5f, 1, front.z)), 26, 8);
                    Lamps();
                }
                if (!third && t > 1.5f)
                {
                    third = true;
                    Fx.Sparkle(at + up * 1.5f, new Color(1, 0.86f, 0.5f), 22, 2.4f);
                    Sfx.Play("chord_10", at, 0.5f, 1, 0, 0, 80);
                }
                yield return null;
            }
            transform.localScale = Vector3.one;
            foreach (var d in darks)
            {
                d.on.sharedMesh = d.was;
                Destroy(d.now);
            }
            Town.I.Refresh(place);
            foreach (var r in ropes)
                Destroy(r.mesh);
            Destroy(stuff.gameObject);
            Destroy(this);
        }

        /// <summary>Its light falls on the ground again, and its halos show.</summary>
        void Lamps()
        {
            if (Scenery.I)
                Scenery.I.LampsOf(place.id);
        }

        void Whip(Rope r)
        {
            foreach (Transform c in r.go.transform)
                Destroy(c.gameObject);
            int n = r.p.Length;
            r.old = new Vector3[n];
            r.gap = 0;
            for (int i = 0; i < n; i++)
                r.gap += (r.p[(i + 1) % n] - r.p[i]).magnitude / n;
            var mid = Vector3.zero;
            foreach (var q in r.p)
                mid += q / n;
            for (int i = 0; i < n; i++)
            {
                var k = i / (n - 1f);
                var end = Mathf.Abs(k - 0.5f) * 2;
                var away = r.p[i] - mid;
                away.y = 0;
                var along = (r.p[(i + 1) % n] - r.p[(i + n - 1) % n]).normalized * (k < 0.5f ? 1 : -1);
                var v =
                    away.normalized * (2.2f + 5.5f * end * end) + along * (9 * end * end) + Vector3.up * (1.6f + 4.5f * end * end + Mathf.Sin(i * 1.3f) * 0.6f);
                r.old[i] = r.p[i] - v * 0.016f;
            }
        }

        static void Pull(Rope r)
        {
            for (int it = 0; it < 3; it++)
            for (int i = 0; i + 1 < r.p.Length; i++)
            {
                var d = r.p[i + 1] - r.p[i];
                var m = d.magnitude;
                if (m < 0.0001f)
                    continue;
                d *= (m - r.gap) / m * 0.5f;
                r.p[i] += d;
                r.p[i + 1] -= d;
            }
        }

        void Fly(Rope r, float dt, float t)
        {
            if (!r.go.activeSelf)
                return;
            var fade = Mathf.InverseLerp(2.1f, 1.45f, t);
            if (fade <= 0)
            {
                for (int i = 0; i < r.p.Length; i += 7)
                    Fx.Puff(transform.TransformPoint(r.p[i]), r.color, 2, 0.25f, 1);
                r.go.SetActive(false);
                return;
            }
            var keep = Mathf.Pow(0.985f, dt * 60);
            for (int i = 0; i < r.p.Length; i++)
            {
                var v = (r.p[i] - r.old[i]) * keep;
                if (v.sqrMagnitude > 0.16f)
                    v = v.normalized * 0.4f;
                if (r.p[i].y <= r.radius + 0.01f)
                    v *= 0.8f;
                r.old[i] = r.p[i];
                r.p[i] += v + Vector3.down * (15 * dt * dt);
            }
            Pull(r);
            for (int i = 0; i < r.p.Length; i++)
                if (r.p[i].y < r.radius)
                    r.p[i].y = r.radius;
            var was = r.radius;
            r.radius *= Mathf.Max(0.05f, fade);
            Draw(r, false);
            r.radius = was;
        }

        /// <summary>The tag spins off in a high arc and bursts.</summary>
        IEnumerator Throw(Transform g)
        {
            foreach (var i in g.GetComponents<Interactable>())
                Destroy(i);
            g.SetParent(transform.parent, true);
            var v = transform.forward * 3.4f + Vector3.up * 8.5f + transform.right * 1.5f;
            var spin = new Vector3(310, 120, 480);
            for (float t = 0; t < 1.35f && g; t += Time.deltaTime)
            {
                v += Vector3.down * (12 * Time.deltaTime);
                g.position += v * Time.deltaTime;
                g.Rotate(spin * Time.deltaTime, Space.Self);
                if (g.position.y < 0.3f)
                    break;
                yield return null;
            }
            if (!g)
                yield break;
            Fx.Confetti(g.position, 20, 5);
            Fx.Puff(g.position, new Color(0.96f, 0.88f, 0.72f), 8, 0.4f, 2.5f);
            Sfx.Play("armadillo_pop", g.position, 0.7f, 1.2f);
            Destroy(g.gameObject);
        }
    }
}
