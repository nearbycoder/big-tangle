using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>The parts of the strands that are the same for every strap: which corner belongs to which strand, the frayed ends and the ball it winds up into.</summary>
    static class StrandMesh
    {
        const int All = Twines.Most * 2; // half strands

        /// <summary>Numbers of vertices: ring by ring from the cut outwards, so that what moves lies together at the front.</summary>
        public static int Corners(int rings, int sides) => rings * All * sides;

        /// <summary>Strand and corner of every vertex.</summary>
        public static Color32[] Codes(int rings, int sides)
        {
            var c = new Color32[Corners(rings, sides)];
            for (int i = 0; i < c.Length; i++)
                c[i] = new Color32((byte)(i / sides % All / 2), (byte)(i % sides * 255 / sides), 0, 0);
            return c;
        }

        /// <summary>Strand by strand, so that a strap with fewer strands only uses the first part: see Length.</summary>
        public static ushort[] Triangles(int rings, int sides)
        {
            var idx = new List<ushort>();
            for (int i = 0; i < All; i++)
            {
                int At(int r, int j) => (r * All + i) * sides + j % sides;
                void Face(int a, int b, int c)
                {
                    idx.Add((ushort)a);
                    idx.Add((ushort)(i % 2 == 0 ? b : c));
                    idx.Add((ushort)(i % 2 == 0 ? c : b));
                }
                for (int j = 1; j < sides - 1; j++)
                {
                    Face(At(0, 0), At(0, j), At(0, j + 1));
                    Face(At(rings - 1, 0), At(rings - 1, j + 1), At(rings - 1, j));
                }
                for (int r = 0; r < rings - 1; r++)
                for (int j = 0; j < sides; j++)
                {
                    Face(At(r, j), At(r + 1, j), At(r + 1, j + 1));
                    Face(At(r, j), At(r + 1, j + 1), At(r, j + 1));
                }
            }
            return idx.ToArray();
        }

        public static int Length(int rings, int sides, int strands) => strands * 2 * ((rings - 1) * sides * 6 + (sides - 2) * 6);

        /// <summary>A web between the middles of neighbouring strands, for the mask of the chalk line: no holes in a hank. Its indices come after those of the strands.</summary>
        public static ushort[] Web(int rings, int sides)
        {
            var idx = new List<ushort>();
            for (int k = 0; k < Twines.Most - 1; k++)
            for (int h = 0; h < 2; h++)
            for (int r = 0; r < rings - 1; r++)
            {
                int a = (r * All + k * 2 + h) * sides,
                    b = a + 2 * sides,
                    next = All * sides;
                foreach (var i in new[] { a, b, a + next, b, b + next, a + next })
                    idx.Add((ushort)i);
            }
            return idx.ToArray();
        }

        public static int WebLength(int rings, int strands) => (strands - 1) * 2 * (rings - 1) * 6;

        /// <summary>The yarns of all frayed ends. The shader (Fray.shader) bends them: a vertex only knows to which end and yarn it belongs, and where on it it is.</summary>
        public static Mesh Frays(bool light)
        {
            int yarns = light ? 6 : 18,
                rings = light ? 3 : 4;
            const int sides = 3;
            var v = new List<Vector3>();
            var c = new List<Color32>();
            var idx = new List<int>();
            for (int e = 0; e < All; e++)
            for (int y = 0; y < yarns; y++)
            {
                int o = v.Count;
                for (int r = 0; r < rings; r++)
                for (int j = 0; j < sides; j++)
                {
                    v.Add(new Vector3(r / (rings - 1f), j / (float)sides, (y + 0.5f) / yarns));
                    c.Add(new Color32((byte)e, (byte)y, (byte)(y >= yarns - (light ? 1 : 2) ? 255 : 0), 0));
                    if (r == rings - 1)
                        continue;
                    int a = o + r * sides + j,
                        b = o + r * sides + (j + 1) % sides;
                    idx.AddRange(new[] { a, b + sides, a + sides, a, b, b + sides });
                }
            }
            var m = new Mesh { name = "Frayed ends" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(idx, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 24);
            m.UploadMeshData(true);
            return m;
        }

        /// <summary>A ball of twine of radius 1 in the same form as the strands: bands of a few turns each, every band in another direction over the ones below.</summary>
        public static Mesh Ball(bool light)
        {
            int bands = light ? 5 : 8,
                around = light ? 13 : 18,
                sides = light ? 5 : 6;
            const float turns = 4.2f,
                thick = 0.20f;
            int rings = (int)(around * turns) + 1;
            var v = new NativeArray<StrandJob.Vert>(bands * rings * sides, Allocator.Temp);
            var c = new Color32[v.Length];
            var idx = new List<ushort>();
            var g = new Unity.Mathematics.Random(77);
            int o = 0;
            float along = 0;
            for (int b = 0; b < bands; b++)
            {
                float a = b * 2.0f,
                    y = 1 - 2 * ((b * 5 % bands) + 0.5f) / bands;
                var axis = float3(sqrt(1 - y * y) * cos(a), y, sqrt(1 - y * y) * sin(a));
                var e1 = normalize(cross(axis, float3(0.3f, 1, 0.2f)));
                var e2 = cross(axis, e1);
                float size = lerp(0.72f, 1 - thick, b / (bands - 1f)),
                    start = g.NextFloat(6.28f);
                float3 Spot(float r)
                {
                    float x = r / (rings - 1),
                        w = start + r * 2 * PI / around,
                        high = (x - 0.5f) * turns * 0.30f, // beside each other, the next turn right at the last one
                        sink = 1 - 0.35f * (smoothstep(0.06f, 0, x) + smoothstep(0.94f, 1, x));
                    return ((e1 * cos(w) + e2 * sin(w)) * cos(high) + axis * sin(high)) * (size * sink);
                }
                for (int r = 0; r < rings; r++)
                {
                    var p = Spot(r);
                    var way = normalize(Spot(r + 0.5f) - Spot(r - 0.5f));
                    var up = normalize(p - way * dot(p, way));
                    along += 2 * PI * size / around * Skein.Size / 0.5f; // the strands are only half as thick there
                    for (int j = 0; j < sides; j++)
                    {
                        c[o + j] = new Color32((byte)b, (byte)(j * 255 / sides), 0, 0);
                        v[o + j] = new StrandJob.Vert
                        {
                            pos = p,
                            along = new half4((half3)way, (half)thick),
                            up = new half4((half3)up, (half)lerp(0.45f, 1, b / (bands - 1f))),
                            way = float2(along, 1),
                        };
                        if (r == rings - 1)
                            continue;
                        int p0 = o + j,
                            p1 = o + (j + 1) % sides;
                        foreach (var i in new[] { p0, p1 + sides, p0 + sides, p0, p1, p1 + sides })
                            idx.Add((ushort)i);
                    }
                    o += sides;
                }
            }
            var m = new Mesh { name = "Ball of twine" };
            m.SetVertexBufferParams(v.Length, StrandJob.Layout);
            m.SetVertexBufferData(v, 0, 0, v.Length);
            m.SetVertexBufferData(c, 0, 0, c.Length, 1);
            m.SetIndexBufferParams(idx.Count, IndexFormat.UInt16);
            m.SetIndexBufferData(idx, 0, 0, idx.Count);
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Count));
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
            v.Dispose();
            return m;
        }
    }

    /// <summary>One strap in front of the player as real strands: cuts them one after the other, lets the halves sink, hauls them in. StrapStage hands the views out and takes them back.</summary>
    sealed class StrapView
    {
        public enum Mark : byte
        {
            None,
            Cut, // the strap to cut
            Pull, // loose, and in reach
            Next, // the one to walk to
        }

        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds;
        const float Hold = 0.085f, // so long the last strands resist
            Settled = 2.8f, // seconds after which a loose strap lies still
            Calm = 1.0f; // and a bitten end
        public Strap S { get; private set; }
        public bool Flying { get; private set; }

        /// <summary>The pull is over.</summary>
        public bool Landed => Flying && pull >= 1;

        /// <summary>It moves: not a good moment to take it away.</summary>
        public bool Busy => Flying || Live || mark > 0;

        /// <summary>It is drawn anew in every frame.</summary>
        public bool Live => Flying || hold > 0 || done < need || done > 0 && quiet < (loose ? Settled : Calm);
        public Mesh Mesh => mesh;
        public Matrix4x4 Place => go.transform.localToWorldMatrix;

        /// <summary>The ball that a pulled strap winds up into, and where it is, if there is one already.</summary>
        public Mesh Twine { get; }
        public Matrix4x4? Wound => ball.activeSelf ? ball.transform.localToWorldMatrix : null;

        /// <summary>The halves hang: before that the strap still lies on the ball as a whole, even if it is through.</summary>
        public bool Loose => loose;

        /// <summary>For how many seconds they have been hanging.</summary>
        public float Since => loose ? since : 0;

        /// <summary>Where a pulled strap winds up, relative to the centre of the ball.</summary>
        public float3 Hand => hand;

        /// <summary>For a pull to the player: where that is seen from the eyes. Anything else stays where it is.</summary>
        public bool Mine { get; private set; }
        public float3 InView;

        /// <summary>Which place in front of the player it has, so that several do not run into each other.</summary>
        public int Slot;

        readonly int rings,
            sides,
            web; // where its indices begin
        readonly GameObject go,
            tufts,
            ball;
        readonly Mesh mesh;
        readonly MeshRenderer skin,
            fringe;
        readonly Material mat,
            tuft;
        NativeArray<float> lights,
            cutFor,
            held,
            busy;
        NativeArray<float4> ends;
        NativeArray<float3> marks;
        readonly Vector4[] told = new Vector4[Twines.Most * 6];
        int strands,
            done, // strands that are through
            need; // and that should be
        Order order;
        float wait, // until the next one gives way
            beat,
            hold,
            cutV,
            since, // the strap gave way
            quiet,
            pull,
            time,
            mark,
            strain,
            lineV,
            line,
            shove,
            shoved,
            owed; // time that has passed since it was drawn
        float3 hand,
            shoveAt,
            seenFrom,
            shun;
        Mark marked;
        bool loose;
        static readonly int KindId = Shader.PropertyToID("_Kind"),
            NumberId = Shader.PropertyToID("_Number"),
            LineId = Shader.PropertyToID("_Line"),
            ShoveId = Shader.PropertyToID("_Shove"),
            FormId = Shader.PropertyToID("_Form"),
            EndsId = Shader.PropertyToID("_Ends");

        bool deep;

        /// <summary>The dear way to draw it: strands that press into each other meet exactly, and ends seen from in front are right. For the few that are near enough to show it.</summary>
        public bool Deep
        {
            set
            {
                if (value == deep)
                    return;
                deep = value;
                if (deep)
                    mat.EnableKeyword(Dear);
                else
                    mat.DisableKeyword(Dear);
            }
        }
        const string Dear = "_DEEP";

        public StrapView(Transform parent, bool light, Mesh frays, Mesh skein, Color32[] codes, ushort[] triangles, ushort[] web)
        {
            rings = light ? 12 : StrandJob.Rings;
            sides = light ? 6 : StrandJob.Sides;
            GameObject Child(string name, Mesh m, Material mat)
            {
                var g = new GameObject(name) { layer = parent.gameObject.layer };
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                g.SetActive(false);
                return g;
            }
            mesh = new Mesh { name = "Strands" };
            mesh.MarkDynamic();
            int n = StrandMesh.Corners(rings, sides);
            mesh.SetVertexBufferParams(n, StrandJob.Layout);
            mesh.SetVertexBufferData(codes, 0, 0, n, 1, Quick);
            mesh.SetIndexBufferParams(triangles.Length + web.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, Quick);
            mesh.SetIndexBufferData(web, 0, triangles.Length, web.Length, Quick);
            mesh.subMeshCount = 2;
            this.web = triangles.Length;
            mat = new Material(Lib.I.strand) { name = "Strands" };
            tuft = new Material(Lib.I.fray) { name = "Frayed ends" };
            tuft.SetVectorArray(EndsId, told);
            go = Child("Strands", mesh, mat);
            tufts = Child("Frayed ends", frays, tuft);
            skin = go.GetComponent<MeshRenderer>();
            fringe = tufts.GetComponent<MeshRenderer>();
            fringe.shadowCastingMode = ShadowCastingMode.Off;
            Twine = skein;
            ball = Child("Ball of twine", skein, mat);
            lights = new(Twines.Most * 2 * StrandJob.Lights, Allocator.Persistent);
            cutFor = new(Twines.Most, Allocator.Persistent);
            held = new(4, Allocator.Persistent);
            busy = new(1, Allocator.Persistent);
            ends = new(told.Length, Allocator.Persistent);
            marks = new(Twines.Most * 2 * StrandJob.Marks, Allocator.Persistent);
        }

        public void Dispose()
        {
            lights.Dispose();
            cutFor.Dispose();
            held.Dispose();
            busy.Dispose();
            ends.Dispose();
            marks.Dispose();
            Object.Destroy(go);
            Object.Destroy(tufts);
            Object.Destroy(ball);
            Object.Destroy(mat);
            Object.Destroy(tuft);
            Object.Destroy(mesh);
        }

        /// <summary>For looking at it from close by: where one of the halves ends and which way it points there.</summary>
        internal (Vector3 at, Vector3 way) End(int half)
        {
            int i = strands / 2 * 2 + half;
            return (ends[i].xyz, ends[i + Twines.Most * 2].xyz);
        }

        /// <summary>The hole in a bitten strap: its middle, relative to the centre of the ball, and half its width. False: there is none, or it is wide open.</summary>
        public bool Hole(out float3 at, out float wide)
        {
            at = default;
            wide = 0;
            if (Flying || loose || done == 0)
                return false;
            var lay = S.Lay;
            wide = lay.HalfWidth(cutV) * done / strands;
            at = lay.Core(order.Middle(0, done), cutV);
            return true;
        }

        // ---- on and off the stage ------------------------------------------------------------------------------------------------------
        public void Take(Strap s, in StrapStage.Air air)
        {
            S = s;
            s.shown = true;
            strands = Twines.Strands(s.kind);
            Flying = false;
            mark = line = shove = wait = beat = hold = owed = 0;
            marked = Mark.None;
            pull = -1;
            loose = s.cut;
            since = loose ? Hank.Rest : -1;
            done = need = s.Through;
            order = s.Order;
            for (int k = 0; k < strands; k++)
                cutFor[k] = -1;
            for (int i = 0; i < done; i++)
                cutFor[order[i]] = Hank.Rest;
            quiet = Hank.Rest;
            cutV = s.cutV;
            strain = done / (float)strands;
            held[0] = held[1] = 0;
            shun = air.eye;
            mat.SetFloat(KindId, s.kind);
            mat.SetFloat(NumberId, s.id);
            tuft.SetFloat(KindId, s.kind);
            tuft.SetFloat(NumberId, s.id);
            Tell();
            Bound(new((Vector3)(S.at * 8.9f), Vector3.one * (S.len + 1.6f)));
            Draw(air, rings, 0, true, true);
            go.SetActive(true);
            tufts.SetActive(done > 0);
        }

        void Bound(Bounds box)
        {
            int n = StrandMesh.Corners(rings, sides);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, StrandMesh.Length(rings, sides, strands)) { vertexCount = n, bounds = box }, Quick);
            mesh.SetSubMesh(1, new SubMeshDescriptor(web, StrandMesh.WebLength(rings, strands)) { vertexCount = n, bounds = box }, Quick);
            mesh.bounds = box;
            Reach(box);
        }

        /// <summary>The engine picks the lamps that shine on something by its box: a box around the whole yard would get the wrong ones.</summary>
        void Reach(Bounds box) => skin.localBounds = fringe.localBounds = box;

        void Follow()
        {
            var box = new Bounds((Vector3)(S.at * 8.9f), Vector3.one * (S.len + 1.6f));
            box.Encapsulate(new Bounds(hand, Vector3.one));
            Reach(box);
        }

        public void Leave()
        {
            S = null;
            Flying = false;
            go.SetActive(false);
            tufts.SetActive(false);
            ball.SetActive(false);
        }

        /// <summary>The straps around it have changed: there is more light now, or less, and something else holds it down.</summary>
        public void Relight(in StrapStage.Air air)
        {
            if (Flying)
                return;
            Draw(air, rings, 0, true);
            if (loose)
                quiet = min(quiet, Settled - 0.6f); // it sinks to where it hangs now
        }

        /// <summary>Somebody next to it has let go.</summary>
        public void Shove(float3 at, float power)
        {
            shoveAt = at;
            shove = max(shove * exp(-shoved * 7), power);
            shoved = 0;
        }

        public void Pull(float3 to, float seconds, bool mine)
        {
            Flying = true;
            Mine = mine;
            hand = to;
            pull = 0;
            time = max(seconds, 0.05f);
            mark = line = shove = hold = 0;
            marked = Mark.None;
            Release();
            tufts.SetActive(true);
            Follow();
        }

        void Release()
        {
            for (int k = 0; k < strands; k++)
                if (cutFor[k] < 0)
                    cutFor[k] = 0;
            done = need = strands;
            if (loose)
                return;
            loose = true;
            since = quiet = 0;
            shun = seenFrom;
        }

        // ---- every frame -----------------------------------------------------------------------------------------------------------------
        /// <summary>want: how it is marked. at: where along it the line for the next cut runs. idle: it is far away and may skip this frame.</summary>
        public void Update(float dt, in StrapStage.Air air, Mark want, float at, bool idle)
        {
            owed += dt;
            if (Flying)
            {
                pull = min(1, pull + dt / time);
                since += dt;
                if (Mine)
                {
                    hand = air.eye + rotate(air.look, InView);
                    Follow();
                }
                if (!idle)
                    Draw(air, rings, owed, false);
                Wind();
            }
            else
                Work(dt, air, idle);
            if (want != Mark.None)
                marked = want;
            mark = clamp(
                mark
                    + (
                        want is Mark.Cut or Mark.Next ? dt
                        : dt > 0 ? -dt
                        : -Time.unscaledDeltaTime
                    ) / 0.1f,
                0,
                1
            ); // behind a panel the clock of the game stands still, the chalk goes all the same
            // the line for the next cut follows the eye, and stays where the first bite was
            lineV = line <= 0 ? at : lerp(lineV, at, 1 - exp(-dt * 26));
            line = want == Mark.Cut ? min(1, line + dt / 0.1f) : 0;
            if (shove > 0)
                shoved += dt;
            if (shoved > 0.9f)
                shove = shoved = 0;
            Tell();
        }

        void Wind()
        {
            float size = Skein.Radius(pull);
            ball.SetActive(size > 0.02f);
            ball.transform.localPosition = hand;
            ball.transform.localRotation = Quaternion.AngleAxis(pull * time * 2000 + S.id * 40, S.across);
            ball.transform.localScale = Vector3.one * size;
        }

        void Work(float dt, in StrapStage.Air air, bool idle)
        {
            bool whole = false; // everything has to be drawn, not only the ends
            int want = S.Through;
            if (want < need || loose && !S.cut)
            { // it has healed
                for (int k = 0; k < strands; k++)
                    cutFor[k] = -1;
                done = 0;
                loose = false;
                since = -1;
                hold = wait = beat = 0;
                whole = true;
                tufts.SetActive(false);
            }
            bool light = S.cutV != cutV;
            if (light && !whole && !air.stage.Spare())
                return; // the next frame will do
            need = want;
            if (light || done == 0 && need > 0)
            {
                cutV = S.cutV;
                order = S.Order;
            }
            for (int k = 0; k < strands; k++)
                if (cutFor[k] >= 0)
                    cutFor[k] += dt;
            if (since >= 0)
                since += dt;
            quiet += dt;
            if (done < need)
                Bite(dt, air);
            strain = lerp(strain, S.cut ? 1 : S.Damage, 1 - exp(-dt * 14));
            bool close = loose && busy[0] - distance(air.eye, seenFrom) < 1.1f && distancesq(air.eye, seenFrom) > 0.0001f;
            if (!(Live || light || whole || close) || idle && !light && !whole)
                return;
            float most = loose ? max(held[0], held[1]) + 0.02f : 0.5f;
            int moving = rings;
            if (!whole && !light && (loose ? since > StrandJob.Wave + 0.1f : hold <= 0))
                moving = min(rings, Within(most) + 2);
            Draw(air, moving, owed, light, light);
        }

        /// <summary>The strands go one after the other. The last two resist a moment longer, then both let go and the strap is loose.</summary>
        void Bite(float dt, in StrapStage.Air air)
        {
            int stay = S.cut && !loose ? min(2, max(1, strands - done)) : 0,
                now = need - (S.cut ? stay : 0);
            if (done < now)
            {
                if (wait <= 0 && beat <= 0)
                    beat = (S.cut ? 0.035f : 0.09f) / (now - done);
                wait -= dt;
                while (wait <= 0 && done < now)
                {
                    cutFor[order[done++]] = 0;
                    wait += beat;
                    quiet = 0;
                }
                tufts.SetActive(true);
            }
            if (done < now)
                return;
            wait = beat = 0;
            if (!S.cut)
                return;
            hold += dt;
            if (hold < Hold)
                return;
            hold = 0;
            tufts.SetActive(true);
            Release();
            air.stage.Jolt(this);
        }

        /// <summary>How many rings lie within so many metres of the cut.</summary>
        int Within(float metres)
        {
            float near = min(1 - cutV, 1 + cutV) * S.len * 0.5f,
                dense = loose ? 1.25f : 1.9f;
            int n = 1;
            while (n < rings && near * pow(n / (rings - 2f), dense) < metres)
                n++;
            return n;
        }

        void Tell()
        {
            var form = Form;
            mat.SetVector(LineId, new Vector4(lineV * S.len * 0.5f, line, 2 / S.len, done > 0 ? cutV * S.len * 0.5f : -99));
            mat.SetVector(ShoveId, ShoveNow);
            mat.SetVector(FormId, form);
            tuft.SetVector(LineId, new Vector4(0, 0, 2 / S.len, 0));
            tuft.SetVector(ShoveId, ShoveNow);
            tuft.SetVector(FormId, form);
        }

        public Vector4 ShoveNow => new(shoveAt.x, shoveAt.y, shoveAt.z, shove <= 0 ? 0 : shove * exp(-shoved * 6.5f) * sin(shoved * 44 + 0.9f));

        /// <summary>How far it comes up when its mark is complete.</summary>
        public float Rise =>
            marked == Mark.Cut ? 0.045f
            : marked == Mark.Next ? 0.02f
            : 0;

        /// <summary>How far it rises, how much it swells, how much its slack ends wave, and how much brighter it is.</summary>
        public Vector4 Form
        {
            get
            {
                float e = mark * mark * (3 - 2 * mark);
                return new Vector4(Rise * e, marked == Mark.Cut ? 0.05f * e : 0, Flying ? 0 : 0.016f, e);
            }
        }

        void Draw(in StrapStage.Air air, int moving, float dt, bool relight, bool fresh = false)
        {
            owed = 0;
            seenFrom = air.eye;
            new StrandJob
            {
                s = S.Lay,
                rings = rings,
                sides = sides,
                moving = moving,
                relight = relight,
                fresh = fresh,
                marks = marks,
                all = air.ribbons.lays,
                near = air.ribbons.near,
                range = air.ribbons.range[S.id],
                lights = lights,
                cutFor = cutFor,
                held = held,
                since = since,
                strain = strain,
                last = hold <= 0 ? 0 : smoothstep(0, 0.6f, hold / Hold),
                clock = hold,
                dt = dt,
                eye = air.eye,
                shun = shun,
                pull = pull,
                hand = hand,
                verts = air.verts,
                ends = ends,
                busy = busy,
            }.Run();
            mesh.SetVertexBufferData(air.verts, 0, 0, StrandMesh.Corners(moving, sides), 0, Quick);
            if (done == 0)
                return;
            ends.Reinterpret<Vector4>().CopyTo(told);
            tuft.SetVectorArray(EndsId, told);
        }
    }
}
