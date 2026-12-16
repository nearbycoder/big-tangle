using UnityEngine;

namespace BigTangle
{
    /// <summary>The Starlite Motel. Door 1 is the player's room and ends the day, behind the others live people who would rather not.</summary>
    public sealed class Motel : Station
    {
        /// <summary>Check-in: from this hour the player may go to bed.</summary>
        public const float Opens = 17f;

        sealed class Room
        {
            public Transform door;
            public float angle,
                speed,
                want,
                wait,
                knock;
            public Interactable use;
            public int said;
            public Light light;
        }

        readonly Room[] rooms = new Room[5];
        float flick,
            flickAt = 3,
            rattle;
        bool slept;
        static readonly Vector3 Sign = new(6.1f, 5.2f, 3.2f);
        static readonly string[][] Jokes =
        {
            null,
            new[] { "Not today, thank you. Whatever it is.", "I gave at the last motel." },
            new[] { "Wrong room. I'm you from next week. Buy the bigger basket.", "Still me. Still next week." },
            new[] { "Shh. The sweater's asleep.", "It's a cardigan now. They grow up so fast." },
            new[] { "I'm not a moth. Why would a moth have a room?", "Could you switch the porch lamp on again? No reason." },
        };

        protected override void Start()
        {
            base.Start();
            for (int i = 0; i < 5; i++)
            {
                var r = rooms[i] = new Room { door = Part("door_" + (i + 1)) };
                if (!r.door)
                    continue;
                int k = i;
                r.use = Interactable.On(gameObject, r.door.localPosition + new Vector3(-0.48f, 1.2f, 0.15f), () => Label(k), () => Use(k), 2.7f, 0);
                r.use.Size = 0.42f;
                foreach (var c in r.door.GetComponentsInChildren<MeshCollider>())
                    Destroy(c);
                Smith.Block(transform, r.door.localPosition + new Vector3(-0.48f, 1.1f, -0.05f), new Vector3(1.0f, 2.2f, 0.12f));
                r.light = Smith.Lamp(
                    transform,
                    r.door.localPosition + new Vector3(-0.5f, 1.3f, -0.35f),
                    i == 4 ? new Color(0.75f, 0.6f, 1) : new Color(1, 0.76f, 0.42f),
                    3.2f
                );
            }
        }

        static bool Late => Game.I.Hour >= Opens;

        string Label(int i)
        {
            var r = rooms[i];
            if (i > 0)
                return r.wait > 0 ? null : "Knock on " + Names[i];
            r.use.Hold = Late && !Game.I.Finale ? 0.6f : 0;
            return slept || Tension.Snapping ? null
                : Game.I.Finale ? "Too much humming to sleep"
                : Late ? "Call it a day"
                : "Check-in is at five";
        }

        static readonly string[] Names = { "1", "number 2", "number 3", "number 4", "number 5" };

        void Use(int i)
        {
            var r = rooms[i];
            var at = r.door.position + transform.TransformVector(new Vector3(-0.5f, 1.2f, 0));
            if (i == 0)
            {
                if (!Late || Game.I.Finale)
                {
                    rattle = 0.4f;
                    Sfx.Play("deny", at, 0.5f);
                    Sfx.Play("door", at, 0.4f, 1.5f);
                    return;
                }
                slept = true;
                r.want = 82;
                r.speed += 160;
                Sfx.Play("door", at, 0.9f, 0.95f);
                Sfx.Play("sleep", null, 0.7f);
                Fx.Puff(at, new Color(1, 0.9f, 0.7f), 4, 0.3f, 1);
                Game.I.Sleep();
                return;
            }
            r.wait = 2.6f;
            r.knock = 0;
            Sfx.Play("pin", at, 0.5f, 0.55f, 0.02f, 0);
            r.speed -= 30;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0 || !Player.I)
                return;
            if (slept && Game.Playing && !Late)
                slept = false;
            rattle -= dt;
            var held = Interactable.Current && Interactable.Current == rooms[0].use ? Interactable.Progress : 0;
            for (int i = 0; i < 5; i++)
            {
                var r = rooms[i];
                if (!r.door)
                    continue;
                if (i == 0)
                {
                    if (!slept)
                        r.want = Late && !Game.I.Finale ? (Interactable.Current == r.use ? 13 + held * 34 : 5) : 0;
                }
                else if (r.wait > 0)
                {
                    float was = r.knock;
                    r.knock += dt;
                    r.wait -= dt;
                    var at = r.door.position + transform.TransformVector(new Vector3(-0.5f, 1.2f, 0));
                    if (was < 0.18f && r.knock >= 0.18f)
                    {
                        Sfx.Play("pin", at, 0.5f, 0.6f, 0.02f, 0);
                        r.speed -= 30;
                    }
                    if (was < 0.62f && r.knock >= 0.62f)
                    {
                        r.want = 15;
                        Sfx.Play("creak", at, 0.5f, 1.2f);
                    }
                    if (was < 0.85f && r.knock >= 0.85f)
                    {
                        var l = Jokes[i];
                        Bus.Say(Speaker.None, "Room " + (i + 1) + ": " + l[r.said++ % l.Length]);
                        Sfx.Play("worsted_blip", at, 0.35f, 1.1f + i * 0.14f);
                    }
                    if (was < 2.2f && r.knock >= 2.2f)
                    {
                        r.want = 0;
                        r.speed -= 150;
                        Sfx.Play("door", at, 0.8f, 1.25f);
                        Bus.Shake(0.03f);
                    }
                }
                r.speed += ((r.want - r.angle) * 70 - r.speed * 11) * dt;
                r.angle += r.speed * dt;
                if (r.angle < 0)
                {
                    r.angle = 0;
                    r.speed *= -0.25f;
                }
                r.door.localRotation = Quaternion.Euler(0, Hinge * r.angle + (i == 0 && rattle > 0 ? Mathf.Sin(Time.time * 70) * rattle * 2 : 0), 0);
                if (r.light)
                {
                    var b = Mathf.Clamp01(r.angle / 12);
                    r.light.intensity = b * 2.4f;
                    r.light.enabled = b > 0.02f;
                }
            }
            // the sign hums to itself, and sometimes it thinks about giving up
            if (DayLight.Night < 0.15f)
                return;
            var sign = transform.TransformPoint(Sign);
            if ((Player.I.Eye - sign).sqrMagnitude > 22 * 22)
                return;
            if ((flickAt -= dt) < 0)
            {
                flickAt = Random.Range(1.5f, 7f);
                flick = Random.Range(0.1f, 0.4f);
                Sfx.Play("spark", sign, 0.10f, 1.6f, 0.2f, 0.1f, 20);
            }
            flick -= dt;
            Sfx.Loop("firework_fuse", (flick > 0 ? 0.16f : 0.075f) * DayLight.Night, flick > 0 ? 0.62f : 0.5f, sign, 20);
        }

        /// <summary>Which way the doors turn to open into the rooms.</summary>
        const float Hinge = -1;
    }
}
