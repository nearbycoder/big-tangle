using UnityEngine;

namespace BigTangle
{
    /// <summary>Walks on the ground, on the ball, under the ball. "Up" is wherever the Velcro Boots say it is.</summary>
    [DefaultExecutionOrder(-40)] // after the things that carry the player, before everything that looks through their eyes
    public sealed class Player : MonoBehaviour
    {
        public static Player I { get; private set; }
        public const float Height = 1.66f,
            Radius = 0.34f;
        const float Walk = 5.0f,
            Run = 7.6f,
            JumpSpeed = 6.2f,
            G = 17f;
        public Vector3 Feet,
            Velocity,
            Up = Vector3.up,
            Forward = Vector3.forward;
        public float Pitch;
        public bool Grounded,
            BootsOn;
        public Camera Cam;
        public Light Lamp;
        public Vector3 Eye => Feet + Up * (Height - dip);
        public Vector3 Look => Cam.transform.forward;
        public Vector3 Body => Feet + Up * 0.85f;

        /// <summary>Where gathered yarn flies to.</summary>
        public Vector3 BasketMouth => Cam.transform.TransformPoint(0, -0.36f, 0.72f);
        CapsuleCollider shape;
        readonly Collider[] hits = new Collider[24];
        int mask;
        float dip,
            dipSpeed,
            bob,
            stepped,
            air,
            shake,
            fov,
            coyote,
            jumpWish,
            spit,
            lampLevel;
        Vector3 spitDir;
        bool wasGrounded;
        Vector3 carry,
            wall;
        float shakeSeed,
            climbStep,
            carried,
            cover;

        /// <summary>Velcro Boots hold on to walls: push into one and up you go.</summary>
        public bool Climbing { get; private set; }

        /// <summary>Set while something else moves the camera (title, endings, stations).</summary>
        public bool Frozen;

        void Awake()
        {
            I = this;
            mask = 1 << Layers.Solid;
            shape = gameObject.AddComponent<CapsuleCollider>();
            shape.radius = Radius;
            shape.height = Height;
            shape.center = Vector3.up * Height / 2;
            shape.isTrigger = true;
            gameObject.layer = Layers.Player;
            Bus.OnShake += Shake;
        }

        void OnDestroy()
        {
            Bus.OnShake -= Shake;
            if (I == this)
                I = null;
        }

        void Shake(float a)
        {
            if (Game.Prefs.shake)
                shake = Mathf.Min(1.2f, shake + a);
        }

        public void Place(Vector3 feet, float yaw)
        {
            Feet = feet;
            Velocity = carry = Vector3.zero;
            Up = Vector3.up;
            Forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Pitch = 0;
            BootsOn = false;
            spit = 0;
            Pose(0);
        }

        public float Yaw => Mathf.Atan2(Forward.x, Forward.z) * Mathf.Rad2Deg;

        /// <summary>The lift moves whoever stands on it.</summary>
        public void Carry(Vector3 by) => carry += by;

        /// <summary>The ball winds itself up with the player inside: out you go, gently.</summary>
        public void SpitOut()
        {
            var d = Feet - Ball.Centre;
            if (d.magnitude < 0.5f)
                d = Forward;
            spitDir = (d.normalized + Vector3.up * 0.15f).normalized;
            spit = 1.6f;
            BootsOn = false;
            Sfx.Play("armadillo_pop", null, 0.8f);
        }

        public void ToggleBoots()
        {
            if (Game.I.Econ.Tier("boots") < 1)
                return;
            if (BootsOn)
            {
                BootsOn = false;
                Sfx.Play("boots_off");
                return;
            }
            if (Ball.I.Depth(Feet) < -2.6f)
            {
                Bus.Note("Too far from the ball for Velcro");
                Sfx.Play("deny", null, 0.5f);
                return;
            }
            BootsOn = true;
            Sfx.Play("boots_on");
            Bus.Did(Deed.Boots);
        }

        void Update()
        {
            if (!Ball.I || !Ball.I.Ready)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            if (Frozen)
            {
                Lighting(dt);
                return;
            }
            var look = Game.Playing ? Controls.Look : Vector2.zero;
            Forward = Quaternion.AngleAxis(look.x, Up) * Forward;
            Pitch = Mathf.Clamp(Pitch - look.y, -88, 88);
            if (Game.Playing && Controls.BootsDown)
                ToggleBoots();
            var from = Feet;
            if (spit > 0)
                Spit(dt);
            else
                Move(dt);
            Lean(dt);
            Pose(dt);
            Feel(dt, (Feet - from).magnitude / dt);
            Lighting(dt);
        }

        void Lean(float dt)
        {
            var r = Body - Ball.Centre;
            if (BootsOn && r.magnitude > Ball.R + 5.5f)
            {
                BootsOn = false;
                Sfx.Play("boots_off", null, 0.6f);
            }
            var want = BootsOn ? r.normalized : Vector3.up;
            var old = Up;
            var body = Body;
            Up = Vector3.Slerp(Up, want, 1 - Mathf.Exp(-(BootsOn ? 9f : 7f) * dt)).normalized;
            if (Vector3.Dot(old, want) < -0.995f)
                Up = Vector3.Slerp(old, Forward, 0.05f).normalized;
            Forward = Vector3.ProjectOnPlane(Quaternion.FromToRotation(old, Up) * Forward, Up).normalized;
            Feet = body - Up * 0.85f; // turn around the belly, not around the toes
        }

        void Move(float dt)
        {
            var m = Game.Playing ? Controls.Move : Vector2.zero;
            var right = Vector3.Cross(Up, Forward);
            var boosted = Game.I.Econ;
            float top = (Controls.Sprint ? Run : Walk) * boosted.Speed;
            if (Hands.I && Hands.I.Carrying)
                top *= 0.9f;
            var wish = (Forward * m.y + right * m.x) * top;
            var vUp = Vector3.Dot(Velocity, Up);
            var flat = Velocity - Up * vUp;
            flat = Vector3.Lerp(flat, wish, 1 - Mathf.Exp(-(Grounded ? 13f : 3.2f) * dt));
            coyote = Grounded ? 0.12f : coyote - dt;
            jumpWish = Game.Playing && Controls.JumpDown ? 0.14f : jumpWish - dt;
            var depth = Ball.I.Depth(Body);
            float g = BootsOn ? (depth > 0 ? Mathf.Lerp(3.5f, 11f, 1 - depth / Ball.R) : 11f) : G;
            if (jumpWish > 0 && coyote > 0)
            {
                vUp = JumpSpeed * boosted.Jump;
                jumpWish = coyote = 0;
                Grounded = false;
                Sfx.Play(BootsOn ? "step_velcro" : "jump", null, 0.5f);
            }
            var into = BootsOn && wall != Vector3.zero ? Vector3.Dot(wish, -wall) : 0;
            Climbing = into > 1.2f && m.sqrMagnitude > 0.1f;
            wall = Vector3.zero;
            if (Climbing)
            {
                vUp = Mathf.Max(vUp, 3.6f * boosted.Speed);
                coyote = 0.12f;
                if ((climbStep -= dt) < 0)
                {
                    climbStep = 0.26f;
                    Sfx.Play("step_velcro", null, 0.45f, 1, 0.1f);
                }
            }
            else
                vUp -=
                    g
                    * dt
                    * (
                        vUp < 0 ? 1.15f
                        : Controls.Jump ? 0.85f
                        : 1.25f
                    );
            vUp = Mathf.Max(vUp, -24);
            Velocity = flat + Up * vUp;
            wasGrounded = Grounded;
            Grounded = false;
            var total = Velocity * dt + carry;
            carried = carry != Vector3.zero ? 0.5f : carried - dt;
            if (carry.y >= -0.2f && carry != Vector3.zero)
                Grounded = true;
            total = KeepOff(total, dt);
            carry = Vector3.zero;
            int n = Mathf.Clamp(Mathf.CeilToInt(total.magnitude / 0.12f), 1, 10);
            for (int i = 0; i < n; i++)
            {
                var before = Feet;
                Feet += total / n;
                Resolve(before, total / n);
            }
            var out2 = new Vector2(Feet.x, Feet.z);
            if (out2.magnitude > 54)
            {
                out2 = out2.normalized * 54;
                Feet.x = out2.x;
                Feet.z = out2.y;
            }
            if (Grounded && !wasGrounded)
            {
                if (vUp < -5)
                {
                    dipSpeed = Mathf.Min(3.4f, -vUp * 0.22f);
                    Sfx.Play("land", null, Mathf.Clamp01(-vUp / 14));
                }
            }
            if (Grounded && vUp < 0)
                Velocity = Vector3.ProjectOnPlane(Velocity, Up) - Up * 0.5f;
        }

        /// <summary>Nobody sees a strap with the nose in it: so far the eye stays from the twine, at least.</summary>
        public const float Off = 1.15f;

        /// <summary>
        /// Walking up to the ball on the ground ends a step away from it, softly, and whoever stands closer is eased back. Only its untouched outside counts,
        /// so every hole can be entered, and it lets somebody closer who looks at the ground to pick things up.
        /// </summary>
        Vector3 KeepOff(Vector3 step, float dt)
        {
            var r = Eye - Ball.Centre;
            float flat = new Vector2(r.x, r.z).magnitude,
                gap = r.magnitude - 8.95f;
            if (BootsOn || carried > 0 || Feet.y > 0.7f || gap is < 0 or > 2.5f || flat < 1)
            {
                cover = 0;
                return step;
            }
            var inward = new Vector3(-r.x, 0, -r.z) / flat;
            float into = Vector3.Dot(step, inward);
            cover = Mathf.MoveTowards(cover, Covered(r, into > 0 ? Vector3.ProjectOnPlane(step, Vector3.up).normalized : inward), dt * 4);
            if (cover <= 0)
                return step;
            float keep = Off * Mathf.SmoothStep(0, 1, cover),
                most = (gap - keep) * r.magnitude / flat * (1 - Mathf.Exp(-9 * dt));
            if (gap < keep)
            {
                var h = Hands.I; // and never out of reach of what the hands are at
                bool far = h && h.Target != null && (h.TargetAt - Eye).sqrMagnitude > 6;
                most = wasGrounded && !far ? Mathf.Max(most, -1.5f * dt) : 0;
            }
            if (into <= most)
                return step;
            if (into > 0)
                Velocity -= inward * ((into - Mathf.Max(0, most)) / dt);
            // who walks straight at it wants to stand there and not to slide along it, away from the strap in front
            var along = Vector3.ProjectOnPlane(step - inward * into, Vector3.up);
            along *=
                0.9f
                * cover
                * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.75f, 0.92f, into / Mathf.Max(1e-5f, Vector3.ProjectOnPlane(step, Vector3.up).magnitude)));
            return step + inward * (most - into) - along;
        }

        /// <summary>How much twine is in the way, 0..1: where the crosshair is, and at the height of the eyes where the feet are going.</summary>
        static float Covered(Vector3 eye, Vector3 dir)
        {
            var h = Hands.I;
            if (!h)
                return 0;
            var down = -I.Look.y;
            bool ground = down > 0.1f && (!h.HasSeen || h.Seen.dist * down > I.Eye.y - 0.1f); // somebody who looks at the ground may come closer
            if (h.HasSeen && h.Seen.strap == null && (h.Seen.point - Ball.Centre).magnitude < Hole)
                return 0;
            float b = Vector3.Dot(eye, dir),
                disc = b * b - eye.sqrMagnitude + 8.85f * 8.85f;
            if (b > 0 || disc < 0) // along the ball, not towards it
            {
                dir = new Vector3(-eye.x, 0, -eye.z).normalized;
                b = Vector3.Dot(eye, dir);
                disc = b * b - eye.sqrMagnitude + 8.85f * 8.85f;
                if (disc < 0)
                    return 0;
            }
            if (Way(eye, dir))
                return 0;
            var p = eye - dir * (b + Mathf.Sqrt(disc));
            var side = Vector3.Cross(Vector3.up, p).normalized * 0.3f;
            var up = Vector3.Cross(p, side).normalized * 0.3f;
            float n = On(p) * 2 + On(p + side) + On(p - side) + On(p + up) + On(p - up);
            return Mathf.Min(ground ? 0.5f : 1, Mathf.InverseLerp(1.5f, 4.5f, n));
        }

        /// <summary>Is there a hole before the head, wherever it looks? Who walks a hand's width beside its middle gets in too.</summary>
        static bool Way(Vector3 eye, Vector3 dir)
        {
            var side = Vector3.Cross(Vector3.up, dir) * 0.35f;
            float gap = eye.magnitude - 8.95f;
            for (int lane = 0; lane < 3; lane++)
            {
                var from = eye + Ball.Centre + side * (lane == 2 ? -1 : lane);
                bool free = Ball.I.Depth(from + dir * (gap + 1.7f)) > 0.6f; // past the ball is no way in
                for (int k = 0; k < 4 && free; k++)
                    free = Ball.I.Solid(from + dir * (gap + 0.5f + 0.4f * k), out _) < -0.05f;
                if (free)
                    return true;
            }
            return false;
        }

        /// <summary>Yarn that lies deeper than this was dug out by somebody.</summary>
        const float Hole = 8.3f;

        static int On(Vector3 p) => Ball.I.straps.At(p) != null || Ball.I.field.At(p.normalized * Hole) > 0 ? 1 : 0;

        void Push(Vector3 by, Vector3 n)
        {
            Feet += by;
            var slope = Vector3.Dot(n, Up);
            if (slope > 0.5f)
                Grounded = true;
            else if (slope > -0.35f && BootsOn)
                wall = Vector3.ProjectOnPlane(n, Up).normalized;
            var v = Vector3.Dot(Velocity, n);
            if (v < 0)
                Velocity -= slope > 0.5f ? Up * (v / slope) : n * v;
        } // a walkable slope takes nothing from the walking speed, whatever the frame rate

        void Resolve(Vector3 before, Vector3 step)
        {
            for (int it = 0; it < 2; it++)
            {
                if ((Feet - Ball.Centre).sqrMagnitude < 170)
                    for (int k = 0; k < 3; k++)
                    {
                        var at =
                            Feet
                            + Up
                                * (
                                    k == 0 ? Radius
                                    : k == 1 ? 0.85f
                                    : Height - Radius + 0.06f
                                );
                        var s = Ball.I.Solid(at, out var n);
                        if (s <= -Radius)
                            continue;
                        var deep = Mathf.Min(s + Radius, 0.25f);
                        if (k == 0 && Vector3.Dot(n, Up) > 0.5f)
                            Push(Up * Mathf.Min(deep / Mathf.Max(Vector3.Dot(n, Up), 0.5f), 0.22f), n);
                        else
                            Push(n * deep, n); // walk up gentle slopes without sliding back
                    }
                for (int k = 0; k < 2; k++)
                {
                    var y = (Feet + Up * (k == 0 ? Radius : Height - Radius)).y - Radius;
                    if (y < 0)
                        Push(Vector3.up * -y, Vector3.up);
                }
                transform.SetPositionAndRotation(Feet, Quaternion.LookRotation(Forward, Up));
                int c = Physics.OverlapCapsuleNonAlloc(Feet + Up * Radius, Feet + Up * (Height - Radius), Radius, hits, mask, QueryTriggerInteraction.Ignore);
                if (c == 0)
                    continue;
                // a low step? Try again from a little higher
                if (it == 0 && wasGrounded && Vector3.Dot(Velocity, Up) < 4 && Vector3.ProjectOnPlane(step, Up).sqrMagnitude > 1e-7f)
                {
                    var hi = Feet + Up * 0.36f;
                    if (
                        !Physics.CheckCapsule(hi + Up * Radius, hi + Up * (Height - Radius), Radius * 0.95f, mask, QueryTriggerInteraction.Ignore)
                        && Physics.SphereCast(hi + Up * Radius, Radius * 0.9f, -Up, out var down, 0.5f, mask, QueryTriggerInteraction.Ignore)
                        && Vector3.Dot(down.normal, Up) > 0.7f
                    )
                    {
                        Feet = hi - Up * Mathf.Max(0, down.distance - 0.02f);
                        Grounded = true;
                        continue;
                    }
                }
                for (int i = 0; i < c; i++)
                    if (
                        Physics.ComputePenetration(
                            shape,
                            transform.position,
                            transform.rotation,
                            hits[i],
                            hits[i].transform.position,
                            hits[i].transform.rotation,
                            out var d,
                            out var m
                        )
                    )
                    {
                        Push(d * (m + 0.001f), d);
                        transform.position = Feet;
                    }
            }
        }

        void Spit(float dt)
        {
            spit -= dt;
            var r = Feet - Ball.Centre;
            if (Ball.I.Depth(Feet) > -1.6f)
            {
                Feet += spitDir * (15 * dt);
                Velocity = spitDir * 7 + Vector3.up * 3;
                Pitch = Mathf.Lerp(Pitch, 10, dt * 4);
            }
            else
            {
                spit = 0;
            }
            if (Feet.y < 0)
                Feet.y = 0;
        }

        void Pose(float dt)
        {
            transform.SetPositionAndRotation(Feet, Quaternion.LookRotation(Forward, Up));
            if (!Cam)
                return;
            shake = Mathf.Max(0, shake - dt * 1.3f);
            shakeSeed += dt * 23;
            var s = shake * shake;
            float N(float o) => Mathf.PerlinNoise(shakeSeed, o) * 2 - 1;
            var rot = Quaternion.LookRotation(Forward, Up) * Quaternion.Euler(Pitch + N(1) * 3.2f * s, N(7) * 3.2f * s, N(13) * 2.4f * s);
            var sway = Mathf.Sin(bob * Mathf.PI) * 0.032f;
            Cam.transform.SetPositionAndRotation(
                Eye + Up * (Mathf.Abs(Mathf.Cos(bob * Mathf.PI)) * 0.045f) + transform.right * sway + rot * new Vector3(N(3), N(5), 0) * (0.05f * s),
                rot
            );
        }

        void Feel(float dt, float speed)
        {
            dipSpeed -= (dip * 130 + dipSpeed * 15) * dt;
            dip = Mathf.Clamp(dip + dipSpeed * dt, -0.1f, 0.4f);
            if (Grounded)
                bob += Mathf.Min(speed, 10) * dt * 0.36f;
            air = Grounded ? 0 : air + dt;
            if (Grounded && bob - stepped > 1)
            {
                stepped = bob;
                var wood = !BootsOn && Physics.Raycast(Feet + Up * 0.2f, -Up, 0.4f, mask);
                Sfx.Play(
                    BootsOn ? "step_velcro"
                        : wood ? "step_wood"
                        : "step_dirt",
                    null,
                    BootsOn ? 0.5f : 0.32f,
                    1,
                    0.1f
                );
            }
            var want = Game.Prefs.fov + (Controls.Sprint && speed > 6 ? 6 : 0) + (BootsOn ? 3 : 0);
            fov = Mathf.Lerp(fov < 10 ? want : fov, want, 1 - Mathf.Exp(-7 * dt));
            if (Cam)
                Cam.fieldOfView = fov;
        }

        void Lighting(float dt)
        {
            if (!Lamp)
                return;
            var depth = Ball.I.Depth(Cam.transform.position);
            var dark = Mathf.Max(Mathf.InverseLerp(0.2f, 1.6f, depth), DayLight.Night * 0.55f);
            lampLevel = Mathf.Lerp(lampLevel, dark, 1 - Mathf.Exp(-4 * dt));
            var good = Game.I && Game.I.Econ.Tier("lamp") > 0;
            Lamp.enabled = lampLevel > 0.02f;
            Lamp.intensity = lampLevel * (good ? 34 : 17);
            Lamp.range = good ? 17 : 12;
            Lamp.spotAngle = good ? 92 : 76;
        }
    }

    public static class Layers
    {
        public const int Solid = 8,
            Player = 9,
            Fx = 10;
    }
}
