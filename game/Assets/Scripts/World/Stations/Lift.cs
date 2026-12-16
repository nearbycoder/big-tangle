using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The Cherry Picker. The truck drives on a ring around the ball, the two arms are solved like an elbow, and the platform floats just outside the yarn wherever the rider looks.
    /// Everything follows from four numbers: where the platform is over the ball (way), how far it has left its parking place (reach), and where the truck is on its ring (truck, travel).
    /// Runs before Player, so whoever stands on it is carried in the same frame.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class Lift : Station
    {
        public static Lift I { get; private set; }

        /// <summary>The player stands on the platform.</summary>
        public bool Riding { get; private set; }

        /// <summary>The player is holding the button and the platform moves.</summary>
        public bool Gliding { get; private set; }

        /// <summary>Parked next to the truck, ready to step on.</summary>
        public bool Parked => reach < 0.001f && travel < 0.02f && Mathf.Abs(Mathf.DeltaAngle(truck, home)) < 1.5f;

        /// <summary>At the foot of the ball, standing still: the gate folds down here too.</summary>
        public bool AtFoot => reach > 0.98f && !returning && way.y < low + 0.015f && glide.sqrMagnitude < 0.02f;

        /// <summary>The middle of the platform's floor.</summary>
        public Vector3 Deck => deck ? deck.position : transform.position;
        public bool AtTop => Deck.y > Ball.Centre.y + 8.1f;
        public float TruckAngle => truck;
        public Quaternion DeckTurn => deck.rotation;

        public const float Ring = 16.9f,
            Half = 1.0f;
        const float HomeR = 14.3f,
            HomeY = 0.33f,
            Tall = 1.2f,
            Mid = 0.8f,
            Speed = 3.5f,
            Turn = 44f,
            Clear = 9.55f,
            Neck = 1.3f,
            LenA = 5f,
            LenB = 4.72f;
        Transform deck,
            turret,
            armA,
            armB,
            neck,
            gate,
            wheelF,
            wheelR,
            rig;
        readonly List<Transform> slideA = new(),
            slideB = new();
        BoxCollider barrier,
            ramp;
        Interactable ride;
        Vector3 way,
            glide;
        float reach,
            reachV,
            truck,
            truckV,
            travel,
            home,
            yaw,
            gateAt,
            gateV,
            low,
            idle,
            hum,
            bob,
            bobV,
            beep,
            honk,
            blink,
            topWait,
            ridden;
        bool returning,
            wasMoving;
        Without plate;
        Vector3 truckFlat;

        protected override void Start()
        {
            base.Start();
            I = this;
            foreach (var c in GetComponentsInChildren<MeshCollider>())
                Destroy(c);
            turret = Part("turret");
            armA = Part("boom_a");
            armB = Part("boom_b");
            deck = Part("platform");
            wheelF = Part("wheels_f");
            wheelR = Part("wheels_r");
            rig = new GameObject("Cherry picker arms").transform;
            rig.SetParent(transform.parent, false);
            foreach (var t in new[] { deck, armB, armA })
                t.SetParent(rig, true);
            Build();
            truck = home = yaw = Azimuth(Place.At);
            way = Flat(truck);
            for (float y = -0.95f; y < 0; y += 0.002f)
            {
                low = y;
                if (Hug(new Vector3(0, y, Mathf.Sqrt(1 - y * y))).y >= HomeY + 0.05f)
                    break;
            }
            way = Lowest(way);
            Pose();
            Physics.SyncTransforms();
            ride = Interactable.On(
                deck.gameObject,
                Vector3.up * 1.5f,
                () =>
                    Place.Open && Riding
                        ? ridden < 12
                            ? "Hold and look where you want to go"
                            : "Hold to glide"
                        : null,
                () => Gliding = true,
                1.45f
            );
            ride.Size = -0.2f;
            foreach (var z in new[] { -1, 1 })
                Interactable
                    .On(
                        gameObject,
                        new Vector3(0.55f, 1.05f, z * 1.0f),
                        () =>
                            Place.Open && !Riding && !Parked
                                ? returning
                                    ? "It's on its way"
                                    : "Bring the platform down"
                                : null,
                        Call,
                        3
                    )
                    .Size = 0.5f;
            Interactable
                .On(
                    deck.gameObject,
                    new Vector3(0, -0.3f, 0),
                    () => Place.Open && !Riding && !returning && reach > 0.5f && Player.I.Feet.y < Deck.y - 0.8f ? "Bring the platform down" : null,
                    Call,
                    3.4f
                )
                .Size = 0.6f;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            plate?.Dispose();
            if (I == this)
                I = null;
        }

        protected override void Opened()
        {
            bobV += 2.5f;
            Sfx.Play("creak", Deck, 0.6f);
            Sfx.Play("boom_lift_loop", Deck, 0.3f, 1.2f);
        }

        /// <summary>Brings the platform down, on the player's side of the ball.</summary>
        public void Call()
        {
            if (Riding || returning)
                return;
            returning = true;
            idle = 0;
            home = Allowed(Azimuth(Player.I.Feet));
            if (Mathf.Abs(Mathf.DeltaAngle(home, truck)) < 25)
                home = Allowed(truck);
            Sfx.Play("ui_tick", null, 0.6f, 0.8f);
            Sfx.Play("striker_bell", transform.position, 0.2f, 1.6f, 0, 0, 40);
        }

        // ---- where things are ------------------------------------------------------------------------------------------------------------------
        static float Azimuth(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        static Vector3 Flat(float az) => new(Mathf.Sin(az * Mathf.Deg2Rad), 0, Mathf.Cos(az * Mathf.Deg2Rad));

        static float Ease(float x)
        {
            x = Mathf.Clamp(x / 0.4f, -1, 1);
            return x * (1.5f - 0.5f * x * x);
        }

        /// <summary>The platform's floor when it hugs the ball in this direction: the outline of the ball grown by the size of the platform with somebody on it.</summary>
        static Vector3 Hug(Vector3 d)
        {
            float r = Mathf.Sqrt(d.x * d.x + d.z * d.z),
                gap = d.y > 0 ? Mathf.Lerp(1.2f, 0.72f, Mathf.SmoothStep(0, 1, d.y)) : Mathf.Lerp(1.2f, 0.80f, Mathf.SmoothStep(0, 1, -d.y / 0.65f)),
                R = Ball.R + gap;
            var f = r > 1e-4f ? new Vector3(d.x / r, 0, d.z / r) : Vector3.zero;
            var p = f * (R * r + Half * Ease(r));
            p.y = Ball.Centre.y + R * d.y + Tall * Ease(d.y) - Mid;
            return p;
        }

        Vector3 Lowest(Vector3 d)
        {
            d.y = 0;
            if (d.sqrMagnitude < 1e-5f)
                d = Flat(truck);
            d = d.normalized * Mathf.Sqrt(1 - low * low);
            d.y = low;
            return d;
        }

        static readonly Collider[] around = new Collider[12];

        /// <summary>Is there room to park here? The chute, the little rope fences around the dish and whatever else is solid say no.</summary>
        bool Free(float az)
        {
            var f = Flat(az);
            var q = Quaternion.LookRotation(f);
            for (int k = 0; k < 2; k++)
            {
                int n =
                    k == 0
                        ? Physics.OverlapBoxNonAlloc(
                            f * 13.7f + Vector3.up * 0.9f,
                            new Vector3(1.25f, 0.6f, 1.7f),
                            around,
                            q,
                            1 << Layers.Solid,
                            QueryTriggerInteraction.Ignore
                        )
                        : Physics.OverlapBoxNonAlloc(
                            f * Ring + Vector3.up * 1.1f,
                            new Vector3(2.2f, 0.8f, 1.1f),
                            around,
                            q,
                            1 << Layers.Solid,
                            QueryTriggerInteraction.Ignore
                        );
                for (int i = 0; i < n; i++)
                    if (!around[i].transform.IsChildOf(transform) && !around[i].transform.IsChildOf(rig))
                        return false;
            }
            return true;
        }

        /// <summary>The free parking place next to this one.</summary>
        float Allowed(float az)
        {
            for (int k = 0; k < 24; k++)
            {
                var a = az + (k % 2 == 0 ? -1 : 1) * ((k + 1) / 2) * 3.5f;
                if (Free(a))
                    return Mathf.Repeat(a, 360);
            }
            return az;
        }

        Vector3 Spot(float turn)
        {
            var k = Mathf.SmoothStep(0, 1, reach);
            var park = Flat(turn) * HomeR + Vector3.up * (HomeY + 3.3f * Mathf.SmoothStep(0, 1, travel));
            return Vector3.Lerp(park, Hug(way), k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.35f * (1 - travel * 0.7f));
        }

        Vector3 Elbow(Vector3 at, Vector3 truckAt)
        {
            var f = at - truckAt;
            f.y = 0;
            return truckAt + f.normalized * 1.4f + Vector3.up * (7.0f + 10.3f * Mathf.Sin(Mathf.Clamp01(at.y / 17.5f) * Mathf.PI / 2));
        }

        static Vector3 Joint(Vector3 at, Vector3 truckAt)
        {
            var f = truckAt - at;
            f.y = 0;
            return at + f.normalized * Neck + Vector3.down * 0.26f;
        }

        /// <summary>How close the upper arm comes to the middle of the ball.</summary>
        float Room(Vector3 at, Vector3 truckAt)
        {
            var a = Joint(at, truckAt);
            var b = Elbow(at, truckAt);
            var d = b - a;
            var t = Mathf.Clamp01(Vector3.Dot(Ball.Centre - a, d) / d.sqrMagnitude);
            return (a + d * t - Ball.Centre).magnitude;
        }

        // ---- moving --------------------------------------------------------------------------------------------------------------------------------
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0 || !Player.I || !Ball.I || !Ball.I.Ready)
                return;
            var p = Player.I;
            var from = deck.position;
            var turnWas = yaw;
            var azWas = Azimuth(from);
            Board(p, dt);
            Gliding &= Riding && Place.Open && Controls.Use && Game.Playing && !Tension.Snapping;
            var wish = Vector3.zero;
            if (Gliding)
            {
                ridden += dt;
                returning = false;
                var l = p.Look;
                l -= way * Vector3.Dot(l, way);
                var m = l.magnitude;
                wish = m > 1e-3f ? l / m * (Speed * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.14f, 0.55f, m))) : Vector3.zero;
            }
            else if (returning && reach > 0.98f)
                wish = (Vector3.down + way * way.y).normalized * (Speed * Mathf.Clamp01((way.y - low) * 5 + 0.15f));
            // nobody aboard and somebody on the ground: go home after a while, so that the straps underneath are free again
            if (!Riding && reach > 0 && !returning && Place.Open)
            {
                idle = p.Feet.y < 2.5f && Game.Playing ? idle + dt : 0;
                if (idle > 6)
                {
                    returning = true;
                    home = Allowed(truck);
                }
            }
            if (Riding)
            {
                idle = 0;
                returning = false;
            }

            var oldWay = way;
            float oldReach = reach,
                oldTruck = truck,
                oldTravel = travel;
            var T = Flat(truck) * Ring;
            var room = Room(from, T);
            glide = Vector3.Lerp(glide, wish, 1 - Mathf.Exp(-(Gliding ? 3.2f : 5f) * dt));
            glide -= way * Vector3.Dot(glide, way);
            if (glide.sqrMagnitude > 1e-6f)
            {
                var next = way + glide * (dt / 10.4f);
                if (next.y < low)
                {
                    var f = next;
                    f.y = 0;
                    next = f.normalized * Mathf.Sqrt(1 - low * low) + Vector3.up * low;
                    if (glide.y < 0)
                        glide.y = 0;
                }
                next = next.normalized;
                var after = Room(Vector3.Lerp(from, Hug(next), Mathf.SmoothStep(0, 1, reach)), T);
                if (after < room)
                {
                    var k = Mathf.InverseLerp(Clear, Clear + 0.5f, after);
                    next = Vector3.Slerp(way, next, k);
                    glide *= Mathf.Lerp(1 - 6 * dt, 1, k);
                }
                way = next; // over the top: wait for the truck to come round
            }
            var go =
                Gliding || Riding && reach > 0.02f || !Riding && !returning && reach > 0 ? 1f
                : returning && way.y > low + 0.004f && reach > 0.5f ? 1f
                : 0f;
            reachV = Mathf.MoveTowards(reachV, go > reach ? 0.75f : -0.6f, 2.2f * dt);
            reach = Mathf.Clamp01(reach + reachV * dt);
            if (reach is 0 or 1)
                reachV = 0;
            if (reach <= 0 && returning)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(home, truck)) < 1.5f && travel <= 0)
                    returning = false;
                way = Lowest(Flat(truck));
            }
            var off = Vector3.ProjectOnPlane(Hug(way), Vector3.up);
            var aim =
                reach > 0.25f
                    ? off.magnitude > 1.2f
                        ? Azimuth(off)
                        : truck
                    : home;
            var lag = Mathf.DeltaAngle(truck, aim);
            truckV = Mathf.MoveTowards(truckV, Mathf.Clamp(lag * 2.4f, -Turn, Turn), 95 * dt);
            if (reach < 0.25f && !Riding && travel < 0.6f)
                truckV *= Mathf.Exp(-8 * dt);
            if (Mathf.Abs(lag) < 0.02f && Mathf.Abs(truckV) < 0.3f)
                truckV = 0;
            truck = Mathf.Repeat(truck + truckV * dt, 360);
            bool away = reach < 0.5f && !Riding && Mathf.Abs(Mathf.DeltaAngle(truck, home)) > 1.4f;
            travel = Mathf.MoveTowards(travel, away ? 1 : 0, dt * (away ? 0.9f : 0.5f));
            if (reach < 0.25f && reach > 0 && !Riding)
                way = Vector3.Slerp(way, Lowest(Flat(truck)), 1 - Mathf.Exp(-6 * dt)).normalized;

            if (!Riding && truck != oldTruck && InTruck(p, truck))
            {
                truck = oldTruck;
                truckV = 0;
                travel = oldTravel;
                if ((honk -= dt) < 0)
                {
                    honk = 2.6f;
                    Sfx.Play("bus_horn", transform.position, 0.22f, 1.7f, 0.02f);
                    Bus.Note("The truck would like to get past");
                }
            }
            else if (honk > 0)
                honk -= dt;
            if (!Riding && Under(p, Spot(truck), from))
            {
                way = oldWay;
                reach = oldReach;
                reachV = 0;
                travel = oldTravel;
                glide = Vector3.zero;
                if ((beep -= dt) < 0)
                {
                    beep = 1.6f;
                    Sfx.Play("ui_tick", from, 0.7f, 0.6f);
                    Sfx.Play("creak", from, 0.4f, 1.3f);
                }
            }
            var to =
                reach > 0.3f
                    ? off.magnitude > 2.2f
                        ? Azimuth(off)
                        : yaw
                    : truck;
            var err = Mathf.DeltaAngle(yaw, to);
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(err, -70 * dt, 70 * dt), 360);
            bob += bobV * dt;
            bobV += (-bob * 120 - bobV * 9) * dt;
            Pose();
            Physics.SyncTransforms();

            var by = deck.position - from;
            if (Riding)
                Take(p, by, from, turnWas, azWas);
            var speed = by.magnitude / dt;
            Sound(p, speed, by.y / dt, dt);
            Place.spot = transform.InverseTransformPoint(deck.position + Vector3.up * 1.1f);
            topWait -= dt;
            if (Riding && AtTop && topWait < 0)
            {
                topWait = Game.I.Chores.Now?.deed == Deed.RideLift ? 1 : 30;
                Bus.Did(Deed.RideLift);
            }
            else if (!AtTop && topWait > 1)
                topWait = 0;
        }

        Vector3 Inside(Player p) => Quaternion.Inverse(deck.rotation) * (p.Feet - deck.position);

        void Board(Player p, float dt)
        {
            var q = Inside(p);
            bool over = Mathf.Abs(q.x) < Half + 0.12f && Mathf.Abs(q.z) < Half + 0.12f;
            bool on = over && q.y > -0.25f && q.y < (Riding ? 1.9f : 0.14f) && (Riding || p.Grounded);
            if (!on && Riding && over && q.y <= -0.25f && q.y > -1.4f)
            {
                p.Feet = new Vector3(p.Feet.x, deck.position.y + 0.02f, p.Feet.z);
                p.Velocity.y = 0;
                on = true;
            } // the net: nobody falls through the floor
            if (on == Riding)
                return;
            Riding = on;
            if (!on)
            {
                Gliding = false;
                bobV += 0.8f;
                return;
            }
            bobV -= 1.1f;
            if (reach < 0.25f)
                home = truck;
            Sfx.Play("creak", deck.position, 0.35f, 1.25f);
            if (p.BootsOn)
                p.ToggleBoots();
        }

        /// <summary>The ride prompt hangs right in front of the eye with the lowest rank: anything else worth using wins.</summary>
        void LateUpdate()
        {
            plate?.Watch();
            if (Riding && Player.I)
                ride.Offset = deck.InverseTransformPoint(Player.I.Eye + Player.I.Look * 1.2f);
        }

        /// <summary>Takes the rider along: feet with the floor, eyes with the way round the ball.</summary>
        void Take(Player p, Vector3 by, Vector3 from, float turnWas, float azWas)
        {
            var arm = p.Feet - from;
            arm.y = 0;
            var spin = Quaternion.AngleAxis(Mathf.DeltaAngle(turnWas, yaw), Vector3.up);
            by += spin * arm - arm;
            if (by.sqrMagnitude > 1e-10f)
            {
                if (p.Feet.y - from.y < 0.12f && p.Velocity.y < 0.5f)
                    p.Carry(by);
                else
                    p.Feet += by;
            }
            var h = deck.position;
            h.y = 0;
            var k = Mathf.InverseLerp(2.5f, 5.5f, h.magnitude) * Mathf.Clamp01(reach * 2);
            if (k > 0)
                p.Forward = Quaternion.AngleAxis(Mathf.DeltaAngle(azWas, Azimuth(h)) * k, Vector3.up) * p.Forward;
        }

        bool InTruck(Player p, float az)
        {
            var f = Flat(az);
            var d = p.Feet - f * Ring;
            return p.Feet.y < 2.6f && Mathf.Abs(Vector3.Dot(d, f)) < 1.4f && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, f))) < 2.6f;
        }

        bool Under(Player p, Vector3 at, Vector3 was)
        {
            var q = Quaternion.Inverse(deck.rotation) * (p.Feet - at);
            if (Mathf.Abs(q.x) > Half + 0.42f || Mathf.Abs(q.z) > Half + 0.42f || q.y > 0.05f || q.y < -0.5f - Player.Height)
                return false;
            return (p.Feet - at).sqrMagnitude < (p.Feet - was).sqrMagnitude;
        }

        void Sound(Player p, float speed, float rise, float dt)
        {
            bool moving = speed > 0.25f;
            hum = Mathf.Lerp(hum, Mathf.Clamp01(speed / Speed), 1 - Mathf.Exp(-7 * dt));
            if (hum > 0.02f)
                Sfx.Loop("boom_lift_loop", 0.12f + 0.42f * hum, 0.72f + 0.35f * hum + Mathf.Clamp(rise, -3, 3) * 0.05f, deck.position, 55);
            if (moving != wasMoving)
            {
                wasMoving = moving;
                bobV += moving ? -0.5f : 0.7f;
                if (Riding || (p.Feet - deck.position).sqrMagnitude < 400)
                    Sfx.Play("creak", deck.position, moving ? 0.25f : 0.35f, moving ? 1.4f : 0.9f, 0.1f, 0.4f);
            }
            var roll = Mathf.Abs(truckV) * Mathf.Deg2Rad * Ring;
            if (roll > 1.5f && Random.value < dt * roll * 1.6f)
            {
                var side = Random.value < 0.5f ? 1.36f : -1.32f;
                Fx.Dust(transform.TransformPoint(new Vector3(side, 0.1f, Random.value < 0.5f ? 0.86f : -0.86f)), Vector3.up, Smith.Hex("#D9AE72"), 1);
            }
            if ((moving || roll > 0.5f) && (blink -= dt) < 0)
            {
                blink = 0.55f;
                Fx.Glow(transform.TransformPoint(new Vector3(-1.30f, 2.02f, -0.40f)), new Color(1, 0.62f, 0.15f, 0.9f), 0.7f, 0.3f);
            }
        }

        // ---- putting the pieces where they belong --------------------------------------------------------------------------------------------------
        void Pose()
        {
            var f = Flat(truck);
            var T = f * Ring;
            var old = truckFlat;
            truckFlat = T;
            transform.SetPositionAndRotation(T, Quaternion.LookRotation(-f));
            if (old != Vector3.zero)
            {
                var roll = Vector3.Dot(T - old, transform.right) / 0.38f * Mathf.Rad2Deg;
                wheelF.Rotate(0, 0, -roll, Space.Self);
                wheelR.Rotate(0, 0, -roll, Space.Self);
            }
            var at = Spot(truck) + Vector3.up * (reach < 0.05f ? Mathf.Max(bob, 0) : bob);
            deck.SetPositionAndRotation(at, Quaternion.LookRotation(-Flat(yaw)));
            var hinge = T + Vector3.up * 1.9f;
            var e = Elbow(at, T);
            var m = Joint(at, T);
            var h = T - at;
            h.y = 0;
            h.Normalize();
            var axis = Vector3.Cross(h, Vector3.up);
            turret.rotation = Quaternion.LookRotation(axis, Vector3.up);
            var da = e - hinge;
            armA.SetPositionAndRotation(hinge, Quaternion.LookRotation(axis, da));
            Stretch(slideA, da.magnitude, LenA);
            var db = m - e;
            armB.SetPositionAndRotation(e, Quaternion.LookRotation(axis, db));
            Stretch(slideB, db.magnitude, LenB);
            neck.SetPositionAndRotation(m, Quaternion.LookRotation(-h, Vector3.up));
            bool down = (Parked || AtFoot) && !Gliding;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var want = down ? 1 : 0;
            gateV += ((want - gateAt) * 90 - gateV * 11) * dt;
            gateAt = Mathf.Clamp(gateAt + gateV * dt, -0.05f, 1.04f);
            gate.localRotation = Quaternion.Euler(gateAt * 136, 0, 0);
            barrier.enabled = gateAt < 0.5f;
            ramp.enabled = gateAt > 0.93f;
        }

        static void Stretch(List<Transform> parts, float length, float first)
        {
            var extra = Mathf.Max(0, length - first);
            for (int i = 0; i < parts.Count; i++)
                parts[i].localPosition = Vector3.up * (first + extra * (i + 1) / parts.Count);
        }

        void Build()
        {
            const string red = "#E2482E",
                cream = "#FFF0D2",
                chrome = "#CDD6DA",
                iron = "#4C4F59",
                mustard = "#F2B134",
                ink = "#2B2230",
                steel = "#8C979E";
            Transform Pivot(string n, Transform parent)
            {
                var t = new GameObject(n).transform;
                t.SetParent(parent, false);
                return t;
            }
            // more pieces that slide out of both arms. Each hangs down from its upper end
            for (int i = 0; i < 2; i++)
            {
                var t = Pivot("Slide " + i, armA);
                float w = 0.30f - i * 0.08f;
                var s = new Smith();
                s.Ink(i == 0 ? cream : mustard).Box(new Vector3(0, -2.72f, 0), new Vector3(w, 5.44f, w * 0.92f), 0.025f);
                s.Ink(iron).Box(new Vector3(0, -0.05f, 0), new Vector3(w + 0.05f, 0.12f, w * 0.92f + 0.05f), 0.02f);
                for (int k = 0; k < 6; k++)
                    s.Ink(i == 0 ? red : ink).Box(new Vector3(0, -0.6f - k * 0.8f, 0), new Vector3(w + 0.006f, 0.13f, w * 0.92f + 0.006f), 0.004f);
                s.Done("Beam", t);
                slideA.Add(t);
            }
            for (int i = 0; i < 3; i++)
            {
                var t = Pivot("Slide " + i, armB);
                float w = 0.205f - i * 0.04f;
                var s = new Smith();
                s.Ink(i == 1 ? cream : chrome, i == 1 ? Smith.Paint : Smith.Metal).Box(new Vector3(0, -2.35f, 0), new Vector3(w, 4.7f, w * 0.9f), 0.02f);
                s.Ink(i == 2 ? red : iron).Box(new Vector3(0, -0.05f, 0), new Vector3(w + 0.04f, 0.12f, w * 0.9f + 0.04f), 0.015f);
                s.Done("Beam", t);
                slideB.Add(t);
            }
            // the elbow
            {
                var s = new Smith();
                s.At(new Vector3(0, 0, -0.30f), 0, 90).Ink(red).Lathe(18, (0, 0), (0.23f, 0), (0.26f, 0.03f), (0.26f, 0.57f), (0.23f, 0.60f), (0, 0.60f));
                foreach (var z in new[] { -0.325f, 0.30f })
                {
                    s.At(new Vector3(0, 0, z), 0, 90).Ink(chrome, Smith.Metal).Lathe(14, (0, 0), (0.12f, 0), (0.12f, 0.025f), (0, 0.025f));
                }
                s.Home();
                s.Done("Elbow", armB);
            }
            // the bent iron that holds the platform from the side, so that the arm never gets between the rider and the ball
            neck = Pivot("Neck", rig);
            {
                var s = new Smith();
                s.Ink(iron, Smith.Metal)
                    .Tube(0.075f, 10, new Vector3(0, 0, 0), new Vector3(0, -0.03f, 0.25f), new Vector3(0, -0.03f, Neck - 0.1f), new Vector3(0, -0.02f, Neck));
                s.Ink(red).Ball(0.15f, 14, 8);
                s.At(Vector3.zero, 90, 90).Ink(chrome, Smith.Metal).Lathe(12, (0, -0.19f), (0.07f, -0.19f), (0.07f, 0.19f), (0, 0.19f));
                s.Home();
                s.At(new Vector3(0, -0.08f, Neck)).Ink(mustard).Lathe(14, (0, -0.06f), (0.16f, -0.05f), (0.16f, 0.05f), (0.12f, 0.1f));
                s.Home();
                s.Done("Iron", neck);
            }

            // the platform: wider than the model, the front plate becomes a gate that folds out as a step
            deck.localScale = new Vector3(Half / 0.8f, 1, Half / 0.8f);
            plate = new Without(deck.GetComponent<MeshFilter>(), m =>
            {
                var v = m.vertices;
                return i => v[i].z > 0.755f && v[i].y > 0.005f && v[i].y < 0.42f;
            });
            var hold = Pivot("Deck", deck);
            hold.localScale = new Vector3(0.8f / Half, 1, 0.8f / Half);
            gate = Pivot("Gate", hold);
            gate.localPosition = new Vector3(0, 0.0f, Half - 0.03f);
            {
                var s = new Smith();
                for (int k = 0; k < 8; k++)
                    s.Ink(k % 2 == 0 ? mustard : ink)
                        .Box(new Vector3((k - 3.5f) * (Half * 1.84f / 8), 0.215f, 0), new Vector3(Half * 1.84f / 8 + 0.002f, 0.36f, 0.035f), 0.004f);
                s.Ink(steel, Smith.Metal).Box(new Vector3(0, 0.40f, 0), new Vector3(Half * 1.88f, 0.05f, 0.055f), 0.015f);
                s.Box(new Vector3(0, 0.03f, 0), new Vector3(Half * 1.88f, 0.05f, 0.055f), 0.015f);
                s.Done("Plate", gate);
            }
            BoxCollider Wall(Transform t, Vector3 c, Vector3 size)
            {
                var b = Smith.Block(t, c, size);
                return b;
            }
            Wall(hold, new Vector3(0, -0.2f, 0), new Vector3(Half * 2, 0.4f, Half * 2));
            foreach (var k in new[] { -1, 1 })
                Wall(hold, new Vector3(k * (Half + 0.06f), 0.4f, 0), new Vector3(0.2f, 1.0f, Half * 2 + 0.32f));
            Wall(hold, new Vector3(0, 0.4f, -Half - 0.06f), new Vector3(Half * 2 + 0.32f, 1.0f, 0.2f));
            barrier = Wall(hold, new Vector3(0, 0.1f, Half + 0.03f), new Vector3(Half * 2 + 0.2f, 0.8f, 0.14f));
            ramp = Wall(hold, new Vector3(0, -0.215f, Half + 0.39f), new Vector3(Half * 1.84f, 0.1f, 0.98f));
            ramp.transform.localRotation = Quaternion.Euler(20.1f, 0, 0);
            ramp.enabled = false;

            // the truck: plain blocks to bump into, and a fat button on either side
            Wall(transform, new Vector3(0, 0.6f, 0), new Vector3(4.1f, 1.0f, 1.86f));
            Wall(transform, new Vector3(-1.36f, 1.35f, 0), new Vector3(1.4f, 1.0f, 1.7f));
            Wall(transform, new Vector3(0, 1.5f, 0), new Vector3(0.9f, 1.0f, 0.9f));
            foreach (var z in new[] { -1, 1 })
            {
                var s = new Smith();
                s.At(new Vector3(0.55f, 1.02f, z * 0.93f), z > 0 ? 0 : 180).Ink(mustard).Box(Vector3.zero, new Vector3(0.24f, 0.24f, 0.09f), 0.02f);
                s.At(new Vector3(0.55f, 1.02f, z * 0.98f), z > 0 ? 0 : 180, 90)
                    .Ink(red, Smith.Paint, 0.25f)
                    .Lathe(14, (0.05f, 0), (0.05f, 0.03f), (0.08f, 0.035f), (0.075f, 0.06f), (0, 0.075f));
                s.Home();
                s.Done("Button", transform);
            }
        }
    }
}
