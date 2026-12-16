using System;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The slow film behind the title: golden hour around the ball, a handful of shots with a soft dip between them. On start it flies to the player's eyes while the sun runs to the real hour.</summary>
    public sealed class TitleShow : MonoBehaviour
    {
        public static TitleShow I { get; private set; }

        /// <summary>0..1: how dark it is between two shots. The title page paints it behind its sign.</summary>
        public float Dip { get; private set; }

        /// <summary>Where the ball hangs in the picture: 0 = in the middle, 0.5 = halfway to the right edge.</summary>
        public float Side = 0.4f;
        public bool Flying { get; private set; }
        public int Shot => shot;

        // angles are degrees around the ball as seen from above: 180 = the gate, 90 = the Yarn Barn, 270 = the Gift Shop
        struct Take
        {
            public float seconds,
                a0,
                a1,
                r0,
                r1,
                h0,
                h1,
                fov,
                aim;
        }

        static readonly Take[] Takes =
        {
            new()
            {
                seconds = 15,
                a0 = 193,
                a1 = 177,
                r0 = 31,
                r1 = 28.5f,
                h0 = 2.3f,
                h1 = 3.0f,
                fov = 47,
                aim = 8.2f,
            },
            new()
            {
                seconds = 11,
                a0 = 216,
                a1 = 234,
                r0 = 15.0f,
                r1 = 14.2f,
                h0 = 5.5f,
                h1 = 8.6f,
                fov = 46,
                aim = 8.8f,
            },
            new()
            {
                seconds = 13,
                a0 = 236,
                a1 = 222,
                r0 = 37,
                r1 = 35,
                h0 = 18,
                h1 = 15,
                fov = 43,
                aim = 6.0f,
            },
            new()
            {
                seconds = 11,
                a0 = 168,
                a1 = 180,
                r0 = 14.5f,
                r1 = 13.6f,
                h0 = 0.8f,
                h1 = 1.3f,
                fov = 62,
                aim = 8.6f,
            },
            new()
            {
                seconds = 12,
                a0 = 285,
                a1 = 271,
                r0 = 23,
                r1 = 22.5f,
                h0 = 2.2f,
                h1 = 4.0f,
                fov = 52,
                aim = 7.6f,
            },
        };
        const float Golden = 18.1f,
            Cut = 0.55f;
        float flight = 2.9f;
        int shot;
        float t,
            fly,
            flySpeed = 1,
            fromHour,
            seed;
        Vector3 p0;
        Quaternion q0;
        float fov0;
        Action done;
        Camera Cam => Player.I ? Player.I.Cam : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        /// <summary>Starts the film, or finds the one that is already running.</summary>
        public static TitleShow Begin()
        {
            if (I)
                return I;
            var g = new GameObject("Title show");
            g.transform.SetParent(Game.I.transform, false);
            return g.AddComponent<TitleShow>();
        }

        void Awake()
        {
            I = this;
            seed = UnityEngine.Random.value * 99;
            Dip = 1;
            Player.I.Frozen = true;
            Game.HideHands = true;
            DayLight.Hold = Golden;
            LateUpdate();
        }

        void OnDestroy()
        {
            if (I != this)
                return;
            I = null;
            DayLight.Hold = -1;
        }

        /// <summary>On to the next shot.</summary>
        public void Skip() => t = Mathf.Max(t, Takes[shot].seconds - Cut);

        static Vector3 Around(float a, float r, float h) => new(Mathf.Sin(a * Mathf.Deg2Rad) * r, h, Mathf.Cos(a * Mathf.Deg2Rad) * r);

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * x * (x * (x * 6 - 15) + 10);
        }

        /// <summary>Leaves the film: lands behind the player's eyes, then calls back. Doing it twice is harmless.</summary>
        public void Fly(Action landed)
        {
            if (Flying)
                return;
            Flying = true;
            done = landed;
            fly = 0;
            flySpeed = 1;
            var c = Cam;
            p0 = c.transform.position;
            q0 = c.transform.rotation;
            fov0 = c.fieldOfView;
            fromHour = DayLight.Hold;
            Sfx.Play("jump", null, 0.4f, 0.55f);
            float a0 = Mathf.Atan2(p0.x, p0.z) * Mathf.Rad2Deg,
                a1 = Mathf.Atan2(Player.I.Eye.x, Player.I.Eye.z) * Mathf.Rad2Deg;
            turn = Mathf.DeltaAngle(a0, a1);
            angle = a0;
            if (Mathf.Abs(turn) > 70 && Mathf.Abs(Mathf.DeltaAngle(a1, 0)) > 30)
            {
                var north = Mathf.DeltaAngle(a0, 0);
                if (north * turn > 0 && Mathf.Abs(north) < Mathf.Abs(turn))
                    turn -= Mathf.Sign(turn) * 360;
            } // the cherry picker stands in the north
            flight = Mathf.Lerp(2.5f, 4.4f, Mathf.Clamp01(Mathf.Abs(turn) / 200));
        }

        float turn,
            angle;

        /// <summary>The impatient may click again.</summary>
        public void Hurry() => flySpeed = 3;

        void LateUpdate()
        {
            var c = Cam;
            if (!c)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (Flying)
            {
                Land(c, dt);
                return;
            }
            var s = Takes[shot];
            t += dt;
            if (t >= s.seconds)
            {
                t = 0;
                shot = (shot + 1) % Takes.Length;
                s = Takes[shot];
            }
            Dip = Mathf.Max(Mathf.SmoothStep(1, 0, t / Cut), Mathf.SmoothStep(0, 1, (t - s.seconds + Cut) / Cut));
            DayLight.Hold = Golden;
            float k = t / s.seconds;
            var p = Around(Mathf.Lerp(s.a0, s.a1, k), Mathf.Lerp(s.r0, s.r1, k), Mathf.Lerp(s.h0, s.h1, k));
            c.fieldOfView = s.fov;
            c.transform.SetPositionAndRotation(p, Frame(c, p, new Vector3(0, s.aim, 0), Side) * Breath());
        }

        /// <summary>A hand holds this camera, a calm one.</summary>
        Quaternion Breath()
        {
            float n = Time.unscaledTime * 0.22f + seed;
            return Quaternion.Euler(
                (Mathf.PerlinNoise(n, 3) - 0.5f) * 0.9f,
                (Mathf.PerlinNoise(n, 17) - 0.5f) * 0.9f,
                (Mathf.PerlinNoise(n, 31) - 0.5f) * 0.5f
            );
        }

        static Quaternion Frame(Camera c, Vector3 from, Vector3 at, float side)
        {
            float wide = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * c.aspect,
                off = Mathf.Atan(side * wide) * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-off, Vector3.up) * Quaternion.LookRotation(at - from);
        }

        void Land(Camera c, float dt)
        {
            fly += dt * flySpeed / flight;
            Dip = Mathf.MoveTowards(Dip, 0, dt * 2.5f);
            var me = Player.I;
            var eye = me.Eye;
            var q1 = Quaternion.LookRotation(me.Forward, me.Up) * Quaternion.Euler(me.Pitch, 0, 0);
            float s = Mathf.SmoothStep(0, 1, fly),
                arc = Mathf.Sin(Mathf.PI * Mathf.Clamp01(fly)),
                far = Mathf.Clamp01(Mathf.Abs(turn) / 90);
            float r0 = new Vector2(p0.x, p0.z).magnitude,
                r1 = new Vector2(eye.x, eye.z).magnitude,
                r = Mathf.Lerp(Mathf.Lerp(r0, r1, s), 17, arc * arc * 0.8f * far),
                h = Mathf.Lerp(p0.y, eye.y, s) + arc * (1.5f + 5f * far);
            var p = Around(angle + turn * s, r, h);
            var out2 = p - Ball.Centre;
            float keep = Mathf.Lerp(Ball.R + 2.2f, 0, Mathf.InverseLerp(0.7f, 1, fly));
            if (out2.magnitude < keep)
                p = Ball.Centre + out2.normalized * keep;
            if (fly >= 0.86f)
                p = Vector3.Lerp(p, eye, Mathf.SmoothStep(0, 1, (fly - 0.86f) / 0.14f));
            c.fieldOfView = Mathf.Lerp(fov0, Game.Prefs.fov, s);
            var ball = Frame(c, p, Ball.Centre, Side * (1 - Smooth(fly * 1.8f)));
            var q = Quaternion.Slerp(q0, ball, Smooth(fly * 3));
            q = Quaternion.Slerp(q, q1, Mathf.SmoothStep(0, 1, (fly - 0.36f) / 0.64f));
            c.transform.SetPositionAndRotation(p, q);
            DayLight.Hold = Mathf.Lerp(fromHour, Game.I.Hour, Smooth(fly * 1.1f));
            if (fly < 1)
                return;
            DayLight.Hold = -1;
            c.transform.SetPositionAndRotation(eye, q1);
            I = null;
            var d = done;
            done = null;
            enabled = false;
            Destroy(gameObject);
            d?.Invoke();
        }
    }
}
