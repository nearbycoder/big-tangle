using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>
    /// The part of a strap that lies on the ball as a smooth sheet, and for every corner how far it is from the border of what can be seen of the strap: from its own
    /// edges and from those of the straps that lie over it. Where that is zero runs the chalk line, whatever the single strands do.
    /// </summary>
    [BurstCompile]
    struct SheetJob : IJob
    {
        public const int Rows = 57,
            Cols = 13;
        const float Near = 0.2f; // metres from where a half begins to hang

        public struct Vert
        {
            public float3 pos;
            public float4 info; // metres to the border (outside below zero), -1..1 along the strap, metres under the edge of another one and how much higher that one lies
            public float3 off; // at the two long edges: which way it is off the strap, shorter at the lower one
        }

        public Lay s;
        public bool loose; // without the halves that hang
        public float rise; // a marked strap comes up a little, and through the edges of those above it

        [ReadOnly]
        public NativeArray<Lay> all;

        [ReadOnly]
        public NativeArray<int> near;
        public int2 range;

        [ReadOnly]
        public NativeArray<float> yarn; // of the ball, see BallField

        public NativeArray<Vert> verts;

        public void Execute()
        {
            var held = loose ? float2(Hank.Held(s, -1, all, near, range), Hank.Held(s, 1, all, near, range)) : 0;
            if (loose)
            {
                var room = new NativeArray<Hank.Node>(Hank.Nodes, Allocator.Temp);
                held = float2(new Hank(s, -1, held.x, Hank.Rest, room).slack, new Hank(s, 1, held.y, Hank.Rest, room).slack);
            }
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                float v = (r / (Rows - 1f) * 2 - 1) * 0.98f,
                    x = (c - Cols / 2) / 4f,
                    u = x + sign(x) * max(0, abs(x) - 1), // the two outermost ones lie beside it, under the strands that stand out there
                    half = s.HalfWidth(v),
                    top = s.Top(u, v),
                    room = min((1.01f - abs(u)) * half, (0.97f - abs(v)) * s.Half);
                var q = s.Dir(u, v);
                // the half that hangs down covers what lies below it: there no other strap hides it
                bool below = dot(s.across * u, float3(0, -1, 0)) > 0.25f;
                float crest = loose || s.across.y * u < 0 ? top : s.Top(clamp(u, -0.88f, 0.88f), v); // the last strand is as high as that right to the edge. Only the upper edge is seen from where it matters
                float2 roof = float2(-1, 0);
                float gap = (0.03f - BallField.Sample(yarn, q * top)) * 2.5f; // to where an end dives into the yarn, and to the straps above. Where two borders meet, they get round
                if (loose)
                {
                    float left = (v - s.cutV) * s.Half;
                    room = min(room, left < 0 ? -left - held.x : left - held.y);
                    below |= left < -held.x - 0.1f || left > held.y + 0.1f; // there the sheet itself is right
                }
                for (int i = range.x; i < range.x + range.y; i++)
                {
                    var b = all[near[i]];
                    if (!b.on || b.grow < 0.5f)
                        continue;
                    float a = atan2(dot(q, b.along), dot(q, b.at)) * BallShape.R,
                        w = asin(clamp(dot(q, b.across), -1, 1)) * BallShape.R,
                        bv = clamp(a / b.Half, -1, 1),
                        bw = b.HalfWidth(bv);
                    float loosely = a - b.cutV * b.Half;
                    if (b.cut && abs(loosely) < Hank.Most(b, loosely < 0 ? -1 : 1))
                        continue; // that piece of it hangs somewhere else
                    float beside = max(abs(w) - bw, abs(a) - b.Half * 0.97f);
                    if (beside > 0.5f)
                        continue;
                    float lift = b.Top(clamp(w / bw, -1, 1), bv) - crest - rise * (1 - smoothstep(0.45f, 0.95f, abs(v))),
                        over = max(beside, lift * -3);
                    float both = max(0.22f - abs(gap - over), 0) / 0.22f;
                    gap = min(gap, over) - both * both * 0.055f;
                    if (!below && -over - 0.04f > roof.x)
                        roof = float2(-over - 0.04f, lift); // not where the two only just touch
                }
                float corner = max(0.16f - abs(gap - room), 0) / 0.16f; // and so is the corner that peeps out beside one
                room = min(room, gap) - corner * corner * 0.04f;
                verts[r * Cols + c] = new Vert
                {
                    pos = q * top,
                    info = float4(room, v, roof),
                    off = s.across * (sign(u) * smoothstep(0.6f, 0.9f, abs(u)) * (s.across.y * u < 0 ? 0.55f : 1)),
                };
            }
            Tidy(held);
        }

        /// <summary>Here and there a sliver of the strap shows between two others. A line of its own around it would only be a riddle. The same goes for the far end of a loose one that peeps out under a neighbour, away from the half that hangs.</summary>
        void Tidy(float2 held)
        {
            var part = new NativeArray<int>(Rows * Cols, Allocator.Temp); // which part a corner belongs to, from 1
            var next = new NativeArray<int>(Rows * Cols, Allocator.Temp);
            var size = new NativeList<int>(8, Allocator.Temp);
            int most = 0;
            for (int i = 0; i < part.Length; i++)
            {
                if (part[i] > 0 || verts[i].info.x <= 0)
                    continue;
                int have = 1;
                bool hangs = !loose;
                next[0] = i;
                part[i] = size.Length + 1;
                for (int at = 0; at < have; at++)
                {
                    int r = next[at] / Cols,
                        c = next[at] % Cols;
                    float left = ((r / (Rows - 1f) * 2 - 1) * 0.98f - s.cutV) * s.Half;
                    hangs |= left < 0 ? -left - held.x < Near : left - held.y < Near;
                    for (int k = 0; k < 4; k++)
                    {
                        int2 to = int2(r, c) + (k < 2 ? int2(k * 2 - 1, 0) : int2(0, k * 2 - 5));
                        int j = to.x * Cols + to.y;
                        if (any(to < 0) || to.x >= Rows || to.y >= Cols || part[j] > 0 || verts[j].info.x <= 0)
                            continue;
                        part[j] = size.Length + 1;
                        next[have++] = j;
                    }
                }
                size.Add(hangs ? have : 0);
                most = max(most, have);
            }
            for (int i = 0; i < part.Length; i++)
            {
                if (part[i] == 0 || size[part[i] - 1] >= min(most * 0.5f, 25))
                    continue;
                var v = verts[i];
                v.info.x = -0.02f;
                verts[i] = v;
            }
        }
    }

    /// <summary>
    /// The chalk line around the strap that comes next, and a thin dim one around others that are loose. What can be seen of a strap is drawn as a flat mask: the part
    /// that lies on the ball as a smooth sheet (SheetJob), the hanging halves as they are. The mask is blurred, and the line runs where the blur is at half its height:
    /// calm, always as wide, and around small gaps. It comes after everything solid and before the tools in the hand, so nothing but the hand covers it.
    /// </summary>
    sealed class Outline : ScriptableRenderPass
    {
        const int Most = 5; // the loud one and four others

        sealed class Item
        {
            public StrapView view;
            public Strap strap;
            public float show;
            public bool wanted;
            public Mesh sheet;
            public Material mask;
            public uint seal; // of what the sheet was made from
            public bool Seen => show > 0 && seal != 0 && strap != null && view.S == strap;
        }

        readonly Ribbons ribbons;
        readonly Item[] items = new Item[Most];
        readonly Material line;
        readonly MaterialPropertyBlock slots = new();
        NativeArray<SheetJob.Vert> verts;
        readonly List<StrapView> before = new(16); // in the air, in front of the others
        Camera cam;
        float dt,
            clock;
        static readonly int FormId = Shader.PropertyToID("_Form"),
            NumberId = Shader.PropertyToID("_Number"),
            LineId = Shader.PropertyToID("_Line"),
            ShoveId = Shader.PropertyToID("_Shove"),
            WhatId = Shader.PropertyToID("_What"),
            LoudId = Shader.PropertyToID("_Loud"),
            PictureId = Shader.PropertyToID("_Picture"),
            SoftId = Shader.PropertyToID("_Soft"),
            StepId = Shader.PropertyToID("_Step");

        /// <summary>A line is on the screen.</summary>
        public static bool Drawn { get; private set; }

        /// <summary>Around which strap the loud line runs at the moment, and how strong it is, 0..1.</summary>
        public static Strap Around { get; private set; }
        public static float Strength { get; private set; }

        public Outline(Ribbons ribbons)
        {
            this.ribbons = ribbons;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
            line = new Material(Lib.I.chalk) { name = "Chalk line" };
            verts = new(SheetJob.Rows * SheetJob.Cols, Allocator.Persistent);
            for (int i = 0; i < Most; i++)
            {
                items[i] = new Item
                {
                    sheet = Sheet(),
                    mask = new Material(Lib.I.chalk) { name = "Chalk mask" },
                };
                items[i].mask.SetVector(WhatId, i == 0 ? new Vector4(1, 0, 0, 0) : new Vector4(0, 1, 0, 0));
            }
            RenderPipelineManager.beginCameraRendering += Begin;
            Drawn = false;
            Around = null;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            foreach (var i in items)
            {
                Object.Destroy(i.mask);
                Object.Destroy(i.sheet);
            }
            Object.Destroy(line);
            verts.Dispose();
            Drawn = false;
            Around = null;
        }

        static Mesh Sheet()
        {
            const int rows = SheetJob.Rows,
                cols = SheetJob.Cols;
            var m = new Mesh { name = "Chalk sheet" };
            m.MarkDynamic();
            m.SetVertexBufferParams(
                rows * cols,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 3)
            );
            var idx = new List<int>();
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < cols - 1; c++)
            {
                int a = r * cols + c;
                idx.AddRange(new[] { a, a + 1, a + cols, a + 1, a + cols + 1, a + cols });
            }
            m.SetIndices(idx, MeshTopology.Triangles, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 24);
            return m;
        }

        // ---- what is marked ------------------------------------------------------------------------------------------------------------
        /// <summary>A new frame: first Loud, then Hint and Cover for as many as there are, then End.</summary>
        public void Begin(Camera camera, float seconds)
        {
            cam = camera;
            dt = seconds;
            clock += seconds;
            before.Clear();
            for (int i = 1; i < Most; i++)
                items[i].wanted = false;
        }

        /// <summary>This one hangs loose or is coming off just now and covers the lines behind it.</summary>
        public void Cover(StrapView view) => before.Add(view);

        /// <summary>The one strap that matters now, or null. The old line is gone in the same frame: there are never two. far: the player has to walk there first.</summary>
        public void Loud(StrapView view, bool far)
        {
            var a = items[0];
            if (a.strap != null && a.view.S != a.strap)
                Clear(a); // it has left the stage
            if (view != null && a.strap != view.S)
            {
                foreach (var i in items)
                    if (i != a && i.strap == view.S)
                        Clear(i);
                Clear(a);
                (a.strap, a.view) = (view.S, view);
            }
            if (view == null)
                Fade(a, 0.05f);
            else if (a.strap == view.S)
                a.show = min(1, a.show + dt / 0.08f);
            breath = far ? 0.80f + 0.20f * sin(clock * 3.4f) : 1;
        }

        float breath = 1,
            kick; // somebody presses the wrong button: the line of the right one jumps
        int nudges;

        void Fade(Item i, float seconds)
        {
            i.show -= (dt > 0 ? dt : Time.unscaledDeltaTime) / seconds; // behind a panel the clock of the game stands still
            if (i.show <= 0)
                Clear(i);
        }

        static void Clear(Item i)
        {
            i.strap = null;
            i.view = null;
            i.show = 0;
            i.seal = 0;
        }

        /// <summary>Another loose strap that could be pulled some time.</summary>
        public void Hint(StrapView view, float3 eye, float3 look)
        {
            var to = view.S.at * 8.9f - eye;
            if (length(to) > 4.5f || dot(to, look) < 0 || dot(to, view.S.at) > 0)
                return;
            if (items[0].strap == view.S)
                return;
            Item free = null;
            for (int i = 1; i < Most; i++)
                if (items[i].strap == view.S)
                {
                    items[i].wanted = true;
                    return;
                }
                else if (items[i].strap == null)
                    free ??= items[i];
            if (free == null)
                return;
            (free.strap, free.view, free.wanted) = (view.S, view, true);
        }

        /// <summary>Takes the line off a strap at once.</summary>
        public void Forget(Strap s)
        {
            foreach (var i in items)
                if (i.strap == s)
                    Clear(i);
            if (Around == s)
                (Around, Strength) = (null, 0);
        }

        public void End()
        {
            Drawn = false;
            spreads = 0;
            for (int k = 0; k < Most; k++)
            {
                var i = items[k];
                if (i.strap == null)
                    continue;
                if (i.view.S != i.strap)
                {
                    Clear(i);
                    continue;
                }
                if (k > 0)
                {
                    if (i.wanted)
                        i.show = min(1, i.show + dt / 0.15f);
                    else
                        Fade(i, 0.05f);
                    if (i.strap == null)
                        continue;
                }
                if (i.show <= 0 || !Spread(i, k == 0))
                    continue;
                Drawn = true;
                i.mask.SetFloat(NumberId, i.strap.id);
                i.mask.SetVector(LineId, new Vector4(i.strap.cutV * i.strap.len * 0.5f, 0, 2 / i.strap.len, 0));
                i.mask.SetVector(ShoveId, i.view.ShoveNow);
                i.mask.SetVector(FormId, i.view.Form);
            }
            int asked = Hands.I ? Hands.I.Nudges : 0;
            kick = asked > nudges ? 1 : max(0, kick - dt / 0.3f);
            nudges = asked;
            Around = items[0].strap;
            Strength = items[0].show;
            float e = items[0].show,
                quiet = 0;
            for (int k = 1; k < Most; k++)
                quiet = max(quiet, items[k].show);
            line.SetVector(LoudId, new Vector4(e * e * (3 - 2 * e) * breath, Around is { cut: true } ? 1 : 0, quiet, kick * kick));
        }

        /// <summary>Sheets made in this frame. One bite can change them all: then the loud one comes at once and the others one after the other.</summary>
        int spreads;

        /// <summary>Makes the sheet for a strap, if it or one of those around it has changed. False: there is none yet.</summary>
        bool Spread(Item i, bool now)
        {
            var range = ribbons.range[i.strap.id];
            var me = ribbons.lays[i.strap.id];
            uint seal = hash(float4(i.strap.id + 1, me.cutV, i.view.Loose ? 1 : 0, i.view.Rise));
            for (int k = range.x; k < range.x + range.y; k++)
            {
                var b = ribbons.lays[ribbons.near[k]];
                seal = seal * 31 + (b.on ? 1u : 0) + (b.cut ? 2u : 0) + (b.grow < 0.5f ? 4u : 0);
            }
            for (int k = -1; k < 2; k++)
                seal = seal * 31 + (uint)(int)round(Ball.I.field.At(me.Dir(0, k * 0.85f) * me.Top(0, k * 0.85f)) * 20); // somebody digs beside it
            if (seal == i.seal)
                return true;
            if (!now && spreads > 0)
                return i.seal != 0;
            spreads++;
            i.seal = seal;
            new SheetJob
            {
                s = me,
                loose = i.view.Loose,
                rise = i.view.Rise,
                all = ribbons.lays,
                near = ribbons.near,
                range = range,
                yarn = Ball.I.field.d,
                verts = verts,
            }.Run();
            i.sheet.SetVertexBufferData(verts, 0, 0, verts.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            return true;
        }

        // ---- the picture ----------------------------------------------------------------------------------------------------------------
        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (Drawn && camera == cam)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        sealed class Job
        {
            public Outline me;
            public TextureHandle from,
                soft;
            public Vector4 step;
            public int pass;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var target = frame.Get<UniversalResourceData>();
            var size = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
            if (target.isActiveTargetBackBuffer)
                return;
            size.depthStencilFormat = GraphicsFormat.None;
            size.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
            var seen = UniversalRenderer.CreateRenderGraphTexture(graph, size, "Chalk mask", true, FilterMode.Bilinear);
            // the same width of the line on every screen: the blur always works on about 400 rows
            int less = Mathf.Max(1, Mathf.RoundToInt(size.height / 400f));
            size.msaaSamples = 1;
            size.width = Mathf.Max(1, size.width / less);
            size.height = Mathf.Max(1, size.height / less);
            var half = UniversalRenderer.CreateRenderGraphTexture(graph, size, "Chalk blur 1", false, FilterMode.Bilinear);
            var soft = UniversalRenderer.CreateRenderGraphTexture(graph, size, "Chalk blur 2", false, FilterMode.Bilinear);
            using (var b = graph.AddRasterRenderPass<Job>("Chalk mask", out var job))
            {
                job.me = this;
                b.SetRenderAttachment(seen, 0);
                b.SetRenderAttachmentDepth(target.activeDepthTexture, AccessFlags.Read);
                b.SetRenderFunc(
                    static (Job j, RasterGraphContext c) =>
                    {
                        var me = j.me;
                        foreach (var i in me.items)
                            if (i.Seen)
                                c.cmd.DrawMesh(i.sheet, i.view.Place, i.mask, 0, 3);
                        foreach (var v in me.before)
                        {
                            c.cmd.DrawMesh(v.Mesh, v.Place, me.line, 0, 4);
                            if (v.Wound is { } ball)
                                c.cmd.DrawMesh(v.Twine, ball, me.line, 0, 4);
                        }
                        foreach (var i in me.items)
                            if (i.Seen && i.view.Loose)
                            {
                                for (int part = 0; part < 2; part++)
                                    c.cmd.DrawMesh(i.view.Mesh, i.view.Place, i.mask, part, 0);
                                c.cmd.DrawMesh(i.sheet, i.view.Place, i.mask, 0, 5);
                            }
                    }
                );
            }
            Full(graph, seen, default, half, new Vector4(1f / size.width, 0, 1f / size.width, 1f / size.height), 1);
            Full(graph, half, default, soft, new Vector4(0, 1f / size.height, 1f / size.width, 1f / size.height), 1);
            if (Around is { cut: true })
            { // cut ends are ragged, their outline is not
                Full(graph, soft, default, half, new Vector4(1.6f / size.width, 0, 1f / size.width, 1f / size.height), 1);
                Full(graph, half, default, soft, new Vector4(0, 1.6f / size.height, 1f / size.width, 1f / size.height), 1);
            }
            Full(graph, seen, soft, target.activeColorTexture, Vector4.zero, 2);
        }

        void Full(RenderGraph graph, TextureHandle from, TextureHandle soft, TextureHandle to, Vector4 step, int pass)
        {
            using var b = graph.AddRasterRenderPass<Job>("Chalk", out var job);
            job.me = this;
            job.from = from;
            job.soft = soft;
            job.step = step;
            job.pass = pass;
            b.UseTexture(from);
            if (soft.IsValid())
                b.UseTexture(soft);
            b.SetRenderAttachment(to, 0);
            b.SetRenderFunc(
                static (Job j, RasterGraphContext c) =>
                {
                    var s = j.me.slots;
                    s.Clear();
                    s.SetTexture(PictureId, j.from);
                    if (j.pass == 2)
                        s.SetTexture(SoftId, j.soft);
                    s.SetVector(StepId, j.step);
                    c.cmd.DrawProcedural(Matrix4x4.identity, j.me.line, j.pass, MeshTopology.Triangles, 3, 1, s);
                }
            );
        }
    }
}
