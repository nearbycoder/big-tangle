using UnityEngine;

namespace BigTangle
{
    /// <summary>Mr. Worsted of Worsted & Sons. He has a grey car, an open suitcase and all the time in the world.</summary>
    public sealed class Worsted : MonoBehaviour
    {
        public static readonly Vector3 At = new(3.7f, 0, -41.4f),
            Case = new(2.45f, 0, -41.1f),
            Bell = new(1.45f, 0, -40.85f),
            CarAt = new(7.6f, 0, -45.4f);

        /// <summary>Where the marker points: the suitcase.</summary>
        public static Vector3 Spot => Case + Vector3.up * 1.0f;
        public Transform Car { get; private set; }
        public Transform Door { get; private set; }
        public Transform Money { get; private set; }
        public Transform Body => body;
        public Transform Head => head;
        public Transform Dome { get; private set; }
        public static Vector3 CaseTop => Case + Vector3.up * 0.98f;

        /// <summary>Where Pearl would sit: a velvet cushion under glass.</summary>
        public static Vector3 Cushion => Bell + Vector3.up * 0.87f;

        /// <summary>The ending moves him: what he looks at, how far he bows, how far the right arm is out.</summary>
        public Vector3? Gaze;
        public float Bow,
            Reach;
        public Light Beam;
        Transform body,
            head,
            armR,
            lid;
        Quaternion headRest,
            armRest;
        float hx,
            hy,
            nod,
            bow,
            reach,
            yaw;
        bool met;
        GameObject solid;

        public static Worsted Make(Transform parent)
        {
            var g = new GameObject("Worsted & Sons");
            g.transform.SetParent(parent, false);
            return g.AddComponent<Worsted>();
        }

        void Awake()
        {
            body = Lib.Make("worsted", transform).transform;
            yaw = -8;
            body.SetPositionAndRotation(At, Quaternion.Euler(0, yaw, 0));
            head = Lib.Part(body, "head");
            armR = Lib.Part(body, "arm_r");
            if (head)
                headRest = head.localRotation;
            if (armR)
                armRest = armR.localRotation;
            Car = Lib.Make("grey_car", transform).transform;
            Car.SetPositionAndRotation(CarAt, Quaternion.Euler(0, 4, 0));
            Door = Lib.Part(Car, "door");
            Beam = new GameObject("Headlights").AddComponent<Light>();
            Beam.transform.SetParent(Car, false);
            Beam.transform.localPosition = new Vector3(-2.5f, 0.85f, 0);
            Beam.transform.localRotation = Quaternion.Euler(6, -90, 0);
            Beam.type = LightType.Spot;
            Beam.spotAngle = 60;
            Beam.range = 16;
            Beam.intensity = 9;
            Beam.color = new Color(1, 0.92f, 0.72f);
            Beam.shadows = LightShadows.None;
            solid = new GameObject("Solid") { layer = Layers.Solid };
            solid.transform.SetParent(transform, false);
            void Box(Vector3 at, Vector3 size, float turn = 0)
            {
                var g = new GameObject("Box") { layer = Layers.Solid };
                g.transform.SetParent(solid.transform, false);
                g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
                g.AddComponent<BoxCollider>().size = size;
            }
            Box(CarAt + Vector3.up * 0.8f, new Vector3(5.1f, 1.6f, 1.9f), 4);
            Box(At + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.5f));
            Box(Case + Vector3.up * 0.5f, new Vector3(0.85f, 1.0f, 0.6f), -8);
            Money = Suitcase();
            Money.SetParent(transform, false);
            Money.SetPositionAndRotation(Case, Quaternion.Euler(0, -8, 0));
            Glasses();
            var glow = new GameObject("Money light").AddComponent<Light>();
            glow.transform.SetParent(Money, false);
            glow.transform.localPosition = new Vector3(0, 1.55f, 0.35f);
            glow.color = new Color(1, 0.86f, 0.6f);
            glow.range = 3.6f;
            glow.intensity = 1.5f;
            glow.shadows = LightShadows.None;
            var use = Interactable.On(
                Money.gameObject,
                new Vector3(0, 1.0f, 0),
                () => Cocoon.I.Now == Cocoon.Step.Held && Hands.I.carried && Hands.I.carried.pearl ? "Sell Pearl" : null,
                () => Ending.I.Play("sold"),
                2.8f,
                1.2f
            );
            use.Size = 0.7f;
            sale = use;
        }

        Interactable sale;

        /// <summary>A leather suitcase full of money on a folding stand. One million looks smaller than you would think.</summary>
        Transform Suitcase()
        {
            Color hide = EndingKit.Hex("#6C4330"),
                edge = EndingKit.Hex("#4A2A22"),
                lining = EndingKit.Hex("#8B4C86"),
                brass = EndingKit.Hex("#D9A441"),
                note = EndingKit.Hex("#7FAE7A"),
                note2 = EndingKit.Hex("#A9C997"),
                band = EndingKit.Hex("#F6E2B8"),
                iron = EndingKit.Hex("#5C6670");
            const float h = 0.80f,
                w = 0.78f,
                d = 0.50f,
                t = 0.15f;
            var k = new EndingKit();
            foreach (var z in new[] { -0.2f, 0.2f })
            {
                k.Rod(new Vector3(-0.34f, 0, z), new Vector3(0.34f, h, z * 0.9f), 0.014f, iron);
                k.Rod(new Vector3(0.34f, 0, z), new Vector3(-0.34f, h, z * 0.9f), 0.014f, iron);
            }
            foreach (var x in new[] { -0.34f, 0.34f })
                k.Rod(new Vector3(x, h, -0.24f), new Vector3(x, h, 0.24f), 0.016f, iron);
            void Tray(EndingKit q, float high)
            {
                q.Box(new Vector3(0, 0.012f, 0), new Vector3(w, 0.024f, d), hide);
                q.Box(new Vector3(0, high / 2, d / 2 - 0.012f), new Vector3(w, high, 0.024f), hide);
                q.Box(new Vector3(0, high / 2, -d / 2 + 0.012f), new Vector3(w, high, 0.024f), hide);
                q.Box(new Vector3(w / 2 - 0.012f, high / 2, 0), new Vector3(0.024f, high, d), hide);
                q.Box(new Vector3(-w / 2 + 0.012f, high / 2, 0), new Vector3(0.024f, high, d), hide);
                q.Box(new Vector3(0, 0.030f, 0), new Vector3(w - 0.05f, 0.012f, d - 0.05f), lining, EndingKit.Wool, 0.004f);
                foreach (var x in new[] { -1, 1 })
                foreach (var z in new[] { -1, 1 })
                    q.Box(
                        new Vector3(x * (w / 2 - 0.02f), high / 2, z * (d / 2 - 0.02f)),
                        new Vector3(0.06f, high + 0.01f, 0.06f),
                        edge,
                        EndingKit.Paint,
                        0.012f
                    );
            }
            k.At = Matrix4x4.Translate(Vector3.up * h);
            Tray(k, t);
            var rnd = new System.Random(7);
            for (int i = 0; i < 6; i++)
            for (int j = 0; j < 3; j++)
            {
                var p = new Vector3((i - 2.5f) * 0.118f, 0.105f + (float)rnd.NextDouble() * 0.028f, (j - 1) * 0.148f);
                var turn = Quaternion.Euler(0, (float)rnd.NextDouble() * 10 - 5, 0);
                k.Box(p, new Vector3(0.100f, 0.085f, 0.138f), (i + j) % 2 == 0 ? note : note2, EndingKit.Paint, 0.006f, 0.02f, turn);
                k.Box(p + Vector3.up * 0.001f, new Vector3(0.104f, 0.087f, 0.034f), band, EndingKit.Paint, 0.004f, 0.03f, turn);
            }
            foreach (var x in new[] { -0.2f, 0.2f })
                k.Box(new Vector3(x, t - 0.03f, d / 2 + 0.008f), new Vector3(0.07f, 0.05f, 0.02f), brass, EndingKit.Metal, 0.006f);
            var root = k.Object("Suitcase", transform).transform;
            var l = new EndingKit();
            l.At = Matrix4x4.Translate(new Vector3(0, 0, d / 2));
            Tray(l, 0.09f);
            lid = l.Object("Lid", root).transform;
            lid.localPosition = new Vector3(0, h + t, -d / 2);
            lid.localRotation = Quaternion.Euler(-104, 0, 0);
            return root;
        }

        /// <summary>A glass dome, a velvet cushion and a brass plate that already says "1 (one) moth".</summary>
        void Glasses()
        {
            Color brass = EndingKit.Hex("#D9A441"),
                iron = EndingKit.Hex("#5C6670"),
                velvet = EndingKit.Hex("#5E2C50"),
                wood = EndingKit.Hex("#3C2630");
            var k = new EndingKit();
            for (int i = 0; i < 3; i++)
            {
                var a = i * 2.094f + 0.4f;
                k.Rod(new Vector3(Mathf.Cos(a) * 0.24f, 0, Mathf.Sin(a) * 0.24f), new Vector3(Mathf.Cos(a) * 0.05f, 0.76f, Mathf.Sin(a) * 0.05f), 0.013f, iron);
            }
            k.Round(
                Vector3.up * 0.755f,
                new[] { (0f, 0f), (0.21f, 0f), (0.22f, 0.012f), (0.22f, 0.035f), (0.20f, 0.05f), (0f, 0.05f) },
                wood,
                EndingKit.Wood,
                0,
                24
            );
            k.Round(
                Vector3.up * 0.80f,
                new[] { (0f, 0f), (0.13f, 0f), (0.155f, 0.02f), (0.15f, 0.045f), (0.10f, 0.062f), (0f, 0.052f) },
                velvet,
                EndingKit.Wool,
                0,
                20
            );
            k.Box(new Vector3(0, 0.78f, 0.222f), new Vector3(0.12f, 0.026f, 0.006f), brass, EndingKit.Metal, 0.002f);
            var root = k.Object("Glass dome", transform).transform;
            root.SetPositionAndRotation(Bell, Quaternion.Euler(0, 6, 0));
            var g = new GameObject("Glass") { layer = Layers.Fx };
            Dome = g.transform;
            Dome.SetParent(root, false);
            Dome.localPosition = new Vector3(-0.34f, 0.80f - 0.80f, 0.02f);
            var m = new EndingKit();
            m.Round(
                Vector3.zero,
                new[] { (0.175f, 0f), (0.178f, 0.10f), (0.178f, 0.24f), (0.165f, 0.32f), (0.13f, 0.38f), (0.07f, 0.415f), (0f, 0.425f) },
                Color.white,
                EndingKit.Glass,
                0,
                28
            );
            g.AddComponent<MeshFilter>().sharedMesh = m.Make("Glass");
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = EndingKit.Silk(5, new Color(0.85f, 0.95f, 1), 0.5f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var knob = new EndingKit();
            knob.Ball(Vector3.up * 0.44f, 0.022f, brass, EndingKit.Metal);
            knob.Round(Vector3.zero, new[] { (0.182f, 0f), (0.184f, 0.012f), (0.180f, 0.016f) }, brass, EndingKit.Metal, 0, 28);
            knob.Object("Knob", Dome);
        }

        /// <summary>0 = wide open, 1 = shut.</summary>
        public float Lid
        {
            set
            {
                if (lid)
                    lid.localRotation = Quaternion.Euler(Mathf.Lerp(-104, 180, value), 0, 0);
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f),
                time = Time.time;
            if (dt <= 0 || !body)
                return;
            var eye = Player.I.Cam.transform.position;
            float far = (eye - At).magnitude;
            var l = body.InverseTransformPoint(Gaze ?? (far < 22 ? eye : Case + new Vector3(0, 1.2f, 5))) - Vector3.up * 1.6f;
            float y = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, -68, 68),
                x = Mathf.Clamp(-Mathf.Atan2(l.y, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg, -30, 34);
            if (Game.Playing && far < 5.5f && !met)
            {
                met = true;
                nod = 1;
                Sfx.Play("worsted_blip", At + Vector3.up * 1.6f, 0.4f);
            }
            nod = Mathf.MoveTowards(nod, 0, dt * 0.8f);
            bool selling = sale && Interactable.Current == sale;
            float p = selling ? Interactable.Progress : 0;
            if (selling && Pearl.I && Game.Playing)
            {
                Pearl.I.Fear = Mathf.Lerp(0.35f, 1, p);
                Pearl.I.Gaze =
                    p > 0.1f ? null
                    : head ? head.position
                    : null;
            }
            else if (Pearl.I && Game.Playing && !Tower.Climbing)
                Pearl.I.Fear = Mathf.MoveTowards(Pearl.I.Fear, far < 4 ? 0.25f : 0, dt);
            hy = Mathf.Lerp(hy, y, EndingKit.Follow(2.4f, dt));
            hx = Mathf.Lerp(hx, x + Mathf.Sin(nod * Mathf.PI) * 14, EndingKit.Follow(5, dt));
            bow = Mathf.Lerp(bow, Bow + p * 0.35f, EndingKit.Follow(3, dt));
            reach = Mathf.Lerp(reach, Mathf.Max(Reach, far < 5.5f && Game.Playing ? 0.45f + p * 0.4f : 0), EndingKit.Follow(3, dt));
            if (head)
                head.localRotation = headRest * Quaternion.Euler(hx - bow * 12, hy, 0);
            if (armR)
                armR.localRotation = armRest * Quaternion.Euler(-reach * 62, 0, reach * 10);
            body.localRotation = Quaternion.Euler(bow * 16 + Mathf.Sin(time * 1.1f) * 0.25f, yaw, 0);
        }
    }
}
