using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    public struct BallHit
    {
        public Vector3 point,
            normal;
        public Mat mat;
        public Strap strap;
        public float dist;
    }

    public struct DigResult
    {
        public int balls,
            kinds;
        public Mat blocked,
            main;
        public bool any;

        public bool Has(Mat m) => (kinds & 1 << (int)m) != 0;
    }

    /// <summary>The World's Largest Ball of Twine. World coordinates in, world coordinates out.</summary>
    public sealed class Ball : MonoBehaviour
    {
        public static Ball I { get; private set; }
        public static readonly Vector3 Centre = new(0, 8.4f, 0);
        public const float R = BallShape.R;
        public Material yarn,
            twine;
        public BallField field;
        public Straps straps;
        public readonly List<Vector3> pins = new();
        public const float PinRadius = 2.3f;

        sealed class Piece
        {
            public Mesh mesh;
            public MeshRenderer view;
            public int3 at;
            public Vector3 mid;
        }

        readonly Piece[] pieces = new Piece[BallField.Per * BallField.Per * BallField.Per];
        NativeList<BallMeshJob.Vert> verts;
        NativeList<ushort> tris;
        NativeArray<int> cell;
        readonly float[] volume = new float[10],
            owed = new float[10];

        sealed class Pulled
        {
            public Strap s;
            public float t,
                time;
            public Vector3 to;
            public int balls;
            public bool used,
                mine; // it comes to the player
        }

        readonly List<Pulled> flying = new();

        /// <summary>How far the pull is that the player has made last, 0..1. 0: there is none.</summary>
        public float Winding { get; private set; }
        static readonly List<Strap> near = new();

        /// <summary>A strap winds itself up in front of the player, and the ball of twine hides this point from him, or is about to.</summary>
        public bool Winds(Vector3 eye, Vector3 point)
        {
            foreach (var f in flying)
            {
                if (!f.used || !f.mine || !straps.Winds(f.s, out var at))
                    continue;
                var to = (Vector3)at + Centre - eye;
                if (Vector3.Cross(to, (point - eye).normalized).magnitude < Skein.Size + 0.05f)
                    return true;
            }
            return false;
        }

        /// <summary>How worried each side of the ball is, 0..1. Working one spot strains it.</summary>
        public readonly float[] strain = new float[20];
        static readonly float3[] sides = new float3[20];
        public event System.Action<Vector3, float> Changed; // dug or wound: where, how far
        public bool Ready { get; private set; }
        float windLeft,
            windStep;
        readonly List<Vector3> relPins = new();

        public void Build(int seed, SaveData save)
        {
            I = this;
            transform.position = Centre;
            for (int i = 0; i < sides.Length; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / sides.Length,
                    r = sqrt(1 - y * y),
                    a = i * 2.3999632f;
                sides[i] = float3(cos(a) * r, y, sin(a) * r);
            }
            field = new BallField(seed);
            if (save != null)
                field.Unpack(save.ball);
            verts = new(8192, Allocator.Persistent);
            tris = new(24576, Allocator.Persistent);
            cell = new(17 * 17 * 17, Allocator.Persistent);
            for (int i = 0; i < pieces.Length; i++)
            {
                int3 c = int3(i % BallField.Per, i / BallField.Per % BallField.Per, i / (BallField.Per * BallField.Per));
                var g = new GameObject("Yarn " + i);
                g.transform.SetParent(transform, false);
                var p = pieces[i] = new Piece
                {
                    at = c,
                    mesh = new Mesh { name = "Yarn " + i },
                };
                p.mesh.MarkDynamic();
                g.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                p.view = g.AddComponent<MeshRenderer>();
                p.view.sharedMaterial = yarn;
                p.view.enabled = false;
                p.mid = (Vector3)(BallField.Pos(c.x * 16 + 8, c.y * 16 + 8, c.z * 16 + 8));
                p.mesh.bounds = new Bounds(p.mid, Vector3.one * 5f);
            }
            straps = new Straps(seed, transform, twine);
            if (save != null)
            {
                straps.Unpack(save.straps);
                pins.Clear();
                pins.AddRange(save.pins);
            }
            for (int i = 0; i < field.dirty.Length; i++)
                if (field.dirty[i])
                    Remesh(i);
            Ready = true;
        }

        public void Store(SaveData s)
        {
            s.ball = field.Pack();
            s.straps = straps.Pack();
            s.pins = new List<Vector3>(pins);
        }

        void OnDestroy()
        {
            if (field == null)
                return;
            field.Dispose();
            straps?.Dispose();
            verts.Dispose();
            tris.Dispose();
            cell.Dispose();
            if (I == this)
                I = null;
        }

        void Remesh(int i)
        {
            field.dirty[i] = false;
            var p = pieces[i];
            new BallMeshJob
            {
                d = field.d,
                lights = field.lights,
                braid = field.braid,
                tape = field.tape,
                chunk = p.at,
                verts = verts,
                tris = tris,
                cell = cell,
            }.Run();
            p.view.enabled = tris.Length > 0;
            if (tris.Length == 0)
                return;
            const MeshUpdateFlags quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds;
            p.mesh.SetVertexBufferParams(verts.Length, BallMeshJob.Layout);
            p.mesh.SetVertexBufferData(verts.AsArray(), 0, 0, verts.Length, 0, quick);
            p.mesh.SetIndexBufferParams(tris.Length, IndexFormat.UInt16);
            p.mesh.SetIndexBufferData(tris.AsArray(), 0, 0, tris.Length, quick);
            p.mesh.subMeshCount = 1;
            p.mesh.SetSubMesh(0, new SubMeshDescriptor(0, tris.Length), quick);
            p.mesh.bounds = new Bounds(p.mid, Vector3.one * 5f);
        }

        void Update()
        {
            if (!Ready)
                return;
            float dt = Time.deltaTime;
            straps.Update(dt);
            for (int i = 0; i < strain.Length; i++)
                strain[i] = max(0, strain[i] - dt * 0.035f);
            if (windLeft > 0)
            {
                var m = Mathf.Min(windLeft, dt * windStep);
                windLeft -= m;
                windAcc += m;
                if (windAcc > 0.03f || windLeft <= 0)
                {
                    relPins.Clear();
                    foreach (var p in pins)
                        relPins.Add(p - Centre);
                    field.Wind(windAcc, relPins, PinRadius);
                    windAcc = 0;
                    Changed?.Invoke(Centre, 99);
                }
            }
            int budget = Game.Light ? 3 : 10;
            var eye = Camera.main ? Camera.main.transform.position - Centre : Vector3.zero;
            while (budget-- > 0)
            {
                int best = -1;
                float bd = 1e9f;
                for (int i = 0; i < pieces.Length; i++)
                    if (field.dirty[i])
                    {
                        var q = (pieces[i].mid - eye).sqrMagnitude;
                        if (q < bd)
                        {
                            bd = q;
                            best = i;
                        }
                    }
                if (best < 0)
                    break;
                Remesh(best);
            }
            Winding = 0;
            for (int i = flying.Count - 1; i >= 0; i--)
                Fly(flying[i], dt);
        }

        float windAcc;

        // ---- looking ------------------------------------------------------------------------------------------------------------
        public bool Raycast(Vector3 from, Vector3 dir, float far, out BallHit hit)
        {
            hit = default;
            hit.mat = Mat.None;
            float3 o = from - Centre,
                d = dir;
            float tHit = far;
            bool any = false;
            if (field.Cast(o, d, far, out var p, out var t))
            {
                any = true;
                tHit = t;
                hit.point = (Vector3)p + Centre;
                hit.normal = field.Out(p);
                hit.dist = t;
                hit.mat = field.MatAt(p - (float3)hit.normal * 0.08f);
            }
            for (int k = 0; k < 2; k++)
            {
                // first a guess, then exactly where the ray meets the twine that lies there
                float shell = 8.92f,
                    s = 0;
                Strap strap = null;
                for (int again = 0; again < 3; again++)
                {
                    float b = dot(o, d),
                        disc = b * b - lengthsq(o) + shell * shell;
                    if (disc <= 0)
                        break;
                    s = k == 0 ? -b - sqrt(disc) : -b + sqrt(disc);
                    if (straps.At(o + d * s, out var height) is not { } there)
                        break;
                    strap = there;
                    shell = height;
                }
                if (strap == null || s < 0.01f || s > tHit)
                    continue;
                var at = o + d * s;
                hit = new BallHit
                {
                    point = (Vector3)at + Centre,
                    normal = normalize(at) * (k == 0 ? 1 : -1),
                    mat = Mat.Twine,
                    strap = strap,
                    dist = s,
                };
                return true;
            }
            return any;
        }

        /// <summary>Depth inside solid yarn or a strap (negative outside) and the way out.</summary>
        public float Solid(Vector3 world, out Vector3 outward)
        {
            float3 p = world - Centre;
            var r = length(p);
            outward = Vector3.up;
            if (r > 9.5f)
                return -2;
            var v = field.At(p);
            outward = field.Out(p);
            if (r > 8.1f)
            {
                var s = straps.At(p);
                if (s != null && !s.cut)
                {
                    var k = r > 8.70f ? 8.94f - r : r - 8.46f;
                    if (k > v)
                    {
                        v = k;
                        outward = normalizesafe(p) * (r >= 8.6f ? 1 : -1);
                    }
                }
            }
            return v;
        }

        public float Density(Vector3 world) => field.At(world - Centre);

        public float Depth(Vector3 world) => R - Vector3.Distance(world, Centre);

        /// <summary>Every basketful tightens the ball by about the same amount, so better tools do not make it any calmer.</summary>
        static float Tight(int balls) => Mathf.Min(14, 10f * balls / (30 + Game.I.Econ.BasketSize));

        float Strain(Vector3 world, float add)
        {
            var d = normalizesafe(world - Centre);
            int best = 0;
            float bd = -2;
            for (int i = 0; i < sides.Length; i++)
            {
                var k = dot(d, sides[i]);
                if (k > bd)
                {
                    bd = k;
                    best = i;
                }
            }
            strain[best] = min(1, strain[best] + add);
            return strain[best];
        }

        // ---- working ---------------------------------------------------------------------------------------------------------------
        /// <summary>One bite of the shears. flip: they come from the side of the last strand. True when the strap gives way.</summary>
        public bool Snip(Strap s, float power, Vector3 at, bool flip = false)
        {
            if (!s.on || s.cut)
                return false;
            s.hurt = 1;
            Tension.Add(0.15f, Strain(at, 0.012f));
            return Wear(s, power, at, flip);
        }

        /// <summary>Takes strength off a strap. The first time decides where along it the cut is and which strands go first: those next to the place in the world. True when it gives way.</summary>
        public bool Wear(Strap s, float power, Vector3 at, bool flip = false)
        {
            if (!s.on || s.cut)
                return false;
            if (!s.begun)
            {
                float3 p = at - Centre;
                s.begun = true;
                s.cutV = clamp(Straps.Along(s, p), -Straps.MaxCut, Straps.MaxCut);
                s.cutU = clamp(Straps.Beside(s, p), -1, 1);
                s.flip = flip;
            }
            s.hp -= power;
            straps.Touch(s);
            if (s.hp > 0.01f)
                return false;
            Cut(s);
            return true;
        }

        public void Cut(Strap s)
        {
            if (s.cut)
                return;
            s.cut = true;
            s.hp = 0;
            s.cutAt = Time.time;
            straps.Touch(s);
            Bus.Did(Deed.Cut);
        }

        /// <summary>The strap comes off the ball. `extra` balls for a good run.</summary>
        public void Pull(Strap s, Vector3 to, int extra, float time = 0.5f, float noise = 1)
        {
            if (!s.on)
                return;
            straps.Pull(s, to - Centre, time);
            Pulled f = null;
            foreach (var k in flying)
                if (!k.used)
                {
                    f = k;
                    break;
                }
            if (f == null)
                flying.Add(f = new Pulled());
            f.used = true;
            f.s = s;
            f.t = 0;
            f.time = time;
            f.to = to - Centre;
            f.mine = Player.I && (to - Player.I.Eye).sqrMagnitude < 1.21f;
            f.balls = 5 + extra;
            var at = (Vector3)(s.at * 8.8f) + Centre;
            Tension.Add((0.35f + Tight(5)) * noise, Strain(at, 0.02f * noise));
            Fx.Lint(s, 16);
            Changed?.Invoke(at, 2.5f);
        }

        void Fly(Pulled f, float dt)
        {
            if (!f.used)
                return;
            f.t += dt / f.time;
            if (f.t < 1)
            {
                if (f.mine)
                    Winding = max(Winding, f.t);
                return;
            }
            f.used = false;
            // the twine has wound itself up into a ball, which bursts
            if (!straps.Winds(f.s, out var wound))
                wound = f.to;
            var at = (Vector3)wound + Centre;
            for (int i = 0; i < f.balls; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / f.balls,
                    a = i * 2.3999632f + f.s.id;
                var off = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1 - y * y), y, Mathf.Sin(a) * Mathf.Sqrt(1 - y * y));
                Loose.I.Spawn(f.s, at + off * (Skein.Size * 0.9f), off * 1.9f + (Vector3)f.s.at * 0.5f + Vector3.up * 1.5f, f.mine);
            }
            Fx.Burst(f.s, at);
        }

        /// <summary>Digs. radius is the bite of the tool, power its strength against the hardness of what it meets, tool the hardest material it can handle (see MatDef.tool).</summary>
        public DigResult Dig(Vector3 world, float radius, float power, int tool, Vector3 towards, float noise = 1, float yield = 1)
        {
            float3 p = world - Centre;
            var res = new DigResult { blocked = Mat.None, main = field.MatAt(p) };
            var hard = Content.Of(res.main == Mat.None ? Mat.Wool : res.main).hardness;
            var eff = radius * (tool >= 5 ? 1 : clamp(pow(power / hard, 0.45f), 0.45f, 1.35f));
            res.blocked = field.Dig(p, eff, tool, volume);
            float most = 0;
            for (int i = 1; i < 9; i++)
            {
                if (volume[i] <= 0)
                    continue;
                res.any = true;
                res.kinds |= 1 << i;
                if (volume[i] > most)
                {
                    most = volume[i];
                    res.main = (Mat)i;
                }
                owed[i] += volume[i] * Content.BallsPerCubicMetre * yield;
                int n = (int)owed[i];
                owed[i] -= n;
                n = min(n, 90);
                res.balls += n;
                for (int k = 0; k < n; k++)
                {
                    var q = UnityEngine.Random.insideUnitSphere * eff * 0.7f;
                    Loose.I.Spawn(
                        (Mat)i,
                        world + q,
                        (towards - world).normalized * UnityEngine.Random.Range(1.2f, 2.8f) + UnityEngine.Random.insideUnitSphere * 1.5f + Vector3.up * 0.8f
                    );
                }
                Known((Mat)i);
            }
            if (!res.any)
                return res;
            Tension.Add(0.12f * noise + Tight(res.balls) * (noise < 0.1f ? noise : 1), Strain(world, 0.010f * noise));
            Changed?.Invoke(world, eff + 0.5f);
            straps.Near(p, eff + 2.2f, near);
            foreach (var s in near)
                if (!s.cut && field.At(s.at * 8.25f) < -0.15f && field.At(s.Point(0, 0.5f) * 0.94f) < 0 && field.At(s.Point(0, -0.5f) * 0.94f) < 0)
                {
                    Cut(s);
                    Sfx.Play("snip_cut", (Vector3)(s.at * 9) + Centre, 0.6f);
                } // nothing left to hold on to
            return res;
        }

        static void Known(Mat m)
        {
            var k = Game.I.Save.knownMats;
            var n = m.ToString();
            if (k.Contains(n))
                return;
            k.Add(n);
            if (m is Mat.Hose or Mat.Cable)
                Game.Bark(m == Mat.Hose ? "hose" : "cable");
            Bus.Note("New: " + Content.Of(m).name + ", $" + Game.I.Econ.Price(m).ToString("0.00") + " a ball");
        }

        // ---- snapback -----------------------------------------------------------------------------------------------------------------
        public void Wind(float metres, float seconds)
        {
            windLeft = metres;
            windStep = metres / seconds;
        }

        /// <summary>Some of the missing straps grow back, never over a pin.</summary>
        public int Regrow(float share)
        {
            int n = 0;
            foreach (var s in straps.All)
            {
                if (s.on)
                {
                    if (s.cut && UnityEngine.Random.value < share)
                    {
                        s.Mend();
                        straps.Touch(s);
                    }
                    continue;
                }
                if (UnityEngine.Random.value > share)
                    continue;
                bool held = false;
                foreach (var p in pins)
                    if (Vector3.Distance(p, (Vector3)(s.at * 8.7f) + Centre) < PinRadius + 1.2f)
                        held = true;
                if (held)
                    continue;
                s.on = true;
                s.Mend();
                s.grow = -UnityEngine.Random.value * 2.5f;
                straps.Touch(s);
                n++;
            }
            return n;
        }
    }
}
