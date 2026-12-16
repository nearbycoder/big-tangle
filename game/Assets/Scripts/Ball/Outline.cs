using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace BigTangle
{
    /// <summary>
    /// The chalk line around the marked straps. It follows exactly what the eye sees of a strap: the visible strands are drawn once more as a flat mask, the mask is
    /// blurred, and the line runs where the blur has a certain height. It comes after everything solid and before the tools in the hand, so nothing but the hand covers it.
    /// </summary>
    sealed class Outline : ScriptableRenderPass
    {
        const int Most = 4;
        readonly List<StrapView> views = new(Most);
        readonly Material[] mask = new Material[Most];
        readonly Material line;
        readonly MaterialPropertyBlock slots = new();
        readonly Mesh patch;
        Camera cam;
        static readonly int FormId = Shader.PropertyToID("_Form"),
            NumberId = Shader.PropertyToID("_Number"),
            LineId = Shader.PropertyToID("_Line"),
            ShoveId = Shader.PropertyToID("_Shove"),
            WhatId = Shader.PropertyToID("_What"),
            PictureId = Shader.PropertyToID("_Picture"),
            SoftId = Shader.PropertyToID("_Soft"),
            StepId = Shader.PropertyToID("_Step"),
            AtId = Shader.PropertyToID("_At"),
            AlongId = Shader.PropertyToID("_Along"),
            AcrossId = Shader.PropertyToID("_Across"),
            CutId = Shader.PropertyToID("_Cut");

        /// <summary>A line is on the screen.</summary>
        public static bool Drawn { get; private set; }

        public Outline()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
            line = new Material(Lib.I.chalk) { name = "Chalk line" };
            for (int i = 0; i < Most; i++)
                mask[i] = new Material(Lib.I.chalk) { name = "Chalk mask" };
            patch = Patch();
            RenderPipelineManager.beginCameraRendering += Begin;
            Drawn = false;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            foreach (var m in mask)
                Object.Destroy(m);
            Object.Destroy(line);
            Object.Destroy(patch);
            Drawn = false;
        }

        /// <summary>A sheet from -1 to 1, the shader lays it over the wound.</summary>
        static Mesh Patch()
        {
            const int n = 8;
            var v = new Vector3[(n + 1) * 3];
            var tri = new int[n * 2 * 6];
            for (int i = 0, k = 0; i <= n; i++)
            for (int j = 0; j < 3; j++)
            {
                v[i * 3 + j] = new Vector3(i * 2f / n - 1, j - 1, 0);
                if (i == n || j == 2)
                    continue;
                int a = i * 3 + j;
                foreach (var t in new[] { a, a + 1, a + 3, a + 1, a + 4, a + 3 })
                    tri[k++] = t;
            }
            return new Mesh
            {
                name = "Chalk patch",
                vertices = v,
                triangles = tri,
            };
        }

        /// <summary>Forgets the straps of the last frame.</summary>
        public void Clear(Camera camera)
        {
            cam = camera;
            views.Clear();
            Drawn = false;
        }

        public void Add(StrapView v)
        {
            if (views.Count >= Most)
                return;
            var m = mask[views.Count];
            float show = v.Form.w;
            if (v.Marked == StrapView.Mark.Next)
                show *= 0.80f + 0.20f * Mathf.Sin(Time.time * 3);
            m.SetFloat(NumberId, v.S.id);
            m.SetVector(LineId, new Vector4(0, 0, 2 / v.S.len, 0));
            m.SetVector(ShoveId, v.ShoveNow);
            m.SetVector(FormId, v.Form);
            m.SetVector(WhatId, v.Marked == StrapView.Mark.Pull ? new Vector4(0, show, 0, 0) : new Vector4(show, 0, 0, 0));
            var s = v.S;
            m.SetVector(AtId, new Vector4(s.at.x, s.at.y, s.at.z, s.lift));
            m.SetVector(AlongId, new Vector4(s.along.x, s.along.y, s.along.z, s.len * 0.5f));
            m.SetVector(AcrossId, new Vector4(s.across.x, s.across.y, s.across.z, s.wid * 0.5f));
            m.SetVector(CutId, new Vector4(s.cutV, 0.5f, 0, 0));
            views.Add(v);
            Drawn = true;
        }

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (views.Count > 0 && camera == cam)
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
                        for (int i = 0; i < j.me.views.Count; i++)
                        {
                            var v = j.me.views[i];
                            c.cmd.DrawMesh(v.Mesh, v.Place, j.me.mask[i], 0, 0);
                            if (v.S.begun && !v.S.cut)
                                c.cmd.DrawMesh(j.me.patch, v.Place, j.me.mask[i], 0, 3);
                        }
                    }
                );
            }
            Full(graph, seen, default, half, new Vector4(1f / size.width, 0, 1f / size.width, 1f / size.height), 1);
            Full(graph, half, default, soft, new Vector4(0, 1f / size.height, 1f / size.width, 1f / size.height), 1);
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
