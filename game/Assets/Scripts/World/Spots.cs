using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The lost things, the button tins and the old postcards inside the ball, and the Listening Can that hears them.</summary>
    public sealed class Spots : MonoBehaviour
    {
        public static Spots I { get; private set; }

        public sealed class Item
        {
            public int id;
            public bool tin;
            public string card;
            public Spot spot;
            public bool gone;
            public GameObject go;
            public float open;
            public Vector3 At => (Vector3)spot.at + Ball.Centre;
        }

        public readonly List<Item> All = new();
        int next;

        /// <summary>What the can heard: shown through the yarn for a while. kind: curio, tin, card, braid, tape.</summary>
        public struct Echo
        {
            public Vector3 at;
            public float until;
            public string kind;
        }

        public readonly List<Echo> Echoes = new();
        List<Pocket> pockets;
        static readonly (string id, float r)[] Cards = { ("p2", 7.4f), ("p3", 6.4f), ("p7", 5.0f), ("p9", 3.55f), ("p12", 2.45f) }; // the others are around town

        void Awake()
        {
            I = this;
            var s = Game.I.Save;
            int i = 0;
            foreach (var c in BallShape.Curios(s.seed))
            {
                All.Add(
                    new Item
                    {
                        id = i,
                        spot = c,
                        gone = s.curiosGone.Contains(i),
                    }
                );
                i++;
            }
            i = 0;
            foreach (var t in BallShape.Tins(s.seed))
            {
                All.Add(
                    new Item
                    {
                        id = i,
                        tin = true,
                        spot = t,
                        gone = s.tinsGone.Contains(i),
                    }
                );
                i++;
            }
            var g = new Unity.Mathematics.Random((uint)s.seed * 13u + 7u);
            foreach (var (id, r) in Cards)
                for (int k = 0; k < 5; k++)
                    All.Add(
                        new Item
                        {
                            id = 100 + k,
                            card = id,
                            spot = new Spot
                            {
                                at = g.NextFloat3Direction() * (r + g.NextFloat(-0.2f, 0.2f)),
                                r = 0.3f,
                                turn = g.NextQuaternionRotation(),
                            },
                            gone = s.cards.Contains(id),
                        }
                    ); // five chances for each card
            foreach (var a in All)
                if (a.card == null && s.movedId.IndexOf(a.id + (a.tin ? 1000 : 0)) is >= 0 and var m && m < s.movedAt.Count)
                    a.spot.at = s.movedAt[m];
            pockets = BallShape.Pockets(s.seed);
            Ball.I.Changed += Near;
            Bus.OnDayStart += Restock;
            Bus.OnPostcard += Found;
            foreach (var a in All)
                Look(a);
        }

        void OnDestroy()
        {
            Bus.OnDayStart -= Restock;
            Bus.OnPostcard -= Found;
            if (Ball.I)
                Ball.I.Changed -= Near;
        }

        void Near(Vector3 at, float r)
        {
            foreach (var a in All)
                if (!a.gone && (a.At - at).sqrMagnitude < (r + 1.2f) * (r + 1.2f))
                    Look(a);
        }

        static readonly Vector3[] around = Around();

        static Vector3[] Around()
        {
            var v = new Vector3[14];
            for (int i = 0; i < 14; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / 14,
                    r = Mathf.Sqrt(1 - y * y),
                    a = i * 2.3999632f;
                v[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            return v;
        }

        /// <summary>How much of it sticks out of the yarn, and whether it has to be there at all.</summary>
        void Look(Item a)
        {
            if (a.gone)
            {
                if (a.go)
                    Destroy(a.go);
                a.go = null;
                return;
            }
            int n = 0;
            foreach (var d in around)
                if (Ball.I.Density(a.At + d * a.spot.r) < 0)
                    n++;
            a.open = n / (float)around.Length;
            if (a.open < 0.06f && Ball.I.Density(a.At) > a.spot.r)
            {
                if (a.go)
                {
                    Destroy(a.go);
                    a.go = null;
                }
                return;
            }
            if (a.go)
                return;
            a.go = Lib.Make(
                a.tin ? "button_tin"
                    : a.card != null ? "postcard"
                    : "curio_" + a.spot.curio,
                transform
            );
            a.go.transform.SetPositionAndRotation(a.At, a.spot.turn);
            if (a.tin)
            {
                var t = a.go.AddComponent<Tin>();
                t.item = a;
            }
            else if (a.card != null)
                Interactable.On(a.go, Vector3.zero, () => a.open > 0.3f ? "Read the postcard" : null, () => Game.I.Postcard(a.card)).Size = 0.5f;
            else
                Interactable
                    .On(
                        a.go,
                        Vector3.zero,
                        () =>
                            Hands.I.Carrying ? null
                            : a.open > 0.42f ? "Take the " + Content.Curio(a.spot.curio).name
                            : "Dig it free first",
                        () => Grab(a)
                    )
                    .Size = 0.6f;
            if (a.open < 0.5f && Game.Playing)
            {
                Sfx.Play("curio_found", a.At, 0.5f, a.tin ? 1.3f : 1, 0.05f, 1.5f);
                Fx.Sparkle(a.At, new Color(1, 0.85f, 0.5f), 8);
            }
        }

        void Grab(Item a)
        {
            if (a.open <= 0.42f)
            {
                Sfx.Play("deny", null, 0.4f);
                Bus.Note("Still stuck. Dig around it");
                return;
            }
            var s = Game.I.Save;
            a.gone = true;
            s.curiosGone.Add(a.id);
            var g = a.go;
            a.go = null;
            foreach (var i in g.GetComponents<Interactable>())
                Destroy(i);
            var c = g.AddComponent<Curio>();
            c.def = Content.Curio(a.spot.curio);
            Fx.Puff(g.transform.position, new Color(0.9f, 0.75f, 0.55f), 8, 0.4f);
            Bus.Note(c.def.name + ": " + c.def.line);
            c.Pick();
        }

        public void Break(Item a)
        {
            a.gone = true;
            if (!Game.I.Save.tinsGone.Contains(a.id))
                Game.I.Save.tinsGone.Add(a.id);
            if (a.go)
                Destroy(a.go);
            a.go = null;
        }

        void Found(string card)
        {
            foreach (var a in All)
                if (a.card == card)
                {
                    a.gone = true;
                    if (a.go)
                        Destroy(a.go);
                    a.go = null;
                }
        }

        /// <summary>The best lost thing (or tin) to go for: one that shows, else one heard, else a shallow one nearby once the can is owned.</summary>
        public Vector3? Best(Vector3 from, bool tins)
        {
            Vector3? best = null;
            float bd = 1e9f;
            bool first = Game.I.Chores.Now?.id == (tins ? "tin" : "curio");
            foreach (var c in Curio.Loose)
                if (!tins && !c.pearl)
                {
                    var d = (c.transform.position - from).magnitude;
                    if (d < bd)
                    {
                        bd = d;
                        best = c.transform.position;
                    }
                }
            foreach (var a in All)
            {
                if (a.gone || a.tin != tins || a.card != null)
                    continue;
                bool heard = false;
                foreach (var e in Echoes)
                    if ((e.at - a.At).sqrMagnitude < 0.1f)
                        heard = true;
                if (a.open < 0.06f && !heard && !first)
                    continue;
                var d = (a.At - from).magnitude + Mathf.Max(0, a.At.y - 4.2f) * (Game.I.Econ.Tier("boots") > 0 ? 0.3f : 5) + (a.open < 0.06f ? 6 : 0);
                if (d < bd)
                {
                    bd = d;
                    best = a.At;
                }
            }
            return best;
        }

        /// <summary>The tin can telephone: what is near this point, under the yarn?</summary>
        public void Listen(Vector3 at, int tier)
        {
            float reach = tier >= 2 ? 6.5f : 3.6f;
            var heard = new List<Echo>();
            foreach (var a in All)
            {
                if (a.gone || a.open > 0.5f)
                    continue;
                var d = Vector3.Distance(a.At, at);
                if (d < reach)
                    heard.Add(
                        new Echo
                        {
                            at = a.At,
                            until = Time.time + 25,
                            kind =
                                a.tin ? "tin"
                                : a.card != null ? "card"
                                : "curio",
                        }
                    );
            }
            if (tier >= 2)
            {
                int n = 0;
                foreach (var p in pockets)
                    if (
                        n < 6
                        && p.mat is Mat.Braid or Mat.Tape
                        && Vector3.Distance((Vector3)p.at + Ball.Centre, at) < 4f
                        && Ball.I.field.At(p.at) > 0.1f
                        && Ball.I.field.MatAt(p.at) == p.mat
                    )
                    {
                        heard.Add(
                            new Echo
                            {
                                at = (Vector3)p.at + Ball.Centre,
                                until = Time.time + 18,
                                kind = p.mat == Mat.Braid ? "braid" : "tape",
                            }
                        );
                        n++;
                    }
            }
            heard.Sort((x, y) => Vector3.Distance(x.at, at).CompareTo(Vector3.Distance(y.at, at)));
            if (heard.Count > 8)
                heard.RemoveRange(8, heard.Count - 8);
            Sfx.Play("listen_ping", null, 0.8f);
            Bus.Did(Deed.Listen);
            if (heard.Count == 0)
            {
                Bus.Note("Just the hum. Try another side");
                return;
            }
            Echoes.RemoveAll(e => heard.Exists(h => (h.at - e.at).sqrMagnitude < 0.1f));
            Echoes.AddRange(heard);
            foreach (var h in heard)
                StartCoroutine(Ping(h.at, 0.35f + Vector3.Distance(h.at, at) * 0.12f));
            int tins = heard.FindAll(h => h.kind == "tin").Count,
                things = heard.FindAll(h => h.kind == "curio").Count;
            var parts = new List<string>();
            if (things > 0)
                parts.Add(things == 1 ? "a lost thing" : things + " lost things");
            if (tins > 0)
                parts.Add(tins == 1 ? "a button tin" : tins + " button tins");
            if (parts.Count > 0)
                Bus.Note("You hear " + string.Join(" and ", parts));
            else
                Bus.Note("You hear something glitter");
        }

        System.Collections.IEnumerator Ping(Vector3 at, float wait)
        {
            yield return new WaitForSeconds(wait);
            Sfx.Play("listen_found", at, 0.7f, 1, 0.1f, 0.05f, 60);
        }

        void Restock() // Half a Grapefruit: things find their way back in
        {
            var s = Game.I.Save;
            if (s.day < 2)
                return;
            int n = Mathf.RoundToInt(Game.I.Econ.Bonus("luck") * 8);
            var lost = All.FindAll(a => a.gone && a.card == null);
            for (; n > 0 && lost.Count > 0; n--)
            {
                int k = UnityEngine.Random.Range(0, lost.Count);
                var a = lost[k];
                lost.RemoveAt(k);
                var at = a.spot.at;
                float r = math.length(at);
                int tries = 0;
                while (Ball.I.field.At(at) < 0.5f && tries++ < 40)
                    at = (float3)UnityEngine.Random.onUnitSphere * r;
                if (tries > 40)
                    continue;
                a.spot.at = at;
                a.gone = false;
                a.open = 0;
                (a.tin ? s.tinsGone : s.curiosGone).Remove(a.id);
                int id = a.id + (a.tin ? 1000 : 0),
                    old = s.movedId.IndexOf(id);
                if (old < 0)
                {
                    s.movedId.Add(id);
                    s.movedAt.Add(at);
                }
                else
                    s.movedAt[old] = at;
            }
        }

        void Update()
        {
            Echoes.RemoveAll(e => e.until < Time.time);
            if (All.Count > 0 && Time.frameCount % 6 == 0)
            {
                next = (next + 1) % All.Count;
                if (!All[next].gone)
                    Look(All[next]);
            }
        }
    }

    /// <summary>A round tin of buttons. Three good hits.</summary>
    public sealed class Tin : MonoBehaviour, IHittable
    {
        public Spots.Item item;
        int hits;
        float shake;
        Vector3 home;

        void OnEnable() => Hittables.All.Add(this);

        void OnDisable() => Hittables.All.Remove(this);

        void Start() => home = transform.position;

        public Vector3 HitAt => transform.position;
        public float HitSize => 0.6f;
        public bool CanHit => item.open > 0.3f;

        void Update()
        {
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 4);
            transform.position = home + UnityEngine.Random.insideUnitSphere * (shake * 0.06f);
        }

        public void Hit(float power, Vector3 from)
        {
            hits++;
            shake = 1;
            Sfx.Play("rake_cable", transform.position, 0.8f, 0.8f + hits * 0.12f);
            Fx.Sparks(transform.position, from - transform.position, 8);
            if (hits < 3 && power < 7)
                return;
            var at = transform.position;
            var go = (from - at).normalized;
            int n = 36 + UnityEngine.Random.Range(0, 12);
            for (int i = 0; i < n; i++)
                Loose.I.Spawn(
                    Mat.Button,
                    at + UnityEngine.Random.insideUnitSphere * 0.3f,
                    (go + UnityEngine.Random.insideUnitSphere * 0.8f).normalized * UnityEngine.Random.Range(3f, 8f) + Vector3.up * 2
                );
            Sfx.Play("button_burst", at);
            Fx.Confetti(at + go * 0.5f, 30);
            Fx.Puff(at, new Color(1, 0.8f, 0.6f), 10, 0.5f, 4);
            Bus.Shake(0.35f);
            Game.I.Save.stats.tins++;
            Game.Bark("tin");
            Spots.I.Break(item);
            Bus.Did(Deed.Tin);
        }
    }

    /// <summary>A lost thing once it is out of the ball. Pearl travels the same way.</summary>
    public sealed class Curio : MonoBehaviour
    {
        public static readonly List<Curio> Loose = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Loose.Clear();

        public CurioDef def;
        public bool pearl;
        Vector3 v,
            spin;
        bool held,
            rest;
        const float R = 0.34f;
        Interactable use;

        void OnEnable() => Loose.Add(this);

        void OnDisable() => Loose.Remove(this);

        void Start()
        {
            if (!pearl)
            {
                use = Interactable.On(gameObject, Vector3.zero, () => held || Hands.I.Carrying ? null : "Pick up the " + def.name, Pick);
                use.Size = 0.5f;
            }
        }

        public void Pick()
        {
            var s = Game.I.Save;
            if (!pearl && Game.I.Econ.Tier("pack") > 0 && s.pocket == "")
            {
                s.pocket = def.id;
                Bus.Note("In the Fanny Pack: " + def.name);
                Sfx.Play("curio_found", null, 0.7f);
                Destroy(gameObject);
                return;
            }
            held = true;
            rest = false;
            Hands.I.Carry(this);
            foreach (var r in GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Carried in both arms, in front of the eyes.</summary>
        public void Held(Transform cam, Vector3 sway, float dt)
        {
            var to = cam.TransformPoint(new Vector3(0, -0.34f, 0.95f) + sway);
            transform.position = Vector3.Lerp(transform.position, to, 1 - Mathf.Exp(-22 * dt));
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                cam.rotation * Quaternion.Euler(8, 180 + Mathf.Sin(Time.time * 0.8f) * 8, 0),
                1 - Mathf.Exp(-9 * dt)
            );
        }

        public void Let(Vector3 at, Vector3 speed)
        {
            held = rest = false;
            transform.position = at;
            v = speed;
            spin = UnityEngine.Random.insideUnitSphere * 200;
            foreach (var r in GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        void Update()
        {
            if (held || rest || pearl)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.034f);
            v.y -= 15 * dt;
            var p = transform.position + v * dt;
            transform.Rotate(spin * dt, Space.World);
            var s = Ball.I.Solid(p, out var n);
            if (s > -R)
            {
                p += n * (s + R);
                var k = Vector3.Dot(v, n);
                if (k < 0)
                    v -= n * (k * 1.4f);
                v *= 1 - 2 * dt;
                spin *= 0.97f;
            }
            if (p.y < R)
            {
                p.y = R;
                if (v.y < -1.5f)
                    Sfx.Play("land", p, 0.4f, 1.2f);
                v.y *= -0.35f;
                v.x *= 0.94f;
                v.z *= 0.94f;
                spin *= 0.92f;
                if (v.sqrMagnitude < 0.12f)
                    rest = true;
            }
            var flat = new Vector2(p.x, p.z);
            if (flat.magnitude > 52)
            {
                flat = flat.normalized * 52;
                p.x = flat.x;
                p.z = flat.y;
            }
            transform.position = p;
        }
    }
}
