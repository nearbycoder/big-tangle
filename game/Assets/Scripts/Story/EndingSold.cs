using UnityEngine;

namespace BigTangle
{
    /// <summary>"Sold": very polite, very quick, and afterwards very quiet. The tune runs from 11.3 s to 44.5 s and leaves out its last note.</summary>
    public sealed partial class Ending
    {
        ParticleSystem money;
        Vector3 carHome;
        Quaternion carTurn;
        float humming = 1;
        Transform tail;
        static readonly (float t, Vector3 p)[] Road =
        {
            (17.4f, Worsted.CarAt),
            (19.2f, new Vector3(3.4f, 0, -45.9f)),
            (21.0f, new Vector3(-6, 0, -48.4f)),
            (22.8f, new Vector3(-22, 0, -50.6f)),
            (25.0f, new Vector3(-50, 0, -51)),
            (28f, new Vector3(-100, 0, -51)),
        };

        void StartSold()
        {
            var w = Home.Buyer;
            carHome = w.Car.position;
            carTurn = w.Car.rotation;
            eye0 = cam.position;
            look0 = eye0 + cam.forward * 3;
            palms = Pearl.Palms(cam);
            humming = 1;
            w.Reach = 0.9f;
            w.Bow = 0.4f;
            pearl.Fear = 0.6f;
        }

        void Sold(float dt)
        {
            float t = T;
            var w = Home.Buyer;
            var crowd = Home.Crowd;
            var moths = Home.Flock;
            Sfx.Loop("ambience_night", 0.16f, 1);
            humming = t < 21 ? 1 : 1 - Seg(21, 26.5f);
            if (humming > 0.01f)
                Sfx.Loop("hum_loop", 0.26f * humming, Mathf.Lerp(0.55f, 1.5f, humming));
            var cushion = Worsted.Cushion;
            float shut = Seg(5.2f, 6.1f);
            if (t < length)
            {
                if (w)
                    w.Gaze =
                        t < 3.4f ? pearl.Face
                        : t < 8.4f ? pearl.Face
                        : t < 11 ? cam.position
                        : null;
                if (crowd)
                    crowd.Watch = t < 26 ? Worsted.Case + Vector3.up * 2 : null;
            }
            else
            {
                Dark(dt, t);
                return;
            }
            // ---- 0: she looks at you the whole time
            if (t < 3.4f)
            {
                float k = EndingKit.Ease(t / 1.3f),
                    give = Seg(1.2f, 2.8f);
                var stand = Worsted.Bell + new Vector3(-0.25f, 1.52f, 1.05f);
                Cam(50, Vector3.Lerp(eye0, stand, k), Vector3.Lerp(look0, cushion + Vector3.up * 0.06f, k), Mathf.Lerp(Game.Prefs.fov, 52, k), 20, 0.6f);
                var seat = cam.TransformPoint(new Vector3(0, -0.315f, 0.63f));
                if (palms)
                    palms.localPosition = new Vector3(0, -0.36f - 0.12f * give - 0.4f * Seg(2.7f, 3.3f), 0.5f + 0.16f * give);
                pearl.Scale = 0.52f;
                pearl.Gaze = null;
                pearl.Fear = 0.75f;
                if (At(0.8f))
                    pearl.Coo(0.5f, 0.85f);
                if (give >= 1 || t > 2.75f)
                {
                    if (was <= 2.75f || At(2.75f))
                        pearl.InHand(false);
                    Stand(cushion, cam.position - cushion, 0.52f);
                }
                else
                {
                    pearl.transform.SetPositionAndRotation(
                        Vector3.Lerp(seat, cushion, give),
                        Quaternion.LookRotation(new Vector3(cam.position.x - cushion.x, 0, cam.position.z - cushion.z))
                    );
                }
                return;
            }
            if (palms)
            {
                Destroy(palms.gameObject);
                palms = null;
            }
            if (At(3.5f))
                pearl.InHand(false);
            if (t < 11.3f)
            {
                // ---- 3.4: a glass dome
                if (w.Dome)
                {
                    var off = new Vector3(-0.34f, 0, 0.02f);
                    var up = new Vector3(0, 1.25f, 0);
                    var on = new Vector3(0, 0.805f, 0);
                    w.Dome.localPosition =
                        t < 4.6f
                            ? Vector3.Lerp(off, new Vector3(-0.2f, 1.2f, 0), Seg(3.6f, 4.6f))
                            : Vector3.Lerp(Vector3.Lerp(new Vector3(-0.2f, 1.2f, 0), up, Seg(4.5f, 5.1f)), on, shut);
                }
                if (At(6.05f))
                {
                    Sfx.Play("pin", null, 0.5f, 1.7f, 0);
                    Sfx.Play("plink_12", null, 0.35f, 1, 0);
                }
                var tower = Tower.Top + Vector3.up * 4;
                Stand(cushion, t < 7.4f ? w.Dome.parent.forward : Vector3.Slerp(w.Dome.parent.forward, tower - cushion, Seg(7.2f, 8)), 0.52f);
                pearl.Gaze =
                    t < 5.1f ? null
                    : t < 6.6f ? cushion + Vector3.up * 2
                    : t < 7.6f ? null
                    : tower;
                pearl.Hint = t > 7.6f ? tower : null;
                pearl.Arms = 0.9f * Seg(6.2f, 6.8f);
                pearl.Fear = Mathf.Lerp(0.6f, 0.3f, Seg(6, 8));
                if (At(6.9f))
                    Sfx.Play("pearl_coo", null, 0.16f, 0.9f, 0);
                w.Bow = t < 8.4f ? 0.5f : 0.2f + 0.9f * Seg(9, 9.8f) * (1 - Seg(10.2f, 11));
                w.Reach = t < 6.2f ? 1 : 0;
                if (t < 8.2f)
                    Cam(
                        51,
                        cushion + w.Dome.parent.forward * 0.95f + w.Dome.parent.right * -0.28f + Vector3.up * 0.28f,
                        cushion + Vector3.up * 0.13f,
                        36,
                        5,
                        0.5f
                    );
                else
                    Cam(52, w.Head.position + new Vector3(-0.95f, -0.05f, 1.75f), w.Head.position + new Vector3(-0.12f, -0.05f, 0), 36, 5, 0.5f);
                if (At(3.7f))
                    film.Say(Speaker.Worsted, "Much obliged. She will be very comfortable.", 1.6f);
                if (At(8.5f))
                    film.Say(Speaker.Worsted, "One million. You may count it.", 1.6f);
                return;
            }
            // ---- 11.3: the suitcase
            if (At(11.35f) || w.Body.gameObject.activeSelf)
            {
                w.Body.gameObject.SetActive(false);
                w.Dome.parent.gameObject.SetActive(false);
                pearl.gameObject.SetActive(false);
                Money();
                w.Money.rotation = Quaternion.Euler(0, 168, 0);
                Sfx.Play("cash_big", null, 0.3f, 0.8f);
            }
            if (money)
            {
                var e = money.emission;
                e.rateOverTime =
                    (
                        t < 12 ? 0
                        : t < 18 ? 34
                        : t < 30 ? 26
                        : t < 40 ? 16
                        : 0
                    ) * (Game.Light ? 0.5f : 1);
                var s = money.shape;
                bool wide = t > 18;
                s.scale = wide ? new Vector3(52, 0.5f, 46) : new Vector3(0.62f, 0.05f, 0.36f);
                money.transform.position = wide ? new Vector3(0, 0.5f, -8) : Worsted.CaseTop;
            }
            if (t < 17.4f)
            {
                float k = Mathf.InverseLerp(11.3f, 17.4f, t);
                Cam(
                    53,
                    Worsted.Case + new Vector3(0.75f, 1.42f + 0.3f * k, -1.75f - k * 0.5f),
                    Worsted.Case + new Vector3(-0.1f, Mathf.Lerp(1.02f, 5.2f, EndingKit.Ease((k - 0.3f) * 1.5f)), 0.6f + 2 * k),
                    Mathf.Lerp(46, 62, k),
                    3
                );
                if (At(13.2f))
                    film.Say(Speaker.Dot, "Well. That's the roof fixed.", 1.8f);
                if (At(14.6f))
                    Sfx.Play("door", w.Car.position, 0.8f);
                if (At(16.0f))
                    Sfx.Play("engine_car", w.Car.position, 0.8f, 1, 0, 0, 90);
            }
            // ---- 17.4: the car. A small warm light in the back window
            if (t > 17.0f && w.Car.gameObject.activeSelf)
            {
                var at = Path(Road, t);
                var d = Path(Road, t + 0.1f) - Path(Road, t - 0.1f);
                if (t > 17.5f && d.sqrMagnitude > 1e-5f)
                    w.Car.SetPositionAndRotation(
                        at,
                        Quaternion.Slerp(w.Car.rotation, Quaternion.LookRotation(d) * Quaternion.Euler(0, 90, 0), EndingKit.Follow(4, dt))
                    );
                if (!tail)
                {
                    var l = new GameObject("Her light").AddComponent<Light>();
                    tail = l.transform;
                    tail.SetParent(w.Car, false);
                    tail.localPosition = new Vector3(1.9f, 1.35f, 0);
                    l.color = Warm;
                    l.range = 4;
                    l.intensity = 2.5f;
                }
                if ((blinkAt -= dt) < 0 && t < 26)
                {
                    blinkAt = 0.05f;
                    Fx.Glow(w.Car.TransformPoint(1.62f, 1.27f, 0), Warm * 0.55f, 0.55f, 0.16f);
                    if (t > 18 && Random.value < 0.35f)
                        Fx.Dust(
                            w.Car.TransformPoint(2.3f, 0.2f, Random.Range(-0.7f, 0.7f)),
                            Vector3.up * 0.3f + w.Car.right * 0.6f,
                            new Color(0.55f, 0.42f, 0.42f),
                            1
                        );
                }
            }
            if (t is >= 17.4f and < 26)
            {
                Cam(
                    54,
                    Vector3.Lerp(new Vector3(0.4f, 1.55f, -41.6f), new Vector3(-0.6f, 1.75f, -42.2f), Seg(17.4f, 24)),
                    w.Car.position + Vector3.up * Mathf.Lerp(0.9f, 1.6f, Seg(20, 26)),
                    Mathf.Lerp(54, 34, Seg(20.5f, 26)),
                    4
                );
                if (At(20.4f))
                    Sfx.Play("engine_car", w.Car.position, 0.5f, 0.85f, 0, 0, 120);
            }
            // ---- 26: the hum stops, and then the windows
            if (t >= 26)
            {
                if (w.Car.gameObject.activeSelf)
                    w.Car.gameObject.SetActive(false);
                Houses();
                dimmed = true;
                foreach (var b in Breakers)
                {
                    if (At(b.t))
                    {
                        Cut(1, b.r);
                        Sfx.Play("striker_hit", null, 0.34f, 0.5f, 0);
                        Sfx.Play("ui_tick", null, 0.4f, 0.4f, 0);
                    }
                    if (t > b.t)
                        for (int i = 0; i < houses.Count; i++)
                            if (new Vector2(houses[i].at.x, houses[i].at.z).magnitude > b.r)
                                lit[i] = Mathf.MoveTowards(Mathf.Min(lit[i], 0.98f), 0, dt * 3);
                }
                if (crowd)
                {
                    crowd.Lanterns = 1 - Seg(35.5f, 39);
                    crowd.Sad = Seg(27, 33);
                }
                night = Mathf.Lerp(1.5f, 1, Seg(30, 40));
                if (moths)
                {
                    moths.Centre = new Vector3(0, Mathf.Lerp(0, 70, Seg(33, 45)), 0);
                    moths.Radius = Mathf.Lerp(13.5f, 24, Seg(33, 45));
                }
                if (At(33.5f))
                    Sfx.Play("moth_away", C + Vector3.up * 9, 0.5f, 0.8f, 0, 0, 120);
                if (t < 37.4f)
                {
                    float k = Mathf.InverseLerp(26, 37.4f, t);
                    Cam(
                        55,
                        Vector3.Lerp(new Vector3(-31, 15, -47), new Vector3(-25, 19, -50), k),
                        Vector3.Lerp(new Vector3(-2, 3.5f, -10), new Vector3(0, 4, -6), k),
                        48,
                        3,
                        0.7f
                    );
                }
                else
                {
                    float k = Mathf.InverseLerp(37.4f, 46.5f, t);
                    Cam(56, new Vector3(Mathf.Lerp(-3.4f, -2.6f, k), 1.5f, Mathf.Lerp(-28, -24.5f, k)), C + new Vector3(0, -1.6f, 0), 50, 3, 0.6f);
                    if (At(40.5f))
                        film.Say(Speaker.Dot, "Well. That's that, then.", 2.6f);
                }
            }
        }

        float blinkAt;

        /// <summary>The town switches off from the outside in, one breaker at a time. The ring of lights around the ball goes last.</summary>
        static readonly (float t, float r)[] Breakers = { (28.3f, 60), (29.6f, 46), (30.9f, 38), (32.1f, 31), (33.3f, 24), (34.5f, 16), (35.6f, -9) };

        /// <summary>Banknotes that fall up.</summary>
        void Money()
        {
            if (money)
                return;
            var g = new GameObject("Money");
            g.SetActive(false);
            g.transform.SetParent(stage.transform, false);
            money = g.AddComponent<ParticleSystem>();
            var m = money.main;
            m.loop = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8, 13);
            m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.15f);
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(-3.1f, 3.1f);
            m.startColor = new ParticleSystem.MinMaxGradient(EndingKit.Hex("#6FA56C"), EndingKit.Hex("#B4D3A0"));
            m.maxParticles = Game.Light ? 160 : 420;
            m.gravityModifier = -0.02f;
            var s = money.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(0.62f, 0.05f, 0.36f);
            var e = money.emission;
            e.rateOverTime = 0;
            var v = money.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);
            v.y = new ParticleSystem.MinMaxCurve(0.9f, 2.1f);
            v.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.55f);
            var n = money.noise;
            n.enabled = true;
            n.strength = 0.55f;
            n.frequency = 0.35f;
            n.quality = ParticleSystemNoiseQuality.Low;
            var o = money.rotationOverLifetime;
            o.enabled = true;
            o.separateAxes = true;
            o.x = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
            o.y = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
            o.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            var z = money.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.05f, 1), new Keyframe(0.88f, 1), new Keyframe(1, 0))
            );
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = EndingKit.Silk(6, new Color(1, 1, 1), 0.55f);
            r.applyActiveColorSpace = false;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Note();
            r.alignment = ParticleSystemRenderSpace.Local;
            r.enableGPUInstancing = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(true);
            money.Play();
        }

        /// <summary>A bent banknote, seen from both sides.</summary>
        static Mesh Note()
        {
            const int n = 5;
            var v = new Vector3[n * 4];
            var c = new Color32[n * 4];
            var t = new int[(n - 1) * 12];
            for (int i = 0; i < n; i++)
            for (int k = 0; k < 4; k++)
            {
                float x = i / (n - 1f) - 0.5f;
                v[i * 4 + k] = new Vector3(x * 0.17f, Mathf.Cos(x * 3) * 0.020f, (k % 2 - 0.5f) * 0.074f);
                c[i * 4 + k] = new Color32(255, 255, 255, 255);
            }
            for (int i = 0, k = 0; i < n - 1; i++)
            {
                int a = i * 4;
                foreach (var q in new[] { a, a + 1, a + 4, a + 1, a + 5, a + 4, a + 2, a + 6, a + 3, a + 3, a + 6, a + 7 })
                    t[k++] = q;
            }
            var m = new Mesh
            {
                name = "Note",
                vertices = v,
                colors32 = c,
                uv = new Vector2[v.Length],
                triangles = t,
            };
            m.RecalculateNormals();
            return m;
        }

        void EndSold()
        {
            if (palms)
            {
                Destroy(palms.gameObject);
                palms = null;
            }
            var w = Home.Buyer;
            w.Body.gameObject.SetActive(false);
            w.Dome.parent.gameObject.SetActive(false);
            w.Car.gameObject.SetActive(false);
            pearl.gameObject.SetActive(false);
            Houses();
            dimmed = true;
            Cut(1, -9);
            for (int i = 0; i < lit.Count; i++)
                lit[i] = 0;
            if (Home.Crowd)
            {
                Home.Crowd.Lanterns = 0;
                Home.Crowd.Sad = 1;
            }
        }

        /// <summary>Behind the credits: the town, dark.</summary>
        void Dark(float dt, float t)
        {
            night = 1;
            if (money)
            {
                var e = money.emission;
                e.rateOverTime = 0;
            }
            if (Home.Flock)
                Home.Flock.Centre = Vector3.up * 400;
            float a = 3.45f + (t - length) * 0.012f;
            Cam(60, Ring(a, 43, 15), C + Vector3.down * 1, 46, 2, 0.5f);
        }
    }
}
