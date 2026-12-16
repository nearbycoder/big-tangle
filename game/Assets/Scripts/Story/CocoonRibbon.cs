using UnityEngine;

namespace BigTangle
{
    /// <summary>A ribbon of light. Put world points into At (and Wide 0..1 for the taper), then Lay it every frame.</summary>
    public sealed class SilkRibbon
    {
        public readonly Vector3[] At;
        public readonly float[] Wide;
        public readonly GameObject Go;
        public float Width,
            Show = 1;
        readonly Vector3[] v;
        readonly Vector2[] uv;
        readonly Color[] col;
        readonly Mesh mesh;
        readonly Material mat;
        readonly Color tint;
        static readonly int ShowId = Shader.PropertyToID("_Show"),
            GlowId = Shader.PropertyToID("_Glow");

        public SilkRibbon(string name, int points, float width, Color c, Transform parent, float glow = 1.5f, float flow = 1)
        {
            At = new Vector3[points];
            Wide = new float[points];
            v = new Vector3[points * 2];
            uv = new Vector2[points * 2];
            col = new Color[points * 2];
            Width = width;
            tint = c;
            var t = new int[(points - 1) * 6];
            for (int i = 0; i < points; i++)
            {
                Wide[i] = Mathf.Clamp01(Mathf.Sin(Mathf.PI * i / (points - 1f)) * 3.5f);
                if (i == points - 1)
                    break;
                int a = i * 2,
                    k = i * 6;
                t[k] = a;
                t[k + 1] = a + 2;
                t[k + 2] = a + 1;
                t[k + 3] = a + 1;
                t[k + 4] = a + 2;
                t[k + 5] = a + 3;
            }
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.colors = col;
            mesh.triangles = t;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400);
            mat = EndingKit.Silk(0, Color.white, glow);
            mat.SetFloat("_Flow", flow);
            Go = new GameObject(name) { layer = Layers.Fx };
            Go.transform.SetParent(parent, false);
            Go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = Go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public float Glow
        {
            set => mat.SetFloat(GlowId, value);
        }

        /// <summary>Builds the strip. It turns around itself a little, so that it glints; run moves the light along it.</summary>
        public void Lay(Vector3 eye, float run = 0, float turn = 1)
        {
            Go.SetActive(Show > 0.004f);
            if (Show <= 0.004f)
                return;
            float along = run;
            int n = At.Length;
            var time = Time.time;
            for (int i = 0; i < n; i++)
            {
                var d = At[Mathf.Min(i + 1, n - 1)] - At[Mathf.Max(i - 1, 0)];
                var side = Vector3.Cross(d, eye - At[i]);
                side = side.sqrMagnitude < 1e-8f ? Vector3.up : side.normalized;
                if (i > 0)
                    along += (At[i] - At[i - 1]).magnitude;
                var w = Width * 0.5f * Wide[i] * Mathf.Lerp(1, 0.62f + 0.38f * Mathf.Sin(along * 1.9f + time * 1.3f), turn);
                v[i * 2] = At[i] - side * w;
                v[i * 2 + 1] = At[i] + side * w;
                uv[i * 2] = new Vector2(-1, along);
                uv[i * 2 + 1] = new Vector2(1, along);
                var c = tint;
                c.a = Mathf.Clamp01(Wide[i] * 1.5f);
                col[i * 2] = col[i * 2 + 1] = c;
            }
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(col);
            mat.SetFloat(ShowId, Show);
        }

        public void Drop()
        {
            if (Go)
                Object.Destroy(Go);
            if (mesh)
                Object.Destroy(mesh);
            if (mat)
                Object.Destroy(mat);
        }
    }
}
