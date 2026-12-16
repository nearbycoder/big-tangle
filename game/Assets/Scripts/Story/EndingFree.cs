using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>"Let Go": open hands on the water tower. Every picture hangs on the music: the box alone until 19.8 s, the second strain at 34.8, the key change at 49.3, the last chord at 82.6.</summary>
    public sealed partial class Ending
    {
        Vector3 rail,
            outward,
            side,
            own,
            ownOut,
            eye0,
            look0;
        Transform palms;
        PearlGrown grown;
        SilkRibbon trail;
        readonly List<SilkRibbon> silk = new();
        Material shell;
        Transform shellAt;
        Light shine;
        float strapWait;
        int strapAt;
        float flutter;
        static readonly Vector3 High = new(0, 22.4f, 0);
        (float t, Vector3 p)[] small,
            big;

        void StartFree()
        {
            var f = Tower.I.transform.forward;
            outward = Quaternion.AngleAxis(28, Vector3.up) * f;
            side = Vector3.Cross(Vector3.up, outward);
            rail = Tower.Top + outward * 3.70f + Vector3.up * 1.13f;
            var d = P.Feet - Tower.Top;
            d.y = 0;
            ownOut = d.sqrMagnitude < 0.2f ? outward : d.normalized;
            own = Tower.Top + ownOut * 3.70f + Vector3.up * 1.13f;
            eye0 = cam.position;
            look0 = eye0 + cam.forward * 3;
            palms = Pearl.Palms(cam);
            shine = new GameObject("Her light").AddComponent<Light>();
            shine.transform.SetParent(stage.transform, false);
            shine.color = Warm;
            shine.range = 12;
            shine.intensity = 0;
            shine.shadows = LightShadows.None;
            trail = new SilkRibbon("Her trail", 56, 0.16f, new Color(1, 0.85f, 0.6f), stage.transform, 1.6f, 1.6f) { Show = 0 };
            for (int i = 0; i < trail.Wide.Length; i++)
                trail.Wide[i] = Mathf.Clamp01(i / 4f) * (1 - i / 55f);
            var low = rail + outward * 1.4f - side * 3.4f;
            low.y = 2.3f; /* beside the street lamp, not into it */
            small = new[]
            {
                (19.2f, low),
                (20.7f, new Vector3(13.6f, 2.7f, 31)),
                (22.0f, new Vector3(14.6f, 3.1f, 20)),
                (23.5f, new Vector3(14.4f, 2.7f, 8)),
                (25.0f, new Vector3(12.8f, 2.4f, -5)),
                (26.2f, new Vector3(8.4f, 2.5f, -14.4f)),
                (27.2f, new Vector3(1.6f, 3.2f, -17)),
                (28.6f, new Vector3(-6.4f, 5, -14.4f)),
                (30.0f, new Vector3(-12.6f, 8, -5)),
                (31.4f, new Vector3(-11.4f, 11.6f, 7)),
                (32.8f, new Vector3(-2, 15.2f, 12)),
                (34.1f, new Vector3(8, 18.6f, 5.5f)),
                (35.4f, new Vector3(4.6f, 21.2f, -3)),
                (37.2f, High),
                (50f, High),
            };
            big = new[]
            {
                (49.3f, High),
                (53.2f, High + new Vector3(0, 0.6f, -0.5f)),
                (55.0f, new Vector3(0, 19.5f, -9)),
                (57.0f, new Vector3(0.5f, 11.6f, -24)),
                (59.0f, new Vector3(4, 10.6f, -41)),
                (61.0f, new Vector3(19, 13, -46)),
                (63.2f, new Vector3(33, 14.5f, -27)),
                (66.0f, new Vector3(27, 13, 3)),
                (69.0f, new Vector3(6, 14, 25)),
                (72.0f, new Vector3(-20, 12.5f, 14)),
                (74.6f, new Vector3(-20, 13, -12)),
                (77.0f, new Vector3(-13, 20, -19)),
                (79.4f, new Vector3(-5, 34, -13)),
                (82.6f, new Vector3(-6, 62, -22)),
                (87f, new Vector3(-16, 118, -70)),
            };
        }

        void Stand(Vector3 at, Vector3 ahead, float scale)
        {
            ahead.y *= 0.3f;
            pearl.transform.SetPositionAndRotation(at, Quaternion.LookRotation(ahead.sqrMagnitude < 1e-4f ? Vector3.back : ahead));
            pearl.Scale = scale;
        }

        void Wings(float gap)
        {
            if ((flutter -= Time.deltaTime) < 0)
            {
                flutter = gap;
                Sfx.Play("pearl_wing", pearl.transform.position, 0.45f, 1.15f, 0.06f, 0.05f, 70);
            }
        }

        void Free(float dt)
        {
            float t = T;
            var crowd = Home.Crowd;
            var moths = Home.Flock;
            Sfx.Loop("ambience_night", 0.16f * (1 - Seg(44, 49)), 1);
            if (crowd)
                crowd.Watch =
                    t < 12 ? null
                    : grown ? grown.transform.position
                    : pearl ? pearl.transform.position
                    : new Vector3(-20, 90, -60);
            // ---- 0: two hands, open
            if (t < 4.1f)
            {
                var k = EndingKit.Ease(t / 2.4f);
                var stand = own - ownOut * 0.92f + Vector3.up * 0.52f;
                Cam(
                    0,
                    Vector3.Lerp(eye0, stand, k),
                    Vector3.Lerp(look0, own + ownOut * 0.5f + Vector3.up * 0.02f, k),
                    Mathf.Lerp(Game.Prefs.fov, 58, k),
                    20,
                    0.6f
                );
                var seat = cam.TransformPoint(new Vector3(0, -0.315f, 0.63f));
                float go = Mathf.InverseLerp(2.5f, 3.25f, t);
                if (palms)
                    palms.localPosition = new Vector3(0, -0.36f - 0.03f * Seg(0.2f, 1) - 0.5f * Seg(3.2f, 4), 0.5f + 0.05f * Seg(0.2f, 1));
                if (t < 2.5f)
                {
                    pearl.transform.SetPositionAndRotation(seat, cam.rotation * Quaternion.Euler(14, 180 + 130 * Seg(0.9f, 1.6f), 0));
                    pearl.Scale = 0.52f;
                    pearl.Gaze =
                        t < 1 ? null
                        : t < 2.1f ? High + Vector3.up * 30
                        : null;
                }
                else
                {
                    if (At(2.5f) || was < 2.5f)
                    {
                        pearl.InHand(false);
                        pearl.Hop();
                        Sfx.Play("jump", null, 0.15f, 1.7f);
                    }
                    var e = EndingKit.Ease(go);
                    Stand(Vector3.Lerp(seat, own, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * 0.12f), ownOut, 0.54f);
                    pearl.Gaze = null;
                }
                if (At(1.3f))
                    pearl.Coo(0.5f, 1.1f);
                return;
            }
            if (palms)
            {
                Destroy(palms.gameObject);
                palms = null;
            }
            // ---- 4.1: alone on the rail. It is a long way down, and she knows
            if (t < 9.5f)
            {
                var at = rail + outward * (0.05f * Seg(5.0f, 5.4f));
                Stand(at, Vector3.Slerp(outward, -outward + side, Seg(6.9f, 7.4f) * (1 - Seg(8.2f, 8.6f))), 0.54f);
                Cam(
                    1,
                    rail - outward * Mathf.Lerp(0.95f, 0.82f, Seg(4, 9.5f)) + side * 0.92f + Vector3.up * 0.30f,
                    at + Vector3.up * 0.13f + (outward - side * 0.6f) * 0.10f,
                    37,
                    8,
                    0.6f
                );
                if (At(4.2f))
                    pearl.InHand(false);
                if (At(5.0f))
                    pearl.Hop();
                pearl.Gaze =
                    t < 5.4f ? High + Vector3.up * 20
                    : t < 6.9f ? rail + outward * 2 - Vector3.up * 8
                    : t < 8.2f ? null
                    : rail + outward * 9 + Vector3.up * 2;
                pearl.Fear = 0.75f * Seg(5.4f, 6.2f) * (1 - Seg(7.0f, 7.6f)) + 0.15f;
                pearl.Tilt = 14 * Seg(7.2f, 7.5f) * (1 - Seg(8.2f, 8.5f));
                pearl.Flap = 0.75f * Seg(8.5f, 9.3f);
                pearl.Arms = Seg(8.6f, 9.3f);
                if (At(7.4f))
                    pearl.Coo(0.65f, 0.95f);
                if (t > 8.6f)
                    Wings(0.5f);
                return;
            }
            // ---- 9.5: the jump
            if (t < 15.4f)
            {
                var off = rail + outward * 0.9f + Vector3.up * 0.42f;
                float k = Seg(10.3f, 11.5f);
                pearl.Now = t > 10.3f ? Pearl.Mood.Wings : Pearl.Mood.Calm;
                float dip = Mathf.Sin(Mathf.Clamp01((t - 10.3f) / 1.1f) * Mathf.PI * 2) * -0.16f;
                var at =
                    Vector3.Lerp(rail + outward * 0.05f, off + outward * (0.7f * Seg(12.4f, 14)), k)
                    + Vector3.up * dip
                    + new Vector3(Mathf.Sin(t * 3.1f), Mathf.Sin(t * 4.3f), Mathf.Cos(t * 2.7f)) * (0.055f * k);
                var face = t < 12.9f ? outward : Vector3.Slerp(outward, -outward, Seg(12.9f, 13.5f));
                if (t > 14.5f)
                {
                    at += Vector3.down * (0.12f * Mathf.Abs(Mathf.Sin((t - 14.5f) * 9)));
                    pearl.Flap = Mathf.Abs(Mathf.Sin(t * 7));
                    pearl.Now = Pearl.Mood.Calm;
                }
                Stand(at, face, 0.56f);
                pearl.Fear = t > 14.5f ? 0.8f : 0.1f;
                pearl.Arms = t < 14.5f ? 1 : 0.5f;
                pearl.Gaze =
                    t < 12.4f ? at + outward * 4 + Vector3.up
                    : t < 14.6f ? null
                    : at + Vector3.down * 5;
                Wings(t > 14.5f ? 0.23f : 0.42f);
                if (At(10.3f))
                {
                    pearl.Hop();
                    pearl.Coo(0.7f, 1.2f);
                }
                if (At(13.4f))
                    pearl.Coo(0.8f, 1.05f);
                if (t < 12.3f)
                    Cam(2, rail + outward * 2.1f - side * 0.75f + Vector3.up * 0.35f, at + Vector3.up * 0.12f, 36, 5, 0.6f);
                else
                    Cam(3, rail - outward * 1.15f + side * 0.22f + Vector3.up * 0.55f, at + Vector3.up * 0.08f, 44, 4, 0.7f);
                return;
            }
            // ---- 15.4: the fall
            if (t < 19.2f)
            {
                float u = (t - 15.4f) / 3.8f;
                var top = rail + outward * 1.6f + Vector3.up * 0.3f;
                var low = small[0].p;
                var at = Vector3.Lerp(top, low, u * u * 0.75f + u * 0.25f);
                at += side * (Mathf.Sin(t * 5) * 0.12f);
                pearl.Now = Pearl.Mood.Falling;
                pearl.Fear = 1;
                pearl.Arms = 1;
                pearl.Gaze = top + Vector3.up * 6;
                pearl.transform.SetPositionAndRotation(
                    at,
                    Quaternion.LookRotation(outward) * Quaternion.Euler(Mathf.Sin(t * 4) * 40, t * 160, Mathf.Sin(t * 3.1f) * 50)
                );
                pearl.Scale = Mathf.Lerp(0.56f, 0.95f, u);
                Sfx.Loop("dust_devil_loop", 0.28f * u, 0.8f + u * 0.7f);
                foreach (var b in new[] { 15.7f, 16.05f, 17.0f, 17.32f, 18.15f, 18.45f })
                    if (At(b))
                    {
                        Sfx.Play("land", null, 0.8f, 0.42f, 0);
                        Bus.Shake(0.02f);
                    }
                if (At(15.5f))
                    Sfx.Play("pearl_coo", null, 0.7f, 1.45f);
                pearl.Lift = 0.55f;
                shine.transform.position = at + (cam.position - at).normalized * 1.1f;
                shine.intensity = 2.5f;
                shine.range = 7;
                if (t < 17.4f)
                    Cam(4, Vector3.Lerp(top + Vector3.up * 1.5f - outward * 0.5f, at + Vector3.up * 2.6f, 0.35f), at, 48, 9, 0.8f);
                else
                    Cam(5, low - Tower.I.transform.forward * -7.5f + side * 1.2f + Vector3.down * 0.9f, at + Vector3.up * 0.1f, 33, 10, 0.6f);
                return;
            }
            // ---- 19.2: the wind
            if (t < 49.3f)
            {
                Rise(dt, t, crowd, moths);
                return;
            }
            if (t < length)
            {
                Fly(dt, t, crowd, moths);
                return;
            }
            Aftermath(dt, t);
        }

        void Rise(float dt, float t, EndingCrowd crowd, EndingMoths moths)
        {
            var at = Path(small, t);
            var ahead = Path(small, t + 0.12f) - Path(small, t - 0.05f);
            float hover = Seg(36, 37.4f);
            pearl.Now = Pearl.Mood.Wings;
            pearl.Fear = 0;
            pearl.Arms = 0.5f;
            float grow = t < 27 ? Mathf.Lerp(0.95f, 1.25f, Seg(19.2f, 24)) : Mathf.Lerp(1.25f, 2.3f, Seg(27, 35));
            at += Vector3.up * (Mathf.Sin(t * 2.2f) * 0.12f * (1 + hover));
            pearl.Scale = grow;
            pearl.Gaze =
                t < 36 ? at + ahead.normalized * 6 + Vector3.up
                : t < 39.6f ? null
                : at + Vector3.up * 20;
            var flat = new Vector3(ahead.x, 0, ahead.z);
            var look = hover > 0.5f ? Quaternion.Euler(0, 205, 0) : Quaternion.LookRotation(flat.sqrMagnitude < 1e-4f ? Vector3.back : flat);
            pearl.transform.SetPositionAndRotation(
                at,
                t < 19.5f
                    ? look
                    : Quaternion.Slerp(
                        pearl.transform.rotation,
                        look * Quaternion.Euler(Mathf.Clamp(-ahead.y * 22, -30, 30) + 12 * (1 - hover), 0, 0),
                        EndingKit.Follow(7, dt)
                    )
            );
            shine.transform.position = at + Vector3.up * 0.4f;
            shine.intensity = 3 + 7 * Seg(27, 30) * (1 - 0.4f * Seg(35, 37)) + 6 * Seg(43, 49);
            shine.range = 9 + 9 * Seg(27, 30);
            pearl.Lift = 0.35f;
            if (At(19.5f))
            {
                Sfx.Play("pearl_wing", at, 1, 0.8f);
                pearl.Coo(0.9f, 1.25f);
                Fx.Sparkle(at, Warm, 14, 0.5f);
            }
            if (t < 36)
                Wings(0.6f);
            if (At(24.6f))
                pearl.Coo(0.8f, 1.2f);
            trail.Show = Seg(19.6f, 21) * (1 - Seg(36.5f, 38));
            if (trail.Show > 0)
            {
                for (int i = 0; i < trail.At.Length; i++)
                {
                    var s = Mathf.Max(19.2f, t - i * 0.04f);
                    trail.At[i] =
                        Path(small, s)
                        + Vector3.up * (0.22f * grow)
                        + new Vector3(Mathf.Sin(s * 5), Mathf.Cos(s * 4.2f), Mathf.Sin(s * 4.6f + 1)) * (0.006f * i);
                }
                trail.Width = 0.10f * grow + 0.04f;
                trail.Lay(cam.position, -t * 2);
            }
            if (moths)
            {
                if (t < 22.5f) { }
                else if (t < 35)
                {
                    moths.Centre = at + ahead.normalized * -0.5f;
                    moths.Radius = 2.4f;
                    moths.Low = -1.2f;
                    moths.High = 1.8f;
                    moths.Haste = 3.2f;
                    moths.Pace = 1.0f;
                    moths.Spread = 0.8f;
                }
                else
                {
                    moths.Centre = High;
                    moths.Radius = Mathf.Lerp(5.2f, 4.2f, Seg(43, 49));
                    moths.Low = -3;
                    moths.High = 4;
                    moths.Pace = 0.7f;
                    moths.Haste = 2;
                }
            }
            if (t < 27)
            {
                var back = Path(small, t - 0.62f);
                Cam(
                    6,
                    (t < 19.9f ? Vector3.Lerp(small[0].p + Vector3.up * 1.1f + (small[0].p - small[1].p).normalized * 2.4f, back, Seg(19.2f, 19.9f)) : back)
                        + Vector3.up * (0.62f + 0.1f * Mathf.Sin(t)),
                    Path(small, t + 0.22f) + Vector3.up * 0.25f,
                    60,
                    12,
                    1.2f
                );
            }
            else if (t < 29.6f)
                Cam(7, new Vector3(Mathf.Lerp(0.3f, -0.3f, Seg(27, 30)), 1.25f, -19.1f), Vector3.Lerp(at, C + Vector3.up * 2, 0.35f), 64, 5);
            else if (t < 34.8f)
            {
                float k = Mathf.InverseLerp(29.6f, 34.8f, t);
                Cam(
                    70,
                    Ring(Mathf.Lerp(-2.55f, 0.45f, k), Mathf.Lerp(21, 19, k), Mathf.Lerp(8.5f, 19.5f, k)),
                    Vector3.Lerp(at, C + Vector3.up * 2, 0.30f),
                    50,
                    6
                );
            }
            else if (t < 39.8f)
            {
                var a = Mathf.Lerp(2.95f, 3.7f, Mathf.InverseLerp(34.8f, 39.8f, t));
                Cam(8, High + new Vector3(Mathf.Sin(a) * 3.5f, 0.25f, Mathf.Cos(a) * 3.5f), at + Vector3.up * 0.55f, 44, 4);
            }
            else if (t < 43.6f && crowd)
            {
                var (face, front) = crowd.Face(3);
                Close(9, crowd, face, front, 1, Seg(39.8f, 43.6f));
            }
            else
            {
                if (crowd)
                    crowd.Soft = 1;
                float k = Mathf.InverseLerp(43.6f, 49.3f, t);
                Cam(
                    10,
                    Vector3.Lerp(new Vector3(-9, 2.2f, -31), new Vector3(-6.4f, 4.2f, -24.5f), k * k),
                    High + Vector3.down * Mathf.Lerp(5, 1.5f, k),
                    Mathf.Lerp(54, 44, k),
                    5,
                    0.8f + k
                );
            }
            // ---- the last silk comes up out of the ball and winds itself around her, as it did the first time
            if (t > 35.4f)
            {
                if (silk.Count == 0)
                    for (int i = 0; i < 8; i++)
                        silk.Add(
                            new SilkRibbon(
                                "Rising silk " + i,
                                64,
                                0.34f,
                                i % 2 == 0 ? new Color(1, 0.92f, 0.76f) : new Color(1, 0.80f, 0.55f),
                                stage.transform,
                                1.7f,
                                1.4f
                            )
                        );
                for (int i = 0; i < silk.Count; i++)
                {
                    float grown1 = Mathf.Clamp01((t - 35.4f - i * 0.45f) / 5.5f),
                        end = EndingKit.Ease(grown1),
                        start = 0.46f * Seg(43.5f, 48.2f);
                    var r = silk[i];
                    for (int n = 0; n < r.At.Length; n++)
                        r.At[n] = Wound(i, Mathf.Lerp(start, Mathf.Max(start + 0.01f, end), n / (r.At.Length - 1f)), t);
                    r.Show = Mathf.Clamp01(grown1 * 6);
                    r.Lay(cam.position, -t * 3);
                    if (At(35.4f + i * 0.45f))
                    {
                        Sfx.Play("zip", C + Vector3.up * 7, 0.35f, 0.5f, 0.05f, 0, 90);
                        Fx.Sparkle(C + Vector3.up * 8.8f, Warm, 10, 1.5f);
                    }
                }
            }
            if (t > 42.5f)
            {
                Shell();
                float k = Seg(42.5f, 48.4f),
                    hum = 1 + 0.03f * Mathf.Sin(t * 7.5f) * k;
                shellAt.localScale = Vector3.one * (2.75f * hum);
                shell.SetFloat("_Show", k * 0.95f);
                shell.SetFloat("_Glow", 0.8f + 1.2f * k);
                night = 1 + 0.35f * k;
                if (At(44))
                    Sfx.Play("pearl_coo", null, 0.35f, 0.8f);
            }
            if (At(46.3f))
                Sfx.Play("pearl_grow", null, 0.9f, 1, 0);
        }

        /// <summary>A face that looks up, with a soft light from above the camera.</summary>
        void Close(int id, EndingCrowd crowd, Vector3 face, Vector3 front, float hand, float k)
        {
            crowd.Soft = 0.3f;
            var s = Vector3.Cross(Vector3.up, front) * hand;
            var at = face + front * 1.6f + s * Mathf.Lerp(0.95f, 0.65f, k) - Vector3.up * 0.2f;
            shine.transform.position = at + Vector3.up * 0.75f + s * 0.6f;
            shine.intensity = 2.3f;
            shine.range = 5;
            Cam(id, at, face + Vector3.up * 0.1f, 42, 4, 0.8f);
        }

        static Vector3 Wound(int i, float u, float t)
        {
            float a = i * 0.785f + u * 8.5f + t * 0.55f;
            if (u < 0.46f)
            {
                float k = u / 0.46f;
                return new Vector3(
                    Mathf.Sin(a) * Mathf.Lerp(4.6f, 0.9f, k * k),
                    Mathf.Lerp(C.y + 7.0f, High.y - 1.9f, k),
                    Mathf.Cos(a) * Mathf.Lerp(4.6f, 0.9f, k * k)
                );
            }
            float w = (u - 0.46f) / 0.54f * Mathf.PI,
                r = 2.45f + 0.10f * (i % 3);
            return High
                + new Vector3(
                    Mathf.Sin(a) * Mathf.Sin(w) * r + Mathf.Sin(a) * 0.12f,
                    0.6f - Mathf.Cos(w) * r,
                    Mathf.Cos(a) * Mathf.Sin(w) * r + Mathf.Cos(a) * 0.12f
                );
        }

        void Shell()
        {
            if (shell)
                return;
            shell = EndingKit.Silk(4, new Color(1, 0.88f, 0.68f), 1);
            var g = new GameObject("Shell of light") { layer = Layers.Fx };
            g.transform.SetParent(stage.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = EndingKit.Shell();
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = shell;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shellAt = g.transform;
            shellAt.position = High + Vector3.up * 0.6f;
        }

        void Fly(float dt, float t, EndingCrowd crowd, EndingMoths moths)
        {
            Shell();
            if (!grown)
            {
                if (pearl)
                    pearl.gameObject.SetActive(false);
                grown = PearlGrown.Make(stage.transform);
                grown.Open = 0;
                grown.Beat = 0;
                trail.Show = 0;
                trail.Lay(cam.position);
                Snow();
                Fx.Glow(High, Warm, 26, 0.9f);
                Fx.Sparkle(High, Warm, 60, 3);
                Sfx.Play("chord_30", null, 0.35f, 1, 0);
                Bus.Shake(0.25f);
                Sfx.Play("pearl_wing", null, 1, 0.35f);
            }
            // ---- 49.3: everybody
            float burst = Mathf.Clamp01((t - 49.3f) / 1.3f);
            shellAt.localScale = Vector3.one * Mathf.Lerp(2.75f, 15, 1 - (1 - burst) * (1 - burst));
            shell.SetFloat("_Show", (1 - burst) * (1 - burst));
            shellAt.gameObject.SetActive(burst < 1);
            lift = Seg(49.3f, 50) * Mathf.Lerp(1, 0.18f, Seg(54.5f, 60)) * (1 + 0.12f * Mathf.Sin(t * 2.4f));
            night = Mathf.Lerp(3.2f, 1.45f, Seg(52.6f, 56.5f)) * Mathf.Lerp(0.6f, 1, Seg(49.3f, 50.2f));
            snowing = Seg(50.5f, 62) * 0.95f;
            var at = Path(big, t);
            var v = Path(big, t + 0.1f) - Path(big, t - 0.1f);
            var later = Path(big, t + 0.6f) - Path(big, t + 0.4f);
            float turn = Vector3.SignedAngle(new Vector3(v.x, 0, v.z), new Vector3(later.x, 0, later.z), Vector3.up);
            float still = 1 - Seg(53, 54.4f);
            var go =
                Quaternion.LookRotation(Vector3.Lerp(v.normalized, Vector3.back, still))
                * Quaternion.Euler(-22 * still, 0, Mathf.Clamp(-turn * 1.5f, -34, 34) * (1 - still));
            grown.transform.SetPositionAndRotation(at, t < 49.5f ? go : Quaternion.Slerp(grown.transform.rotation, go, EndingKit.Follow(2.6f, dt)));
            float far = Seg(79, 85);
            grown.transform.localScale =
                Vector3.one * Mathf.Max(0.01f, Mathf.Lerp(0.12f, 1, EndingKit.Over((t - 49.3f) / 2.2f, 1.1f)) * Mathf.Lerp(1, 0.55f, far));
            grown.Open = EndingKit.Over((t - 49.9f) / 2.3f, 1.3f);
            grown.Beat = Mathf.Lerp(0.35f, 1, Seg(52, 54));
            grown.Rate =
                t < 55 ? 0.9f
                : t < 77 ? 1
                : 1.35f;
            grown.Shine = Mathf.Lerp(1.35f, 0.95f, Seg(50, 54)) + 0.6f * Seg(78, 82);
            shine.transform.position = at + Vector3.down * 2;
            shine.range = 34;
            shine.intensity = 9 * (1 - burst) + 2;
            if (At(51.0f))
            {
                Sfx.Play("pearl_wing", null, 0.9f, 0.4f);
            }
            if (At(52.6f))
                Sfx.Play("pearl_coo", null, 0.8f, 0.55f);
            if (At(56.6f))
                Sfx.Play("pearl_wing", null, 1, 0.3f);
            if (At(71.2f))
                Sfx.Play("pearl_coo", grown.transform.position, 0.7f, 0.6f, 0, 0, 120);
            // silk streams from the tips of her wings
            for (int i = 0; i < silk.Count; i++)
            {
                var r = silk[i];
                float s = i % 2 == 0 ? 1 : -1,
                    reach = 3.9f - (i / 2) * 0.95f;
                if (t < 52)
                {
                    r.Show = 1 - Seg(49.5f, 51.5f);
                    for (int n = 0; n < r.At.Length; n++)
                        r.At[n] += (r.At[n] - High).normalized * (dt * (3 + i * 0.4f));
                }
                else if (i < 6)
                {
                    r.Show = Seg(54, 56) * (1 - 0.5f * far);
                    r.Width = 0.22f;
                    for (int n = 0; n < r.At.Length; n++)
                    {
                        var b = t - 0.12f - n * 0.035f;
                        var d = Path(big, b + 0.05f) - Path(big, b - 0.05f);
                        var across = Vector3.Cross(Vector3.up, d).normalized;
                        r.At[n] = Path(big, b) + across * (s * reach * (1 - n * 0.004f)) + Vector3.up * (Mathf.Sin(b * 2.5f + i) * 0.35f - 0.2f);
                        r.Wide[n] = Mathf.Clamp01(n / 3f) * (1 - n / 63f);
                    }
                }
                else
                    r.Show = 0;
                r.Lay(cam.position, -t * 4);
            }
            if (moths)
            {
                moths.Centre = at - v.normalized * 4;
                moths.Radius = t < 51 ? 12 : 4.5f;
                moths.Low = -2;
                moths.High = 2.5f;
                moths.Haste = 2.6f;
                moths.Pace = 0.8f;
            }
            if (t is > 61 and < 76.5f)
                LetGo(dt);
            Float(dt, t);
            // ---- pictures
            if (t < 52.2f)
            {
                float k = Mathf.InverseLerp(49.3f, 52.6f, t);
                Cam(
                    20,
                    High + new Vector3(Mathf.Lerp(-3.5f, 3.0f, k), Mathf.Lerp(-3.2f, -1.2f, k), -Mathf.Lerp(9.5f, 15.5f, EndingKit.Ease(k * 1.4f))),
                    at + Vector3.up * 0.3f,
                    50,
                    6
                );
            }
            else if (t < 55.2f)
            {
                float k = Mathf.InverseLerp(52.2f, 55.2f, t);
                Cam(27, Vector3.Lerp(new Vector3(-27, 13, -47), new Vector3(-25, 11.5f, -44.5f), k), new Vector3(2, 10.5f, -4), 56, 4, 0.8f);
            }
            else if (t < 58.2f)
                Cam(21, new Vector3(1.5f, 1.35f, -29.5f), at + Vector3.up * 0.3f, 66, 6, 0.8f);
            else if (t < 62.6f)
            {
                var b = Path(big, t - 1.05f);
                Cam(22, b + Vector3.up * 3.4f - (at - b).normalized * 3, Path(big, t + 0.5f) + Vector3.down * 1.0f, 58, 6);
            }
            else if (t < 69.6f)
            {
                float k = Mathf.InverseLerp(62.6f, 69.6f, t);
                Cam(23, Vector3.Lerp(new Vector3(-21, 8.5f, -25), new Vector3(-25.5f, 11.5f, -18), k), Vector3.Lerp(C + Vector3.up * 2, at, 0.22f), 54, 2.5f);
                if (At(65.4f))
                    film.Say(Speaker.Dot, "It's snowing.", 2.4f);
            }
            else if (t < 73.0f && crowd)
            {
                var (face, front) = crowd.Face(2);
                Close(24, crowd, face, front, -1, Seg(69.6f, 73));
            }
            else if (t < 77.2f)
            {
                if (crowd)
                    crowd.Soft = 1;
                Cam(
                    25,
                    Vector3.Lerp(new Vector3(-0.2f, 1.4f, -19.4f), new Vector3(-0.9f, 1.7f, -18.5f), Seg(73, 77)),
                    Vector3.Lerp(C + Vector3.up * 4, at, 0.25f),
                    62,
                    2.5f
                );
                if (At(73.6f))
                    film.Say(Speaker.Dot, "She's fine, Orla.", 2.6f);
            }
            else
            {
                float k = Seg(77.2f, 85);
                Cam(26, Tower.Top + Tower.I.transform.forward * 2.95f + Vector3.up * 1.62f, at, Mathf.Lerp(56, 40, k), 4, 0.6f);
                if (At(82.6f))
                {
                    Fx.Glow(Vector3.Lerp(cam.position, at, 0.5f), Warm, 5, 1.6f);
                }
            }
        }

        // ---- the last straps let go, one after the other, and turn into light on the way up
        sealed class Stray
        {
            public SilkRibbon r;
            public Strap s;
            public float t,
                seed;
        }

        readonly List<Stray> strays = new();

        void LetGo(float dt)
        {
            if ((strapWait -= dt) > 0)
                return;
            strapWait = 0.5f;
            var all = Ball.I.straps.All;
            Stray f = null;
            foreach (var x in strays)
                if (x.s == null)
                {
                    f = x;
                    break;
                }
            if (f == null)
            {
                if (strays.Count >= (Game.Light ? 9 : 18))
                    return;
                f = new Stray { r = new SilkRibbon("Stray " + strays.Count, 26, 0.5f, new Color(1, 0.82f, 0.56f), stage.transform, 1, 0.6f) };
                for (int i = 0; i < 26; i++)
                    f.r.Wide[i] = Mathf.Clamp01(Mathf.Min(i + 0.6f, 25.6f - i) / 2.5f);
                strays.Add(f);
            }
            for (int tries = 0; tries < 80; tries++)
            {
                strapAt = Random.Range(0, all.Count);
                var s = all[strapAt];
                if (!s.on || s.at.y < -0.15f || Vector3.Dot((Vector3)s.at, (cam.position - C).normalized) < 0.05f)
                    continue;
                s.on = false;
                Ball.I.straps.Touch(s);
                f.s = s;
                f.t = 0;
                f.seed = strapAt * 0.37f;
                f.r.Width = s.wid * 0.36f;
                var at = (Vector3)(s.at * 9) + C;
                Fx.Sparkle(at, Warm, 6, 0.8f);
                Sfx.Play("zip", at, 0.13f, 0.45f, 0.1f, 0, 60);
                Sfx.Play("plink_" + (6 + strapAt % 9).ToString("00"), at, 0.10f, 0.5f, 0, 0, 60);
                return;
            }
        }

        void Float(float dt, float time)
        {
            foreach (var f in strays)
            {
                if (f.s == null)
                    continue;
                f.t += dt;
                var o = (Vector3)f.s.at;
                int n = f.r.At.Length;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (n - 1f),
                        age = Mathf.Max(0, f.t - u * 2.8f),
                        loose = EndingKit.Ease(age / 1.6f);
                    var p = C + (Vector3)f.s.Point(0, u * 2 - 1, 0.06f);
                    p +=
                        Vector3.up * (2.1f * (age - (1 - Mathf.Exp(-0.7f * age)) / 0.7f))
                        + o * (1.1f * loose)
                        + new Vector3(
                            Mathf.Sin(time * 0.9f + u * 3.4f + f.seed),
                            Mathf.Sin(time * 1.2f + u * 4 + f.seed * 2) * 0.3f,
                            Mathf.Cos(time * 0.8f + u * 3 + f.seed)
                        ) * (0.7f * loose);
                    f.r.At[i] = p;
                }
                f.r.Glow = Mathf.Lerp(0.35f, 1.7f, f.t / 3.5f);
                f.r.Show = Mathf.Clamp01(f.t * 4) * Mathf.Clamp01((10.5f - f.t) / 3);
                f.r.Lay(cam.position, -time, Mathf.Clamp01(f.t / 4));
                if (f.t > 10.5f)
                    f.s = null;
            }
        }

        void EndFree()
        {
            if (palms)
            {
                Destroy(palms.gameObject);
                palms = null;
            }
            if (pearl)
                pearl.gameObject.SetActive(false);
            Snow();
            snowing = 0.95f;
            night = 1.45f;
        }

        /// <summary>Behind the credits: the town under snow.</summary>
        void Aftermath(float dt, float t)
        {
            if (grown)
            {
                Destroy(grown.gameObject);
                grown = null;
                foreach (var r in silk)
                    r.Drop();
                silk.Clear();
                foreach (var f in strays)
                    f.r.Drop();
                strays.Clear();
            }
            if (shellAt)
                shellAt.gameObject.SetActive(false);
            if (pearl && pearl.gameObject.activeSelf)
                pearl.gameObject.SetActive(false);
            shine.intensity = 0;
            trail.Show = 0;
            trail.Lay(cam.position);
            Snow();
            snowing = 0.95f;
            night = 1.35f;
            float a = 3.5f + (t - length) * 0.018f;
            Cam(40, Ring(a, 45, 19), C + Vector3.up * 1.5f, 46, 2, 0.5f);
            if (Home.Flock)
            {
                Home.Flock.Centre = new Vector3(0, 0, 0);
                Home.Flock.Radius = 14;
                Home.Flock.Low = 16;
                Home.Flock.High = 30;
                Home.Flock.Haste = 1;
                Home.Flock.Pace = 0.3f;
            }
        }
    }
}
