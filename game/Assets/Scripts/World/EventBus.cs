using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The tour bus: comes in from the highway, parks at the arch, lets its people out, and for 70 seconds everything pays half as much again.</summary>
    public sealed class TourBus : Happening
    {
        public const float Stay = 70;
        const float ParkX = 2.4f,
            ParkZ = -42.7f,
            LaneZ = -47.6f,
            Far = 112;
        const float Axle = 2.4f;
        public override string Title => part == Part.Coming ? "Tour bus coming in" : "Tour bus! Everything pays 50% more";

        enum Part
        {
            Coming,
            Opening,
            Here,
            Boarding,
            Closing,
            Going,
        }

        Part part = Part.Coming;
        readonly Transform bus,
            chassis,
            door,
            front,
            rear;
        float x = Far,
            v = 14.5f,
            t,
            doorNow,
            doorV,
            brake,
            brakeV,
            rollNow,
            rollV,
            dust,
            blocked,
            shut;
        int honks;
        readonly List<Guest> guests = new();
        int due;
        float nextOut;

        sealed class Guest
        {
            public Walker who;
            public readonly Queue<Vector3> way = new();
            public float next,
                act,
                flash,
                cheer,
                delay;
            public int mode;
            public Vector3 spot;
            public bool aboard,
                posed,
                climbing;
        }

        static readonly string[] Names = { "tourist_a", "tourist_b", "tourist_c", "tourist_a", "tourist_b", "tourist_c", "tourist_a" };

        /// <summary>What they say when you stop for a picture.</summary>
        static readonly string[] Lines =
        {
            "\"Is it real yarn?\"",
            "\"We drove nine hours for this.\"",
            "\"It was bigger in the brochure. No, wait.\"",
            "\"Hold still. Now look like you enjoy it.\"",
            "\"My sister knits. She'd faint.\"",
            "\"Can it roll?\"",
            "\"Is that the gift shop? Is there a bigger one?\"",
            "\"My uncle had one like this. Smaller. Nicer.\"",
            "\"Does it have a name?\"",
        };

        /// <summary>The people who are outside now.</summary>
        public int Outside
        {
            get
            {
                int n = 0;
                foreach (var g in guests)
                    if (!g.aboard)
                        n++;
                return n;
            }
        }
        public Vector3 At => bus.position;
        public bool Parked => part is not (Part.Coming or Part.Going);

        public Vector3 Spot(int i) => guests[i % guests.Count].who ? guests[i % guests.Count].who.Face : At;

        public TourBus()
            : base("Tour bus")
        {
            Left = Stay;
            var g = Lib.Make("tour_bus", Root);
            bus = g.transform;
            Transform P(string n) => Lib.Part(bus, n);
            chassis = new GameObject("Chassis").transform;
            chassis.SetParent(bus, false);
            foreach (var n in new[] { "body", "door" })
            {
                var p = P(n);
                if (p)
                    p.SetParent(chassis, true);
            }
            door = P("door");
            front = P("wheels_f");
            rear = P("wheels_r");
            g.AddComponent<Rigidbody>().isKinematic = true;
            void Wall(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var w = new GameObject("Wall") { layer = Layers.Solid };
                w.transform.SetParent(bus, false);
                var c = w.AddComponent<BoxCollider>();
                c.center = new((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
                c.size = new(x1 - x0, y1 - y0, z1 - z0);
            }
            Wall(-4.6f, 4.6f, 0.25f, 3.35f, -1.28f, 1.24f);
            DayLight.AddLamp(bus, new Vector3(-3.3f, 2.1f, 1.5f), new Color(1, 0.82f, 0.55f), 2.4f, 5);
            DayLight.AddLamp(bus, new Vector3(-5.6f, 0.9f, 0), new Color(1, 0.93f, 0.75f), 3.2f, 9);
            due = Game.Light ? 4 : Random.Range(5, 8);
            Place(0);
            Sfx.Play("bus_horn", bus.position, 0.8f, 1, 0, 0.1f, 170);
        }

        // ---- the road -----------------------------------------------------------------------------------------------------------------------------------
        static float Lane(float x) =>
            x > ParkX ? Mathf.Lerp(LaneZ, ParkZ, EventKit.Smooth((21.5f - x) / 14f)) : Mathf.Lerp(ParkZ, LaneZ, EventKit.Smooth((-4f - x) / 17f));

        static Vector3 On(float x) => new(x, 0, Lane(x));

        void Place(float dt)
        {
            Vector3 a = On(x - Axle),
                b = On(x + Axle),
                d = (a - b).normalized;
            var was = bus.position;
            var mid = (a + b) / 2;
            var yaw = Mathf.Atan2(d.z, -d.x) * Mathf.Rad2Deg;
            var turn = Mathf.DeltaAngle(bus.eulerAngles.y, yaw);
            bus.SetPositionAndRotation(mid, Quaternion.Euler(0, yaw, 0));
            if (dt > 0)
            {
                var roll = v / 0.5f * Mathf.Rad2Deg * dt;
                if (front)
                    front.localRotation = Quaternion.Euler(0, 0, roll) * front.localRotation;
                if (rear)
                    rear.localRotation = Quaternion.Euler(0, 0, roll) * rear.localRotation;
                var p = Player.I;
                var l = bus.InverseTransformPoint(p.Feet);
                if (Mathf.Abs(l.x) < 4.7f && Mathf.Abs(l.z) < 1.4f && l.y is > 3f and < 3.9f)
                    p.Carry(mid - was);
                rollV += (-rollNow * 60 - rollV * 7 + turn / dt * v * 0.035f) * dt;
            }
        }

        /// <summary>Springs: the nose dives when it brakes, the body rocks when somebody gets off.</summary>
        void Rock(float dt, float accel)
        {
            brakeV += (-brake * 70 - brakeV * 6.5f - accel * 13f) * dt;
            brake += brakeV * dt;
            rollNow += rollV * dt;
            rollV += (-rollNow * 60 - rollV * 7) * dt * 0.5f;
            var hum = part is Part.Coming or Part.Going ? Mathf.Sin(Time.time * 31) * Mathf.Clamp01(v / 8) * 0.010f : Mathf.Sin(Time.time * 46) * 0.0025f;
            chassis.localPosition = new Vector3(0, hum + Mathf.Abs(rollNow) * 0.004f, 0);
            chassis.localRotation = Quaternion.Euler(rollNow, 0, Mathf.Clamp(brake, -5, 5));
        }

        /// <summary>How far the next person in the way stands in front of the bumper (99 = nobody).</summary>
        float Ahead()
        {
            var l = bus.InverseTransformPoint(Player.I.Feet);
            return l.x < -4.4f && Mathf.Abs(l.z) < 2 && l.y < 2.5f ? -4.6f - l.x : 99;
        }

        void Drive(float dt, bool leaving)
        {
            float rem = leaving ? 99 : x - ParkX,
                want = leaving ? 15 : Mathf.Min(14.5f, Mathf.Sqrt(Mathf.Max(0, 2 * 2.7f * rem))),
                was = v;
            var ahead = Ahead();
            if (ahead < 13)
            {
                want = Mathf.Min(want, blocked > 8 ? 0.7f : Mathf.Max(0, ahead - 3.4f) * 1.2f);
                blocked += dt;
                if ((shut -= dt) < 0)
                {
                    shut = 2.4f;
                    Honk();
                }
            }
            v = leaving || want > v ? Mathf.MoveTowards(v, Mathf.Max(want, 0), dt * (ahead < 13 ? 11 : 2.6f)) : Mathf.MoveTowards(v, want, dt * 9);
            if (!leaving && rem > 0.02f && ahead >= 13)
                v = Mathf.Max(v, 0.25f);
            x -= v * dt;
            if (!leaving && x < ParkX)
                x = ParkX;
            Place(dt);
            Rock(dt, (v - was) / Mathf.Max(dt, 0.001f));
            var off = bus.position.z > -45.6f;
            Sfx.Loop("motor_loop", 0.5f + v * 0.02f, 0.62f + v * 0.035f, bus.position, 75);
            if ((dust -= dt) < 0 && v > 1)
            {
                dust = 0.07f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var at = bus.TransformPoint(new Vector3(3.1f, 0.15f, s * 1.0f));
                    if (off)
                        Fx.Dust(at, bus.right * 0.8f + Vector3.up * 0.4f, EventKit.Dust, 2);
                    else if (Random.value < 0.3f)
                        Fx.Puff(bus.TransformPoint(new Vector3(4.7f, 0.4f, -0.7f)), new Color(0.62f, 0.58f, 0.60f), 1, 0.3f, 0.6f);
                }
            }
        }

        void Honk(float vol = 0.9f) => Sfx.Play("bus_horn", bus.position, vol, 1, 0.02f, 0.2f, 140);

        void Door(float open, float dt)
        {
            doorV += ((open - doorNow) * 130 - doorV * 12) * dt;
            doorNow += doorV * dt;
            if (door)
                door.localRotation = Quaternion.Euler(0, -95 * Mathf.Clamp(doorNow, 0, 1.15f), 0);
        }

        // ---- the visit ------------------------------------------------------------------------------------------------------------------------------------
        public override void Tick(float dt)
        {
            t += dt;
            switch (part)
            {
                case Part.Coming:
                    if (honks == 0 && x < 46)
                    {
                        honks++;
                        Honk();
                    }
                    Drive(dt, false);
                    if (x <= ParkX + 0.015f)
                    {
                        part = Part.Opening;
                        t = 0;
                        v = 0;
                        Sfx.Play("bus_arrive", bus.position, 0.9f, 1, 0, 0.1f, 70);
                        foreach (var s in new[] { -2.2f, 2.5f })
                            Fx.Puff(bus.TransformPoint(new Vector3(s, 0.2f, 1.2f)), EventKit.Dust, 5, 0.7f, 1.5f);
                    }
                    break;
                case Part.Opening:
                    Still(dt);
                    if (t < 0.7f)
                        break;
                    if (doorNow < 0.02f && doorV < 0.1f)
                        Sfx.Play("door", bus.position, 0.9f, 0.9f);
                    Door(1, dt);
                    if (t < 1.25f)
                        break;
                    part = Part.Here;
                    t = 0;
                    nextOut = 0;
                    Game.I.Econ.priceBoost = 1.5f;
                    Game.Bark("bus");
                    Bus.Did(Deed.Bus);
                    Bus.Banner("Tour bus", "Everything pays half as much again");
                    break;
                case Part.Here:
                    Still(dt);
                    Door(1, dt);
                    Left -= dt;
                    Game.I.Econ.priceBoost = 1.5f;
                    if (guests.Count < due && (nextOut -= dt) < 0)
                    {
                        nextOut = Random.Range(0.75f, 1.15f);
                        Out();
                    }
                    foreach (var g in guests)
                        Visit(g, dt);
                    if (Left > 0)
                        break;
                    Home();
                    break;
                case Part.Boarding:
                    Still(dt);
                    Door(1, dt);
                    bool all = true;
                    foreach (var g in guests)
                    {
                        Return(g, dt);
                        all &= g.aboard;
                    }
                    if (t is > 12 and < 12.1f)
                    {
                        Honk();
                        t = 12.1f;
                    }
                    if (!all)
                        break;
                    part = Part.Closing;
                    t = 0;
                    Sfx.Play("door", bus.position, 0.9f, 0.8f);
                    break;
                case Part.Closing:
                    Still(dt);
                    Door(0, dt);
                    if (t < 0.9f)
                        break;
                    part = Part.Going;
                    t = 0;
                    blocked = shut = 0;
                    Honk(0.7f);
                    break;
                case Part.Going:
                    Door(0, dt);
                    Drive(dt, true);
                    if (x < -Far)
                        Over = true;
                    break;
            }
        }

        void Still(float dt)
        {
            Rock(dt, 0);
            Sfx.Loop("motor_loop", 0.22f, 0.62f, bus.position, 40);
            if (Random.value < dt * 1.5f)
                Fx.Puff(bus.TransformPoint(new Vector3(4.7f, 0.4f, -0.7f)), new Color(0.7f, 0.66f, 0.68f), 1, 0.25f, 0.5f);
        }

        Vector3 Step => bus.TransformPoint(new Vector3(-3.36f, 0, 0.75f));
        Vector3 Curb => bus.TransformPoint(new Vector3(-3.36f, 0, 2.3f));

        static Vector3 Arch(float side) => new(side, 0, -37.6f);

        void Out()
        {
            int i = guests.Count;
            var kind = Names[i % Names.Length];
            var g = new Guest { who = Walker.Make(kind, i / 3 + (i % 3 == 0 ? Random.Range(0, 2) : 0), Root, Step, bus.eulerAngles.y) };
            var w = g.who;
            w.Size = Random.Range(0.94f, 1.06f);
            w.Voice = kind switch
            {
                "tourist_a" => 1.15f,
                "tourist_b" => 1.5f,
                _ => 2.1f,
            };
            w.Ground = 0.5f;
            w.Ghost = true;
            w.Go(Curb, 1.7f);
            w.Squash(-4);
            rollV += 9;
            guests.Add(g);
            Sfx.Play("step_wood", Step, 0.6f, 1.1f);
            Sfx.Play("creak", bus.position, 0.25f, 1.4f, 0.1f, 0.3f);
            var a = (-52 + 104f * ((i * 3 + 1) % due) / Mathf.Max(1, due - 1) + Random.Range(-5f, 5f)) * Mathf.Deg2Rad;
            g.spot = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * Random.Range(14.6f, 16.6f);
            g.way.Enqueue(Arch(Random.Range(-2.2f, 2.2f)));
            g.way.Enqueue(g.spot);
            Interactable
                .On(
                    w.gameObject,
                    new Vector3(0, kind == "tourist_c" ? 0.8f : 1.15f, 0),
                    () => g.posed || !g.who.Here || part != Part.Here ? null : "Pose for a picture",
                    () => Pose(g),
                    2.4f
                )
                .Size = 0.4f;
        }

        void Visit(Guest g, float dt)
        {
            var w = g.who;
            w.Ground = Mathf.MoveTowards(w.Ground, 0, dt * 2.2f);
            if (g.delay > 0 && (g.delay -= dt) <= 0)
            {
                w.Hop();
                w.Babble(0.9f);
                w.Arms = 1;
                g.cheer = Random.Range(1.2f, 1.9f);
            }
            if (g.cheer > 0)
            {
                if ((g.cheer -= dt) <= 0)
                    w.Arms = 0;
                else if (Random.value < dt * 2.4f)
                    w.Hop(0.6f);
            }
            if (w.Here && g.way.Count > 0)
            {
                w.Ghost = false;
                w.Go(g.way.Dequeue(), w.Kind == "tourist_c" ? 2.1f : Random.Range(1.5f, 1.8f));
                if (g.way.Count == 0)
                    w.Eyes = new Vector3(0, 9, 0);
            }
            if (g.flash > 0 && (g.flash -= dt) <= 0)
            {
                EventKit.Flash(w.Face + (Ball.Centre - w.Face).normalized * 0.38f);
                w.Squash(-1.4f);
            }
            if (!w.Here || g.way.Count > 0 || g.cheer > 0 || (g.next -= dt) > 0)
                return;
            w.Photo = 0;
            w.Yes = w.No = 0;
            var pick = Random.Range(0, 10);
            if (w.Kind == "tourist_a")
                pick = Mathf.Max(0, pick - 3);
            g.next = Random.Range(1.8f, 3.6f);
            if (pick < 4)
            {
                w.Eyes = new Vector3(Random.Range(-4f, 4f), Random.Range(8f, 15f), Random.Range(-5f, 0f));
                w.Photo =
                    w.Kind == "tourist_b" ? 0.55f
                    : w.Kind == "tourist_a" ? 1
                    : 0;
                if (w.Kind == "tourist_a")
                    g.flash = 0.75f;
                else if (w.Kind == "tourist_c")
                    w.Hop();
            }
            else if (pick < 6)
            {
                w.Eyes = Player.I.Eye;
                w.Yes = 0.6f;
                if (Random.value < 0.4f)
                    w.Babble();
            }
            else if (pick < 8)
            {
                var o = guests[Random.Range(0, guests.Count)].who;
                if (o && o != w)
                {
                    w.Eyes = o.Face;
                    w.Babble(Random.Range(0.6f, 1.4f));
                    w.Yes = 0.5f;
                }
            }
            else if (pick < 9)
            {
                w.Eyes = new Vector3(0, Random.Range(10f, 17f), 0);
                w.Babble(0.5f);
            }
            else
            {
                var a = Mathf.Atan2(g.spot.x, -g.spot.z) + Random.Range(-0.14f, 0.14f);
                w.Go(new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * Random.Range(14.6f, 16.6f), 1.2f);
                w.Eyes = new Vector3(0, 9, 0);
            }
        }

        /// <summary>Ten straps in a row: the crowd goes wild.</summary>
        public override void Run(int steps)
        {
            if (steps <= 0 || steps % 10 != 0 || part != Part.Here)
                return;
            foreach (var g in guests)
            {
                g.delay = Random.Range(0.02f, 0.4f);
                g.who.Eyes = Player.I.Eye;
                g.next = 2.4f;
            }
            var m = Vector3.zero;
            foreach (var g in guests)
                m += g.who.transform.position;
            if (guests.Count > 0)
            {
                m /= guests.Count;
                Fx.Confetti(m + Vector3.up * 1.5f, 24, 6);
                Sfx.Play("chord_10", m, 0.5f, 1.2f, 0, 0.1f, 60);
            }
        }

        public override void Snap()
        {
            foreach (var g in guests)
                if (!g.aboard && g.who)
                {
                    g.who.Hop(1.4f);
                    g.who.Babble(1.6f);
                    g.who.Arms = 1;
                    g.cheer = 2.2f;
                    g.who.Eyes = Ball.Centre;
                }
        }

        /// <summary>Everybody stands still for a second. So do you.</summary>
        void Pose(Guest g)
        {
            g.posed = true;
            var w = g.who;
            w.Eyes = Player.I.Eye;
            w.Photo = w.Kind == "tourist_a" ? 1 : 0.3f;
            g.next = 3.2f;
            w.Babble(1.1f);
            w.Hop(0.6f);
            var at = w.Face + (Player.I.Eye - w.Face).normalized * 0.5f;
            EventKit.Flash(at);
            Fx.Sparkle(at, new Color(1, 0.95f, 0.8f), 6, 0.25f);
            Bus.Note(Lines[Random.Range(0, Lines.Length)]);
            Game.I.Econ.Earn(Mathf.Round(2 * Game.I.Econ.Legacy), "Tip", w.Face);
            Sfx.Play("coin", at, 0.6f);
        }

        // ---- going home --------------------------------------------------------------------------------------------------------------------------------------
        void Home()
        {
            part = Part.Boarding;
            t = 0;
            Live = false;
            Game.I.Econ.priceBoost = 1;
            Game.Bark("busend");
            Honk();
            foreach (var g in guests)
            {
                var w = g.who;
                w.Arms = w.Photo = w.No = w.Yes = 0;
                w.Eyes = null;
                g.way.Clear();
                g.delay = g.cheer = g.flash = 0;
                w.Hop(0.6f);
                g.way.Enqueue(Arch(Random.Range(-1.6f, 1.6f)));
                g.way.Enqueue(Curb);
                w.Go(w.transform.position, 1);
                g.next = Random.Range(0.2f, 1.6f);
            }
        }

        void Return(Guest g, float dt)
        {
            if (g.aboard)
                return;
            var w = g.who;
            if ((g.next -= dt) > 0)
                return;
            if (g.climbing)
            {
                w.Ground = Mathf.MoveTowards(w.Ground, 0.52f, dt * 1.6f);
                if (!w.Here && g.next > -1.6f)
                    return;
                g.aboard = true;
                rollV -= 8;
                Sfx.Play("step_wood", Step, 0.5f);
                Object.Destroy(w.gameObject);
                return;
            }
            if (!w.Here && t < 34)
            {
                if (g.way.Count == 1 && w.transform.position.z < -37)
                {
                    w.Ghost = true;
                    w.Go(g.way.Dequeue(), 2.4f);
                }
                return;
            }
            if (g.way.Count > 0 && t < 34)
            {
                w.Go(g.way.Dequeue(), (w.Kind == "tourist_c" ? 2.9f : 2.3f) + (t > 10 ? 1 : 0));
                return;
            }
            foreach (var o in guests)
                if (o != g && o.climbing && !o.aboard)
                    return;
            g.climbing = true;
            g.next = 0;
            w.Ghost = true;
            w.Go(Step, 1.5f);
            w.Squash(2);
        }

        public override void Clear()
        {
            if (Game.I?.Econ != null)
                Game.I.Econ.priceBoost = 1;
            base.Clear();
        }
    }
}
