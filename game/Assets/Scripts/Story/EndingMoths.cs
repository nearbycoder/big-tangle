using UnityEngine;

namespace BigTangle
{
    /// <summary>They never wanted the yarn. Quiet moths that circle the ball on the last night, and later whoever they came for.</summary>
    public sealed class EndingMoths : MonoBehaviour
    {
        sealed class One
        {
            public Transform t,
                l,
                r;
            public Vector3 p,
                v;
            public float a,
                h,
                rad,
                s,
                beat;
            public Quaternion lr,
                rr;
        }

        One[] all;
        Material pale;

        void OnDestroy() => Destroy(pale);

        /// <summary>The middle of the circle, its size, from which to which height they spread, and how fast they follow.</summary>
        public Vector3 Centre = new(0, 0, 0);
        public float Radius = 13.5f,
            Low = 5,
            High = 18,
            Pace = 0.34f,
            Haste = 1.4f,
            Size = 1.3f,
            Spread = 1;

        public static EndingMoths Make(Transform parent, int n)
        {
            var g = new GameObject("Moths on the last night");
            g.transform.SetParent(parent, false);
            var m = g.AddComponent<EndingMoths>();
            m.Fill(n);
            return m;
        }

        void Fill(int n)
        {
            all = new One[n];
            pale = new Material(Lib.I.prop);
            pale.SetColor("_Tint", new Color(1.25f, 1.2f, 1.1f));
            pale.SetFloat("_Lift", 0.8f);
            for (int i = 0; i < n; i++)
            {
                var g = Lib.Make("moth", transform);
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterial = pale;
                }
                var o = all[i] = new One
                {
                    t = g.transform,
                    l = Lib.Part(g.transform, "wing_l"),
                    r = Lib.Part(g.transform, "wing_r"),
                    a = i * 2.4f,
                    h = (i * 0.618f) % 1,
                    rad = 0.82f + (i * 0.37f) % 0.4f,
                    s = Random.Range(0.8f, 1.25f),
                    beat = Random.value * 6,
                };
                if (o.l)
                    o.lr = o.l.localRotation;
                if (o.r)
                    o.rr = o.r.localRotation;
                o.p = Goal(o);
            }
        }

        Vector3 Goal(One o)
        {
            float r = Radius * Mathf.Lerp(1, o.rad, Spread);
            return Centre
                + new Vector3(Mathf.Cos(o.a) * r, Mathf.Lerp(Low, High, o.h) + Mathf.Sin(o.a * 2 + o.h * 9) * 0.06f * (High - Low), Mathf.Sin(o.a) * r);
        }

        /// <summary>Puts them where they belong at once (for a cut).</summary>
        public void Snap()
        {
            foreach (var o in all)
            {
                o.p = Goal(o);
                o.v = Vector3.zero;
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f),
                time = Time.time;
            if (dt <= 0)
                return;
            foreach (var o in all)
            {
                o.a += dt * Pace * (0.8f + o.h * 0.4f);
                var to =
                    Goal(o)
                    + new Vector3(Mathf.Sin(time * 2.3f + o.h * 40), Mathf.Sin(time * 3.1f + o.h * 70) * 0.8f, Mathf.Cos(time * 2.7f + o.h * 50))
                        * (0.35f * Spread);
                var want = (to - o.p) * Haste;
                o.v = Vector3.Lerp(o.v, Vector3.ClampMagnitude(want, 16), EndingKit.Follow(3.5f, dt));
                o.p += o.v * dt;
                o.beat += dt * (20 + o.v.magnitude * 1.5f);
                var f = new Vector3(o.v.x, o.v.y * 0.5f, o.v.z);
                if (f.sqrMagnitude > 0.05f)
                    o.t.rotation = Quaternion.Slerp(o.t.rotation, Quaternion.LookRotation(f, Vector3.up), EndingKit.Follow(5, dt));
                o.t.position = o.p + Vector3.up * (Mathf.Sin(o.beat) * -0.035f);
                o.t.localScale = Vector3.one * (Size * o.s);
                float w = Mathf.Sin(o.beat) * 52 + 10;
                if (o.l)
                    o.l.localRotation = o.lr * Quaternion.Euler(0, 0, -w);
                if (o.r)
                    o.r.localRotation = o.rr * Quaternion.Euler(0, 0, w);
            }
            if (all.Length > 0)
                Sfx.Loop("moth_loop", 0.10f, 0.8f, all[0].p, 30);
        }
    }
}
