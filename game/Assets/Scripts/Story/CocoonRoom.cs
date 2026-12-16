using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The hollow: its walls, its floor of silk threads, the weak pull in there, and the way out.</summary>
    public sealed partial class Cocoon
    {
        static readonly int Steps = Shader.PropertyToID("_SilkStep");
        readonly Vector4[] steps = new Vector4[6];
        int nextStep;
        float walked,
            sink,
            sinkSpeed,
            below;
        bool onWeb,
            corridor;
        Vector3 lastFeet;
        Transform web;
        Material webMat;

        /// <summary>Where the way out ends, outside the ball.</summary>
        public static readonly Vector3 Door = new(0, 1.2f, -9.6f);
        static readonly Vector3 In = new(0, 7.62f, -1.9f),
            Out = new(0, 1.75f, -8.3f);

        static Vector3[] Walls()
        {
            var v = new Vector3[34];
            for (int i = 0; i < v.Length; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / v.Length,
                    r = Mathf.Sqrt(1 - y * y),
                    a = i * 2.3999632f;
                v[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            return v;
        }

        /// <summary>Has somebody been here?</summary>
        static bool RoomOpen
        {
            get
            {
                int n = 0;
                foreach (var d in Walls())
                    if (Ball.I.Density(C + d * 2.45f) < 0)
                        n++;
                return n > 30;
            }
        }

        /// <summary>Makes sure that the hollow is all there (it can have been interrupted by somebody going to bed).</summary>
        void Carve()
        {
            foreach (var d in Walls())
                if (Ball.I.Density(C + d * 2.6f) > -0.1f)
                    Ball.I.Dig(C + d * 1.92f, 0.97f, 99, 6, C, 0, 0);
        }

        void BuildRoom()
        {
            const int seg = 40,
                rings = 5;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j <= rings; j++)
            for (int i = 0; i <= seg; i++)
            {
                float a = i * 6.28319f / seg,
                    r = 2.4f * j / rings;
                var p = new Vector3(Mathf.Cos(a) * r, 0.02f * j * j / 6, Mathf.Sin(a) * r);
                v.Add(p);
                uv.Add(new Vector2(p.x, p.z));
                c.Add(Color.white);
                n.Add(Vector3.up);
                if (j == rings || i == seg)
                    continue;
                int q = j * (seg + 1) + i;
                t.Add(q);
                t.Add(q + seg + 1);
                t.Add(q + 1);
                t.Add(q + 1);
                t.Add(q + seg + 1);
                t.Add(q + seg + 2);
            }
            var m = new Mesh { name = "Web" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(c);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            webMat = EndingKit.Silk(1, Color.white, 1.2f);
            var g = new GameObject("Web") { layer = Layers.Fx };
            web = g.transform;
            web.SetParent(transform, false);
            web.position = new Vector3(0, WebY, 0);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r2 = g.AddComponent<MeshRenderer>();
            r2.sharedMaterial = webMat;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static readonly int[] Ambients = { Shader.PropertyToID("_BT_AmbSky"), Shader.PropertyToID("_BT_AmbSide"), Shader.PropertyToID("_BT_AmbGround") };

        /// <summary>Eyes get used to it: near the middle the day stays outside, the headlamp goes down and the only light is hers.</summary>
        void Mood()
        {
            if (Now is Step.Held or Step.Film)
                P.Lamp.intensity *= 0.22f; // she is the lantern now
            float r = (P.Cam.transform.position - C).magnitude,
                near = Mathf.InverseLerp(5.2f, 3.3f, r);
            if (near <= 0)
                return;
            float deep = Now is Step.Shut ? 0 : Mathf.InverseLerp(3.9f, 2.7f, r) * Mathf.Clamp01(glow * 2);
            P.Lamp.intensity *= Mathf.Lerp(1 - 0.72f * near, 0, deep);
            if (deep <= 0)
                return;
            var k = Vector4.Lerp(Vector4.one, new Vector4(0.24f, 0.13f, 0.17f, 1), deep);
            foreach (var id in Ambients)
                Shader.SetGlobalVector(id, Vector4.Scale(Shader.GetGlobalVector(id), k));
        }

        /// <summary>Orla wrote it five times. One is enough: it leans on the wall, a little to the side of the way in.</summary>
        void OneCard()
        {
            Spots.Item keep = null;
            foreach (var a in Spots.I.All)
            {
                if (a.card != "p12" || a.gone)
                    continue;
                if (keep == null)
                {
                    keep = a;
                    continue;
                }
                a.gone = true;
                if (a.go)
                    Destroy(a.go);
                a.go = null;
            }
            if (keep == null)
                return;
            var d = touchAt.sqrMagnitude > 0.1f ? touchAt : Vector3.back;
            d.y = 0;
            d = Quaternion.Euler(0, 118, 0) * (d.sqrMagnitude < 0.05f ? Vector3.back : d.normalized);
            var at = d * 2.62f + Vector3.up * 0.12f;
            var turn = Quaternion.LookRotation(-d + Vector3.up * 0.15f);
            keep.spot.at = at;
            keep.spot.turn = turn;
            if (keep.go)
                keep.go.transform.SetPositionAndRotation(C + at, turn);
        }

        void Shift(Vector3 by)
        {
            P.Feet += by;
            P.transform.position += by;
            P.Cam.transform.position += by;
        }

        void Wave(Vector3 at, float power)
        {
            steps[nextStep] = new Vector4(at.x, at.z, 0, power);
            nextStep = (nextStep + 1) % steps.Length;
        }

        /// <summary>Holds the player up, softly. Runs after the player has moved.</summary>
        void Floor(float dt)
        {
            for (int i = 0; i < steps.Length; i++)
                steps[i].z += dt;
            Shader.SetGlobalVectorArray(Steps, steps);
            float k =
                Now is Step.Shut ? 0
                : Now == Step.Gone ? 0.35f
                : glow;
            webMat.SetFloat("_Show", k);
            web.gameObject.SetActive(k > 0.01f);
            web.position = new Vector3(0, WebY + sink, 0);
            sinkSpeed += (-sink * 95 - sinkSpeed * 8.5f) * dt;
            sink = Mathf.Clamp(sink + sinkSpeed * dt, -0.45f, 0.12f);
            if (Now == Step.Held)
                Glide();
            if (!Inside || P.Frozen)
            {
                onWeb = false;
                return;
            }
            if (P.BootsOn && (P.Body - C).magnitude < 2.05f)
            {
                P.BootsOn = false;
                Sfx.Play("boots_off", null, 0.6f);
                if (!warned)
                {
                    warned = true;
                    Bus.Note("Velcro doesn't hold on silk");
                }
            }
            if (P.BootsOn)
            {
                onWeb = false;
                return;
            }
            // weak pull: everything takes its time in here, and holding jump floats
            float up = Controls.Jump && !P.Grounded ? 19.5f : 10.5f;
            if (P.Velocity.y < 2.3f || up < 15)
                P.Velocity.y += up * dt;
            P.Velocity.y = Mathf.Max(P.Velocity.y, -4.5f);
            float flat = new Vector2(P.Feet.x, P.Feet.z).magnitude,
                y = WebY + sink - P.Feet.y;
            if (flat < 2.45f && y > 0 && y < 0.6f && P.Velocity.y <= 0.8f)
            {
                if (!onWeb)
                {
                    var v = -P.Velocity.y;
                    sinkSpeed -= Mathf.Clamp(v * 0.5f, 0.3f, 2.4f);
                    Wave(P.Feet, Mathf.Clamp(0.5f + v * 0.2f, 0.6f, 1.4f));
                    Sfx.Play("plink_04", null, 0.3f, 0.5f, 0.02f);
                    Sfx.Play("creak", null, 0.10f, 1.9f);
                    lastFeet = P.Feet;
                }
                onWeb = true;
                Shift(Vector3.up * Mathf.Min(y, dt * 6 + y * 0.6f));
                P.Velocity.y = Mathf.Max(P.Velocity.y, 0);
                P.Grounded = true;
                sinkSpeed -= dt * 4.5f;
                walked += (P.Feet - lastFeet).magnitude;
                lastFeet = P.Feet;
                if (walked > 0.75f)
                {
                    walked = 0;
                    Wave(P.Feet, 0.7f);
                    sinkSpeed -= 0.28f;
                    Sfx.Play("plink_" + Random.Range(2, 8).ToString("00"), null, 0.13f, 0.5f, 0.02f);
                }
            }
            else
            {
                onWeb = false;
                if (y >= 0.6f && flat < 2.6f)
                {
                    P.Velocity.y = Mathf.Lerp(P.Velocity.y, 3.2f, EndingKit.Follow(6, dt));
                }
            } // came in from below: up you go
        }

        /// <summary>Nobody falls hard with Pearl in their hands.</summary>
        void Glide()
        {
            bool falls = !P.BootsOn && !P.Grounded && P.Velocity.y < -2.2f && !P.Frozen;
            if (falls && P.Velocity.y < -3.4f)
                P.Velocity.y = -3.4f;
            if (Pearl.I)
            {
                Pearl.I.Flap = Mathf.MoveTowards(Pearl.I.Flap, falls ? 0.9f : 0, Time.deltaTime * 5);
                if (falls)
                    Sfx.Play("pearl_wing", null, 0.35f, 1.2f, 0.05f, 0.45f);
            }
        }

        /// <summary>The ball opens a way out towards the gate and lets in the night.</summary>
        void Corridor(bool atOnce)
        {
            if (corridor)
                return;
            corridor = true;
            if (atOnce)
            {
                foreach (var (p, r) in Way())
                    if (Ball.I.Density(p) > -0.3f)
                        Ball.I.Dig(p, r, 99, 6, p + Vector3.back, 0, 0);
                var near = new List<Strap>();
                Ball.I.straps.Near(Out - C, 2.6f, near);
                foreach (var s in near)
                {
                    if (!s.on)
                        continue;
                    s.on = false;
                    Ball.I.straps.Touch(s);
                }
            }
            else
                StartCoroutine(Part());
        }

        static IEnumerable<(Vector3, float)> Way()
        {
            for (float t = 0; t <= 1.001f; t += 0.0625f)
            {
                var p = Vector3.Lerp(In, Out, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
                yield return (p, Mathf.Lerp(1.15f, 1.62f, Mathf.Clamp01(t * 2)));
            }
        }

        IEnumerator Part()
        {
            Sfx.Play("creak", Out, 0.7f, 0.6f);
            Bus.Shake(0.12f);
            int n = 0;
            foreach (var (p, r) in Way())
            {
                Ball.I.Dig(p, r, 99, 6, p + Vector3.back, 0, 0);
                Fx.Dust(p, Vector3.back, new Color(1, 0.9f, 0.75f), 5);
                Fx.Sparkle(p, Warm, 7, r * 0.7f);
                Fx.Strands(p, Vector3.back, Loose.ColorOf(Mat.Wool, n), 8);
                Sfx.Play("zip", p, 0.45f, 0.7f + n * 0.03f);
                Sfx.Play("plink_" + Mathf.Max(1, 16 - n).ToString("00"), p, 0.3f, 1, 0);
                n++;
                yield return new WaitForSeconds(0.1f);
            }
            var near = new List<Strap>();
            Ball.I.straps.Near(Out - C, 2.6f, near);
            foreach (var s in near)
            {
                if (!s.on)
                    continue;
                Ball.I.Cut(s);
                yield return new WaitForSeconds(0.05f);
                if (s.on)
                {
                    Ball.I.Pull(s, Out + new Vector3(Random.Range(-4f, 4f), 1.5f, -5), 0, 0.6f, 0);
                    Sfx.Play("zip", Out, 0.5f, 0.9f);
                }
            }
        }
    }
}
