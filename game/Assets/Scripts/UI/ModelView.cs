using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>
    /// A model from the Lib (or one of the Goods) on a panel, turning slowly, cut out like a sticker. new ModelView("cat") { Tint = colour }, give it a size and add it to any element.
    /// All views on the screen share one picture and one camera. A view that leaves the panel stops and costs nothing.
    /// </summary>
    public sealed class ModelView : VisualElement
    {
        /// <summary>Degrees. Yaw 0 looks at the front. Spin is degrees per second, 0 stands still.</summary>
        public float Yaw,
            Spin = 26;
        public Vector3 Tilt;

        /// <summary>Degrees the top leans to the viewer, to look into a bowl or onto a plate.</summary>
        public float Lean;

        /// <summary>1 fills the element.</summary>
        public float Zoom = 1;

        /// <summary>Width of the dark rim in pixels, 0 for none.</summary>
        public float Rim = 3;

        /// <summary>Only the outline, for things nobody has found yet.</summary>
        public bool Dark
        {
            get => dark;
            set
            {
                if (dark == value)
                    return;
                dark = value;
                MarkDirtyRepaint();
            }
        }
        public Color Tint = Color.white;

        /// <summary>Parts that stay hidden: the gloves that hold a tool, closed eyes.</summary>
        public string[] Hide = { "hand_r", "hand_l", "fingers_r", "eyes_shut", "fill" };

        /// <summary>A hat, the part that wears it, and where on that part (height 0 finds the top by itself).</summary>
        public string Hat,
            Wear;
        public Vector3 HatAt = new(0, 0, 0.09f);
        public float HatTurn;

        /// <summary>Called every frame with the model and its age, to breathe, blink and wag.</summary>
        public Action<Transform, float> Pose;

        /// <summary>Builds the model instead of the Lib, for things that dress themselves.</summary>
        public Func<Transform, GameObject> Maker;
        public string Model { get; private set; }
        bool dark;
        internal Rect cell;
        internal Transform holder,
            spin,
            body;
        internal float age,
            turned;
        internal Bounds box;
        internal bool stale = true;

        public ModelView(string model = null)
        {
            pickingMode = PickingMode.Ignore;
            Model = model;
            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ => ModelStage.Add(this));
            RegisterCallback<DetachFromPanelEvent>(_ => ModelStage.Remove(this));
            RegisterCallback<GeometryChangedEvent>(_ => ModelStage.Changed());
        }

        /// <summary>Another model in the same place.</summary>
        public ModelView Show(string model)
        {
            if (model == Model && !stale)
                return this;
            Model = model;
            Refresh();
            return this;
        }

        /// <summary>Call after changing Tint, Hat, Hide or Tilt of a view that is already visible.</summary>
        public void Refresh()
        {
            stale = true;
            turned = 0;
            age = 0;
            ModelStage.Changed();
        }

        static readonly Vector2[] Round =
        {
            new(1, 0),
            new(0.7f, 0.7f),
            new(0, 1),
            new(-0.7f, 0.7f),
            new(-1, 0),
            new(-0.7f, -0.7f),
            new(0, -1),
            new(0.7f, -0.7f),
        };

        void Draw(MeshGenerationContext c)
        {
            var t = ModelStage.Picture;
            if (!t || cell.width <= 0 || Model == null)
                return;
            float w = layout.width,
                h = layout.height,
                u0 = cell.x,
                v0 = cell.y,
                u1 = cell.xMax,
                v1 = cell.yMax;
            int copies = dark || Rim <= 0 ? 2 : 2 + Round.Length;
            c.AllocateTempMesh(copies * 4, copies * 6, out var v, out var k);
            int n = 0;
            void Quad(Vector2 o, Color32 tint)
            {
                int a = n * 4,
                    b = n * 6;
                v[a] = V(o.x, o.y, u0, v1);
                v[a + 1] = V(o.x + w, o.y, u1, v1);
                v[a + 2] = V(o.x + w, o.y + h, u1, v0);
                v[a + 3] = V(o.x, o.y + h, u0, v0);
                k[b] = (ushort)a;
                k[b + 1] = (ushort)(a + 1);
                k[b + 2] = (ushort)(a + 2);
                k[b + 3] = (ushort)a;
                k[b + 4] = (ushort)(a + 2);
                k[b + 5] = (ushort)(a + 3);
                n++;
                Vertex V(float x, float y, float s, float q) =>
                    new()
                    {
                        position = new Vector3(x, y, Vertex.nearZ),
                        tint = tint,
                        uv = new Vector2(s, q),
                    };
            }
            var ink = new Color32(0, 0, 0, 255);
            Quad(new Vector2(Rim * 0.8f, Rim * 2.6f), new Color32(0, 0, 0, (byte)(dark ? 0 : 70)));
            if (copies > 2)
                foreach (var r in Round)
                    Quad(r * Rim, ink);
            Quad(Vector2.zero, dark ? new Color32(0, 0, 0, 205) : new Color32(255, 255, 255, 255));
            c.DrawMesh(v, k, t, TextureOptions.PremultipliedAlpha | TextureOptions.SkipDynamicAtlas);
        }
    }

    /// <summary>The little photo studio far below the town. One camera, one picture, its own light at every hour of the day.</summary>
    [DefaultExecutionOrder(60)]
    sealed class ModelStage : MonoBehaviour
    {
        const int Layer = 12;
        const float Unit = 400,
            Gap = 6;
        static readonly Vector3 Home = new(0, -400, 0);
        static ModelStage me;
        static readonly List<ModelView> views = new();
        static bool changed;
        public static RenderTexture Picture => me ? me.picture : null;
        RenderTexture picture;
        Camera cam;
        float idle;
        int tick;
        readonly UniversalRenderPipeline.SingleCameraRequest request = new();
        static readonly List<ModelView> order = new();
        static MaterialPropertyBlock block;
        static readonly List<Renderer> parts = new();
        static readonly int TintId = Shader.PropertyToID("_Tint"),
            Night = Shader.PropertyToID("_BT_Night"),
            Haze = Shader.PropertyToID("_BT_Haze");
        static readonly (int id, Vector4 to)[] Look =
        {
            G("_BT_AmbSky", 0.60f, 0.61f, 0.72f),
            G("_BT_AmbSide", 0.46f, 0.42f, 0.50f),
            G("_BT_AmbGround", 0.42f, 0.30f, 0.26f),
            G("_BT_SkyTop", 0.35f, 0.62f, 0.85f),
            G("_BT_SkyMid", 0.80f, 0.90f, 0.95f),
            G("_BT_SkyLow", 1.0f, 0.86f, 0.70f),
            G("_BT_SunColor", 1, 0.93f, 0.80f),
            (Shader.PropertyToID("_BT_SunDir"), new Vector4(-0.45f, 0.65f, -0.61f, 0)),
        };
        static readonly Vector4[] kept = new Vector4[8];

        static (int, Vector4) G(string n, float r, float g, float b) => (Shader.PropertyToID(n), new Color(r, g, b, 1).linear);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            me = null;
            views.Clear();
            order.Clear();
            changed = false;
            block = null;
        }

        public static void Changed() => changed = true;

        public static void Add(ModelView v)
        {
            if (!views.Contains(v))
                views.Add(v);
            v.stale = true;
            changed = true;
            if (!me && Game.I)
                Open();
        }

        public static void Remove(ModelView v)
        {
            views.Remove(v);
            if (v.holder)
                Destroy(v.holder.gameObject);
            v.holder = v.body = null;
            v.cell = default;
            changed = true;
        }

        static void Open()
        {
            var g = new GameObject("Photo studio");
            g.transform.SetParent(Game.I.transform, false);
            g.transform.position = Home;
            me = g.AddComponent<ModelStage>();
            var c = new GameObject("Camera");
            c.transform.SetParent(g.transform, false);
            me.cam = c.AddComponent<Camera>();
            me.cam.enabled = false;
            me.cam.orthographic = true;
            me.cam.clearFlags = CameraClearFlags.SolidColor;
            me.cam.backgroundColor = Color.clear;
            me.cam.cullingMask = 1 << Layer;
            me.cam.nearClipPlane = 0.1f;
            me.cam.farClipPlane = 18;
            me.cam.allowHDR = false;
            var d = c.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = false;
            d.renderShadows = false;
            d.requiresColorTexture = d.requiresDepthTexture = false;
            d.volumeLayerMask = 0;
            c.transform.SetLocalPositionAndRotation(Quaternion.Euler(13, 0, 0) * Vector3.back * 9, Quaternion.Euler(13, 0, 0));
            if (Camera.main)
                Camera.main.cullingMask &= ~(1 << Layer);
        }

        void OnDestroy()
        {
            if (picture)
            {
                picture.Release();
                Destroy(picture);
            }
            if (me == this)
                me = null;
        }

        /// <summary>After the panels have moved their things, before they are laid out: so the picture and the pieces cut out of it always belong together.</summary>
        void Update()
        {
            if (views.Count == 0)
            {
                if (picture && (idle += Time.unscaledDeltaTime) > 4)
                {
                    picture.Release();
                    Destroy(picture);
                    picture = null;
                }
                return;
            }
            idle = 0;
            bool now = changed;
            if (changed)
                Arrange();
            if (!picture)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (var v in views)
            {
                if (!v.body)
                    continue;
                v.age += dt;
                v.turned += v.Spin * dt;
                v.spin.localRotation = Quaternion.Euler(0, 180 + v.Yaw + v.turned, 0);
                v.Pose?.Invoke(v.body, v.age);
            }
            if (Game.Light && (++tick & 1) == 0 && !now)
                return;
            Shoot();
        }

        /// <summary>Gives every view its rectangle in the picture, biggest first, row by row.</summary>
        void Arrange()
        {
            changed = false;
            order.Clear();
            double from = Time.realtimeSinceStartupAsDouble;
            int built = 0; /* a page full of things is filled over a few frames */
            float want = 0.75f;
            foreach (var v in views)
            {
                if (!(v.layout.width > 4) || !(v.layout.height > 4))
                {
                    changed = true;
                    continue;
                }
                if (v.stale)
                {
                    if (built > 0 && Time.realtimeSinceStartupAsDouble - from > 0.006)
                        changed = true;
                    else
                    {
                        Model(v);
                        built++;
                    }
                }
                if (v.body || v.stale)
                    order.Add(v);
                want = Mathf.Max(want, v.scaledPixelsPerPoint * Mathf.Max(0.4f, v.worldBound.height / v.layout.height));
            }
            if (order.Count == 0)
                return;
            order.Sort((a, b) => b.layout.height.CompareTo(a.layout.height));
            int most = Game.Light ? 1024 : 2048;
            float s = Mathf.Clamp(want, 0.75f, Game.Light ? 1.1f : 2f),
                W = 0,
                H = 0;
            for (int tries = 0; tries < 12; tries++)
            {
                float wide = most / s,
                    x = Gap,
                    y = Gap,
                    row = 0;
                W = 0;
                bool over = false;
                foreach (var v in order)
                {
                    float w = v.layout.width,
                        h = v.layout.height;
                    if (x + w + Gap > wide && x > Gap)
                    {
                        x = Gap;
                        y += row + Gap;
                        row = 0;
                    }
                    if (w + 2 * Gap > wide)
                        over = true;
                    v.cell = new Rect(x, y, w, h);
                    x += w + Gap;
                    row = Mathf.Max(row, h);
                    W = Mathf.Max(W, x);
                }
                H = y + row + Gap;
                if (!over && H * s <= most)
                    break;
                s *= 0.86f;
            }
            int Size(float v) => Mathf.Clamp(Mathf.CeilToInt(v * s / 64) * 64, 64, most);
            int pw = Size(W),
                ph = Size(H);
            if (!picture || picture.width < pw || picture.height < ph || picture.width * picture.height > pw * ph * 3)
            {
                if (picture)
                {
                    picture.Release();
                    Destroy(picture);
                }
                picture = new RenderTexture(pw, ph, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Photo studio",
                    antiAliasing = Game.Light ? 2 : 4,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                picture.Create();
            }
            pw = picture.width;
            ph = picture.height;
            cam.orthographicSize = ph / s / Unit / 2;
            cam.aspect = pw / (float)ph;
            var t = cam.transform;
            foreach (var v in order)
            {
                if (!v.body)
                {
                    v.cell = default;
                    v.MarkDirtyRepaint();
                    continue;
                }
                var c = v.cell;
                v.holder.position = Home + t.right * ((c.center.x - pw / s / 2) / Unit) + t.up * ((ph / s / 2 - c.center.y) / Unit);
                var b = v.box;
                float wide = v.Spin != 0
                        ? 2 * Mathf.Sqrt(b.extents.x * b.extents.x + b.extents.z * b.extents.z) * 0.96f
                        : Mathf.Abs(Mathf.Cos(v.Yaw * Mathf.Deg2Rad)) * b.size.x + Mathf.Abs(Mathf.Sin(v.Yaw * Mathf.Deg2Rad)) * b.size.z,
                    lean = (13 + v.Lean) * Mathf.Deg2Rad,
                    high = b.size.y * Mathf.Cos(lean) + (v.Spin != 0 ? wide : Mathf.Max(b.size.x, b.size.z)) * Mathf.Sin(lean) * (v.Lean > 0 ? 0.92f : 0.71f);
                v.holder.localRotation = Quaternion.Euler(-v.Lean, 0, 0);
                float room = 2 * v.Rim + 4,
                    k = Mathf.Min((c.width - room) / Mathf.Max(wide, 0.01f), (c.height - room) / Mathf.Max(high, 0.01f)) / Unit * v.Zoom;
                v.holder.localScale = Vector3.one * k;
                v.cell = Rect.MinMaxRect(c.x * s / pw, 1 - c.yMax * s / ph, c.xMax * s / pw, 1 - c.y * s / ph);
                v.MarkDirtyRepaint();
            }
        }

        void Model(ModelView v)
        {
            v.stale = false;
            if (v.holder)
                Destroy(v.holder.gameObject);
            v.holder = v.body = null;
            if (string.IsNullOrEmpty(v.Model))
            {
                v.MarkDirtyRepaint();
                return;
            }
            v.holder = new GameObject(v.Model).transform;
            v.holder.SetParent(transform, false);
            v.spin = new GameObject("spin").transform;
            v.spin.SetParent(v.holder, false);
            var lean = new GameObject("lean").transform;
            lean.SetParent(v.spin, false);
            lean.localRotation = Quaternion.Euler(v.Tilt);
            var g =
                v.Maker != null ? v.Maker(lean)
                : Goods.Has(v.Model) ? Goods.Make(v.Model, lean)
                : Lib.Make(Lib.Has(v.Model) ? v.Model : "crate", lean);
            v.body = g.transform;
            foreach (var n in v.Hide)
            {
                var p = Lib.Part(v.body, n);
                if (p)
                    p.gameObject.SetActive(false);
            }
            block ??= new MaterialPropertyBlock();
            block.SetColor(TintId, v.Tint);
            g.GetComponentsInChildren(parts);
            foreach (var r in parts)
                if (v.Tint != Color.white)
                    r.SetPropertyBlock(block);
            var box = new Bounds();
            bool any = false;
            foreach (var r in parts)
            {
                if (!r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh)
                    continue;
                var m = v.spin.worldToLocalMatrix * r.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var q = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    if (!any)
                    {
                        box = new Bounds(q, Vector3.zero);
                        any = true;
                    }
                    else
                        box.Encapsulate(q);
                }
            }
            if (v.Hat != null && Lib.Has(v.Hat) && Lib.Part(v.body, v.Wear) is { } on)
            {
                var at = v.HatAt;
                if (at.y == 0 && on.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && f.sharedMesh.isReadable)
                    foreach (var q in f.sharedMesh.vertices)
                        if (Mathf.Abs(q.x) < 0.03f && Mathf.Abs(q.z - at.z) < 0.05f && q.y > at.y)
                            at.y = q.y; // the highest point of the head
                var h = Lib.Make(v.Hat, on);
                h.transform.localPosition = at - Vector3.up * 0.012f;
                h.transform.localRotation = Quaternion.Euler(-6, 0, v.HatTurn);
                box.Encapsulate(v.spin.InverseTransformPoint(on.TransformPoint(at + Vector3.up * 0.16f)));
            }
            foreach (var x in v.holder.GetComponentsInChildren<Transform>(true))
                x.gameObject.layer = Layer;
            foreach (var r in v.holder.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            v.box = box;
            lean.localPosition = -box.center;
        }

        /// <summary>Takes the picture. The sun and the sky of the town are borrowed for a moment and put back.</summary>
        void Shoot()
        {
            var sun = DayLight.Sun;
            if (!sun || GraphicsSettings.currentRenderPipeline == null)
                return;
            var st = sun.transform;
            var turn = st.rotation;
            var col = sun.color;
            var power = sun.intensity;
            float night = Shader.GetGlobalFloat(Night);
            var haze = Shader.GetGlobalVector(Haze);
            for (int i = 0; i < Look.Length; i++)
            {
                kept[i] = Shader.GetGlobalVector(Look[i].id);
                Shader.SetGlobalVector(Look[i].id, Look[i].to);
            }
            Shader.SetGlobalFloat(Night, 0.25f);
            Shader.SetGlobalVector(Haze, Vector4.zero);
            st.rotation = Quaternion.Euler(40, 36, 0);
            sun.color = new Color(1, 0.94f, 0.83f);
            sun.intensity = 3.1f;
            request.destination = picture;
            cam.targetTexture = picture;
            var pipe = UniversalRenderPipeline.asset;
            float scale = pipe ? pipe.renderScale : 1;
            if (pipe)
                pipe.renderScale = 1;
            RenderPipeline.SubmitRenderRequest(cam, request);
            if (pipe)
                pipe.renderScale = scale;
            st.rotation = turn;
            sun.color = col;
            sun.intensity = power;
            Shader.SetGlobalFloat(Night, night);
            Shader.SetGlobalVector(Haze, haze);
            for (int i = 0; i < Look.Length; i++)
                Shader.SetGlobalVector(Look[i].id, kept[i]);
        }
    }
}
