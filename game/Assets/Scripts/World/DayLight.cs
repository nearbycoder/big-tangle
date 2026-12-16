using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace BigTangle
{
    /// <summary>Sun, moon, sky, haze and every lamp in town, all driven by the hour. Hundreds of lamps look lit (see Beams); the few nearest to the visitor really are.</summary>
    public sealed class DayLight : MonoBehaviour
    {
        /// <summary>0 by day, 1 in the dark.</summary>
        public static float Night { get; private set; }

        /// <summary>0..1: the long starry night of the finale. Set by the finale, followed slowly.</summary>
        public static float Stars;

        /// <summary>The title and the cutscenes can hold an hour here (negative = the real one).</summary>
        public static float Hold = -1;
        public static Light Sun { get; private set; }

        /// <summary>The hour the light stands at now.</summary>
        public static float Now { get; private set; }

        sealed class Key
        {
            public float h,
                sun,
                pitch;
            public Color light,
                top,
                mid,
                low,
                haze,
                amb;
            public float fog;
        }

        static Color H(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var c);
            return c;
        }

        static readonly Color SunLow = H("#FFBFA4"); // the disc itself, when it is low: the tone curve turns orange into lime, so it goes peach
        static readonly Key[] Keys =
        {
            new()
            {
                h = 7.0f,
                sun = 2.7f,
                pitch = 11,
                light = H("#FFB27A"),
                top = H("#5C9DD0"),
                mid = H("#F7C6B4"),
                low = H("#FFAE98"),
                haze = H("#FFC6AE"),
                amb = H("#A79CCB"),
                fog = 0.0058f,
            },
            new()
            {
                h = 8.2f,
                sun = 3.1f,
                pitch = 23,
                light = H("#FFD09A"),
                top = H("#4796D2"),
                mid = H("#C9DDDC"),
                low = H("#FFD6B0"),
                haze = H("#FADCBC"),
                amb = H("#A3ACD2"),
                fog = 0.0044f,
            },
            new()
            {
                h = 9.5f,
                sun = 3.35f,
                pitch = 37,
                light = H("#FFE4BC"),
                top = H("#378ED0"),
                mid = H("#A2DAE8"),
                low = H("#FAE6C6"),
                haze = H("#F2E1C6"),
                amb = H("#A0B8D8"),
                fog = 0.0035f,
            },
            new()
            {
                h = 13.0f,
                sun = 3.6f,
                pitch = 60,
                light = H("#FFF1D6"),
                top = H("#2A82CC"),
                mid = H("#8AD0E8"),
                low = H("#F2E7CC"),
                haze = H("#E9DFCA"),
                amb = H("#A4BCDA"),
                fog = 0.0030f,
            },
            new()
            {
                h = 16.2f,
                sun = 3.5f,
                pitch = 36,
                light = H("#FFDFA6"),
                top = H("#3884C6"),
                mid = H("#B2D6DA"),
                low = H("#FFDCA6"),
                haze = H("#F8DAAC"),
                amb = H("#A7AFCD"),
                fog = 0.0038f,
            },
            new()
            {
                h = 17.6f,
                sun = 3.6f,
                pitch = 21,
                light = H("#FFC37E"),
                top = H("#3F7CC4"),
                mid = H("#E9D2B4"),
                low = H("#FFBE84"),
                haze = H("#FACBA2"),
                amb = H("#8F96CE"),
                fog = 0.0040f,
            },
            new()
            {
                h = 18.6f,
                sun = 3.3f,
                pitch = 11,
                light = H("#FF9E58"),
                top = H("#4465B6"),
                mid = H("#F6AC90"),
                low = H("#FF8E60"),
                haze = H("#F5A98A"),
                amb = H("#8581C4"),
                fog = 0.0044f,
            },
            new()
            {
                h = 19.4f,
                sun = 1.3f,
                pitch = 4,
                light = H("#FF6A4E"),
                top = H("#363785"),
                mid = H("#B65A92"),
                low = H("#FF7A66"),
                haze = H("#A85C90"),
                amb = H("#7C69AC"),
                fog = 0.0060f,
            },
            new()
            {
                h = 20.2f,
                sun = 0.85f,
                pitch = 30,
                light = H("#93A8EE"),
                top = H("#191C50"),
                mid = H("#4A3B86"),
                low = H("#93508C"),
                haze = H("#4C3C7E"),
                amb = H("#6362A8"),
                fog = 0.0052f,
            },
            new()
            {
                h = 21.0f,
                sun = 0.95f,
                pitch = 38,
                light = H("#A3B8F6"),
                top = H("#0F1440"),
                mid = H("#2C2F70"),
                low = H("#5C4486"),
                haze = H("#33346A"),
                amb = H("#5E64AC"),
                fog = 0.0046f,
            },
        };
        static readonly int Top = Shader.PropertyToID("_BT_SkyTop"),
            Mid = Shader.PropertyToID("_BT_SkyMid"),
            Low = Shader.PropertyToID("_BT_SkyLow"),
            NightId = Shader.PropertyToID("_BT_Night"),
            SunDir = Shader.PropertyToID("_BT_SunDir"),
            SunCol = Shader.PropertyToID("_BT_SunColor"),
            StarsId = Shader.PropertyToID("_BT_Stars"),
            AmbSky = Shader.PropertyToID("_BT_AmbSky"),
            AmbSide = Shader.PropertyToID("_BT_AmbSide"),
            AmbGround = Shader.PropertyToID("_BT_AmbGround"),
            Haze = Shader.PropertyToID("_BT_Haze"),
            Gust = Shader.PropertyToID("_BT_Gust");

        sealed class Lamp
        {
            public Light light;
            public float bright,
                seed,
                lit,
                want,
                weight;
            public bool always;
            public Func<bool> on;
        }

        static readonly List<Lamp> lamps = new(),
            order = new();
        static readonly Comparison<Lamp> Nearest = (a, b) => a.weight.CompareTo(b.weight);
        static readonly List<Renderer> beams = new();
        float stars,
            rank;
        int room = 7;
        Camera eye;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            lamps.Clear();
            order.Clear();
            beams.Clear();
            Night = Stars = 0;
            Hold = -1;
            Sun = null;
        }

        void Awake()
        {
            lamps.Clear();
            order.Clear();
            beams.Clear();
            Stars = 0;
            Hold = -1;
            var g = new GameObject("Sun");
            g.transform.SetParent(transform, false);
            Sun = g.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.86f;
            Sun.shadowBias = 0.06f;
            Sun.shadowNormalBias = 0.5f;
            RenderSettings.skybox = Lib.I.sky;
            RenderSettings.sun = Sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            Apply(Game.I.Hour);
        }

        /// <summary>A lamp that comes on in the evening. bright is its intensity at night; always = it also burns by day; on = a condition (a place that has to be open first). Only the nearest few give real light, and they fade in and out on their own.</summary>
        public static Light AddLamp(Transform parent, Vector3 local, Color c, float bright, float range, bool always = false, Func<bool> on = null)
        {
            var g = new GameObject("Lamp");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.shadows = LightShadows.None;
            l.intensity = 0;
            l.enabled = false;
            lamps.Add(
                new Lamp
                {
                    light = l,
                    bright = bright,
                    seed = Random.value * 99,
                    always = always,
                    on = on,
                }
            );
            return l;
        }

        /// <summary>A lamp with a direction, for the ball.</summary>
        public static Light AddFlood(Transform parent, Vector3 at, Vector3 target, Color c, float bright, float range, float angle)
        {
            var l = AddLamp(parent, at, c, bright, range);
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.5f;
            l.transform.rotation = Quaternion.LookRotation(target - l.transform.position);
            return l;
        }

        /// <summary>Things that only show after sunset.</summary>
        public static void AtNight(Renderer r)
        {
            beams.Add(r);
            r.enabled = Night > 0.01f || Stars > 0;
        }

        void Update()
        {
            stars = Mathf.MoveTowards(stars, Stars, Time.deltaTime * 0.12f);
            var h = Hold >= 0 ? Hold : Game.I.Hour;
            Apply(Mathf.Lerp(h, 21, stars));
            Lamps(Time.deltaTime);
            Sounds();
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                var r = beams[i];
                if (!r)
                    beams.RemoveAt(i);
                else if (r.enabled != Night > 0.01f)
                    r.enabled = Night > 0.01f;
            }
        }

        void Lamps(float dt)
        {
            if (!eye)
                eye = Camera.main;
            var from = eye ? eye.transform.position + eye.transform.forward * 4 : Vector3.zero;
            if ((rank -= dt) <= 0)
            {
                rank = 0.2f;
                var pipe = UniversalRenderPipeline.asset;
                room = Mathf.Clamp((pipe ? pipe.maxAdditionalLightsCount : 8) - 1, 1, 7); /* one is kept for the headlamp */
                bool inside = Player.I && Ball.I && Ball.I.Ready && Ball.I.Depth(Player.I.Eye) > 0.3f;
                order.Clear();
                for (int i = lamps.Count - 1; i >= 0; i--)
                {
                    var l = lamps[i];
                    if (!l.light)
                    {
                        lamps.RemoveAt(i);
                        continue;
                    }
                    var level = l.always ? 1 : Mathf.SmoothStep(0, 1, Night * 1.6f - Mathf.Repeat(l.seed, 0.5f));
                    l.want = 0;
                    if (level <= 0.01f || l.on != null && !l.on() || !l.light.gameObject.activeInHierarchy)
                        continue;
                    var d = (l.light.transform.position - from).magnitude;
                    if (d > 75 + l.light.range)
                        continue;
                    l.weight = l.light.type == LightType.Spot ? Mathf.Max(0, d - 22) : d - l.light.range * 0.5f - (l.lit > 0 ? 1.5f : 0);
                    if (l.always && inside)
                        l.weight -= 10;
                    order.Add(l);
                    l.want = level;
                }
                order.Sort(Nearest);
                for (int i = room; i < order.Count; i++)
                    order[i].want = 0;
            }
            int lit = 0;
            foreach (var l in lamps)
                if (l.lit > 0)
                    lit++;
            foreach (var l in lamps)
            {
                if (!l.light)
                    continue;
                if (l.lit <= 0 && (l.want <= 0 || lit >= room))
                {
                    if (l.light.enabled)
                        l.light.enabled = false;
                    continue;
                }
                if (l.lit <= 0)
                    lit++;
                l.lit = Mathf.MoveTowards(l.lit, l.want, dt * 2.2f);
                l.light.intensity = l.bright * l.lit * (0.95f + 0.05f * Mathf.Sin(Time.time * 9 + l.seed));
                l.light.enabled = l.lit > 0.01f;
            }
        }

        /// <summary>The air itself: insects and wind by day, crickets at night.</summary>
        void Sounds()
        {
            if (!Game.I.Ready)
                return;
            var v = Game.I.Scene || Ui.Now is Panel.None or Panel.Pause ? 1 : 0.4f;
            var dusk = Mathf.SmoothStep(0, 1, Night);
            if (dusk < 0.98f)
                Sfx.Loop("ambience_day", 0.34f * v * (1 - dusk));
            if (dusk > 0.02f)
                Sfx.Loop("ambience_night", 0.36f * v * dusk);
        }

        void Apply(float h)
        {
            Now = h;
            int i = 0;
            while (i < Keys.Length - 2 && h > Keys[i + 1].h)
                i++;
            var a = Keys[i];
            var b = Keys[i + 1];
            var t = Mathf.Clamp01((h - a.h) / (b.h - a.h));
            Color L(Color x, Color y) => Color.Lerp(x, y, t);
            float F(float x, float y) => Mathf.Lerp(x, y, t);
            Night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18.5f, 20.1f, h));
            var moon = h > 19.75f;
            var day = Mathf.InverseLerp(7, 19.6f, h);
            var yaw = moon ? -138 + (h - 19.75f) * 9 : Mathf.Lerp(-66, 74, day); // the sun crosses the southern sky, behind the visitor; the moon comes up beyond the ball
            var dim = Mathf.Clamp01(Mathf.Abs(h - 19.75f) / 0.25f);
            var pitch =
                moon ? Mathf.Max(F(a.pitch, b.pitch), 24)
                : h > 19.4f ? Mathf.Lerp(4, 0.5f, (h - 19.4f) / 0.35f)
                : F(a.pitch, b.pitch);
            Sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            Sun.color = L(a.light, b.light);
            Sun.intensity = F(a.sun, b.sun) * dim;
            Sun.shadowStrength = moon ? 0.7f : 0.86f;
            var amb = L(a.amb, b.amb);
            var low = L(a.low, b.low);
            RenderSettings.ambientSkyColor = amb * 1.10f;
            RenderSettings.ambientEquatorColor = Color.Lerp(amb, low, 0.45f) * 0.86f;
            RenderSettings.ambientGroundColor = Color.Lerp(amb, H2, 0.55f) * Mathf.Lerp(0.62f, 0.38f, Night);
            var haze = L(a.haze, b.haze).linear;
            haze.a = F(a.fog, b.fog);
            Shader.SetGlobalColor(AmbSky, RenderSettings.ambientSkyColor.linear);
            Shader.SetGlobalColor(AmbSide, RenderSettings.ambientEquatorColor.linear);
            Shader.SetGlobalColor(AmbGround, RenderSettings.ambientGroundColor.linear);
            Shader.SetGlobalVector(Haze, (Vector4)haze);
            Shader.SetGlobalVector(Gust, new Vector4(0.94f, 0, 0.34f, 1));
            Shader.SetGlobalColor(Top, L(a.top, b.top).linear);
            Shader.SetGlobalColor(Mid, L(a.mid, b.mid).linear);
            Shader.SetGlobalColor(Low, low.linear);
            Shader.SetGlobalFloat(NightId, Night);
            Shader.SetGlobalVector(SunDir, -Sun.transform.forward);
            var disc = Color.Lerp(Sun.color, SunLow, moon ? 0 : Mathf.InverseLerp(26, 9, pitch) * 0.85f).linear * ((moon ? 0.35f : 1) * dim);
            disc.a = moon ? 0 : 1;
            Shader.SetGlobalColor(SunCol, disc);
            Shader.SetGlobalFloat(StarsId, Mathf.Max(Night * 0.95f, stars));
        }

        static readonly Color H2 = H("#C98450");
    }

    /// <summary>Light you can see without a lamp being lit: halos, cones of dusty light, fireflies, the bright stars and the moon. Collected into one mesh and drawn with Cone.shader, at night only.</summary>
    public sealed class Beams
    {
        readonly List<Vector3> p = new(),
            n = new();
        readonly List<Color> c = new();
        readonly List<Vector2> uv = new(),
            how = new();
        readonly List<int> t = new();

        void Flat(Vector3 at, Color color, float size, float kind, float seed)
        {
            int i = p.Count;
            for (int k = 0; k < 4; k++)
            {
                p.Add(at);
                n.Add(new(seed, 0, 0));
                c.Add(color);
                uv.Add(new(k is 1 or 2 ? 1 : -1, k > 1 ? 1 : -1));
                how.Add(new(kind, size));
            }
            t.Add(i);
            t.Add(i + 1);
            t.Add(i + 2);
            t.Add(i);
            t.Add(i + 2);
            t.Add(i + 3);
        }

        /// <summary>A soft round shine. strength 0..1.</summary>
        public void Halo(Vector3 at, Color color, float size, float strength = 0.5f)
        {
            color.a = strength;
            Flat(at, color, size, 1, Hash(at));
        }

        public void Firefly(Vector3 at, Color color, float size, float seed)
        {
            color.a = 0.9f;
            Flat(at, color, size, 3, seed);
        }

        public void Star(Vector3 dir, Color color, float size, float strength, float seed)
        {
            color.a = strength;
            Flat(dir.normalized, color, size, 2, seed);
        }

        public void Moon(Color color, float size)
        {
            color.a = 0.5f;
            Flat(Vector3.up, color, size, 4, 0);
        }

        /// <summary>A cone of light from a lamp to wherever it shines. post: something thin that stands in it on one side, the light leaves it out.</summary>
        public void Cone(Vector3 from, Vector3 to, float r0, float r1, Color color, float strength, int sides = 14, Vector3? post = null)
        {
            color.a = strength;
            var d = (to - from).normalized;
            var s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var u = Vector3.Cross(d, s);
            int i = p.Count;
            for (int k = 0; k <= sides; k++)
            {
                var a = k * Mathf.PI * 2 / sides;
                var o = s * Mathf.Cos(a) + u * Mathf.Sin(a);
                for (int e = 0; e < 2; e++)
                {
                    p.Add((e == 0 ? from : to) + o * (e == 0 ? r0 : r1));
                    n.Add(o);
                    c.Add(color);
                    uv.Add(new(k / (float)sides, e));
                    how.Add(Vector2.zero);
                }
            }
            if (post is { } pole)
            {
                pole -= from;
                pole.y = 0;
                pole.Normalize();
                for (int k = i; k < p.Count; k++)
                {
                    var q = c[k];
                    q.a *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.9f, Vector3.Dot(n[k], pole)));
                    c[k] = q;
                }
            } // no light in front of the post that carries the lamp
            for (int k = 0; k < sides; k++)
            {
                int v = i + k * 2;
                t.Add(v);
                t.Add(v + 1);
                t.Add(v + 2);
                t.Add(v + 2);
                t.Add(v + 1);
                t.Add(v + 3);
            }
        }

        static float Hash(Vector3 v) => Mathf.Repeat(Mathf.Sin(v.x * 12.9f + v.y * 37.7f + v.z * 78.2f) * 4375.5f, 1);

        public GameObject Make(string name, Transform parent, bool everywhere = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var m = new Mesh { name = name };
            m.SetVertices(p);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetUVs(1, how);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(everywhere ? 4000 : 4);
            m.bounds = b;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.I.beam;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            DayLight.AtNight(r);
            p.Clear();
            n.Clear();
            c.Clear();
            uv.Clear();
            how.Clear();
            t.Clear();
            return g;
        }
    }
}
