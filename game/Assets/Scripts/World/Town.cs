using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Everything around the ball: where the buildings stand, what stops people, and which places are still tied shut. Brings in the scenery, the people and everything else that makes it a town.</summary>
    public sealed class Town : MonoBehaviour
    {
        public static Town I { get; private set; }

        public sealed class Place
        {
            public string id,
                model;
            public float x,
                z,
                yaw = float.NaN;
            public string unlock;
            public Type station;
            public Vector3 spot; // spot: where the marker points, in the model's own space (+Z is its front)

            [NonSerialized]
            public GameObject go;
            public bool Open => unlock == null || Game.I.Save.unlocked.Contains(unlock);
            public Vector3 At => new(x, 0, z);
            public Vector3 Spot => go ? go.transform.TransformPoint(spot) : At;

            /// <summary>Where it looks. Places without a yaw of their own look at the ball.</summary>
            public float Turn => float.IsNaN(yaw) ? Mathf.Atan2(-x, -z) * Mathf.Rad2Deg : yaw;

            /// <summary>From the model's own space into the world, also before the model is there.</summary>
            public Vector3 World(Vector3 local) => At + Quaternion.Euler(0, Turn, 0) * local;
        }

        public static readonly Place[] Places =
        {
            new()
            {
                id = "arch",
                model = "entrance_arch",
                x = 0,
                z = -38,
                yaw = 180,
            },
            new()
            {
                id = "booth",
                model = "ticket_booth",
                x = -12,
                z = -24.5f,
                yaw = 98,
                spot = new(0.3f, 1.4f, 1.5f),
            },
            new()
            {
                id = "barn",
                model = "yarn_barn",
                x = 27,
                z = 2,
                unlock = "barn",
                spot = new(-2.2f, 1.3f, 3.5f),
                station = typeof(Barn),
            },
            new()
            {
                id = "hank",
                model = "hank_truck",
                x = 20,
                z = -20,
                unlock = "hank",
                spot = new(1.75f, 1.2f, 1.6f),
                station = typeof(HankShop),
            },
            new()
            {
                id = "slack",
                model = "slack_shack",
                x = 21,
                z = 21,
                unlock = "slack",
                spot = new(0.18f, 1.4f, 2.0f),
                station = typeof(SlackShack),
            },
            new()
            {
                id = "gift",
                model = "gift_shop",
                x = -28,
                z = -4,
                unlock = "gift",
                spot = new(0.5f, 1.2f, 2.75f),
                station = typeof(GiftShop),
            },
            new()
            {
                id = "lift",
                model = "cherry_picker",
                x = 0,
                z = 16.9f,
                unlock = "lift",
                spot = new(0, 1.2f, 1.6f),
                station = typeof(Lift),
            },
            new()
            {
                id = "cattery",
                model = "cattery",
                x = -22,
                z = 18,
                unlock = "cattery",
                spot = new(0, 1.2f, 2.2f),
                station = typeof(Cattery),
            },
            new()
            {
                id = "ranch",
                model = "ranch",
                x = -6,
                z = 31,
                unlock = "ranch",
                spot = new(0, 1.1f, 2.7f),
                station = typeof(Ranch),
            },
            new()
            {
                id = "diner",
                model = "diner",
                x = -30,
                z = -32,
                spot = new(1.72f, 1.5f, 2.6f),
                station = typeof(Diner),
            },
            new()
            {
                id = "motel",
                model = "motel",
                x = 31.5f,
                z = -35,
                spot = new(-6.7f, 1.4f, 1.4f),
                station = typeof(Motel),
            },
            new()
            {
                id = "tower",
                model = "water_tower",
                x = 12,
                z = 44,
                spot = new(0, 1.4f, 4.3f),
                station = typeof(Tower),
            },
            new()
            {
                id = "striker",
                model = "high_striker",
                x = 10,
                z = -30,
                unlock = "striker",
                spot = new(0, 1.2f, 1.1f),
                station = typeof(Striker),
            },
        };

        /// <summary>Where a new visitor starts, and where the day begins.</summary>
        public static readonly Vector3 Gate = new(0, 0, -36),
            DinerDoor = new(-24.5f, 0, -26.5f);
        public const float DinerYaw = 43;

        public static Place Find(string id)
        {
            foreach (var p in Places)
                if (p.id == id)
                    return p;
            return null;
        }

        /// <summary>World position of a place's marker (null when there is no such place).</summary>
        public Vector3? Spot(string id)
        {
            var p = Find(id);
            return p?.go ? p.Spot : null;
        }

        /// <summary>A safe place to stand next to the dish.</summary>
        public static Vector3 DishSide(Vector3 from)
        {
            from.y = 0;
            if (from.sqrMagnitude < 0.1f)
                from = Vector3.back;
            return from.normalized * 13.5f;
        }

        /// <summary>Round footprints of everything solid on the ground: x, z and radius. For whoever has to find a way through town.</summary>
        public static readonly List<Vector3> Obstacles = new();

        /// <summary>Is there room for something of this size, away from everything solid?</summary>
        public static bool Clear(float x, float z, float radius)
        {
            foreach (var o in Obstacles)
            {
                float dx = o.x - x,
                    dz = o.y - z,
                    r = o.z + radius;
                if (dx * dx + dz * dz < r * r)
                    return false;
            }
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            Obstacles.Clear();
            known.Clear();
            foreach (var p in Places)
                p.go = null;
        }

        void Awake()
        {
            I = this;
            Obstacles.Clear();
            foreach (var p in Places)
            {
                p.go = Put(p.model, p.At, p.Turn, true);
                if (p.station != null)
                    ((Station)p.go.AddComponent(p.station)).Place = p;
                if (!p.Open)
                    Tied.Up(p);
            }
            T Add<T>(string name)
                where T : Component
            {
                var g = new GameObject(name);
                g.transform.SetParent(transform, false);
                return g.AddComponent<T>();
            }
            Add<Scenery>("Scenery");
            Add<SkyThings>("Sky things");
            Add<People>("People");
            Add<Cards>("Postcards");
            Add<Cozy>("Cozies");
        }

        void OnDestroy()
        {
            if (I == this)
                I = null;
        }

        /// <summary>One part of a building with its coarse twin for the distance.</summary>
        sealed class Piece
        {
            public MeshFilter on;
            public Renderer r;
            public Mesh full,
                thin;
            public bool small;
        }

        sealed class House
        {
            public Place place;
            public GameObject go;
            public readonly List<Piece> pieces = new();
            public bool near = true,
                hold;
            public float size;
        }

        readonly List<House> houses = new();
        float look;
        Transform cam;
        Vector3 was;

        /// <summary>Takes stock of a building's parts again, after one of its meshes has been changed. hold = it stays at its best until the next time (something is happening there).</summary>
        public void Refresh(Place p, bool hold = false) => Coarse(p.go, p, hold);

        /// <summary>Only what came with a model (or is a darkened copy of it) gets a twin. Meshes that somebody builds while playing may change at any time.</summary>
        static bool Stays(Mesh m)
        {
            if (m.name.EndsWith("(Clone)"))
                return true;
            if (known.Count == 0)
                foreach (var one in Lib.I.models)
                    if (one.prefab)
                        foreach (var f in one.prefab.GetComponentsInChildren<MeshFilter>(true))
                            if (f.sharedMesh)
                                known.Add(f.sharedMesh);
            return known.Contains(m);
        }

        static readonly HashSet<Mesh> known = new();

        /// <summary>From now on this thing gets simpler when it is far away.</summary>
        public void Coarse(GameObject go, Place p = null, bool hold = false, float finest = 0.05f)
        {
            var h = houses.Find(x => x.go == go);
            if (h == null)
                houses.Add(h = new House { place = p, go = go });
            else if (!h.near)
                Look(h, true);
            foreach (var x in h.pieces)
                if (x.full && x.full.name.EndsWith("(Clone)") || !x.full)
                    Destroy(x.thin);
            h.pieces.Clear();
            h.size = 0;
            h.hold = hold;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<Renderer>();
                if (!r || !f.sharedMesh || f.sharedMesh.vertexCount < 24 || f.name is "cozy" or "Rope" or "Knot" or "Tag" || !Stays(f.sharedMesh))
                    continue;
                var b = f.sharedMesh.bounds.size.magnitude;
                h.pieces.Add(
                    new Piece
                    {
                        on = f,
                        r = r,
                        full = f.sharedMesh,
                        thin = Shaper.Thin(
                            f.sharedMesh,
                            Mathf.Clamp(b * (Game.Light ? 0.018f : 0.014f), finest * (Game.Light ? 1.2f : 1), 0.2f),
                            !f.sharedMesh.name.EndsWith("(Clone)")
                        ),
                        small = finest > 0.04f && b < (Game.Light ? 3 : 1.3f),
                    }
                );
                h.size = Mathf.Max(h.size, b * 0.4f);
            }
        }

        static void Look(House h, bool near)
        {
            h.near = near;
            foreach (var p in h.pieces)
            {
                if (!p.on)
                    continue;
                if (near)
                {
                    if (p.on.sharedMesh == p.thin)
                        p.on.sharedMesh = p.full;
                }
                else if (p.on.sharedMesh == p.full)
                    p.on.sharedMesh = p.thin;
                if (p.small)
                    p.r.shadowCastingMode = near ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void Start()
        {
            foreach (var p in Places)
                Refresh(p);
        }

        void Update()
        {
            if (!cam)
            {
                var c = Camera.main;
                if (!c)
                    return;
                cam = c.transform;
            }
            var eye = cam.position;
            if ((look -= Time.deltaTime) > 0 && (eye - was).sqrMagnitude < 4)
                return;
            look = 0.2f;
            was = eye;
            float far = Game.Light ? 11 : 19;
            for (int i = houses.Count - 1; i >= 0; i--)
            {
                var h = houses[i];
                if (!h.go)
                {
                    houses.RemoveAt(i);
                    continue;
                }
                var d = (h.go.transform.position - eye).magnitude - h.size;
                var near = h.hold || d < (h.near ? far + 2.5f : far);
                if (near != h.near)
                    Look(h, near);
            }
        }

        /// <summary>Puts a model into the world, solid if it should stop people. Knitted covers start hidden (see Cozy) and are never solid.</summary>
        public GameObject Put(string model, Vector3 at, float yaw, bool solid, float scale = 1)
        {
            var g = Lib.Make(model, transform);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            g.transform.localScale = Vector3.one * scale;
            var cover = Lib.Part(g.transform, "cozy");
            if (cover)
                cover.gameObject.SetActive(false);
            if (solid)
                Solid.Make(g, model);
            return g;
        }
    }

    /// <summary>What stops people, for every model: a few boxes, cans and balls instead of the thousand corners of the mesh. In the model's own space.</summary>
    public static class Solid
    {
        readonly struct Form
        {
            public readonly string part;
            public readonly Vector3 mid,
                size;
            public readonly char kind;

            public Form(char kind, Vector3 mid, Vector3 size, string part = null)
            {
                this.kind = kind;
                this.mid = mid;
                this.size = size;
                this.part = part;
            }
        }

        /// <summary>A block from x0 to x1 and z0 to z1, from the ground (or y0) up to h.</summary>
        static Form B(float x0, float x1, float z0, float z1, float h, float y0 = 0, string part = null) =>
            new('b', new((x0 + x1) / 2, (y0 + h) / 2, (z0 + z1) / 2), new(x1 - x0, h - y0, z1 - z0), part);

        static Form C(float x, float z, float r, float h) => new('c', new(x, h / 2, z), new(r, h, r));

        static Form S(float x, float z, float r) => new('s', new(x, 0, z), new(r, r, r));

        static readonly Dictionary<string, Form[]> Forms = new()
        {
            ["entrance_arch"] = new[] { B(4.35f, 5.8f, -0.6f, 0.6f, 5), B(-5.8f, -4.35f, -0.6f, 0.6f, 5) },
            ["ticket_booth"] = new[]
            {
                C(0.3f, -0.3f, 1.35f, 3),
                B(-1.5f, -0.86f, 0.53f, 1.17f, 0.5f),
                B(-1.62f, -1.02f, -0.36f, 0.12f, 0.45f),
                B(0.9f, 1.55f, 1.08f, 1.36f, 1.5f),
            },
            ["yarn_barn"] = new[]
            {
                B(-4.8f, -4.4f, -3.5f, 3.4f, 4),
                B(4.4f, 4.8f, -3.5f, 3.4f, 4),
                B(-4.8f, 4.8f, -3.65f, -3.2f, 4),
                B(-3.95f, -3.5f, 3.08f, 3.52f, 4),
                B(3.5f, 3.95f, 3.08f, 3.52f, 4),
                B(-3.14f, -1.26f, 2.06f, 3.94f, 1.1f),
                B(-1.48f, 1.68f, -1.27f, 0.78f, 2.6f),
                B(-4.4f, -1.58f, -1.25f, 0.97f, 2.8f),
                C(2.75f, 0.8f, 1.45f, 0.8f),
                B(1.88f, 4.4f, -3.25f, -2.65f, 2.4f),
            },
            ["gift_shop"] = new[]
            {
                B(-3.97f, -3.6f, -3, 2.9f, 3.2f),
                B(3.6f, 3.97f, -3, 2.9f, 3.2f),
                B(-3.97f, 3.97f, -3.15f, -2.8f, 3.2f),
                B(-3.6f, 3.6f, -2.8f, -1.97f, 2.4f),
                B(-4.02f, -3.4f, 2.22f, 2.88f, 3.2f),
                B(3.37f, 4.02f, 2.22f, 2.88f, 3.2f),
                B(-2.17f, 3.4f, 1.78f, 2.63f, 1.0f),
                C(3.1f, 1.15f, 0.35f, 1.7f),
                C(-3.0f, 0.55f, 0.22f, 0.5f),
            },
            ["slack_shack"] = new[] { B(-1.15f, 1.65f, -1.25f, 1.37f, 3.4f), B(-2.2f, -1.1f, -0.1f, 0.8f, 1.7f), C(-1.62f, 1.2f, 0.36f, 1.2f) },
            ["cattery"] = new[] { B(-2, 2, -1.8f, 1.5f, 3.2f), C(-2.2f, 1.72f, 0.22f, 1.3f), C(2.2f, 1.72f, 0.22f, 1.3f) },
            ["ranch"] = new[]
            {
                B(-2.96f, -2.76f, -2.45f, 2.4f, 1.15f),
                B(2.76f, 2.96f, -2.45f, 2.4f, 1.15f),
                B(-2.96f, 2.96f, -2.5f, -2.3f, 1.15f),
                B(-2.96f, -1.42f, 2.26f, 2.44f, 1.15f),
                B(1.42f, 2.96f, 2.26f, 2.44f, 1.15f),
                S(-1.85f, -1.3f, 0.95f),
                S(0, -1.8f, 1),
                S(1.8f, -1.2f, 0.95f),
                S(-2, 1.25f, 0.62f),
                B(1.66f, 2.54f, 0.32f, 1.98f, 0.5f),
            },
            ["diner"] = new[]
            {
                B(-5.15f, 5.15f, -2.25f, 1.42f, 4.5f),
                B(0.87f, 2.57f, 1.4f, 2.46f, 0.17f),
                B(0.87f, 2.57f, 1.4f, 2.29f, 0.34f),
                B(0.87f, 2.57f, 1.4f, 2.13f, 0.51f),
                B(0.9f, 1.0f, 1.4f, 2.35f, 1.35f),
                B(2.42f, 2.52f, 1.4f, 2.35f, 1.35f),
                B(1, 2.2f, -2.97f, -2.25f, 0.5f),
            },
            ["motel"] = new[]
            {
                B(-4.25f, 8.9f, -3.55f, 0.92f, 3.4f),
                B(-4.95f, -4.25f, 0.72f, 0.95f, 3.4f),
                B(-8.95f, -8.55f, -3.6f, 0.95f, 3.4f),
                B(-8.95f, -4.25f, -3.65f, -3.2f, 3.4f),
                B(-8.9f, 8.9f, 0.8f, 2.8f, 0.14f),
                B(-8.9f, -4.25f, -3.3f, 0.85f, 0.14f),
                B(-5.1f, -4.25f, -2.65f, -0.45f, 0.5f),
                C(-5.65f, -1.7f, 0.36f, 0.62f),
                C(-4.62f, -2.85f, 0.2f, 1.2f),
                B(5.5f, 6.67f, 2.78f, 3.53f, 4),
                B(-4.75f, -3.95f, 0.95f, 1.78f, 1.9f),
                B(-3.0f, -2.4f, 1.05f, 1.65f, 0.55f),
                B(2.15f, 2.75f, 1.05f, 1.65f, 0.55f),
                B(8.7f, 8.95f, 0.9f, 2.5f, 3),
                C(-8.6f, 2.47f, 0.08f, 3),
                C(-4.65f, 2.47f, 0.08f, 3),
                C(-1.7f, 2.47f, 0.08f, 3),
                C(0.85f, 2.47f, 0.08f, 3),
                C(3.4f, 2.47f, 0.08f, 3),
                C(8.45f, 2.47f, 0.08f, 3),
            },
            ["water_tower"] = new[]
            {
                B(2.2f, 3.3f, 2.2f, 3.3f, 0.4f),
                B(-3.3f, -2.2f, 2.2f, 3.3f, 0.4f),
                B(2.2f, 3.3f, -3.3f, -2.2f, 0.4f),
                B(-3.3f, -2.2f, -3.3f, -2.2f, 0.4f),
                C(2.72f, 2.72f, 0.2f, 7),
                C(-2.72f, 2.72f, 0.2f, 7),
                C(2.72f, -2.72f, 0.2f, 7),
                C(-2.72f, -2.72f, 0.2f, 7),
                C(0, 0, 0.52f, 13.5f),
                B(-0.3f, 0.3f, 3.78f, 3.95f, 13.5f),
            },
            ["hank_truck"] = new[]
            {
                B(-3.28f, 3.2f, -2.4f, -0.35f, 2.3f),
                B(-0.4f, 3.05f, -0.35f, 0.16f, 1.1f),
                B(0.6f, 2.9f, 0.87f, 1.5f, 1.0f),
                C(-0.5f, 1.66f, 0.07f, 2.4f),
                C(3.1f, 1.66f, 0.07f, 2.4f),
                C(0.3f, 1.15f, 0.2f, 0.45f),
                B(-1.66f, -1.06f, 0.35f, 0.8f, 1.3f),
                B(-2.55f, -1.75f, -0.05f, 0.75f, 0.8f),
                C(-2.95f, 1.45f, 0.28f, 0.5f),
            },
            ["cherry_picker"] = new[] { B(-2.17f, 2.14f, -1.05f, 1.05f, 1.5f, 0.1f, "body"), new Form('m', default, default, "platform") },
            ["high_striker"] = new[] { B(-0.7f, 0.7f, -0.7f, 0.2f, 0.45f), B(-0.35f, 0.35f, -0.4f, 0, 5.5f), B(-0.35f, 0.35f, 0.2f, 0.7f, 0.3f) },
            ["boom_shed"] = new[]
            {
                B(-1.75f, 1.75f, -1.4f, 0.65f, 3),
                B(-1.4f, 1.4f, 0.38f, 0.95f, 1.05f),
                C(-1.85f, 1.5f, 0.08f, 2.4f),
                C(1.85f, 1.5f, 0.08f, 2.4f),
                B(-1.65f, -0.95f, 0.9f, 1.55f, 0.65f),
                B(0.95f, 1.65f, 0.9f, 1.55f, 0.65f),
                C(1.95f, -0.3f, 0.35f, 0.5f),
                C(-1.95f, -1.05f, 0.35f, 0.5f),
            },
            ["bus_stop"] = new[]
            {
                B(-1.35f, 0.95f, -0.65f, -0.45f, 2.4f),
                C(-1.27f, 0.3f, 0.08f, 2.4f),
                C(0.86f, 0.3f, 0.08f, 2.4f),
                B(-0.92f, 0.7f, -0.5f, -0.05f, 0.5f),
                C(1.4f, 0.52f, 0.07f, 2.5f),
            },
            ["street_lamp"] = new[] { C(0, 0, 0.2f, 3) },
            ["string_light_pole"] = new[] { C(0, 0, 0.24f, 0.24f), C(0, 0, 0.08f, 3.2f) },
            ["telephone_pole"] = new[] { C(0, 0, 0.2f, 6) },
            ["cactus_a"] = new[] { C(0, 0, 0.42f, 3.6f) },
            ["cactus_b"] = new[] { C(0, 0, 0.5f, 1.8f) },
            ["cactus_c"] = new[] { C(0, 0, 0.5f, 0.8f) },
            ["joshua_tree"] = new[] { C(0, 0, 0.3f, 2.6f) },
            ["rock_a"] = new[] { B(-1.15f, 1.15f, -0.65f, 0.65f, 0.95f) },
            ["rock_b"] = new[] { C(0, 0, 0.85f, 2.4f) },
            ["rock_c"] = new[] { B(-1.6f, 1.6f, -1.0f, 1.0f, 2.2f) },
            ["fence_wood"] = new[] { B(-1.5f, 1.5f, -0.08f, 0.08f, 1.15f) },
            ["fence_post_rope"] = new[] { C(0, 0, 0.09f, 1) },
            ["hay_bale"] = new[] { B(-0.66f, 0.66f, -0.35f, 0.35f, 0.62f) },
            ["barrel"] = new[] { C(0, 0, 0.37f, 0.94f) },
            ["crate"] = new[] { B(-0.42f, 0.42f, -0.42f, 0.42f, 0.84f) },
            ["picnic_table"] = new[] { B(-0.9f, 0.9f, -0.75f, 0.75f, 0.75f), C(0, 0, 0.06f, 2.3f) },
            ["trash_can"] = new[] { C(0, 0, 0.33f, 1) },
            ["mailbox"] = new[] { C(0, 0, 0.14f, 1.4f) },
            ["gas_pump"] = new[] { B(-1.5f, 1.5f, -0.6f, 0.6f, 0.2f), B(-1.1f, 1.1f, -0.35f, 0.35f, 2.1f) },
            ["windmill"] = new[] { B(-1.0f, 1.0f, -1.0f, 1.0f, 3), B(-0.7f, 0.7f, -2.08f, -0.9f, 0.6f) },
            ["phone_booth"] = new[] { B(-0.58f, 0.58f, -0.58f, 0.58f, 2.8f) },
            ["signpost"] = new[] { C(0, 0, 0.14f, 3) },
            ["paddling_pool"] = new[] { C(0, 0, 1.18f, 0.3f) },
            ["porch_speaker"] = new[] { C(0, 0, 0.1f, 2.6f) },
            ["chalkboard"] = new[] { B(-0.38f, 0.38f, -0.28f, 0.28f, 1.05f) },
            ["billboard"] = new[] { B(-3.2f, 3.2f, -0.6f, 0.3f, 2) },
        };

        /// <summary>Gives a placed model its solid shape, and its name on the list of obstacles.</summary>
        public static void Make(GameObject g, string model)
        {
            var root = g.transform;
            if (!Forms.TryGetValue(model, out var forms))
            {
                foreach (var f in g.GetComponentsInChildren<MeshFilter>())
                    Mesh(f);
                return;
            }
            GameObject walls = null;
            foreach (var f in forms)
            {
                GameObject on;
                if (f.part != null)
                {
                    var p = Lib.Part(root, f.part);
                    if (!p)
                        continue;
                    on = p.gameObject;
                    if (f.kind == 'm')
                    {
                        foreach (var m in on.GetComponentsInChildren<MeshFilter>())
                            Mesh(m);
                        continue;
                    }
                }
                else
                {
                    if (!walls)
                    {
                        walls = new GameObject("Solid");
                        walls.transform.SetParent(root, false);
                    }
                    on = walls;
                }
                on.layer = Layers.Solid;
                var mid = f.mid;
                if (f.part != null)
                    mid -= root.InverseTransformPoint(on.transform.position);
                One(on, f, mid, 1);
            }
            List(model, root.position, root.eulerAngles.y, root.localScale.x);
        }

        /// <summary>The same for something that is only drawn, not a thing of its own: puts the shapes under `walls`.</summary>
        public static void Make(Transform walls, string model, Vector3 at, float yaw, float scale)
        {
            if (!Forms.TryGetValue(model, out var forms))
                return;
            var on = new GameObject(model) { layer = Layers.Solid };
            on.transform.SetParent(walls, false);
            on.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            foreach (var f in forms)
                One(on, f, f.mid * scale, scale);
            List(model, at, yaw, scale);
        }

        static void Mesh(MeshFilter f)
        {
            f.gameObject.layer = Layers.Solid;
            f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }

        static void One(GameObject on, Form f, Vector3 mid, float k)
        {
            if (f.kind == 'b')
            {
                var b = on.AddComponent<BoxCollider>();
                b.center = mid;
                b.size = f.size * k;
            }
            else if (f.kind == 's')
            {
                var b = on.AddComponent<SphereCollider>();
                b.center = mid;
                b.radius = f.size.x * k;
            }
            else if (f.size.y < f.size.x * 3)
            {
                var q = new GameObject("Can") { layer = Layers.Solid };
                q.transform.SetParent(on.transform, false);
                for (int i = 0; i < 2; i++)
                {
                    var t = new GameObject("Can") { layer = Layers.Solid };
                    t.transform.SetParent(q.transform, false);
                    t.transform.localPosition = mid;
                    t.transform.localRotation = Quaternion.Euler(0, 22.5f + i * 45, 0);
                    var w = f.size.x * k;
                    t.AddComponent<BoxCollider>().size = new(w * 1.84f, f.size.y * k, w * 0.78f);
                    t.AddComponent<BoxCollider>().size = new(w * 0.78f, f.size.y * k, w * 1.84f);
                }
            } // low and flat on top: eight sides made of boxes
            else
            {
                var b = on.AddComponent<CapsuleCollider>();
                b.center = mid;
                b.radius = f.size.x * k;
                b.height = f.size.y * k + f.size.x * k * 2;
            }
        }

        static void List(string model, Vector3 at, float yaw, float k)
        {
            if (!Forms.TryGetValue(model, out var forms))
                return;
            var q = Quaternion.Euler(0, yaw, 0);
            foreach (var f in forms)
            {
                if (f.kind == 'm' || f.mid.y - f.size.y / 2 > 2 || f.size.y < 0.2f)
                    continue;
                var m = at + q * (f.mid * k);
                if (f.kind != 'b')
                {
                    Town.Obstacles.Add(new(m.x, m.z, f.size.x * k));
                    continue;
                }
                float a = f.size.x * k,
                    b = f.size.z * k,
                    wide = Mathf.Max(a, b),
                    slim = Mathf.Min(a, b);
                int n = Mathf.Max(1, Mathf.CeilToInt(wide / Mathf.Max(slim, 0.8f)));
                for (int i = 0; i < n; i++)
                {
                    var o = ((i + 0.5f) / n - 0.5f) * wide;
                    var w = m + q * (a > b ? new Vector3(o, 0, 0) : new Vector3(0, 0, o));
                    var r = wide / n / 2;
                    Town.Obstacles.Add(new(w.x, w.z, Mathf.Sqrt(r * r + slim * slim / 4)));
                }
            }
        }
    }

    /// <summary>A place where you can do something. Attached to the building; Place is set right after it is made, before Start.</summary>
    public abstract class Station : MonoBehaviour
    {
        public Town.Place Place;
        protected static Econ E => Game.I.Econ;
        protected static SaveData S => Game.I.Save;

        protected Transform Part(string n) => Lib.Part(transform, n);

        protected virtual void Start()
        {
            Bus.OnUnlock += Unlocked;
        }

        protected virtual void OnDestroy()
        {
            Bus.OnUnlock -= Unlocked;
        }

        void Unlocked(string id)
        {
            if (Place != null && id == Place.unlock)
                Opened();
        }

        /// <summary>The moment the ropes come off.</summary>
        protected virtual void Opened() { }
    }
}
