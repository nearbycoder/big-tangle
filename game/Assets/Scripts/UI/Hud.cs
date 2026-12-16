using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>The size of the screen in interface units, how much of it is safe to use, and what kind of player sits in front of it.</summary>
    public static class HudFrame
    {
        /// <summary>Width and height of the whole stage, and the unsafe margins (notch, rounded corners).</summary>
        public static float W = 1600,
            H = 900,
            L,
            T,
            R,
            B;
        public static bool Touch,
            Big;

        /// <summary>The pilot pretends to have a notch: fractions of the screen, left, top, right, bottom.</summary>
        public static Vector4 Notch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            W = 1600;
            H = 900;
            L = T = R = B = 0;
            Touch = Big = false;
            Notch = default;
        }

        /// <summary>Looks at the screen again. True when something moved. Keeps the classes .touch and .big-text on the stage up to date.</summary>
        public static bool Refresh(VisualElement stage)
        {
            float w = stage.layout.width,
                h = stage.layout.height;
            if (!(w > 10))
                return false;
            var s = Screen.safeArea;
            float sw = Mathf.Max(1, Screen.width),
                sh = Mathf.Max(1, Screen.height);
            float l = (s.xMin / sw + Notch.x) * w,
                r = ((sw - s.xMax) / sw + Notch.z) * w,
                t = ((sh - s.yMax) / sh + Notch.y) * h,
                b = (s.yMin / sh + Notch.w) * h;
            bool touch = Controls.Device == Device.Touch,
                big = Game.Prefs.bigText;
            if (w == W && h == H && l == L && r == R && t == T && b == B && touch == Touch && big == Big)
                return false;
            W = w;
            H = h;
            L = Mathf.Max(0, l);
            R = Mathf.Max(0, r);
            T = Mathf.Max(0, t);
            B = Mathf.Max(0, b);
            Touch = touch;
            Big = big;
            stage.EnableInClassList("touch", touch);
            stage.EnableInClassList("big-text", big);
            return true;
        }

        /// <summary>A text size that listens to "big text" and to small screens.</summary>
        public static float Type(float size) => size * (Big ? 1.16f : 1) * (Touch ? 1.1f : 1);

        /// <summary>Where a point of the world is on the stage. False when it is behind the camera (then the direction still makes sense).</summary>
        public static bool Project(Vector3 world, out Vector2 at)
        {
            var c = Player.I && Player.I.Cam ? Player.I.Cam : Camera.main;
            if (!c)
            {
                at = default;
                return false;
            }
            var v = c.transform.InverseTransformPoint(world);
            float tan = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad),
                z = Mathf.Max(Mathf.Abs(v.z), 0.05f);
            at = new Vector2(W / 2 + v.x / (z * tan) * H / 2, H / 2 - v.y / (z * tan) * H / 2);
            return v.z > 0.05f;
        }
    }

    /// <summary>One thing on the screen while playing: the money tag, the clock, the basket...</summary>
    public abstract class HudPart
    {
        public VisualElement Root;
        protected static SaveData S => Game.I.Save;
        protected static Econ E => Game.I.Econ;

        /// <summary>Takes its place. Called whenever the size of the screen changes.</summary>
        public virtual void Fit() { }

        public abstract void Tick(float dt);

        public virtual void Dispose() { }

        /// <summary>The area it covers right now, or null while it shows nothing. The pilot checks that no two areas touch.</summary>
        public virtual Rect? Covers => null;

        protected static VisualElement Make(VisualElement parent, params string[] classes)
        {
            var v = Ui.Box(classes);
            v.pickingMode = PickingMode.Ignore;
            parent?.Add(v);
            return v;
        }

        protected static Label Say(VisualElement parent, float size, params string[] classes)
        {
            var l = Ui.Text("", classes);
            if (size > 0)
                l.style.fontSize = HudFrame.Type(size);
            parent?.Add(l);
            return l;
        }

        protected static void Place(VisualElement v, float? left = null, float? top = null, float? right = null, float? bottom = null)
        {
            static StyleLength At(float? x) => x.HasValue ? new StyleLength(x.Value) : new StyleLength(StyleKeyword.Auto);
            v.style.position = Position.Absolute;
            v.style.left = At(left);
            v.style.top = At(top);
            v.style.right = At(right);
            v.style.bottom = At(bottom);
        }

        protected static void Show(VisualElement v, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (v.style.display != d)
                v.style.display = d;
        }

        protected static void Scale(VisualElement v, float x, float y) => v.style.scale = new Scale(new Vector2(x, y));

        protected static void Turn(VisualElement v, float degrees) => v.style.rotate = new Rotate(Angle.Degrees(degrees));

        protected static void Shift(VisualElement v, float x, float y) => v.style.translate = new Translate(x, y);

        protected static void Moves(VisualElement v) => v.usageHints = UsageHints.DynamicTransform;

        protected static float Out(float t)
        {
            t = 1 - Mathf.Clamp01(t);
            return 1 - t * t * t;
        }

        protected static float Back(float t)
        {
            t = Mathf.Clamp01(t) - 1;
            return 1 + t * t * (2.7f * t + 1.7f);
        }

        /// <summary>Is the player in charge? Timers of the HUD stand still in a scene, but the HUD may be visible.</summary>
        protected static bool Live => Game.Playing && !Player.I.Frozen;
    }

    /// <summary>Everything on the screen while playing. Each thing is a HudPart of its own; this one sets the table.</summary>
    public sealed class Hud
    {
        public static Hud I { get; private set; }
        public readonly List<HudPart> Parts = new();
        readonly VisualElement layer;
        readonly HudBits bits;
        bool placed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        public Hud(VisualElement layer)
        {
            I = this;
            this.layer = layer;
            var stage = layer.parent ?? layer;
            HudFrame.Refresh(stage);
            Add(new HudGlow(layer));
            Add(new HudMarks(layer));
            Add(new HudAim(layer));
            Add(new HudBasket(layer));
            Add(new HudTension(layer));
            Add(new HudClock(layer));
            Add(new HudBelt(layer));
            var chore = new HudChore(layer);
            Add(chore);
            Add(new HudNotes(chore.Column));
            Add(new HudToasts(layer));
            Add(new HudRun(layer));
            Add(new HudTalk(layer));
            var banner = new HudBanner(layer);
            Add(new HudEvent(layer, banner));
            Add(banner);
            Add(new HudTag(layer));
            Add(bits = new HudBits(layer));
            HudLoader.Hang(stage.Q("curtain"));
        }

        void Add(HudPart p) => Parts.Add(p);

        public T Part<T>()
            where T : HudPart
        {
            foreach (var p in Parts)
                if (p is T t)
                    return t;
            return null;
        }

        public void Dispose()
        {
            foreach (var p in Parts)
                p.Dispose();
            if (I == this)
                I = null;
        }

        public void Tick(float dt)
        {
            if (!Game.I || !Player.I || !Hands.I || !Guide.I)
                return;
            if (HudFrame.Refresh(layer.parent) || !placed)
            {
                placed = true;
                foreach (var p in Parts)
                    p.Fit();
            }
            foreach (var p in Parts)
                p.Tick(dt);
            walls.Clear();
            foreach (var p in Parts)
                if (p is not (HudAim or HudMarks) && p.Covers is { width: > 1 } r)
                    walls.Add(r);
            if (HudFrame.Touch)
                walls.Add(Rect.MinMaxRect(HudFrame.W - HudFrame.R - 420, HudFrame.H - HudFrame.B - 320, HudFrame.W, HudFrame.H)); // the thumb
        }

        readonly List<Rect> walls = new(16);

        /// <summary>Does something of the interface lie over that place of the world? Nobody should be sent there.</summary>
        public static bool Hides(Vector3 world)
        {
            if (I == null || !HudFrame.Project(world, out var p))
                return false;
            foreach (var r in I.walls)
                if (r.Contains(p))
                    return true;
            return false;
        }

        /// <summary>Moves a box of the interface aside, as little as it takes, until it lies next to everything that is there.</summary>
        public static Vector2 Beside(Rect box)
        {
            if (I != null)
                for (int again = 0; again < 2; again++)
                    foreach (var r in I.walls)
                    {
                        if (!r.Overlaps(box))
                            continue;
                        float l = box.xMax - r.xMin,
                            t = box.yMax - r.yMin,
                            w = r.xMax - box.xMin,
                            h = r.yMax - box.yMin,
                            least = Mathf.Min(Mathf.Min(l, w), Mathf.Min(t, h));
                        if (least == l)
                            box.x -= l;
                        else if (least == w)
                            box.x += w;
                        else if (least == t)
                            box.y -= t;
                        else
                            box.y += h;
                    }
            return box.position;
        }

        /// <summary>Paper confetti on the screen, at a place in interface units.</summary>
        public static void Confetti(Vector2 at, int n, float speed = 620) => I?.bits.Burst(at, n, speed);
    }

    /// <summary>Confetti in front of everything.</summary>
    public sealed class HudBits : HudPart
    {
        struct Bit
        {
            public Vector2 p,
                v;
            public float a,
                spin,
                size,
                life;
            public Color c;
        }

        readonly Bit[] bits = new Bit[90];
        int next,
            alive;
        static readonly Color[] Paint = { Tone.Tomato, Tone.Mustard, Tone.Teal, Tone.Pink, Tone.Cream, Tone.Mint, Tone.Grape };

        public HudBits(VisualElement layer)
        {
            Root = Make(layer, "fill");
            Root.generateVisualContent += Draw;
        }

        public void Burst(Vector2 at, int n, float speed)
        {
            if (Game.Light)
                n /= 2;
            for (int i = 0; i < n; i++)
            {
                var a = Random.Range(0f, 6.283f);
                bits[next] = new Bit
                {
                    p = at,
                    v = new Vector2(Mathf.Cos(a), Mathf.Sin(a) - 0.75f) * Random.Range(0.25f, 1f) * speed,
                    a = Random.value * 6,
                    spin = Random.Range(-14f, 14f),
                    size = Random.Range(7f, 13f),
                    life = Random.Range(0.9f, 1.7f),
                    c = Paint[Random.Range(0, Paint.Length)],
                };
                next = (next + 1) % bits.Length;
            }
            alive = 1;
        }

        public override void Tick(float dt)
        {
            if (alive == 0)
                return;
            alive = 0;
            for (int i = 0; i < bits.Length; i++)
            {
                ref var b = ref bits[i];
                if (b.life <= 0)
                    continue;
                alive++;
                b.life -= dt;
                b.v.y += 1150 * dt;
                b.v *= 1 - 1.9f * dt;
                b.p += b.v * dt;
                b.a += b.spin * dt;
            }
            Root.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext g)
        {
            if (alive == 0)
                return;
            int n = 0;
            foreach (var b in bits)
                if (b.life > 0)
                    n++;
            if (n == 0)
                return;
            var m = g.Allocate(n * 4, n * 6);
            foreach (var b in bits)
            {
                if (b.life <= 0)
                    continue;
                float c = Mathf.Cos(b.a),
                    s = Mathf.Sin(b.a),
                    w = b.size,
                    h = b.size * 0.62f * Mathf.Abs(Mathf.Cos(b.a * 1.7f)) + 1;
                var k = b.c;
                k.a = Mathf.Clamp01(b.life * 4);
                void V(float x, float y) =>
                    m.SetNextVertex(new Vertex { position = new Vector3(b.p.x + x * c - y * s, b.p.y + x * s + y * c, Vertex.nearZ), tint = k });
                V(-w, -h);
                V(w, -h);
                V(w, h);
                V(-w, h);
            }
            for (int i = 0; i < n; i++)
            {
                var o = (ushort)(i * 4);
                m.SetNextIndex(o);
                m.SetNextIndex((ushort)(o + 1));
                m.SetNextIndex((ushort)(o + 2));
                m.SetNextIndex(o);
                m.SetNextIndex((ushort)(o + 2));
                m.SetNextIndex((ushort)(o + 3));
            }
        }
    }

    /// <summary>The edges of the view: red and beating while the ball is about to go, flashing while it does, warm when a run is hot.</summary>
    public sealed class HudGlow : HudPart
    {
        Color color;
        float level,
            shown = -1,
            flash,
            time;
        const int N = 24;

        public HudGlow(VisualElement layer)
        {
            Root = Make(layer, "fill");
            Root.generateVisualContent += Draw;
            Bus.OnSnapback += Snap;
        }

        public override void Dispose() => Bus.OnSnapback -= Snap;

        void Snap(bool start) => flash = start ? 1 : 0.35f;

        public override void Tick(float dt)
        {
            time += dt;
            flash = Mathf.MoveTowards(flash, 0, dt * 0.9f);
            var t = Tension.Value;
            float to = 0;
            var c = Tone.Tomato;
            if (Tension.Snapping)
            {
                to = 0.42f + 0.16f * Mathf.Sin(time * 11);
                c = Color.Lerp(Tone.Tomato, Tone.Grape, 0.5f + 0.5f * Mathf.Sin(time * 5));
            }
            else if (t > 78)
            {
                var k = Mathf.InverseLerp(78, 100, t);
                var beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin(time * (3.2f + k * 5))), 3);
                to = k * (0.16f + 0.26f * beat);
            }
            else if (Hands.I.RunSteps >= 10)
            {
                to = 0.10f + 0.10f * Mathf.InverseLerp(10, 30, Hands.I.RunSteps);
                c = Tone.Mustard;
            }
            level = Mathf.Lerp(level, Mathf.Max(to, flash * 0.7f), 1 - Mathf.Exp(-9 * dt));
            color = Color.Lerp(color, c, 1 - Mathf.Exp(-6 * dt));
            var now = Mathf.Round(level * 100) / 100;
            if (now == shown && now == 0)
                return;
            shown = now;
            Root.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext g)
        {
            if (shown <= 0.005f)
                return;
            var r = Root.contentRect;
            var m = g.Allocate(N * 3, N * 12);
            var mid = r.center;
            for (int i = 0; i < N; i++)
            {
                var a = i * 6.2832f / N;
                float c = Mathf.Cos(a),
                    s = Mathf.Sin(a);
                for (int k = 0; k < 3; k++)
                {
                    float f =
                        k == 0 ? 0.62f
                        : k == 1 ? 0.95f
                        : 1.6f;
                    var v = color;
                    v.a =
                        k == 0 ? 0
                        : k == 1 ? shown * 0.45f
                        : Mathf.Min(1, shown * 1.9f);
                    m.SetNextVertex(
                        new Vertex { position = new Vector3(mid.x + c * r.width * 0.5f * f, mid.y + s * r.height * 0.5f * f, Vertex.nearZ), tint = v }
                    );
                }
            }
            for (int i = 0; i < N; i++)
            for (int k = 0; k < 2; k++)
            {
                int a = i * 3 + k,
                    b = (i + 1) % N * 3 + k;
                m.SetNextIndex((ushort)a);
                m.SetNextIndex((ushort)(a + 1));
                m.SetNextIndex((ushort)(b + 1));
                m.SetNextIndex((ushort)a);
                m.SetNextIndex((ushort)(b + 1));
                m.SetNextIndex((ushort)b);
            }
        }
    }
}
