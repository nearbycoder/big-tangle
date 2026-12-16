using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>One strap in front of the player as real strands: cuts them one after the other, lets the ends whip, hauls them in. StrapStage hands them out and takes them back.</summary>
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
        public Strap S { get; private set; }
        public bool Flying { get; private set; }

        /// <summary>The pull is over.</summary>
        public bool Landed => Flying && pull >= 1;

        /// <summary>It moves: not a good moment to take it away.</summary>
        public bool Busy => Flying || live || mark > 0;
        public Mark Marked { get; private set; }

        /// <summary>0..1, eases in and out.</summary>
        public float Shown => mark;
        public Mesh Mesh => mesh;
        public Matrix4x4 Place => go.transform.localToWorldMatrix;
        public int Strands { get; private set; }

        /// <summary>Made for a phone: fewer knots, fewer corners.</summary>
        public readonly bool Light;
        readonly int rings,
            sides;
        readonly GameObject go;
        readonly Mesh mesh;
        readonly Material mat;
        readonly MeshRenderer view;
        int tubes, // indices without and with the frayed ends
            all;
        NativeArray<Knot> knots;
        NativeArray<float> cutFor,
            busy;
        NativeArray<bool> kick;
        int done; // strands that are through
        float wait, // until the next one gives way
            beat,
            cutV,
            rest,
            quiet,
            pull,
            time,
            mark,
            strain,
            lineV,
            line,
            shove,
            shoved;
        float3 hand,
            shoveAt;
        bool live,
            loose,
            frayed;
        static readonly int KindId = Shader.PropertyToID("_Kind"),
            NumberId = Shader.PropertyToID("_Number"),
            LineId = Shader.PropertyToID("_Line"),
            ShoveId = Shader.PropertyToID("_Shove"),
            FormId = Shader.PropertyToID("_Form");

        public StrapView(Transform parent, Material from, bool light)
        {
            Light = light;
            rings = light ? 11 : StrandJob.Rings;
            sides = light ? 5 : 6;
            go = new GameObject("Strands") { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Strands" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = mat = new Material(from) { name = "Strands" };
            if (!light)
                mat.EnableKeyword("_DEEP");
            knots = new(Twines.Most * 2 * rings, Allocator.Persistent);
            cutFor = new(Twines.Most, Allocator.Persistent);
            kick = new(Twines.Most, Allocator.Persistent);
            busy = new(1, Allocator.Persistent);
            go.SetActive(false);
        }

        public void Dispose()
        {
            knots.Dispose();
            cutFor.Dispose();
            kick.Dispose();
            busy.Dispose();
            Object.Destroy(go);
            Object.Destroy(mat);
            Object.Destroy(mesh);
        }

        // ---- the mesh ---------------------------------------------------------------------------------------------------------------
        int Corners(int n) => (n * 2 * rings + n * 6 * StrandJob.Tuft) * sides;

        /// <summary>Everything about the mesh that only depends on the number of strands.</summary>
        void Shape(int n)
        {
            if (Strands == n)
                return;
            Strands = n;
            mesh.SetVertexBufferParams(Corners(n), StrandJob.Layout);
            var fixedPart = new NativeArray<Color32>(Corners(n), Allocator.Temp);
            var idx = new List<ushort>();
            int o = 0;
            void Tube(int length, bool turned, int strand, int ply)
            {
                for (int r = 0; r < length; r++)
                for (int j = 0; j < sides; j++)
                {
                    fixedPart[o + r * sides + j] = new Color32(
                        (byte)strand,
                        (byte)(j * 255 / sides),
                        (byte)ply,
                        (byte)(
                            ply == 0 ? 0
                            : r == length - 1 ? 255
                            : r * 240 / (length - 2)
                        )
                    );
                    if (r == length - 1)
                        continue;
                    int a = o + r * sides + j,
                        b = o + r * sides + (j + 1) % sides;
                    var (p, q) = turned ? (b, a) : (a, b);
                    idx.Add((ushort)p);
                    idx.Add((ushort)(q + sides));
                    idx.Add((ushort)(p + sides));
                    idx.Add((ushort)p);
                    idx.Add((ushort)q);
                    idx.Add((ushort)(q + sides));
                }
                o += length * sides;
            }
            for (int k = 0; k < n; k++)
            for (int h = 0; h < 2; h++)
                Tube(rings, h == 1, k, 0);
            tubes = idx.Count;
            for (int k = 0; k < n; k++)
            for (int h = 0; h < 2; h++)
            for (int p = 1; p < 4; p++)
                Tube(StrandJob.Tuft, h == 1, k, p);
            mesh.SetVertexBufferData(fixedPart, 0, 0, fixedPart.Length, 1, Quick);
            all = idx.Count;
            mesh.SetIndexBufferParams(idx.Count, IndexFormat.UInt16);
            mesh.SetIndexBufferData(idx, 0, 0, idx.Count, Quick);
            fixedPart.Dispose();
            frayed = true;
        }

        /// <summary>The frayed ends are only drawn while there are any.</summary>
        void Fray(bool on, Bounds box)
        {
            frayed = on;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, on ? all : tubes) { vertexCount = Corners(Strands), bounds = box }, Quick);
            mesh.bounds = box;
        }

        // ---- on and off the stage ------------------------------------------------------------------------------------------------------
        public void Take(Strap s, in StrapStage.Air air)
        {
            S = s;
            s.shown = true;
            Shape(Twines.Strands(s.kind));
            Flying = live = false;
            mark = line = shove = quiet = wait = 0;
            Marked = Mark.None;
            pull = -1;
            loose = s.cut;
            done = s.cut ? Strands : Through(s);
            for (int k = 0; k < Strands; k++)
            {
                cutFor[k] = -1;
                kick[k] = false;
            }
            for (int i = 0; i < done; i++)
                cutFor[Order(i)] = 99;
            cutV = s.cutV;
            strain = done / (float)Strands;
            mat.SetFloat(KindId, s.kind);
            mat.SetFloat(NumberId, s.id);
            Tell();
            Fray(done > 0, Box());
            Run(air, true, done > 0, 0, 1, 0);
            go.SetActive(true);
        }

        Bounds Box() => new((Vector3)(S.at * 8.9f), Vector3.one * (S.len + 1.6f));

        public void Leave()
        {
            if (S != null)
                S.shown = false;
            S = null;
            Flying = live = false;
            go.SetActive(false);
        }

        int Through(Strap s) =>
            s.cut ? Strands
            : s.hp >= 2.99f ? 0
            : clamp((int)round(s.Damage * Strands), 1, Strands - 1);

        int Order(int i) => S.flip ? Strands - 1 - i : i;

        public void Relight(in StrapStage.Air air)
        {
            if (!Flying)
                Run(air, false, false, 0, rest, 0, true);
        }

        /// <summary>Somebody next to it has let go.</summary>
        public void Shove(float3 at, float power)
        {
            shoveAt = at;
            shove = max(shove * exp(-shoved * 7), power);
            shoved = 0;
        }

        public void Pull(float3 to, float seconds)
        {
            Flying = live = true;
            pull = 0;
            time = max(seconds, 0.05f);
            float3 back = S.Lay.Core(0, S.cutV) - to;
            hand = to + normalizesafe(back) * min(Ball.Gather, length(back) * 0.5f);
            for (int k = 0; k < Strands; k++)
                if (cutFor[k] < 0)
                    cutFor[k] = 0;
            Fray(true, new Bounds(Vector3.zero, Vector3.one * 120));
        }

        // ---- every frame -----------------------------------------------------------------------------------------------------------------
        public void Update(float dt, in StrapStage.Air air, Mark want, float at)
        {
            if (Flying)
            {
                want = Mark.None;
                pull = min(1, pull + dt / time);
                Run(air, false, false, 0, 1, dt);
            }
            else
                Work(dt, air);
            if (want != Mark.None)
                Marked = want;
            mark = clamp(mark + (want != Mark.None ? dt : -Time.unscaledDeltaTime) / (Flying ? 0.05f : 0.11f), 0, 1); // behind a panel the clock of the game stands still, the chalk goes all the same
            // the chalk line follows the eye, and stays where the first bite was
            var show = want == Mark.Cut;
            lineV = line <= 0 ? at : lerp(lineV, at, 1 - exp(-dt * 26));
            line = clamp(line + (show ? dt : -dt) / 0.11f, 0, 1);
            if (shove > 0)
                shoved += dt;
            if (shoved > 0.9f)
                shove = shoved = 0;
            Tell();
        }

        void Work(float dt, in StrapStage.Air air)
        {
            int need = Through(S);
            bool again = need < done || loose && !S.cut;
            if (again)
            {
                for (int k = 0; k < Strands; k++)
                    cutFor[k] = -1;
                done = 0;
                loose = false;
                live = true;
            }
            if (S.cutV != cutV)
            {
                cutV = S.cutV;
                again = true;
            }
            for (int k = 0; k < Strands; k++)
                if (cutFor[k] >= 0)
                    cutFor[k] += dt;
            if (done < need)
            {
                if (wait <= 0 && beat <= 0)
                    beat = 0.11f / (need - done);
                wait -= dt;
                while (wait <= 0 && done < need)
                {
                    int k = Order(done++);
                    cutFor[k] = 0;
                    kick[k] = true;
                    wait += beat;
                    live = true;
                    quiet = 0;
                }
                if (!frayed)
                    Fray(true, Box());
                if (done >= need)
                    wait = beat = 0;
            }
            if (S.cut && !loose && done >= Strands)
            {
                loose = live = true;
                quiet = 0;
                for (int k = 0; k < Strands; k++)
                    kick[k] = true;
                air.stage.Jolt(this);
            }
            strain = lerp(strain, S.cut ? 0 : S.Damage, 1 - exp(-dt * 14));
            if (!live && !again)
                return;
            rest += min(dt, 0.06f);
            int steps = (int)(rest / StrandJob.Step);
            rest -= steps * StrandJob.Step;
            Run(air, again, false, steps, rest / StrandJob.Step, dt);
            quiet = busy[0] > 0.00045f ? 0 : quiet + dt;
            if (quiet > 0.35f && done >= need)
            {
                live = false;
                if (done == 0 && frayed)
                    Fray(false, Box());
            }
        }

        void Tell()
        {
            mat.SetVector(LineId, new Vector4(lineV * S.len * 0.5f, line, 2 / S.len, 0));
            mat.SetVector(ShoveId, ShoveNow);
            mat.SetVector(FormId, Form);
        }

        public Vector4 ShoveNow => new(shoveAt.x, shoveAt.y, shoveAt.z, shove <= 0 ? 0 : shove * exp(-shoved * 6.5f) * sin(shoved * 44 + 0.9f));

        /// <summary>How far it rises, how much it swells, how much its slack ends wave, and how much of its edge is in chalk.</summary>
        public Vector4 Form
        {
            get
            {
                float e = mark * mark * (3 - 2 * mark);
                return new Vector4(
                    Marked == Mark.Cut ? 0.055f * e
                        : Marked == Mark.Next ? 0.02f * e
                        : 0,
                    Marked == Mark.Cut ? 0.07f * e : 0,
                    Flying ? 0 : lerp(0.018f, 0.075f, Marked == Mark.Pull ? e : 0),
                    e
                );
            }
        }

        void Run(in StrapStage.Air air, bool lay, bool join, int steps, float part, float dt, bool relight = false)
        {
            new StrandJob
            {
                s = S.Lay,
                rings = rings,
                sides = sides,
                lay = lay,
                relight = relight,
                join = join,
                loose = loose,
                all = air.ribbons.lays,
                near = air.ribbons.near,
                range = air.ribbons.range[S.id],
                knots = knots,
                cutFor = cutFor,
                kick = kick,
                steps = steps,
                part = part,
                strain = strain,
                eye = air.eye,
                pull = pull,
                dt = dt,
                hand = hand,
                verts = air.verts,
                busy = busy,
            }.Run();
            mesh.SetVertexBufferData(air.verts, 0, 0, Corners(Strands), 0, Quick);
        }
    }
}
