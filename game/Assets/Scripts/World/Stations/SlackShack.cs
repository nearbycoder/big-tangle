using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The Slack Shack: a crank that lets the ball breathe out. The player steps up to it, the needle sweeps, and a press in the green gives slack.
    /// No panel, all in the world. Runs before Player and the HUD so that its prompt is the one that shows.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class SlackShack : Station
    {
        public static SlackShack I { get; private set; }

        /// <summary>The player is at the crank right now.</summary>
        public bool Cranking => state != State.Off;

        /// <summary>Where the needle is: 0 = left end of the gauge (green), 180 = right end (red). And which stop this is, 0..2.</summary>
        public float Needle => needleAt;
        public int Stops => good;
        public const float GreenEnd = 68f,
            Sweet = 34f,
            SweetHalf = 9f;

        enum State
        {
            Off,
            Step,
            Wind,
            Sweep,
            Stopped,
            Done,
            Leave,
        }

        static readonly float[] Relief =  { 18, 24, 30 },
            Pace =  { 150, 205, 265 }; // points of slack, and degrees per second
        static readonly Vector3 Stand = new(0.10f, 0, 3.5f),
            EyeAt = new(-0.30f, 1.95f, 4.05f),
            LookAt = new(0.12f, 2.02f, 1.5f);
        const float Rest = 90,
            MinTension = 10;
        State state;
        Transform crank,
            needle;
        Interactable use;
        float t,
            needleAt = Rest,
            needleV,
            dir = 1,
            crankAt,
            crankV,
            crankWant,
            kick,
            kickV,
            started,
            wait,
            bang,
            clickAt,
            lean;
        int good,
            tries;
        bool perfect,
            press,
            off;
        string text;
        int seen = -1;
        static readonly string[] Groans = { "Too far. It groaned at you", "Not in the green", "The ball did not care for that", "Close. No slack for close" };

        protected override void Start()
        {
            base.Start();
            I = this;
            crank = Smith.Free(Part("crank"));
            needle = Smith.Free(Part("gauge_needle") ?? Part("needle"));
            use = Interactable.On(gameObject, new Vector3(0.18f, 1.45f, 1.9f), Label, Use, 3.2f);
            use.Size = 0.85f;
            Ui.LetGo += LetGo;
            Mark();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Ui.LetGo -= LetGo;
            if (state != State.Off && Hands.I)
                Hands.I.Stow = false;
            if (I == this)
                I = null;
        }

        protected override void Opened()
        {
            crankV += 900;
            Sfx.Play("crank", transform.position, 0.8f);
        }

        /// <summary>A little golden arrow over the middle of the green: stopping right there gives more.</summary>
        void Mark()
        {
            if (!needle)
                return;
            mark = new GameObject("Mark").transform;
            mark.SetParent(needle.parent, false);
            mark.localPosition = needle.localPosition + new Vector3(0, 0, -0.02f);
            mark.localRotation = Quaternion.Euler(0, 0, Sweet - 90);
            var s = new Smith();
            for (int i = 0; i < 2; i++)
                s.At(new Vector3((i * 2 - 1) * 0.030f, 0.995f, 0.03f), 0, 0, (i * 2 - 1) * -32)
                    .Ink("#F2B134", Smith.Metal, 0.35f)
                    .Box(Vector3.zero, new Vector3(0.034f, 0.13f, 0.03f), 0.01f);
            s.Home();
            s.Done("Arrow", mark);
        }

        Transform mark;

        string Label()
        {
            if (!Place.Open || state != State.Off || wait > 0)
                return null;
            var v = Mathf.RoundToInt(Tension.Value);
            if (Tension.Value <= MinTension)
                return "Plenty of slack (tension " + v + ")";
            if (v != seen)
            {
                seen = v;
                text = "Crank out some slack (tension " + v + ")";
            }
            return text;
        }

        void Use()
        {
            if (Tension.Value <= MinTension)
            {
                kickV += 40;
                crankV += 60;
                Sfx.Play("crank", crank.position, 0.4f, 1.3f);
                Bus.Note("It's as loose as it gets");
                wait = 0.6f;
                return;
            }
            var p = Player.I;
            if (p.Frozen || Tension.Snapping)
                return;
            state = State.Step;
            t = 0;
            good = tries = 0;
            perfect = false;
            started = Tension.Value;
            p.Velocity = Vector3.zero;
            p.BootsOn = false;
            Hands.I.Stow = true;
            needleAt = Rest;
            Sfx.Play("step_wood", null, 0.6f);
            Bus.Shake(0.03f);
        }

        /// <summary>The pause button lets go of the crank instead of pausing.</summary>
        bool LetGo()
        {
            if (state is State.Off or State.Leave)
                return false;
            Leave();
            return true;
        }

        void Leave()
        {
            if (state is State.Off or State.Leave)
                return;
            state = State.Leave;
            t = 0;
            Hands.I.Stow = false;
            Sfx.Play("step_wood", null, 0.5f);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0 || !Player.I)
                return;
            wait -= dt;
            if (state != State.Off)
            {
                Hold(dt);
                Crank(dt);
            }
            crankV += ((crankWant - crankAt) * (state is State.Sweep ? 0 : 90) - crankV * (state is State.Sweep ? 0 : 9)) * dt;
            if (state is State.Sweep)
                crankV = Mathf.Lerp(crankV, 360, 1 - Mathf.Exp(-6 * dt));
            else if (state is State.Off or State.Leave)
                crankWant = Mathf.Round(crankAt / 360) * 360;
            crankAt += crankV * dt;
            if (crank)
                crank.localRotation = Quaternion.Euler(0, 0, crankAt);
            if (state is not (State.Sweep or State.Stopped))
            {
                var want = Mathf.Lerp(8, 172, Tension.Value / 100);
                needleV += ((want - needleAt) * 70 - needleV * 7) * dt;
                needleAt += needleV * dt;
                if (Tension.Value > 60)
                    needleAt += Mathf.Sin(Time.time * 37) * (Tension.Value - 60) * 0.02f;
            }
            kickV += (-kick * 320 - kickV * 14) * dt;
            kick += kickV * dt;
            if (mark)
            {
                var on = state == State.Sweep ? 1 + 0.16f * Mathf.Sin(Time.time * 11) : 1;
                mark.localScale = new Vector3(on, 1, 1);
            }
            if (needle)
                needle.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(needleAt, -4, 184) - 90 + kick);
            if (crankAt - clickAt > 60 || clickAt - crankAt > 60)
            {
                clickAt = crankAt;
                if (state != State.Off || Mathf.Abs(crankV) > 80)
                    Sfx.Play(
                        "crank",
                        crank ? crank.position : null,
                        state == State.Sweep ? 0.30f : 0.6f,
                        0.85f + 0.12f * good + Mathf.Clamp01(Mathf.Abs(crankV) / 900) * 0.4f,
                        0.03f,
                        0.05f
                    );
            }
        }

        void Crank(float dt)
        {
            t += dt;
            var p = Player.I;
            if (state != State.Leave && (Game.I.Scene || Tension.Snapping))
            {
                if (Tension.Snapping)
                    crankV -= 1500;
                Leave();
            }
            switch (state)
            {
                case State.Step:
                    if (t > 0.5f)
                    {
                        state = State.Wind;
                        t = 0;
                        crankWant = crankAt - 50;
                        Sfx.Play("creak", crank.position, 0.45f, 1.3f);
                    }
                    break;
                case State.Wind:
                    if (t > 0.28f)
                    {
                        state = State.Sweep;
                        t = 0;
                        dir = 1;
                        needleV = 0;
                    }
                    break;
                case State.Sweep:
                {
                    var v = Pace[Mathf.Min(good, 2)] * Mathf.Lerp(1, 0.55f, Mathf.Clamp01(Mathf.Abs(needleAt - 90) / 90 * 2 - 1));
                    needleAt += dir * v * dt;
                    if (needleAt > 180)
                    {
                        needleAt = 180;
                        dir = -1;
                        Sfx.Play("ui_tick", null, 0.35f, 0.8f, 0);
                    }
                    else if (needleAt < 0)
                    {
                        needleAt = 0;
                        dir = 1;
                        Sfx.Play("ui_tick", null, 0.35f, 1.2f, 0);
                    }
                    if (press)
                        Stop();
                    else if (off || t > 25)
                        Leave();
                    break;
                }
                case State.Stopped:
                    if (t > (tries > 0 && bang > 0 ? 0.62f : 0.75f))
                    {
                        if (good >= 3 || Tension.Value <= 0.5f)
                            Finish();
                        else if (off)
                            Leave();
                        else
                        {
                            state = State.Sweep;
                            t = 0;
                            dir = needleAt > 90 ? -1 : 1;
                        }
                    }
                    break;
                case State.Done:
                    if (t > 1.15f || t > 0.4f && (press || off))
                        Leave();
                    break;
                case State.Leave:
                    if (t > 0.45f)
                    {
                        state = State.Off;
                        wait = 0.4f;
                        return;
                    }
                    break;
            }
            lean = Mathf.MoveTowards(lean, state == State.Leave ? 0 : 1, dt / 0.45f);
            bang = Mathf.Max(0, bang - dt * 2.2f);
            if (state is State.Step or State.Wind or State.Sweep or State.Stopped && Game.Playing)
            {
                Interactable.Current = use;
                Interactable.Progress = 0;
                Interactable.Prompt =
                    good == 0 && tries == 0 ? "Stop it in the green (1 of 3)"
                    : good == 1 ? "Again, faster (2 of 3)"
                    : good == 2 ? "Last one (3 of 3)"
                    : good >= 3 ? null
                    : "Stop it in the green (1 of 3)";
                if (Interactable.Prompt == null)
                    Interactable.Current = null;
            }
        }

        /// <summary>Takes the buttons away from everybody else, and lets the body step up to the crank.</summary>
        void Hold(float dt)
        {
            bool mine = Game.Playing;
            press = mine && (Controls.UseDown || Controls.CutDown || Controls.JumpDown);
            off = mine && (Controls.TakeDown || Controls.Move.y < -0.6f || Mathf.Abs(Controls.Move.x) > 0.8f);
            Controls.Move = Controls.Look = Vector2.zero;
            Controls.Cut = Controls.CutDown = Controls.Take = Controls.TakeDown = Controls.Jump = Controls.JumpDown = Controls.BootsDown = false;
            Controls.Cycle = 0;
            Controls.Slot = -1;
            if (state == State.Leave)
                return;
            var p = Player.I;
            var to = transform.TransformPoint(Stand);
            to.y = p.Feet.y;
            p.Feet = Vector3.MoveTowards(p.Feet, to, 4.5f * dt);
            p.Forward = Vector3.Slerp(p.Forward, -transform.forward, 1 - Mathf.Exp(-8 * dt)).normalized;
            p.Pitch = Mathf.Lerp(p.Pitch, 2, 1 - Mathf.Exp(-8 * dt));
        }

        /// <summary>The eye leans in to the crank and back: a blend on top of where the player's own eye is.</summary>
        void LateUpdate()
        {
            if (state == State.Off || Time.deltaTime <= 0 || !Player.I)
                return;
            var cam = Player.I.Cam;
            var k = Mathf.SmoothStep(0, 1, lean);
            var eye = transform.TransformPoint(EyeAt);
            var at = transform.TransformPoint(LookAt);
            eye += (at - eye).normalized * (good * 0.06f);
            var aim =
                Quaternion.LookRotation(at - eye)
                * Quaternion.Euler(Mathf.Sin(Time.time * 31) * bang * 1.1f, Mathf.Sin(Time.time * 27) * bang * 0.9f, Mathf.Sin(Time.time * 1.1f) * 0.35f);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, eye, k), Quaternion.Slerp(cam.transform.rotation, aim, k));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 54, k);
        }

        void Stop()
        {
            state = State.Stopped;
            t = 0;
            var at = crank.position;
            var off = Mathf.Abs(needleAt - Sweet);
            if (needleAt <= GreenEnd)
            {
                bool centre = off <= SweetHalf;
                var ease = Relief[good] + (centre ? 8 : 0);
                Tension.Calm(ease);
                perfect = good == 0 ? centre : perfect && centre;
                good++;
                kickV += centre ? 220 : 120;
                crankV = 0;
                crankWant = crankAt + 360 + 90 * good;
                bang = 0;
                Sfx.Play("slack_good", null, 0.8f, 0.94f + good * 0.11f, 0);
                if (centre)
                {
                    Sfx.Play("coin_2", null, 0.5f, 1.2f + good * 0.12f, 0);
                    Fx.Sparkle(needle.position + transform.forward * 0.15f, new Color(1, 0.88f, 0.45f), 12, 0.35f);
                    Bus.Note("Dead centre");
                }
                Fx.Strands(at + transform.forward * 0.2f, transform.forward + Vector3.up, Loose.ColorOf(Mat.Twine, 0), 8 + good * 4);
                Fx.Puff(at, new Color(1, 0.95f, 0.82f), 3, 0.2f, 1.6f);
                Bus.Shake(0.06f);
                Sfx.Play("creak", Ball.Centre, 0.55f, 0.95f - good * 0.12f, 0.02f, 0, 90);
            }
            else
            {
                tries++;
                bang = 1;
                S.tension = Mathf.Min(98, S.tension + 2);
                kickV -= 260;
                crankV = -240;
                crankWant = crankAt - 70;
                Sfx.Play("slack_bad", null, 0.75f, 1, 0.06f);
                Sfx.Play("creak", at, 0.5f, 0.7f);
                Bus.Shake(0.10f);
                Bus.Note(Groans[(tries - 1) % Groans.Length]);
                Fx.Sparks(at + transform.forward * 0.1f, transform.forward, 9);
                Fx.Strands(at, Vector3.down, Smith.Hex("#8C979E"), 3);
            }
        }

        void Finish()
        {
            state = State.Done;
            t = 0;
            crankWant = crankAt + 720;
            Sfx.Play("slack_done", null, 0.9f, 1, 0);
            Fx.Confetti(transform.TransformPoint(0, 2.2f, 2.2f), perfect ? 40 : 18, 4);
            Bus.Did(Deed.Slack);
            if (started > 90)
                Game.I.Ribbon("calm");
            if (Ball.I)
                for (int i = 0; i < 10; i++)
                {
                    var d = Random.onUnitSphere;
                    Fx.Dust(Ball.Centre + d * 9.1f, d, new Color(0.9f, 0.78f, 0.56f), 2);
                }
            Bus.Note(perfect ? "Smooth as a gravy boat" : "The ball let out a long breath");
        }
    }
}
