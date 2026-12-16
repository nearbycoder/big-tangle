using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// Everything that flies, glows or puffs. A handful of shared particle systems, all made here. Whatever has a body is kept small on the screen:
    /// the player works at arm's length, and a bit of string that flies at the eye must not become a tree.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        static Fx me;
        ParticleSystem dust,
            strand,
            crumb,
            lint,
            spark,
            glow,
            confetti,
            smoke;
        ParticleSystem.Particle[] swarm;
        static Mesh[] bits,
            crumbs;
        static Vector4[] tones,
            odds;
        static Mesh hair,
            quad;

        /// <summary>How long things may get on the screen, as a share of their distance from the eye (the picture is 1.3 high at that distance).</summary>
        const float StrandMost = 0.15f,
            CrumbMost = 0.12f,
            LintMost = 0.10f,
            PaperMost = 0.16f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            me = null;
            bits = crumbs = null;
            tones = odds = null;
            hair = quad = null;
        }

        void Awake()
        {
            me = this;
            bits = new[] { Bit(0.10f, 0), Bit(0.55f, 0.35f), Bit(1.1f, -0.9f), Bit(2.1f, 0.5f) };
            crumbs = new[] { Bit(0.25f, 0.2f, 2.1f), Bit(0.9f, -0.5f, 1.8f), Bit(1.7f, 0.7f, 1.7f) };
            hair = Hair();
            quad = Flat();
            gameObject.AddComponent<Rumble>();
            var L = Lib.I;
            dust = Soft("Dust", 320, 0.06f, 2.6f);
            strand = Make("Strands", L.fluff, bits[0], 420, 1.4f, 0.85f, 1.1f, false, true);
            strand.GetComponent<ParticleSystemRenderer>().SetMeshes(bits);
            crumb = Make("Crumbs", new Material(L.fluff) { name = "Crumbs" }, crumbs[0], 160, 1.4f, 1.1f, 1.6f, false, true);
            crumb.GetComponent<ParticleSystemRenderer>().SetMeshes(crumbs);
            crumb.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Twine", 1);
            lint = Make("Lint", L.fluff, hair, 300, 1.4f, 0.13f, 2.6f, false, true);
            smoke = Soft("Smoke", 160, -0.05f, 1.6f);
            spark = Make("Sparks", L.spark, null, 320, 0.7f, 1.1f, 0.6f, false);
            var r = spark.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1.2f;
            glow = Make("Glow", L.glow, null, 120, 0.5f, 0, 0, true);
            confetti = Make("Confetti", L.fluff, quad, 260, 3.4f, 0.28f, 2.2f, false, true);
            swarm = new ParticleSystem.Particle[strand.main.maxParticles];
        }

        ParticleSystem Make(string n, Material mat, Mesh mesh, int max, float life, float gravity, float drag, bool fade, bool spin = false)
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
            m.startRotation3D = spin;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mesh)
            {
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
            r.maxParticleSize = 0.24f;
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

        static void Emit(ParticleSystem p, Vector3 at, Vector3 v, Color c, float size, float life, float turn = 0)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = v,
                startColor = c,
                startSize = size,
                startLifetime = life,
            };
            if (turn > 0)
            {
                e.rotation3D = Random.insideUnitSphere * 360;
                e.angularVelocity3D = Random.insideUnitSphere * turn;
            }
            p.Emit(e, 1);
        }

        static Vector3 Cone(Vector3 dir, float wide) => (dir.normalized + Random.insideUnitSphere * wide).normalized;

        static int Few(int n) => Game.Light ? Mathf.Max(1, n / 2) : n;

        static Vector3 Eye => Player.I && Player.I.Cam ? Player.I.Cam.transform.position : Vector3.one * 999;

        /// <summary>How big and how fast things are that start here: 1 from two metres on, less at the player's nose.</summary>
        static float Close(Vector3 at) => Mathf.Clamp((at - Eye).magnitude / 1.9f, 0.05f, 1);

        /// <summary>Takes out of a flight what would end in the player's eye.</summary>
        static Vector3 Past(Vector3 at, Vector3 v)
        {
            var e = Eye - at;
            var m = e.magnitude;
            if (m > 6 || m < 0.01f)
                return v;
            e /= m;
            var c = Vector3.Dot(v, e);
            return v - e * Mathf.Max(0, c - m * 0.35f);
        }

        /// <summary>Keeps everything with a body small on the screen, however near it comes, and lets bits that fall lie on the ground for a while.</summary>
        void LateUpdate()
        {
            if (Time.deltaTime <= 0)
                return;
            var eye = Eye;
            Keep(strand, StrandMost, eye, 0.02f);
            Keep(crumb, CrumbMost, eye, 0.02f);
            Keep(lint, LintMost, eye, 0.01f);
            Keep(confetti, PaperMost, eye, 0.02f);
        }

        void Keep(ParticleSystem p, float most, Vector3 eye, float floor)
        {
            if (p.particleCount == 0)
                return;
            int n = p.GetParticles(swarm);
            for (int i = 0; i < n; i++)
            {
                ref var a = ref swarm[i];
                var q = a.position;
                var d = (q - eye).magnitude;
                var may = most * d * Mathf.Clamp01((d - 0.03f) * 14);
                if (a.startSize > may)
                    a.startSize = may;
                if (q.y > floor)
                    continue;
                q.y = floor;
                a.position = q;
                a.angularVelocity3D = Vector3.zero;
                var v = a.velocity;
                a.velocity = v.y < -1.2f ? new Vector3(v.x * 0.5f, -v.y * 0.25f, v.z * 0.5f) : Vector3.zero;
            }
            p.SetParticles(swarm, n);
        }

        // ---- small ones ---------------------------------------------------------------------------------------------------------------
        public static void Dust(Vector3 at, Vector3 dir, Color c, int n)
        {
            if (!me)
                return;
            n = Few(n);
            var k = Close(at);
            for (int i = 0; i < n; i++)
                Emit(
                    me.dust,
                    at + Random.insideUnitSphere * (0.25f * k),
                    Past(at, Cone(dir, 0.9f) * (Random.Range(0.8f, 3.2f) * k)),
                    Vary(c),
                    Random.Range(0.22f, 0.62f) * k,
                    Random.Range(0.6f, 1.4f)
                );
        }

        public static void Strands(Vector3 at, Vector3 dir, Color c, int n)
        {
            if (!me)
                return;
            n = Few(n);
            var k = Close(at);
            for (int i = 0; i < n; i++)
                Emit(
                    me.strand,
                    at + Random.insideUnitSphere * (0.06f * k),
                    Past(at, Cone(dir, 0.8f) * (Random.Range(1.5f, 5f) * Mathf.Lerp(0.35f, 1, k))),
                    Vary(c),
                    Random.Range(0.11f, 0.24f) * k,
                    Random.Range(0.9f, 1.9f),
                    560
                );
        }

        static readonly Color Cream = new(1, 0.95f, 0.83f);
        static readonly string[] BiteName = { "bite_01", "bite_02", "bite_03" };

        /// <summary>The real colours of a strap: that of two of its three plies, and the odd one.</summary>
        public static void Plies(Strap s, out Color tone, out Color odd)
        {
            tone = odd = Straps.ColorOf(s);
            if (tones == null)
            { // the table the shaders got, see Twines
                tones = Shader.GetGlobalVectorArray("_BT_TwineA");
                odds = Shader.GetGlobalVectorArray("_BT_TwineB");
            }
            if (tones == null || s.kind >= tones.Length)
                return;
            Vector4 a = tones[s.kind],
                b = odds[s.kind];
            tone = new Color(a.x, a.y, a.z).gamma;
            odd = new Color(b.x, b.y, b.z).gamma;
        }

        /// <summary>One of the two, as often as there are plies of it: never the average, which nobody has ever spun.</summary>
        static Color Ply(Strap s)
        {
            Plies(s, out var tone, out var odd);
            return Random.value < 0.67f ? tone : odd;
        }

        /// <summary>A short end of the twine a strap is made of: two plies twisted around each other in its own colours.</summary>
        static void Crumb(Strap s, Vector3 at, Vector3 v, float size, float life) =>
            // not a colour but what the shader makes one from, see Fluff.shader
            Emit(me.crumb, at, v, new Color(s.kind / 16f, Random.Range(0.86f, 1), Random.value < 0.75f ? 1 : 0), size, life, 520);

        /// <summary>A few short ends of a strap that jump off it here and fall.</summary>
        public static void Crumbs(Strap s, Vector3 at, Vector3 dir, int n)
        {
            if (!me)
                return;
            var k = Close(at);
            dir = dir.normalized;
            for (int i = 0, m = Few(n); i < m; i++)
                Crumb(
                    s,
                    at + Random.insideUnitSphere * (0.1f * k),
                    Past(at, (dir + Random.insideUnitSphere) * (Random.Range(0.5f, 1.3f) * Mathf.Sqrt(k)) + Vector3.up * 0.5f),
                    Random.Range(0.10f, 0.17f) * k,
                    Random.Range(0.8f, 1.3f)
                );
        }

        /// <summary>
        /// A bite of the shears into a strap. Everything comes from the cut line where the strands part that this bite took: a wink of light, fine lint
        /// that is gone before the eye looks for the wound, and a few short ends that drop. gave: it was the last one and the strap parted.
        /// </summary>
        public static void Snip(Vector3 at, Vector3 dir, Strap s, bool gave)
        {
            Sfx.Play(
                BiteName[
                    gave || s.Damage > 0.8f ? 2
                    : s.Damage > 0.45f ? 1
                    : 0
                ],
                at,
                gave ? 0.6f : 0.75f,
                1,
                0.025f
            );
            Rumble.Bite(gave ? 1 : 0.35f + 0.3f * s.Damage);
            if (!me)
                return;
            float mid = Mathf.Clamp(Straps.Beside(s, at - Ball.Centre), -0.85f, 0.85f),
                half = Mathf.Clamp(Game.I.Econ.Snip / 3, 0.1f, 1) * 0.8f,
                k = Close(at),
                fast = Mathf.Sqrt(k);
            Vector3 along = s.along;
            dir = dir.normalized;
            Vector3 Line(float u) => (Vector3)s.Point(Mathf.Clamp(u, -0.95f, 0.95f), s.cutV, 0.03f) + Ball.Centre;
            for (int i = 0, n = Few(gave ? 8 : 6); i < n; i++)
            {
                var from = Line(mid + half * Random.Range(-1f, 1f));
                var v = along * (Random.Range(0.25f, 0.95f) * (i % 2 == 0 ? 1 : -1)) + dir * Random.Range(0.25f, 0.65f) + Vector3.up * Random.Range(0.1f, 0.7f);
                Crumb(s, from, Past(from, v * (1.35f * fast)), Random.Range(0.12f, 0.19f) * k, Random.Range(0.7f, 1.2f));
            }
            for (int i = 0, n = Few(gave ? 18 : 12); i < n; i++)
            {
                var from = Line(mid + half * Random.Range(-1f, 1f));
                var v = (Cone(dir * 0.5f, 1) + along * Random.Range(-1.2f, 1.2f)) * (Random.Range(0.4f, 1.7f) * fast);
                Emit(
                    me.lint,
                    from,
                    Past(from, v),
                    Vary(Color.Lerp(Ply(s), Cream, Random.Range(0f, 0.5f))),
                    Random.Range(0.05f, 0.11f) * k,
                    Random.Range(0.16f, 0.38f),
                    300
                );
            }
            // a breath of dust where it bit; when the strap gives, a whole puff of it out of the gap
            for (int i = 0, n = Few(gave ? 10 : 2); i < n; i++)
            {
                var from = Line(gave ? Random.Range(-0.9f, 0.9f) : mid + half * Random.Range(-0.6f, 0.6f)) - dir * (gave ? 0.1f : 0);
                var pale = Color.Lerp(Ply(s), Cream, 0.6f);
                Emit(
                    me.dust,
                    from,
                    Past(from, (dir * Random.Range(0.3f, 1f) + along * Random.Range(-0.8f, 0.8f)) * ((gave ? 1.5f : 0.6f) * k)),
                    new Color(pale.r, pale.g, pale.b, gave ? Random.Range(0.25f, 0.42f) : Random.Range(0.14f, 0.24f)),
                    Random.Range(0.22f, 0.4f) * k * (gave ? 1.25f : 0.8f),
                    Random.Range(0.22f, 0.4f)
                );
            }
            for (int i = -1; i <= 1; i++)
                Emit(
                    me.glow,
                    Line(mid + half * 0.55f * i),
                    Vector3.zero,
                    new Color(1, 0.93f, 0.78f, i == 0 ? 0.5f : 0.3f),
                    (i == 0 ? 0.42f : 0.28f) * k,
                    0.085f
                );
        }

        /// <summary>A strap that was pulled off has wound itself into a ball, and the ball bursts here: a soft pop, short ends and fluff all around.</summary>
        public static void Burst(Strap s, Vector3 at)
        {
            Sfx.Play("burst", at, 0.6f);
            if (!me)
                return;
            var k = Close(at);
            Crumbs(s, at, Vector3.up * 0.4f, 7);
            for (int i = 0, n = Few(14); i < n; i++)
            {
                var d = Random.onUnitSphere;
                Emit(
                    me.lint,
                    at + d * (0.12f * k),
                    Past(at, d * (Random.Range(1.2f, 2.6f) * k)),
                    Vary(Ply(s)),
                    Random.Range(0.07f, 0.14f) * k,
                    Random.Range(0.25f, 0.5f),
                    300
                );
            }
            for (int i = 0, n = Few(7); i < n; i++)
            {
                var d = Random.onUnitSphere;
                var pale = Color.Lerp(Ply(s), Cream, 0.6f);
                Emit(
                    me.dust,
                    at + d * (0.1f * k),
                    Past(at, d * (1.5f * k)),
                    new Color(pale.r, pale.g, pale.b, 0.3f),
                    Random.Range(0.3f, 0.5f) * k,
                    Random.Range(0.25f, 0.42f)
                );
            }
        }

        /// <summary>A whole strap comes off the ball: fluff jumps off everywhere along it.</summary>
        public static void Lint(Strap s, int n)
        {
            for (int i = 0; i < n; i += 4)
                Lint((Vector3)s.Point(Random.Range(-0.8f, 0.8f), Random.Range(-0.8f, 0.8f), 0.05f) + Ball.Centre, Ply(s), 4);
        }

        /// <summary>Fibres and a breath of pale dust.</summary>
        public static void Lint(Vector3 at, Color c, int n)
        {
            if (!me)
                return;
            var k = Close(at);
            for (int i = 0, m = Few(n); i < m; i++)
                Emit(
                    me.lint,
                    at + Random.insideUnitSphere * (0.16f * k),
                    Past(at, Random.insideUnitSphere * (2.4f * k) + Vector3.up * 0.5f),
                    Vary(Color.Lerp(c, Cream, Random.Range(0.35f, 1f))),
                    Random.Range(0.09f, 0.2f) * k,
                    Random.Range(0.6f, 1.6f),
                    300
                );
            var pale = Color.Lerp(c, Cream, 0.7f);
            for (int i = 0, m = Mathf.Max(1, Few(n) / 4); i < m; i++)
                Emit(
                    me.dust,
                    at + Random.insideUnitSphere * (0.14f * k),
                    Past(at, Random.insideUnitSphere * (1.1f * k) + Vector3.up * 0.2f),
                    new Color(pale.r, pale.g, pale.b, Random.Range(0.18f, 0.34f)),
                    Random.Range(0.25f, 0.5f) * k,
                    Random.Range(0.35f, 0.75f)
                );
        }

        public static void Sparks(Vector3 at, Vector3 dir, int n, Color? c = null)
        {
            if (!me)
                return;
            n = Few(n);
            var k = Mathf.Lerp(0.3f, 1, Close(at));
            for (int i = 0; i < n; i++)
                Emit(
                    me.spark,
                    at,
                    Past(at, Cone(dir, 0.8f) * (Random.Range(3f, 11f) * k)),
                    c ?? Color.Lerp(new Color(1, 0.75f, 0.25f), new Color(1, 0.4f, 0.1f), Random.value),
                    Random.Range(0.02f, 0.05f) * k,
                    Random.Range(0.2f, 0.55f)
                );
            Glow(at, c ?? new Color(1, 0.7f, 0.3f), 0.6f, 0.12f);
        }

        /// <summary>A soft flash of light. Small ones (below a metre) stay small before the eyes.</summary>
        public static void Glow(Vector3 at, Color c, float size, float life)
        {
            if (me)
                Emit(me.glow, at, Vector3.zero, c, size < 1 ? size * Close(at) : size, life);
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
                    Past(at, Cone(Vector3.up, 0.7f) * (Random.Range(0.4f, 1f) * speed)),
                    Loose.ColorOf(Mat.Wool, Random.Range(0, 8)),
                    Random.Range(0.09f, 0.18f),
                    Random.Range(2f, 3.6f),
                    400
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
        /// <summary>
        /// A short bit of twine, one long: two plies twisted around each other, the second one darker, with pale frayed ends. turn and hook bend it.
        /// With `fat` it is a thick one for straps: the alpha of its colour tells the plies apart, see Fluff.shader.
        /// </summary>
        static Mesh Bit(float turn, float hook, float fat = 0)
        {
            const int rows = 9,
                seg = 4;
            float ply = 0.052f * Mathf.Max(1, fat),
                thick = 0.066f * Mathf.Max(1, fat),
                twist = fat > 0 ? 8 : 13;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            var tri = new List<int>();
            var line = new Vector3[rows];
            var way = new Vector3[rows];
            var at = Vector3.zero;
            var middle = Vector3.zero;
            for (int i = 0; i < rows; i++)
            {
                float s = i / (rows - 1f),
                    a = (s - 0.5f) * turn * 2,
                    b = (s - 0.5f) * (s - 0.5f) * hook * 4;
                way[i] = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b)).normalized;
                line[i] = at;
                at += way[i] / (rows - 1);
                middle += line[i] / rows;
            }
            for (int p = 0; p < 2; p++)
            {
                int first = v.Count;
                for (int i = 0; i < rows; i++)
                {
                    float s = i / (rows - 1f),
                        end = Mathf.Abs(s - 0.5f) * 2,
                        a = s * twist + p * Mathf.PI,
                        r = thick * (1 - 0.35f * Mathf.Pow(end, 6));
                    var x = Vector3.Cross(way[i], Vector3.forward).normalized;
                    var y = Vector3.Cross(x, way[i]);
                    var o = line[i] - middle + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * (ply * (1 + 0.6f * Mathf.Pow(end, 8)));
                    for (int j = 0; j < seg; j++)
                    {
                        var w = a + j * Mathf.PI * 2 / seg;
                        var d = x * Mathf.Cos(w) + y * Mathf.Sin(w);
                        v.Add(o + d * r);
                        n.Add(d);
                        // bright on the outside of the ply, dark in the groove, pale where it was cut
                        var tone =
                            (p == 0 || fat > 0 ? 1 : 0.76f)
                            * (
                                j == 0 ? 1
                                : j == 2 ? 0.62f
                                : 0.9f
                            );
                        tone = Mathf.Lerp(tone, 1, Mathf.Pow(end, 10) * 0.9f);
                        c.Add(fat > 0 ? new Color(1, tone * 0.9f, 1, p) : new Color(tone, tone, tone));
                        if (i == rows - 1)
                            continue;
                        int k = first + i * seg + j,
                            l = first + i * seg + (j + 1) % seg;
                        tri.Add(k);
                        tri.Add(k + seg);
                        tri.Add(l);
                        tri.Add(l);
                        tri.Add(k + seg);
                        tri.Add(l + seg);
                    }
                }
            }
            for (int e = 0; e < 2; e++) // frayed ends
            for (int f = 0; f < 5; f++)
            {
                var d = way[e * (rows - 1)] * (e * 2 - 1);
                var o = line[e * (rows - 1)] - middle;
                var x = Vector3.Cross(d, Vector3.forward).normalized;
                var y = Vector3.Cross(x, d);
                var a = f * 1.2566f + e;
                var side = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                var flat = Vector3.Cross(side, d);
                int k = v.Count;
                var wide = Mathf.Max(1, fat * 0.75f);
                v.Add(o + (side * 0.05f - flat * 0.016f) * wide - d * 0.02f);
                v.Add(o + (side * 0.05f + flat * 0.016f) * wide - d * 0.02f);
                v.Add(o + side * ((0.07f + 0.008f * f) * wide) + d * (0.045f + 0.014f * (f * 3 % 5)));
                for (int j = 0; j < 3; j++)
                {
                    n.Add(side);
                    c.Add(fat > 0 ? new Color(1, 1, 1, f % 2) : Color.white);
                    tri.Add(k + j);
                }
            }
            return Shape("Twine", v, n, c, tri);
        }

        /// <summary>A single fibre, one long: a thin strip with a bend, seen from all sides.</summary>
        static Mesh Hair()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            var tri = new List<int>();
            for (int p = 0; p < 2; p++)
            {
                int first = v.Count;
                var side = p == 0 ? Vector3.right : Vector3.forward;
                for (int i = 0; i < 6; i++)
                {
                    float s = i / 5f,
                        w = 0.028f * Mathf.Sin((0.12f + s * 0.76f) * Mathf.PI);
                    var o = new Vector3(Mathf.Sin(s * 4.1f) * 0.16f, s - 0.5f, Mathf.Cos(s * 3.1f) * 0.14f);
                    v.Add(o - side * w);
                    v.Add(o + side * w);
                    for (int j = 0; j < 2; j++)
                    {
                        n.Add(p == 0 ? Vector3.forward : Vector3.right);
                        c.Add(Color.white);
                    }
                    if (i == 5)
                        continue;
                    int k = first + i * 2;
                    tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
            }
            return Shape("Lint", v, n, c, tri);
        }

        static Mesh Shape(string name, List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> tri)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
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
