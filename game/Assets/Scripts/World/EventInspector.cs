using UnityEngine;

namespace BigTangle
{
    /// <summary>The man from the county. He walks around the ball for a minute with his clipboard. Below fifty the whole time: he signs and the county pays.</summary>
    public sealed class Inspector : Happening
    {
        public const float Limit = 50,
            Minute = 60;
        static readonly string[] Titles = new string[102];
        static readonly Color Grey = EventShape.Hex("#6E6878"),
            White = EventShape.Hex("#F6F1E4"),
            Skin = EventShape.Hex("#EDB594");
        public override string Title
        {
            get
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(Tension.Value - 0.01f), 0, 100);
                return Titles[n] ??= n < Limit ? "Inspector: tension " + n + ", keep it under 50" : "Inspector: tension " + n + ", too high!";
            }
        }

        enum Part
        {
            Coming,
            Round,
            Signing,
            Shaking,
            Leaving,
        }

        Part part = Part.Coming;
        readonly Walker who;
        readonly Transform board,
            pen,
            sheet;
        float t,
            look,
            grace = 7,
            write,
            paid,
            over,
            warn,
            arc,
            fly;
        bool passed,
            stopped;
        Vector3 sheetFrom;
        readonly float way;
        float angle;

        /// <summary>The man himself.</summary>
        public Walker Man => who;
        public bool Passed => passed;
        public bool Judged => part is Part.Signing or Part.Shaking or Part.Leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => System.Array.Clear(Titles, 0, Titles.Length);

        public Inspector()
            : base("Inspector")
        {
            Left = Minute;
            Vector3 at = new(-7.5f, 0, -41),
                best = at;
            float score = -99;
            foreach (
                var q in new[]
                {
                    at,
                    new Vector3(8.5f, 0, -41),
                    new Vector3(-16, 0, -30),
                    new Vector3(24.5f, 0, -17),
                    new Vector3(-33, 0, -9),
                    new Vector3(16, 0, 33),
                }
            )
            {
                var s = (EventKit.Unseen(q, 45) ? 10 : 0) - Mathf.Abs((q - Player.I.Feet).magnitude - 24) * 0.2f;
                if (s > score)
                {
                    score = s;
                    best = q;
                }
            }
            at = best;
            way = Random.value < 0.5f ? -1 : 1;
            who = Walker.Make("tourist_a", 0, Root, at, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg);
            who.Clerk = true;
            who.Size = 0.93f;
            who.Voice = 0.95f;
            Dress();
            board = Board(who.ArmL ? who.ArmL : who.transform);
            pen = new EventShape()
                .Turned(
                    new(0, 0, 0),
                    new(0, 0.15f, 0),
                    6,
                    EventShape.Stuff.Paint,
                    (0, 0.001f, Grey),
                    (0.14f, 0.009f, Grey),
                    (0.15f, 0.010f, EventShape.Hex("#1F8F8E")),
                    (1, 0.010f, EventShape.Hex("#1F8F8E")),
                    (1, 0, EventShape.Hex("#1F8F8E"))
                )
                .Make("Pen", who.ArmR ? who.ArmR : who.transform)
                .transform;
            Hold(pen, new Vector3(0.135f, 0.885f, 0.335f), Quaternion.Euler(-35, 20, 20));
            sheet = new EventShape()
                .Quad(new(-0.1f, -0.13f, 0), new(-0.1f, 0.13f, 0), new(0.1f, 0.13f, 0), new(0.1f, -0.13f, 0), White)
                .Quad(new(0.1f, -0.13f, 0.002f), new(0.1f, 0.13f, 0.002f), new(-0.1f, 0.13f, 0.002f), new(-0.1f, -0.13f, 0.002f), White)
                .Box(new(0.03f, -0.06f, -0.002f), new(0.09f, 0.05f, 0.002f), EventShape.Hex("#E2482E"))
                .Make("Permit", Root)
                .transform;
            sheet.gameObject.SetActive(false);
            angle = Mathf.Atan2(at.z, at.x);
            who.Go(Ring(angle), 2.4f);
            who.Eyes = Ball.Centre;
            who.Extra = Hands;
            Game.Bark("inspector");
            Sfx.Play("hank_blip", at, 0.5f, 0.9f);
        }

        static Vector3 Ring(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 18.2f;

        /// <summary>Puts something into a hand that is given in the space of the whole body.</summary>
        void Hold(Transform thing, Vector3 at, Quaternion turn)
        {
            var b = who.transform;
            thing.SetPositionAndRotation(b.TransformPoint(at), b.rotation * turn);
        }

        // ---- the uniform -------------------------------------------------------------------------------------------------------------------------------
        /// <summary>White shirt, tie, grey trousers, hard hat. Underneath it is the man with the camera, who needed the money.</summary>
        void Dress()
        {
            Color sky = EventShape.Hex("#8FD0E0"),
                teal = EventShape.Hex("#1F8F8E"),
                tomato = EventShape.Hex("#E2482E"),
                coral = EventShape.Hex("#F47F5C"),
                mustard = EventShape.Hex("#F2B134"),
                gone = Color.clear;
            foreach (var f in who.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh || !f.sharedMesh.isReadable)
                    continue;
                var part = f.transform;
                var to = who.transform.worldToLocalMatrix * part.localToWorldMatrix;
                bool body = part == who.Body,
                    head = part == who.Head,
                    arm = part == who.ArmL || part == who.ArmR;
                f.sharedMesh = Own(EventShape.Dye(f.sharedMesh, (p, c) =>
                    {
                        var q = to.MultiplyPoint3x4(p);
                        if (body)
                        {
                            if (EventShape.Same(c, tomato, 0.2f) && q.y > 0.88f)
                                return gone;
                            if (
                                q.y is > 0.62f and < 0.80f
                                && (EventShape.Same(c, coral, 0.2f) && q.z > 0.1f || EventShape.Same(c, mustard, 0.2f) || q.z > 0.262f)
                            )
                                return gone;
                            if (q.y < 0.105f)
                                return EventShape.Hex("#3A2E38") * Mathf.Max(0.8f, c.maxColorComponent);
                            if (q.y < 0.70f)
                                return Grey * Mathf.Clamp(c.maxColorComponent, 0.85f, 1.05f);
                            if (EventShape.Same(c, teal))
                                return White;
                            if (EventShape.Same(c, sky) || EventShape.Same(c, Color.white, 0.12f))
                                return White * Mathf.Clamp(c.maxColorComponent + 0.1f, 0.85f, 1);
                            return c;
                        }
                        if (head)
                        {
                            if (
                                !EventShape.Same(c, Skin, 0.28f) && (q.y > 1.46f || q.y > 1.33f && new Vector2(q.x, q.z).magnitude > 0.236f)
                                || EventShape.Same(c, mustard, 0.1f)
                            )
                                return gone;
                            if (q.z > 0.2f && Mathf.Abs(q.x) < 0.06f && q.y is > 1.2f and < 1.45f && EventShape.Same(c, Color.white, 0.1f))
                                return new Color(0.90f, 0.55f, 0.42f);
                            return c;
                        }
                        if (arm)
                        {
                            if (EventShape.Same(c, sky))
                                return White;
                            if (Mathf.Abs(q.x) < 0.112f && q.z > 0.24f && !EventShape.Same(c, Skin, 0.3f))
                                return gone;
                        }
                        return c;
                    }));
            }
            if (who.Head && Lib.Has("cat_hat_3"))
            {
                var hat = Lib.Make("cat_hat_3", who.Head).transform;
                hat.SetPositionAndRotation(who.transform.TransformPoint(new Vector3(0, 1.455f, 0)), who.transform.rotation * Quaternion.Euler(-4, 0, 0));
                hat.localScale = Vector3.one * 2.25f;
            }
            if (who.Head)
            {
                var m = new EventShape();
                var fur = EventShape.Hex("#7C5640");
                foreach (var s in new[] { -1, 1 })
                    m.Egg(
                        new Vector3(s * 0.038f, 0, 0),
                        new Vector3(0.052f, 0.019f, 0.02f),
                        fur,
                        EventShape.Stuff.Wool,
                        Quaternion.Euler(0, s * 14, s * -20),
                        8
                    );
                Hold(m.Make("Moustache", who.Head).transform, new Vector3(0, 1.255f, 0.213f), Quaternion.identity);
            }
            var tie = new EventShape();
            var red = EventShape.Hex("#B2321C");
            var line = new[]
            {
                (1.030f, 0.128f, 0.020f),
                (1.005f, 0.152f, 0.026f),
                (0.990f, 0.160f, 0.016f),
                (0.930f, 0.188f, 0.026f),
                (0.860f, 0.222f, 0.032f),
                (0.795f, 0.240f, 0.036f),
                (0.762f, 0.243f, 0.004f),
            };
            for (int i = 0; i + 1 < line.Length; i++)
            {
                var (y0, z0, w0) = line[i];
                var (y1, z1, w1) = line[i + 1];
                tie.Quad(new(-w1, y1, z1), new(w1, y1, z1), new(w0, y0, z0), new(-w0, y0, z0), i % 2 == 0 ? red : red * 1.15f, EventShape.Stuff.Knit);
            }
            if (who.Body)
                Hold(tie.Make("Tie", who.Body).transform, Vector3.zero, Quaternion.identity);
        }

        Transform Board(Transform hand)
        {
            var s = new EventShape()
                .Box(new(0, 0, 0), new(0.23f, 0.31f, 0.012f), EventShape.Hex("#A66B43"), null, EventShape.Stuff.Wood)
                .Box(new(0, -0.012f, -0.008f), new(0.2f, 0.26f, 0.006f), White)
                .Box(new(0, 0.145f, -0.012f), new(0.09f, 0.035f, 0.02f), EventShape.Hex("#B9BCC6"), null, EventShape.Stuff.Metal);
            for (int i = 0; i < 6; i++)
                s.Box(new(-0.015f + (i % 2) * 0.01f, 0.07f - i * 0.033f, -0.0115f), new(i % 3 == 2 ? 0.09f : 0.145f, 0.007f, 0.002f), Grey);
            s.Box(new(0.065f, 0.095f, -0.0115f), new(0.045f, 0.03f, 0.002f), EventShape.Hex("#E2482E"));
            var b = s.Make("Clipboard", hand).transform;
            Hold(b, new Vector3(-0.10f, 0.93f, 0.395f), Quaternion.Euler(52, 12, 0));
            return b;
        }

        /// <summary>The right hand writes: small, fast, with opinions.</summary>
        void Hands(Walker w, float dt)
        {
            if (write <= 0 || !w.ArmR)
                return;
            var s = Time.time * 21;
            w.ArmR.localRotation *= Quaternion.Euler(Mathf.Sin(s) * 2.2f - 5, 13 + Mathf.Sin(s * 0.37f) * 5, 0);
        }

        // ---- his minute ----------------------------------------------------------------------------------------------------------------------------------
        public override void Tick(float dt)
        {
            t += dt;
            write -= dt;
            var tense = Tension.Value;
            if (write > 0 && Mathf.Repeat(write, 0.16f) < dt)
                Sfx.Play("rake", who.transform.position, 0.07f, 2.4f, 0.2f, 0.05f, 12);
            switch (part)
            {
                case Part.Coming:
                    if (who.Here || t > 14)
                    {
                        part = Part.Round;
                        t = 0;
                        look = 1.6f;
                        stopped = true;
                        write = 1.3f;
                        who.Babble(0.5f);
                    }
                    break;
                case Part.Round:
                    Left -= dt;
                    grace -= dt;
                    bool high = tense >= Limit || Tension.Snapping;
                    over = high ? over + dt : Mathf.Max(0, over - dt * 2);
                    if (high && (warn -= dt) < 0)
                    {
                        warn = 1.6f;
                        who.Babble(0.4f);
                        Sfx.Play("deny", who.transform.position, 0.4f, 1.2f, 0, 0.2f, 60);
                    }
                    if (over > (grace > 0 ? grace + 0.5f : 0.8f))
                    {
                        Judge(false);
                        break;
                    }
                    if (Left <= 0)
                    {
                        Judge(!high);
                        break;
                    }
                    if ((look -= dt) < 0)
                    {
                        stopped = !stopped;
                        if (stopped)
                        {
                            look = Random.Range(2.2f, 4f);
                            who.Go(who.transform.position, 1);
                            who.Eyes = Ball.Centre + Vector3.up * Random.Range(-5f, 6f);
                            if (Random.value < 0.7f)
                                write = look - 0.8f;
                        }
                        else
                        {
                            look = Random.Range(4f, 6.5f);
                            who.Eyes = Ball.Centre;
                        }
                    }
                    who.Yes = write > 0 ? 0 : 0.2f;
                    who.No = high ? 0.5f : 0;
                    if (write > 0 && stopped && look < 1.9f)
                        who.Eyes = board.position;
                    if (!stopped)
                    {
                        var p = who.transform.position;
                        angle = Mathf.Atan2(p.z, p.x) + way * 0.24f;
                        var to = Ring(angle);
                        if (who.Here || (who.To - p).sqrMagnitude < 5)
                            who.Go(to, 1.75f);
                    }
                    break;
                case Part.Signing:
                    who.Eyes = t < 1.1f ? board.position : Player.I.Eye;
                    if (t > 1.15f && paid == 0)
                    {
                        paid = 0.001f;
                        who.Yes = 1;
                        who.Arms = 0.25f;
                        who.Hop(0.7f);
                        sheet.gameObject.SetActive(true);
                        sheetFrom = board.position;
                        Route();
                        Sfx.Play("page", sheetFrom, 0.8f, 1, 0, 0.1f, 60);
                        Fx.Sparkle(sheetFrom, new Color(1, 0.95f, 0.75f), 10, 0.2f);
                        Game.Bark("inspectorok");
                    }
                    if (paid is > 0 and < 1)
                    {
                        paid = Mathf.Min(1, paid + dt / fly);
                        var k = EventKit.Smooth(paid);
                        var end = Player.I.Eye + Player.I.Look * 0.55f - Vector3.up * 0.25f;
                        sheet.SetPositionAndRotation(
                            Vector3.Lerp(sheetFrom, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc),
                            Quaternion.Euler(Mathf.Sin(paid * 14) * 40, paid * 540, 0)
                        );
                        sheet.localScale = Vector3.one * (1.6f - 0.5f * k);
                        if (Random.value < dt * 30)
                            Fx.Sparkle(sheet.position, new Color(1, 0.9f, 0.6f), 1, 0.1f);
                        if (paid >= 1)
                        {
                            sheet.gameObject.SetActive(false);
                            var at = who.Face;
                            Game.I.Econ.Earn(EventKit.Pay(20, 14), "County permit", end);
                            Sfx.Play("cash_big", null, 0.8f);
                            Sfx.Play("chore_done", null, 0.5f);
                            Fx.Confetti(at + Vector3.up * 0.5f, 26, 5);
                            Fx.Glow(end, new Color(1, 0.9f, 0.6f), 1, 0.2f);
                        }
                    }
                    if (t > 3.6f && paid >= 1)
                        Leave();
                    break;
                case Part.Shaking:
                    who.Eyes = t < 1.4f ? board.position : Player.I.Eye;
                    who.No = t > 1.2f ? 1 : 0.2f;
                    if (t > 1.5f && paid == 0)
                    {
                        paid = 1;
                        who.Babble(1.1f);
                        Game.Bark("inspectorbad");
                    }
                    if (t > 3.8f)
                        Leave();
                    break;
                case Part.Leaving:
                    if (who.Here || t > 3 && EventKit.Unseen(who.transform.position, 34) || t > 26)
                    {
                        if (t > 26)
                            Fx.Puff(who.transform.position + Vector3.up * 0.6f, EventKit.Dust, 8, 0.7f, 1.4f);
                        Over = true;
                    }
                    break;
            }
        }

        /// <summary>The permit flies to the player. With the ball between them it goes over the top, because it is official.</summary>
        void Route()
        {
            var to = Player.I.Eye - sheetFrom;
            var k = Mathf.Clamp01(Vector3.Dot(Ball.Centre - sheetFrom, to) / Mathf.Max(1, to.sqrMagnitude));
            var gap = sheetFrom + to * k - Ball.Centre;
            gap.y = 0;
            bool over = gap.magnitude < Ball.R + 1.5f;
            arc = over ? Ball.Centre.y + Ball.R + 3 : 2.6f;
            fly = over ? 2.1f : 1;
        }

        void Judge(bool ok)
        {
            passed = ok;
            part = ok ? Part.Signing : Part.Shaking;
            t = 0;
            Live = false;
            who.Go(who.transform.position, 1);
            who.No = 0;
            write = 1.1f;
            if (!ok)
                Sfx.Play("deny", null, 0.5f, 0.9f);
            else
                Sfx.Play("haggle_win", null, 0.5f);
        }

        /// <summary>Off to the car, which he parked where nobody asked.</summary>
        void Leave()
        {
            part = Part.Leaving;
            t = 0;
            who.Yes = who.No = who.Arms = 0;
            who.Eyes = null;
            var p = who.transform.position;
            Vector3 to = new(-7.5f, 0, -43),
                other = new(8.5f, 0, -43);
            who.Go((p - to).sqrMagnitude < (p - other).sqrMagnitude ? to : other, 2.3f);
        }
    }
}
