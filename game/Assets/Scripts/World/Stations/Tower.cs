using UnityEngine;

namespace BigTangle
{
    /// <summary>The water tower. Walk into the ladder and push, or press use; look around as much as you like. The platform is as high as the town gets.</summary>
    public sealed class Tower : Station
    {
        public static Tower I { get; private set; }
        public const float Deck = 14.0f,
            RailIn = 3.55f,
            TankOut = 2.62f;
        const float LadderZ = 4.0f,
            BodyZ = 4.42f,
            Pace = 3.5f,
            Fast = 5.6f;

        /// <summary>The middle of the tank at the height of the platform, in the world.</summary>
        public static Vector3 Top => (Town.Find("tower")?.At ?? new Vector3(12, 0, 44)) + Vector3.up * Deck;
        public static bool Climbing => I && I.on;

        /// <summary>Up on the walkway?</summary>
        public static bool Up(Vector3 feet)
        {
            var d = feet - Top;
            return Mathf.Abs(d.y) < 1.6f && new Vector2(d.x, d.z).sqrMagnitude < 3.9f * 3.9f;
        }

        /// <summary>The place at the rail that is closest to a point, at hand height.</summary>
        public static Vector3 Rail(Vector3 from)
        {
            var d = from - Top;
            d.y = 0;
            if (d.sqrMagnitude < 0.01f)
                d = Vector3.back;
            return Top + d.normalized * 3.72f + Vector3.up * 1.1f;
        }

        bool on,
            getOn,
            getOff,
            fromTop;
        float y,
            way = 1,
            held,
            t,
            rung,
            sway,
            lockOut,
            wind;
        Vector3 a,
            b;
        Player P => Player.I;

        Vector3 World(float x, float h, float z) => transform.TransformPoint(new Vector3(x, h, z));

        Vector3 Out => transform.forward;
        GameObject solid;

        void Awake() => I = this;

        protected override void Start()
        {
            base.Start();
            Bus.OnDayEnd += Night;
            Interactable
                .On(
                    gameObject,
                    new Vector3(0, 1.25f, LadderZ),
                    () => on || lockOut > 0 || P.Feet.y > 3 ? null : "Climb the water tower",
                    () => Mount(false),
                    2.4f
                )
                .Size = 0.7f;
            Interactable
                .On(
                    gameObject,
                    new Vector3(0, Deck + 0.75f, LadderZ - 0.15f),
                    () => on || lockOut > 0 || !Up(P.Feet) || Hands.I.carried && Hands.I.carried.pearl ? null : "Climb down",
                    () => Mount(true),
                    1.7f
                )
                .Size = 0.5f;
            // a floor, a tank and a tall invisible rail: the view is for looking, not for falling
            solid = new GameObject("Tower walkway") { layer = Layers.Solid };
            solid.transform.SetParent(transform, false);
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                var q = Quaternion.Euler(0, (i + 0.5f) * 360f / n, 0);
                Box(q, new Vector3(0, Deck - 0.2f, 3.05f), new Vector3(1.62f, 0.4f, 1.7f));
                Box(q, new Vector3(0, Deck + 1.5f, 4.06f), new Vector3(1.75f, 3.6f, 0.5f));
                Box(q, new Vector3(0, Deck + 1.5f, 2.2f), new Vector3(1.1f, 3.2f, 0.56f));
            }
        }

        /// <summary>Quitting time on the ladder: the next day starts at the diner, with both feet on the ground.</summary>
        void Night()
        {
            if (!on)
                return;
            speed = 0;
            Let(Vector3.zero);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Bus.OnDayEnd -= Night;
            if (I == this)
                I = null;
        }

        void Box(Quaternion turn, Vector3 at, Vector3 size)
        {
            var g = new GameObject("Wall") { layer = Layers.Solid };
            g.transform.SetParent(solid.transform, false);
            g.transform.localPosition = turn * at;
            g.transform.localRotation = turn;
            g.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>Onto the ladder, from the ground or from the platform.</summary>
        void Mount(bool top)
        {
            if (on || P.Frozen || !Game.Playing)
                return;
            on = getOn = true;
            getOff = false;
            fromTop = top;
            P.BootsOn = false;
            P.Frozen = true;
            Hands.I.Stow = true;
            t = 0;
            a = P.Feet;
            y = top ? Deck - 0.35f : Mathf.Clamp(P.Feet.y + 0.25f, 0.25f, Deck - 1);
            b = World(0, y, BodyZ);
            way = top ? -1 : 1;
            held = 1;
            rung = y;
            Sfx.Play("step_wood", null, 0.5f, 1.5f);
            upWas = P.Up;
        }

        Vector3 upWas;

        /// <summary>Lets go. Nobody has ever been hurt by a fall in Big Tangle.</summary>
        void Let(Vector3 push)
        {
            on = false;
            P.Frozen = false;
            Hands.I.Stow = false;
            lockOut = 0.7f;
            P.Velocity = push;
            P.Up = Vector3.up;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            lockOut -= dt;
            if (!P || dt <= 0)
                return;
            var rel = transform.InverseTransformPoint(P.Feet);
            bool high = P.Feet.y > 9 && (P.Feet - transform.position).sqrMagnitude < 400;
            wind = Mathf.MoveTowards(wind, high ? 0.16f : 0, dt * 0.1f);
            if (wind > 0.005f)
                Sfx.Loop("dust_devil_loop", wind, 0.55f);
            if (!on)
            {
                if (!Game.Playing || P.Frozen || P.BootsOn || lockOut > 0)
                    return;
                var go = Controls.Move;
                if (go.sqrMagnitude < 0.16f)
                    return;
                var dir = P.Forward * go.y + Vector3.Cross(P.Up, P.Forward) * go.x;
                dir.Normalize();
                float into = Vector3.Dot(dir, -Out);
                if (rel.y < 2.2f && Mathf.Abs(rel.x) < 0.75f && rel.z > LadderZ && rel.z < 5.15f && into > 0.6f && go.y > 0.3f)
                    Mount(false);
                else if (Mathf.Abs(rel.y - Deck) < 0.5f && Mathf.Abs(rel.x) < 0.42f && rel.z > 3.25f && into < -0.75f)
                    Mount(true);
                return;
            }
            if (!Game.Playing)
            {
                Pose(0, b, 0);
                return;
            }
            // looking around is free
            var look = Controls.Look;
            P.Forward = Quaternion.AngleAxis(look.x, Vector3.up) * P.Forward;
            P.Forward.y = 0;
            P.Forward.Normalize();
            P.Pitch = Mathf.Clamp(P.Pitch - look.y, -88, 88);
            if (getOn)
            {
                t += dt / (fromTop ? 0.55f : 0.35f);
                var k = EndingKit.Ease(t);
                P.Feet = Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * (fromTop ? 0.25f : 0.08f));
                P.Up = Vector3.Slerp(upWas, Vector3.up, k);
                if (t >= 1)
                    getOn = false;
                Pose(dt, P.Feet, 0);
                return;
            }
            if (getOff)
            {
                t += dt / 0.5f;
                var k = EndingKit.Ease(t);
                P.Feet = Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.16f);
                Pose(dt, P.Feet, 0);
                if (t >= 1)
                {
                    P.Feet = b;
                    Let(Vector3.zero);
                    Sfx.Play("step_wood", null, 0.6f, 0.9f);
                }
                return;
            }
            // forward goes on in the direction it started; looking steeply up or down when you press it changes that
            float push = Controls.Move.y;
            if (Mathf.Abs(push) < 0.2f)
                held = 0;
            else if (held == 0)
            {
                held = 1;
                if (P.Pitch < -18)
                    way = 1;
                else if (P.Pitch > 32)
                    way = -1;
                else if (y < 1)
                    way = 1;
                else if (y > Deck - 1)
                    way = -1;
            }
            float v = Mathf.Abs(push) < 0.2f ? 0 : push * way * (Controls.Sprint ? Fast : Pace);
            if (Controls.JumpDown)
            {
                Let(Out * 2.6f + Vector3.up * 1.5f);
                Sfx.Play("jump", null, 0.5f);
                return;
            }
            speed = Mathf.Lerp(speed, v, EndingKit.Follow(10, dt));
            y += speed * dt;
            if (Mathf.Abs(y - rung) > 0.6f)
            {
                rung = y;
                sway = -sway == 0 ? 1 : -sway;
                Sfx.Play("step_wood", null, 0.30f, 1.55f, 0.06f);
                Sfx.Play("pin", null, 0.035f, 0.8f, 0.15f);
            }
            if (y >= Deck - 0.05f && speed > 0)
            {
                getOff = true;
                t = 0;
                a = P.Feet;
                b = World(0, Deck + 0.01f, 3.08f);
                P.Feet = a;
                speed = 0;
                return;
            }
            if (y <= 0.02f && speed < 0)
            {
                P.Feet = World(0, 0, 4.75f);
                speed = 0;
                Let(Vector3.zero);
                Sfx.Play("step_dirt", null, 0.4f);
                return;
            }
            y = Mathf.Clamp(y, 0, Deck);
            P.Feet = World(0, y, BodyZ);
            Pose(dt, P.Feet, Mathf.Abs(speed));
        }

        float speed,
            bob;

        void Pose(float dt, Vector3 feet, float moving)
        {
            P.Feet = feet;
            P.Velocity = Vector3.up * speed;
            bob = Mathf.Lerp(bob, sway * Mathf.Clamp01(moving / 3), EndingKit.Follow(7, dt));
            var rot = Quaternion.LookRotation(P.Forward, P.Up) * Quaternion.Euler(P.Pitch, 0, bob * 1.5f);
            P.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(P.Forward, P.Up));
            P.Cam.transform.SetPositionAndRotation(P.Eye + P.transform.right * (bob * 0.05f) + Vector3.down * (Mathf.Abs(bob) * 0.02f), rot);
        }
    }
}
