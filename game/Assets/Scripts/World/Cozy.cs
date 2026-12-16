using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BigTangle
{
    /// <summary>The town gets cosier as the player earns: lamp posts get leg warmers, cacti get jumpers, and in the end the water tower gets a hat. Counts everything ever earned, so that it is all there again after loading.</summary>
    public sealed class Cozy : MonoBehaviour
    {
        public static Cozy I { get; private set; }

        sealed class Piece
        {
            public string model;
            public Mesh mesh;
            public Matrix4x4 at;
            public GameObject big;
            public float price;
            public bool on;
            public Vector3 Mid => big ? big.transform.position + Vector3.up * 3 : at.MultiplyPoint3x4(mesh.bounds.center);
        }

        readonly List<Piece> all = new();
        readonly Dictionary<Mesh, (List<Matrix4x4> list, Matrix4x4[] now)> settled = new();
        int next;
        bool ready;
        float pause,
            check;
        int popped;

        /// <summary>How many covers there are, and how many are on.</summary>
        public static int Count => I ? I.all.Count : 0;
        public static int On => I ? I.next : 0;
        static readonly Dictionary<string, float> Milestones = new()
        {
            ["booth"] = 60,
            ["diner"] = 900,
            ["arch"] = 2000,
            ["tower"] = 4200,
        };
        static readonly string[] Notes =
        {
            "Somebody knitted a leg warmer for a telephone pole",
            "Another one. Nobody saw who did it",
            "Population 212, and all of them knit",
            "That cactus asked for a jumper. Probably",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this)
                I = null;
        }

        void Start()
        {
            if (Scenery.I)
                foreach (var c in Scenery.I.Covers)
                    all.Add(
                        new Piece
                        {
                            model = c.model,
                            mesh = c.mesh,
                            at = c.at,
                        }
                    );
            var barn = new Vector3(15, 0, -6);
            float Near(Piece p)
            {
                var m = p.at.GetPosition();
                m.y = 0;
                return (m - barn).magnitude + Mathf.Repeat(m.x * 1.7f + m.z * 2.9f, 1) * 14;
            }
            all.Sort((a, b) => Near(a).CompareTo(Near(b)));
            float price = 5;
            for (int i = 0; i < all.Count; i++)
            {
                all[i].price = price;
                price += 6 * Mathf.Pow(1.085f, i);
            }
            foreach (var p in Town.Places)
                if (p.go && Milestones.TryGetValue(p.id, out var at))
                {
                    var part = Lib.Part(p.go.transform, "cozy");
                    if (part)
                        all.Add(
                            new Piece
                            {
                                model = p.id,
                                big = part.gameObject,
                                price = at,
                            }
                        );
                }
            all.Sort((a, b) => a.price.CompareTo(b.price));
            Restore();
        }

        /// <summary>Puts on everything that is already paid for, without a fuss.</summary>
        void Restore()
        {
            var earned = Game.I.Save.stats.earned;
            while (next < all.Count && all[next].price <= earned)
            {
                Settle(all[next]);
                next++;
            }
            ready = true;
        }

        void Settle(Piece p)
        {
            p.on = true;
            if (p.big)
            {
                p.big.SetActive(true);
                p.big.transform.localScale = Vector3.one;
                return;
            }
            if (!settled.TryGetValue(p.mesh, out var s))
                s = (new List<Matrix4x4>(), null);
            s.list.Add(p.at);
            s.now = s.list.ToArray();
            settled[p.mesh] = s;
        }

        void Update()
        {
            if (!ready)
                return;
            Draw();
            if ((check -= Time.deltaTime) > 0)
                return;
            check = 0.1f;
            if ((pause -= 0.1f) > 0 || next >= all.Count || !Game.Playing)
                return;
            var earned = Game.I.Save.stats.earned;
            if (all[next].price > earned)
                return;
            int waiting = 0;
            for (int i = next; i < all.Count && all[i].price <= earned; i++)
                waiting++;
            StartCoroutine(Pop(all[next]));
            next++;
            pause = waiting > 6 ? 0.18f : 0.75f;
        }

        void Draw()
        {
            foreach (var (mesh, s) in settled)
            {
                var rp = new RenderParams(Lib.I.loose)
                {
                    shadowCastingMode = Game.Light ? ShadowCastingMode.Off : ShadowCastingMode.On,
                    receiveShadows = true,
                    worldBounds = new Bounds(Vector3.up * 4, new Vector3(150, 30, 150)),
                };
                Graphics.RenderMeshInstanced(rp, mesh, 0, s.now);
            }
        }

        /// <summary>One cover jumps on: yarn swirls, it is far too big for a moment, then it fits.</summary>
        IEnumerator Pop(Piece p)
        {
            popped++;
            var mid = p.Mid;
            bool big = p.big;
            GameObject g;
            Vector3 rest,
                full;
            if (big)
            {
                g = p.big;
                rest = g.transform.localPosition;
                full = Vector3.one;
            }
            else
            {
                var b = p.mesh.bounds;
                var pivot = new Vector3(b.center.x, b.center.y, b.center.z);
                g = new GameObject("Cover");
                g.transform.SetParent(transform, false);
                var m = new GameObject("Knit");
                m.transform.SetParent(g.transform, false);
                m.transform.localPosition = -pivot;
                m.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                m.AddComponent<MeshRenderer>().sharedMaterial = Lib.I.prop;
                full = p.at.lossyScale;
                g.transform.SetPositionAndRotation(p.at.MultiplyPoint3x4(pivot), p.at.rotation);
                rest = g.transform.localPosition;
                g.transform.localScale = Vector3.zero;
            }
            if (!big || p.model == "booth")
            {
                if (popped <= Notes.Length && p.mesh)
                    Bus.Note(Notes[popped - 1]);
            }
            else
            {
                Bus.Banner(
                    p.model switch
                    {
                        "diner" => "The diner got a jumper",
                        "arch" => "The gate got dressed up",
                        _ => "The water tower got its hat",
                    },
                    p.model switch
                    {
                        "diner" => "It says it isn't cold. It is",
                        "arch" => "Two thousand dollars in wool, and it shows",
                        _ => "Nobody in town is cold any more",
                    }
                );
                Sfx.Play("cash_big", mid, 0.6f, 1, 0, 0, 140);
            }
            float size = big
                ? p.model == "booth"
                    ? 1.2f
                    : 4
                : 0.7f;
            for (int i = 0; i < (big ? 5 : 2); i++)
            {
                var q = mid + Random.insideUnitSphere * size;
                Fx.Strands(q, Vector3.up * 0.6f + Random.insideUnitSphere, Loose.ColorOf(Mat.Wool, Random.Range(0, 8)), big ? 18 : 9);
                Fx.Puff(q, Loose.ColorOf(Mat.Wool, Random.Range(0, 8)), big ? 6 : 4, big ? 1.1f : 0.42f, big ? 4 : 2);
            }
            Sfx.Play("zip", mid, big ? 0.9f : 0.55f, 1.15f, 0.05f, 0, 70);
            if (big)
            {
                g.transform.localScale = Vector3.zero;
                g.SetActive(true);
            }
            bool sound = false;
            float span = big ? 1.5f : 0.85f;
            for (float t = 0; t < span; t += Time.deltaTime)
            {
                var k = t / span;
                var grow = Mathf.Clamp01(k / 0.28f);
                grow = grow * grow * (3 - 2 * grow);
                var ring = k < 0.2f ? 0 : Mathf.Exp(-(k - 0.2f) * 6) * Mathf.Sin((k - 0.2f) * 24) * (big ? 0.10f : 0.30f);
                g.transform.localScale = Vector3.Scale(full, new Vector3(grow * (1 + ring), grow * (1 - ring * 0.8f), grow * (1 + ring)));
                if (!big)
                    g.transform.localPosition = rest + Vector3.up * (Mathf.Sin(Mathf.Clamp01(k / 0.4f) * Mathf.PI) * 0.16f);
                if (!sound && k > 0.2f)
                {
                    sound = true;
                    var note = 1 + popped % 12;
                    Sfx.Play("pluck_" + note.ToString("00"), mid, 0.7f, 1, 0, 0, 80);
                    Sfx.Play("button_get", mid, 0.4f, 1.1f, 0.05f, 0, 60);
                    Fx.Sparkle(mid, new Color(1, 0.9f, 0.7f), big ? 26 : 8, big ? 3.5f : 0.6f);
                    if (big)
                    {
                        Fx.Confetti(mid + Vector3.up * 2, 60, 10);
                        Bus.Shake(0.15f);
                    }
                }
                yield return null;
            }
            if (!big)
                Destroy(g);
            Settle(p);
        }
    }
}
