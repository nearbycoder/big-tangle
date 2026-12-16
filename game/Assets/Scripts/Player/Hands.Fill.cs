using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>What lies in a basket: little balls of what was gathered, the twine in the colours of the straps it comes from.</summary>
    public sealed partial class Hands
    {
        /// <summary>The balls on top of a basket. The model has them all in one mesh, each an island of its own: those take the colour of hose, cable or buttons. Where twine or wool lies, a real little ball sits on them.</summary>
        sealed class Heap
        {
            public Mesh mesh;
            public int[] ballOf; // for every corner
            public Color32[] dye,
                bare,
                paint; // of every ball
            public Vector4[] place; // of every ball: the middle and the radius, 0: that is only the ground below them
            public MeshRenderer[] clews;
            public int painted = -1; // what was in it then
            public float high = -1;
        }

        const int Shares = 40;
        readonly byte[] twines = new byte[Shares]; // of which kinds the twine in the basket is, share by share
        int share;
        Material pile;
        MaterialPropertyBlock who;
        static readonly int Who = Shader.PropertyToID("_Who");

        void OnDestroy() => Destroy(pile);

        /// <summary>So many more balls of this kind of twine are in the basket.</summary>
        void Remember(byte kind, int n)
        {
            int all = S.basket[(int)Mat.Twine];
            for (int i = Mathf.CeilToInt(Shares * n / (float)Mathf.Max(1, all)); i > 0; i--)
                twines[share++ * 7 % Shares] = kind;
            share %= Shares;
        }

        /// <summary>How full a basket looks, and with what.</summary>
        void Fill(Tool t, float full, float pop)
        {
            if (!t.fill)
                return;
            t.fill.gameObject.SetActive(full > 0.01f);
            float high = Mathf.Lerp(0.12f, 1, full) * (1 + pop * 0.05f);
            t.fill.localScale = new Vector3(1, high, 1);
            Dye(t);
            var h = t.heap;
            if (Mathf.Abs(high - h.high) < 0.001f)
                return;
            h.high = high;
            for (int b = 0; b < h.clews.Length; b++)
                if (h.clews[b])
                    h.clews[b].transform.localScale = new Vector3(1, 1 / high, 1) * h.place[b].w; // they stay round
        }

        /// <summary>Puts the balls into a basket. That takes a while, so it is done before anybody plays.</summary>
        void Pile(Tool t)
        {
            if (t.fill)
                Dye(t);
        }

        void Dye(Tool t)
        {
            int key = 17;
            foreach (var n in S.basket)
                key = (key * 31 + n) & 0xffffff;
            var h = t.heap ??= Sort(t.fill);
            if (key == h.painted || E.BasketCount == 0 && h.painted >= 0)
                return; // what is being tipped out still looks like what it was
            h.painted = key;
            int all = Mathf.Max(1, E.BasketCount);
            for (int b = 0; b < h.paint.Length; b++)
            {
                int at = (int)((b * 0.618034f % 1f) * all);
                int m = 0;
                while (m < 9 && (at -= S.basket[m]) >= 0)
                    m++;
                h.paint[b] = Loose.ColorOf((Mat)m, b);
                if (!h.clews[b])
                    continue;
                bool twine = Loose.Clewed((Mat)m, twines[b % Shares], b, out var it);
                h.clews[b].enabled = twine;
                who.SetVector(Who, it);
                h.clews[b].SetPropertyBlock(who);
            }
            for (int i = 0; i < h.dye.Length; i++)
            {
                var c = h.paint[h.ballOf[i]];
                c.a = h.bare[i].a;
                h.dye[i] = c;
            }
            h.mesh.colors32 = h.dye;
        }

        /// <summary>Finds out which corner of the mesh belongs to which ball, and lays a ball of twine over each of them.</summary>
        Heap Sort(Transform fill)
        {
            var f = fill.GetComponentInChildren<MeshFilter>(true);
            var h = new Heap { mesh = f.mesh };
            var v = h.mesh.vertices;
            var tri = h.mesh.triangles;
            var root = new int[v.Length];
            for (int i = 0; i < root.Length; i++)
                root[i] = i;
            int Find(int i)
            {
                while (root[i] != i)
                    i = root[i] = root[root[i]];
                return i;
            }
            var same = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var k = Vector3Int.RoundToInt(v[i] * 4000);
                if (same.TryGetValue(k, out var j))
                    root[Find(i)] = Find(j);
                else
                    same[k] = i;
            }
            for (int i = 0; i < tri.Length; i += 3)
            {
                root[Find(tri[i + 1])] = Find(tri[i]);
                root[Find(tri[i + 2])] = Find(tri[i]);
            }
            var names = new Dictionary<int, int>();
            var room = new List<Bounds>();
            h.ballOf = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var r = Find(i);
                if (!names.TryGetValue(r, out var n))
                {
                    names[r] = n = names.Count;
                    room.Add(new Bounds(v[i], Vector3.zero));
                }
                var b = room[n];
                b.Encapsulate(v[i]);
                room[n] = b;
                h.ballOf[i] = n;
            }
            h.bare = h.mesh.colors32;
            h.dye = new Color32[v.Length];
            h.paint = new Color32[names.Count];
            h.place = new Vector4[names.Count];
            h.clews = new MeshRenderer[names.Count];
            who ??= new MaterialPropertyBlock();
            if (!pile)
            { // in the hand things are drawn in front of everything, see Setup
                pile = new Material(Lib.I.clew) { name = "Clews in hand", renderQueue = Lib.I.view.renderQueue };
                pile.SetFloat("_Squeeze", Lib.I.view.GetFloat("_Squeeze"));
            }
            for (int i = 0; i < names.Count; i++)
            {
                var b = room[i];
                float r = (b.extents.x + b.extents.z) * 0.5f;
                if (r > 0.07f)
                    continue;
                h.place[i] = new Vector4(b.center.x, b.max.y - r, b.center.z, r * 1.12f);
                var g = new GameObject("Clew") { layer = f.gameObject.layer };
                g.transform.SetParent(f.transform, false);
                g.transform.localPosition = h.place[i];
                g.AddComponent<MeshFilter>().sharedMesh = Loose.I.Clews;
                var m = h.clews[i] = g.AddComponent<MeshRenderer>();
                m.sharedMaterial = pile;
                m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return h;
        }
    }
}
