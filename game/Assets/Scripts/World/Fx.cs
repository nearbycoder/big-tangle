using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Everything that flies, glows or puffs. A handful of shared particle systems, all made here.</summary>
    public sealed class Fx : MonoBehaviour
    {
        static Fx me;
        ParticleSystem dust,
            strand,
            spark,
            glow,
            confetti,
            ring,
            smoke;
        static Mesh curl,
            quad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            me = null;
            curl = quad = null;
        }

        void Awake()
        {
            me = this;
            curl = Curl();
            quad = Flat();
            var L = Lib.I;
            dust = Soft("Dust", 320, 0.06f, 2.6f);
            strand = Make("Strands", L.fluff, curl, 420, 1.4f, 0.8f, 1.2f, false, 0.5f);
            smoke = Soft("Smoke", 160, -0.05f, 1.6f);
            spark = Make("Sparks", L.spark, null, 320, 0.7f, 1.1f, 0.6f, false);
            var r = spark.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1.2f;
            glow = Make("Glow", L.glow, null, 120, 0.5f, 0, 0, true);
            confetti = Make("Confetti", L.fluff, quad, 260, 3.4f, 0.28f, 2.2f, false, 0.8f);
            ring = Make("Rings", L.glow, null, 24, 0.6f, 0, 0, false);
            ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        }

        ParticleSystem Make(string n, Material mat, Mesh mesh, int max, float life, float gravity, float drag, bool fade, float spin = 0)
        {
            var g = new GameObject(n);
            g.SetActive(false);
            g.transform.SetParent(transform, false);
            var p = g.AddComponent<ParticleSystem>();
            var m = p.main;
            m.playOnAwake = false;
            m.loop = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = Game.Light ? max / 2 : max;
            m.startLifetime = life;
            m.startSpeed = 0;
            m.gravityModifier = gravity;
            m.startSize3D = false;
            var e = p.emission;
            e.enabled = false;
            var s = p.shape;
            s.enabled = false;
            if (drag > 0)
            {
                var l = p.limitVelocityOverLifetime;
                l.enabled = true;
                l.limit = 100;
                l.dampen = 0;
                l.drag = drag;
                l.multiplyDragByParticleSize = l.multiplyDragByParticleVelocity = false;
            }
            var z = p.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(
                1,
                fade
                    ? new AnimationCurve(new Keyframe(0, 0.45f, 0, 3), new Keyframe(0.25f, 1, 0, 0), new Keyframe(1, 0, -1.6f, 0))
                    : new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.7f, 1), new Keyframe(1, 0))
            );
            if (spin > 0)
            {
                m.startRotation3D = true;
                var o = p.rotationOverLifetime;
                o.enabled = true;
                o.separateAxes = true;
                o.x = o.y = o.z = new ParticleSystem.MinMaxCurve(-9 * spin, 9 * spin);
            }
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mesh)
            {
                r.applyActiveColorSpace = false;
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = mesh;
                r.alignment = ParticleSystemRenderSpace.Local;
                r.enableGPUInstancing = false;
                r.applyActiveColorSpace = false;
            }
            g.SetActive(true);
            p.Play();
            return p;
        }

        /// <summary>Lint and smoke: soft billboards that swell and thin out.</summary>
        ParticleSystem Soft(string n, int max, float gravity, float drag)
        {
            var p = Make(n, Lib.I.puff, null, max, 1, gravity, drag, true);
            var z = p.sizeOverLifetime;
            z.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(new Keyframe(0, 0.35f, 0, 5), new Keyframe(0.3f, 0.85f, 0.7f, 0.7f), new Keyframe(1, 1.25f, 0.3f, 0))
            );
            var c = p.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.8f, 0.08f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0, 1) }
            );
            c.color = g;
            var o = p.rotationOverLifetime;
            o.enabled = true;
            o.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var r = p.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.applyActiveColorSpace = false;
            r.SetActiveVertexStreams(
                new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position,
                    ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.StableRandomX,
                    ParticleSystemVertexStream.AgePercent,
                }
            );
            return p;
        }

        static void Emit(ParticleSystem p, Vector3 at, Vector3 v, Color c, float size, float life, bool turn = false)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = v,
                startColor = c,
                startSize = size,
                startLifetime = life,
            };
            if (turn)
                e.rotation3D = Random.insideUnitSphere * 360;
            p.Emit(e, 1);
        }

        static Vector3 Cone(Vector3 dir, float wide) => (dir.normalized + Random.insideUnitSphere * wide).normalized;

        static int Few(int n) => Game.Light ? Mathf.Max(1, n / 2) : n;

        // ---- small ones ---------------------------------------------------------------------------------------------------------------
        public static void Dust(Vector3 at, Vector3 dir, Color c, int n)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
                Emit(
                    me.dust,
                    at + Random.insideUnitSphere * 0.25f,
                    Cone(dir, 0.9f) * Random.Range(0.8f, 3.2f),
                    Vary(c),
                    Random.Range(0.22f, 0.62f),
                    Random.Range(0.6f, 1.4f)
                );
        }

        public static void Strands(Vector3 at, Vector3 dir, Color c, int n)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
                Emit(me.strand, at, Cone(dir, 0.8f) * Random.Range(1.5f, 5f), Vary(c), Random.Range(0.10f, 0.24f), Random.Range(0.5f, 1.2f), true);
        }

        public static void Sparks(Vector3 at, Vector3 dir, int n, Color? c = null)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
                Emit(
                    me.spark,
                    at,
                    Cone(dir, 0.8f) * Random.Range(3f, 11f),
                    c ?? Color.Lerp(new Color(1, 0.75f, 0.25f), new Color(1, 0.4f, 0.1f), Random.value),
                    Random.Range(0.02f, 0.05f),
                    Random.Range(0.2f, 0.55f)
                );
            Glow(at, c ?? new Color(1, 0.7f, 0.3f), 0.6f, 0.12f);
        }

        /// <summary>A soft flash of light.</summary>
        public static void Glow(Vector3 at, Color c, float size, float life)
        {
            if (me)
                Emit(me.glow, at, Vector3.zero, c, size, life);
        }

        public static void Puff(Vector3 at, Color c, int n, float size = 0.5f, float speed = 2f)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Emit(me.smoke, at + d * size * 0.4f, d * Random.Range(0.3f, 1f) * speed, Vary(c), size * Random.Range(0.6f, 1.3f), Random.Range(0.7f, 1.7f));
            }
        }

        public static void Confetti(Vector3 at, int n, float speed = 7f)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
                Emit(
                    me.confetti,
                    at,
                    Cone(Vector3.up, 0.7f) * Random.Range(0.4f, 1f) * speed,
                    Loose.ColorOf(Mat.Wool, Random.Range(0, 8)),
                    Random.Range(0.09f, 0.18f),
                    Random.Range(2f, 3.6f),
                    true
                );
        }

        /// <summary>Little lights that drift up: magic, silk, good news.</summary>
        public static void Sparkle(Vector3 at, Color c, int n, float spread = 0.6f)
        {
            if (!me)
                return;
            n = Few(n);
            for (int i = 0; i < n; i++)
                Emit(
                    me.glow,
                    at + Random.insideUnitSphere * spread,
                    Random.insideUnitSphere * 0.4f + Vector3.up * Random.Range(0.2f, 1.1f),
                    c,
                    Random.Range(0.05f, 0.16f),
                    Random.Range(0.6f, 1.8f)
                );
        }

        // ---- big ones --------------------------------------------------------------------------------------------------------------------
        public static void Boom(Vector3 at, float radius)
        {
            if (!me)
                return;
            Glow(at, new Color(1, 0.86f, 0.55f), radius * 7, 0.22f);
            Glow(at, new Color(1, 0.5f, 0.2f), radius * 4, 0.5f);
            int n = Few((int)(radius * 24));
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                Emit(
                    me.smoke,
                    at + d * radius * 0.3f,
                    d * Random.Range(1.5f, 7f) * Mathf.Sqrt(radius),
                    Color.Lerp(new Color(0.95f, 0.78f, 0.6f), new Color(0.42f, 0.32f, 0.38f), Random.value),
                    radius * Random.Range(0.25f, 0.7f),
                    Random.Range(0.8f, 2.4f)
                );
            }
            Sparks(at, Vector3.up * 0.2f, (int)(radius * 40));
            for (int i = 0; i < 14; i++)
                Emit(me.spark, at, Random.onUnitSphere * Random.Range(8f, 18f), Loose.ColorOf(Mat.Wool, i), 0.07f, Random.Range(0.5f, 1.1f));
            Confetti(at, (int)(radius * 14), 11);
            Bus.Shake(0.35f + radius * 0.2f);
        }

        static Color Vary(Color c)
        {
            var k = Random.Range(0.82f, 1.12f);
            return new Color(c.r * k, c.g * k, c.b * k, 1);
        }

        // ---- shapes ------------------------------------------------------------------------------------------------------------------------
        static Mesh Curl() // a curly bit of string: a thin three sided tube along half a spiral
        {
            const int n = 9;
            var v = new Vector3[n * 3];
            var c = new Color[n * 3];
            var t = new int[(n - 1) * 18];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                float s = i / (n - 1f),
                    a = s * 4.6f;
                var mid = new Vector3(Mathf.Cos(a) * 0.35f, (s - 0.5f) * 0.9f, Mathf.Sin(a) * 0.35f);
                for (int j = 0; j < 3; j++)
                {
                    var b = j * 2.094f;
                    v[i * 3 + j] = mid + new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a)) * 0.075f;
                    c[i * 3 + j] = Color.white;
                }
                if (i == n - 1)
                    break;
                for (int j = 0; j < 3; j++)
                {
                    int a0 = i * 3 + j,
                        a1 = i * 3 + (j + 1) % 3;
                    t[k++] = a0;
                    t[k++] = a0 + 3;
                    t[k++] = a1;
                    t[k++] = a1;
                    t[k++] = a0 + 3;
                    t[k++] = a1 + 3;
                }
            }
            var m = new Mesh
            {
                name = "Curl",
                vertices = v,
                colors32 = System.Array.ConvertAll(c, x => (Color32)x),
                triangles = t,
            };
            m.RecalculateNormals();
            var uv = new Vector2[v.Length];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(0, 3.5f / 8);
            m.uv2 = uv;
            m.uv = new Vector2[v.Length];
            return m;
        }

        static Mesh Flat()
        {
            var m = new Mesh
            {
                name = "Confetti",
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.3f, 0),
                    new Vector3(0.5f, -0.3f, 0.1f),
                    new Vector3(0.5f, 0.3f, 0),
                    new Vector3(-0.5f, 0.3f, 0.1f),
                    new Vector3(-0.5f, -0.3f, 0),
                    new Vector3(0.5f, -0.3f, 0.1f),
                    new Vector3(0.5f, 0.3f, 0),
                    new Vector3(-0.5f, 0.3f, 0.1f),
                },
                triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7 },
            };
            var c = new Color32[8];
            var uv = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                c[i] = Color.white;
                uv[i] = new Vector2(0, 0.5f / 8);
            }
            m.colors32 = c;
            m.uv = new Vector2[8];
            m.uv2 = uv;
            m.RecalculateNormals();
            return m;
        }
    }
}
