using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The sleeve behind a glove. The models end in a short stub that points wherever the hand points; here it is replaced by a long one that always
    /// comes from the elbow, out of the picture, and bends at the wrist.
    /// </summary>
    public sealed class Sleeve : MonoBehaviour
    {
        /// <summary>Where the elbow is in front of the eye: just outside of the picture, and not so near that the sleeve would fill it. It goes along with the hand to the side.</summary>
        static readonly Vector3 Elbow = new(0.56f, -0.50f, 0.27f);
        static readonly (float z, float r)[] Cut =
        {
            (-0.030f, 0.0250f),
            (-0.012f, 0.0380f),
            (0.008f, 0.0425f),
            (0.032f, 0.0475f),
            (0.054f, 0.0520f),
            (0.076f, 0.0495f),
            (0.104f, 0.0555f),
            (0.150f, 0.0560f),
            (0.240f, 0.0620f),
            (0.480f, 0.0720f),
            (1.000f, 0.0820f),
        };
        Transform hand,
            eye;
        Vector3 socket,
            way;

        /// <summary>Which way the cuff of the glove points, in the world: an arm that lies there does not bend the wrist.</summary>
        public Vector3 Way => hand.TransformDirection(way);
        float side;

        /// <summary>Gives every hand of this tool a sleeve, once.</summary>
        public static void Dress(Transform tool)
        {
            if (tool.GetComponentInChildren<Sleeve>(true))
                return;
            foreach (var n in new[] { "hand_r", "hand_l" })
            {
                var h = Lib.Part(tool, n);
                var f = h ? h.GetComponentInChildren<MeshFilter>(true) : null;
                if (f)
                    Sew(tool, f, n == "hand_l" ? -1 : 1);
            }
        }

        static void Sew(Transform tool, MeshFilter f, float side)
        {
            var m = f.mesh;
            var v = m.vertices;
            var c = m.colors32;
            var tri = m.triangles;
            if (c.Length != v.Length)
                return;
            // the stub is the only thing on a hand that is more blue than red; the knitted cuff is cream
            Vector3 stub = default,
                cuff = default,
                palm = default;
            int ns = 0,
                nc = 0;
            for (int i = 0; i < v.Length; i++)
                if (c[i].b > c[i].r + 12)
                {
                    stub += v[i];
                    ns++;
                }
                else if (c[i].b > 150)
                {
                    cuff += v[i];
                    nc++;
                }
                else
                    palm += v[i];
            if (ns == 0 || nc == 0)
                return;
            var way = (stub / ns - cuff / nc).normalized;
            cuff /= nc;
            palm /= Mathf.Max(1, v.Length - ns - nc);
            float from = float.MaxValue;
            Color32 cloth = default,
                band = default;
            float light = 0;
            var keep = new List<int>(tri.Length);
            for (int i = 0; i < v.Length; i++)
                if (c[i].b > c[i].r + 12)
                {
                    from = Mathf.Min(from, Vector3.Dot(v[i] - cuff, way));
                    if (c[i].r > light)
                    {
                        light = c[i].r;
                        band = c[i];
                    }
                    if (cloth.a == 0 || c[i].r < cloth.r)
                        cloth = c[i];
                }
            for (int i = 0; i < tri.Length; i += 3)
                if (c[tri[i]].b <= c[tri[i]].r + 12)
                {
                    keep.Add(tri[i]);
                    keep.Add(tri[i + 1]);
                    keep.Add(tri[i + 2]);
                }
            m.SetTriangles(keep, 0);
            var g = new GameObject("Sleeve");
            g.transform.SetParent(tool, false);
            g.AddComponent<MeshFilter>().sharedMesh = Cloth(cloth, band);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.view;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var s = g.AddComponent<Sleeve>();
            s.hand = f.transform;
            s.eye = Player.I.Cam.transform;
            s.socket = cuff + way * from;
            s.way = ((cuff - palm).normalized + way).normalized;
            s.side = side;
        }

        /// <summary>Where the elbow is when the hand is here, both as the camera sees them.</summary>
        public static Vector3 Arm(Vector3 here, float side) => new(Mathf.Lerp(Elbow.x * side, here.x + 0.14f * side, 0.6f), Elbow.y, Elbow.z);

        /// <summary>After the hands have moved.</summary>
        void LateUpdate()
        {
            var at = hand.TransformPoint(socket);
            var to = eye.TransformPoint(Arm(eye.InverseTransformPoint(at), side)) - at;
            transform.SetPositionAndRotation(at, Quaternion.LookRotation(to, eye.up));
        }

        static Mesh Cloth(Color32 cloth, Color32 band)
        {
            const int seg = 12;
            int rows = Cut.Length;
            var v = new Vector3[rows * (seg + 1)];
            var c = new Color32[v.Length];
            var uv = new Vector2[v.Length];
            var fx = new Vector2[v.Length];
            var tri = new int[(rows - 1) * seg * 6];
            int k = 0;
            for (int j = 0; j < rows; j++)
            for (int i = 0; i <= seg; i++)
            {
                int n = j * (seg + 1) + i;
                float a = i * Mathf.PI * 2 / seg;
                v[n] = new Vector3(Mathf.Cos(a) * Cut[j].r, Mathf.Sin(a) * Cut[j].r, Cut[j].z);
                c[n] = j is 4 or 5 ? band : cloth;
                c[n].a = (byte)(j < 2 ? 120 : 235);
                uv[n] = new Vector2(a * 0.052f, Cut[j].z);
                fx[n] = new Vector2(0, 2.5f / 8); // knitted, see Prop.hlsl
                if (j == rows - 1 || i == seg)
                    continue;
                tri[k++] = n;
                tri[k++] = n + 1;
                tri[k++] = n + seg + 1;
                tri[k++] = n + 1;
                tri[k++] = n + seg + 2;
                tri[k++] = n + seg + 1;
            }
            var m = new Mesh
            {
                name = "Sleeve",
                vertices = v,
                colors32 = c,
                uv = uv,
                uv2 = fx,
                triangles = tri,
            };
            m.RecalculateNormals();
            return m;
        }
    }
}
