using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All art by name. Filled by the editor (Tools > Big Tangle > Rebuild), loaded from Resources.</summary>
    public sealed class Lib : ScriptableObject
    {
        [Serializable]
        public struct Model
        {
            public string name;
            public GameObject prefab;
        }

        public List<Model> models = new();
        public Material prop,
            view,
            yarn,
            twine,
            strand,
            fray,
            chalk,
            loose,
            clew,
            glow,
            fluff,
            puff,
            spark,
            silk,
            sky,
            ground,
            cone,
            outline,
            beam,
            wind;
        static Lib me;
        readonly Dictionary<string, GameObject> map = new();
        public static Lib I
        {
            get
            {
                if (me == null)
                {
                    me = Resources.Load<Lib>("Lib");
                    me.map.Clear();
                    foreach (var m in me.models)
                        if (m.prefab)
                            me.map[m.name] = m.prefab;
                }
                return me;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => me = null;

        public static GameObject Prefab(string name)
        {
            if (I.map.TryGetValue(name, out var p))
                return p;
            Debug.LogWarning("No model called " + name);
            return null;
        }

        public static bool Has(string name) => I.map.ContainsKey(name);

        /// <summary>A copy of a model in the scene. Never null: a missing model becomes a small pink cube so that the game keeps running.</summary>
        public static GameObject Make(string name, Transform parent = null, Material mat = null)
        {
            var p = Prefab(name);
            GameObject g;
            if (p)
                g = Instantiate(p, parent, false);
            else
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(parent, false);
                g.transform.localScale = Vector3.one * 0.3f;
            }
            g.name = name;
            if (mat)
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = mat;
            return g;
        }

        /// <summary>The first mesh of a model, for instancing.</summary>
        public static Mesh MeshOf(string name)
        {
            var p = Prefab(name);
            var f = p ? p.GetComponentInChildren<MeshFilter>() : null;
            return f ? f.sharedMesh : null;
        }

        /// <summary>Finds a Part of a model by its name, however deep.</summary>
        public static Transform Part(Transform root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform c in root)
            {
                var r = Part(c, name);
                if (r)
                    return r;
            }
            return null;
        }
    }
}
