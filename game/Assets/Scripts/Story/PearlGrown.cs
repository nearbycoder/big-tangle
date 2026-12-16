using UnityEngine;

namespace BigTangle
{
    /// <summary>Nine metres of silk and light. Slow wings, a long body that follows, and the same two feathers.</summary>
    public sealed class PearlGrown : MonoBehaviour
    {
        /// <summary>0 = the wings are still folded above her, 1 = open. Beat: how strongly they work. Shine: how brightly they glow.</summary>
        public float Open = 1,
            Beat = 1,
            Shine = 1,
            Rate = 1;
        Transform body;
        readonly Transform[] wing = new Transform[2],
            lower = new Transform[2],
            ant = new Transform[2];
        readonly Quaternion[] antRest = new Quaternion[2];
        Material silk;
        Light glow;
        float phase;
        Vector3 last,
            speed;
        bool known;
        static readonly int Glow = Shader.PropertyToID("_Glow");
        public float Phase => phase;
        public Vector3 Face => transform.TransformPoint(0, 0.1f, 0.9f);

        public static PearlGrown Make(Transform parent)
        {
            var g = Lib.Make("pearl_grown", parent);
            g.name = "Pearl, grown";
            return g.AddComponent<PearlGrown>();
        }

        void Awake()
        {
            Transform P(string n) => Lib.Part(transform, n);
            body = P("body") ?? transform;
            silk = EndingKit.Silk(2, Color.white, 1);
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = silk;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            for (int i = 0; i < 2; i++)
            {
                var s = i == 0 ? "_l" : "_r";
                wing[i] = P("wing" + s);
                lower[i] = P("lower" + s);
                ant[i] = P("ant" + s);
                if (ant[i])
                    antRest[i] = ant[i].localRotation;
            }
            glow = new GameObject("Pearl's light").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, -1.2f, 0.4f);
            glow.color = new Color(1, 0.84f, 0.62f);
            glow.range = 30;
            glow.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            if (silk)
                Destroy(silk);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            phase += dt * 2.5f * Rate;
            var at = transform.position;
            if (known)
                speed = Vector3.Lerp(speed, (at - last) / dt, EndingKit.Follow(4, dt));
            last = at;
            known = true;
            float lift = Mathf.Sin(phase),
                late = Mathf.Sin(phase - 0.75f),
                shut = (1 - Open) * 74; // the hind wings follow a little later, the body answers
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                if (wing[i])
                    wing[i].localRotation = Quaternion.Euler(Mathf.Cos(phase) * 7 * Beat, 0, s * (lift * 30 * Beat + 7 + shut));
                if (lower[i])
                    lower[i].localRotation = Quaternion.Euler(Mathf.Cos(phase - 0.75f) * 6 * Beat, 0, s * (late * 23 * Beat + 4 + shut * 0.95f));
                if (ant[i])
                    ant[i].localRotation =
                        antRest[i]
                        * Quaternion.Euler(
                            -Mathf.Clamp(speed.magnitude, 0, 14) * 0.9f + Mathf.Sin(phase * 0.5f + i) * 4,
                            0,
                            s * Mathf.Sin(phase * 0.7f + i) * 3
                        );
            }
            body.localPosition = Vector3.up * (-lift * 0.28f * Beat);
            body.localRotation = Quaternion.Euler(Mathf.Cos(phase) * 3 * Beat, 0, 0);
            silk.SetFloat(Glow, Shine * (0.9f + 0.1f * lift));
            glow.intensity = 11 * Shine;
            glow.enabled = Shine > 0.02f;
        }
    }
}
