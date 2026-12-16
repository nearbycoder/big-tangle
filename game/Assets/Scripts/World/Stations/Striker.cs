using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>
    /// The High Striker. A light runs up and down the tower; press at the top, or hold and let go there. The mallet does the rest.
    /// A ring pays once per hour of the day, and the target grows a little with every miss.
    /// </summary>
    public sealed class Striker : Station, IHittable
    {
        enum Step
        {
            Idle,
            Walk,
            Aim,
            Swing,
            Rise,
            Fall,
            Cheer,
            Back,
        }

        const float Foot = 0.62f,
            Tall = 4.0f,
            Bottom = 0.60f,
            BellY = 4.94f,
            Handle = 1.22f;
        const int BulbCount = 22;
        static readonly Color Gold = new(1, 0.80f, 0.30f),
            Mint = new(0.45f, 1, 0.72f),
            Amber = new(1, 0.72f, 0.2f),
            Red = new(1, 0.30f, 0.16f);
        static readonly string[] Weak =
            {
                "Did you press it?",
                "That was a pat.",
                "The puck thanks you for the nap.",
                "The tumbleweeds are laughing.",
                "Gentle. Very gentle.",
            },
            Middling =  { "Respectable-ish.", "Try the other arm.", "The bell heard a rumor.", "Solid. Like oatmeal.", "Halfway to somewhere." },
            Near =  { "SO close.", "It felt the breeze.", "One more biscuit.", "The bell flinched.", "Oof. A hair." },
            Rings =  { "DING!", "That's a ring!", "Somebody call Ma.", "They heard that in Kansas.", "Arm of the county!" };

        Step part;
        Transform puck,
            bell,
            mallet,
            strip,
            band,
            needleL,
            needleR;
        Material stripMat,
            bandMat,
            needleMat;
        Mesh bulbs;
        Color32[] bulbColour;
        Vector3 puckHome;
        Quaternion bellHome,
            bellSwing = Quaternion.identity;
        float t,
            run,
            level,
            top,
            height,
            held,
            zone,
            bellA,
            bellV,
            cameraK,
            pad,
            padV,
            leaveFor,
            lit,
            chase,
            flash,
            wait,
            marked,
            hang,
            kick,
            backFrom,
            pendFrom;
        int misses,
            rings,
            bursts;
        bool ringing,
            armed,
            pressed,
            tap;
        Vector3 eye0,
            fist,
            head,
            fistV,
            headV;
        Quaternion look0;
        float fov0;
        double paidAt = -999;
        VisualElement sign,
            hint;
        Label word,
            hintText;
        KeyCap cap;
        string hintNow = "";

        /// <summary>Rings and misses since the town was built, and where the light is now (0..1). For tests.</summary>
        public int RingCount => rings;
        public int MissCount { get; private set; }
        public float Level => level;
        public float Zone => zone;
        public bool Busy => part != Step.Idle;
        public bool Aiming => part == Step.Aim && armed;

        protected override void Start()
        {
            base.Start();
            puck = Part("puck");
            bell = Part("bell");
            if (puck)
                puckHome = puck.localPosition;
            if (bell)
                bellHome = bell.localRotation;
            Build();
            Interactable.On(gameObject, new Vector3(0, 1.0f, 0.5f), Prompt, Begin, 3.4f).Size = 0.8f;
            Hittables.All.Add(this);
            Bus.OnDayEnd += Abort;
            zone = First;
            Lights(0);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Bus.OnDayEnd -= Abort;
            Hittables.All.Remove(this);
            Abort();
            sign?.RemoveFromHierarchy();
            foreach (var o in new Object[] { stripMat, bandMat, needleMat, bulbs })
                if (o)
                    Destroy(o);
        }

        const float First = 0.13f;
        double Clock => S.day * 100000.0 + S.clock;
        bool Pays => Clock - paidAt >= E.DaySeconds / 14;

        string Prompt() =>
            !Place.Open || part != Step.Idle || Hands.I && Hands.I.Carrying ? null
            : Pays ? "Test your pull"
            : "Test your pull (for glory)";

        protected override void Opened()
        {
            flash = 2.5f;
            Fx.Confetti(transform.TransformPoint(0, 3, 0.4f), 40, 7);
        }

        // ---- a swing at the pad starts it too --------------------------------------------------------------------------------------------------------
        public Vector3 HitAt => transform.TransformPoint(0, 0.6f, 0.36f);
        public float HitSize => 0.4f;
        public bool CanHit => Prompt() != null;

        public void Hit(float power, Vector3 who)
        {
            if ((who - Player.I.Eye).sqrMagnitude < 1)
                Begin();
            else
                Sfx.Play("striker_bell", transform.position, 0.6f);
        } // a rocket only rings the bell

        /// <summary>Steps up to the tower.</summary>
        public void Begin()
        {
            if (part != Step.Idle || !Game.Playing)
                return;
            var p = Player.I;
            var cam = p.Cam.transform;
            p.Frozen = true;
            p.Velocity = Vector3.zero;
            if (Hands.I)
                Hands.I.Stow = true;
            eye0 = cam.position;
            look0 = cam.rotation;
            fov0 = p.Cam.fieldOfView;
            To(Step.Walk);
            level = 0;
            run = 0;
            armed = false;
            held = 0;
            Label();
            mallet.gameObject.SetActive(true);
            fist = Fist(0);
            head = fist + Dir(0);
            fistV = headV = Vector3.zero;
            Sfx.Play("jump", null, 0.4f, 0.8f);
            Sfx.Play("creak", transform.position, 0.5f);
            Say(null);
        }

        void To(Step next)
        {
            part = next;
            t = 0;
        }

        /// <summary>Lets go of everything at once: night, loading.</summary>
        void Abort()
        {
            if (part == Step.Idle)
                return;
            part = Step.Idle;
            if (Player.I)
                Player.I.Frozen = false;
            if (Hands.I)
                Hands.I.Stow = false;
            if (mallet)
                mallet.gameObject.SetActive(false);
            cameraK = 0;
            if (puck)
                puck.localPosition = puckHome;
            Hint("");
            Say(null);
            Lights(0);
            Show(false);
        }

        void Show(bool on)
        {
            if (strip)
            {
                strip.gameObject.SetActive(on);
                band.gameObject.SetActive(on);
                needleL.gameObject.SetActive(on);
                needleR.gameObject.SetActive(on);
            }
        }

        static bool Pressing()
        {
            var s = Touchscreen.current;
            return Controls.Use
                || Controls.Jump
                || Controls.Cut
                || !Controls.BotOn && s != null && s.primaryTouch.press.isPressed && Controls.Move.sqrMagnitude < 0.04f;
        }

        // ---- every frame --------------------------------------------------------------------------------------------------------------------------------
        void Update()
        {
            if (!Game.I || !Game.I.Ready)
                return;
            if (!Game.Playing)
            {
                if (part != Step.Idle)
                {
                    if (Game.I.Scene)
                        Abort();
                    else
                        Hint("");
                }
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Attract(dt);
            Springs(dt);
            if (part == Step.Idle)
                return;
            t += dt;
            bool down = Pressing(),
                hit = down && !pressed;
            pressed = down;
            leaveFor = Controls.Move.magnitude > 0.5f ? leaveFor + dt : 0;
            if (leaveFor > 0.12f && held <= 0 && part is (Step.Walk or Step.Aim or Step.Cheer))
                Away();
            switch (part)
            {
                case Step.Walk:
                    cameraK = EventKit.Smooth(t / 0.5f);
                    if (t > 0.5f)
                        Ready();
                    break;
                case Step.Aim:
                    Aim(dt, down, hit);
                    break;
                case Step.Swing:
                    Swing();
                    break;
                case Step.Rise:
                    Rise(dt);
                    break;
                case Step.Fall:
                {
                    var k = Mathf.Max(0, t - hang);
                    height = Mathf.Max(0, top - 6.5f * k * k);
                    if (height <= 0)
                    {
                        Sfx.Play("land", puck.position, 0.5f, 1.5f);
                        padV -= 1.2f;
                        To(Step.Cheer);
                        wait = 0.55f;
                    }
                    break;
                }
                case Step.Cheer:
                    height = Mathf.MoveTowards(height, 0, dt * 2.4f);
                    if (ringing && bursts > 0 && t > (4 - bursts) * 0.28f)
                    {
                        bursts--;
                        Firework();
                    }
                    if (t > wait)
                    {
                        if (ringing)
                        {
                            ringing = false;
                            Away();
                        }
                        else
                            Ready();
                    }
                    break;
                case Step.Back:
                    cameraK = backFrom * (1 - EventKit.Smooth(t / 0.45f));
                    height = Mathf.MoveTowards(height, 0, dt * 3);
                    if (t >= 0.45f)
                    {
                        Abort();
                        return;
                    }
                    break;
            }
            Camera(dt);
            Mallet(dt);
            if (puck)
                puck.localPosition = puckHome + Vector3.up * (height * (BellY - Bottom));
            Draw(dt);
        }

        void Away()
        {
            backFrom = cameraK;
            To(Step.Back);
            Hint("");
            Say(null);
        }

        void Ready()
        {
            To(Step.Aim);
            run = 0;
            level = 0;
            armed = false;
            held = 0;
            cameraK = 1;
            Show(true);
            Say(null);
            Hint(Help());
        }

        static string Help() => Controls.Device == Device.Touch ? "Tap when the light is at the top" : "when the light is at the top";

        /// <summary>The light: slow at the bottom, quick at the top, once every 1.7 seconds. Short press = now. Long press = when you let go.</summary>
        void Aim(float dt, bool down, bool hit)
        {
            if (!armed)
            {
                if (!down && t > 0.12f)
                    armed = true;
            }
            run += dt;
            var tri = Mathf.PingPong(run / 0.88f, 1);
            level = Mathf.Pow(tri, 1.75f);
            var near = level > 1 - zone;
            if (near && marked <= 0)
            {
                marked = 0.3f;
                Sfx.Play("ui_tick", transform.position, 0.5f, 1.5f, 0, 0.05f);
            }
            marked -= dt;
            if (hintNow == "" && held <= 0)
                Hint(Help());
            if (!armed)
                return;
            if (hit && held <= 0)
            {
                held = 0.0001f;
                pendFrom = level;
                Sfx.Play("creak", transform.position, 0.35f, 1.5f);
            }
            if (held <= 0)
                return;
            held += dt;
            if (down)
                return;
            level = held < 0.2f ? pendFrom : level;
            tap = held < 0.2f;
            held = 0;
            Hint("");
            To(Step.Swing);
        }

        void Swing()
        {
            var lead = tap ? 0.10f : 0.03f;
            if (t < lead + 0.13f)
                return;
            var strong = level;
            ringing = level >= 1 - zone;
            top = ringing ? 1 : Mathf.Min(0.95f, level * 0.955f);
            if (!ringing && level > 1 - zone - 0.12f)
                top = Mathf.Lerp(0.90f, 0.955f, Mathf.InverseLerp(1 - zone - 0.12f, 1 - zone, level));
            padV -= 6;
            kick = 1;
            marked = 0;
            Sfx.Play("striker_hit", HitAt, 0.75f + strong * 0.25f, 0.85f + strong * 0.2f);
            Bus.Shake(0.18f + strong * 0.3f);
            Fx.Dust(HitAt, Vector3.up, EventKit.Dust, 6 + (int)(strong * 10));
            Fx.Sparks(HitAt, Vector3.up, 4 + (int)(strong * 14));
            bandMat.SetFloat(Lift, 0);
            To(Step.Rise);
            height = 0;
            notes = 0;
        }

        int notes;
        static readonly int Lift = Shader.PropertyToID("_Lift"),
            Tint = Shader.PropertyToID("_Tint");

        /// <summary>Fast off the pad, slower and slower near the top. The last hand's width takes for ever.</summary>
        void Rise(float dt)
        {
            float time = ringing ? 0.62f : 0.30f + top * 0.75f,
                k = Mathf.Clamp01(t / time);
            height = ringing ? Mathf.Lerp(1 - Mathf.Pow(1 - k, 2.4f), k, 0.22f) : top * (1 - Mathf.Pow(1 - k, 2.7f));
            var n = (int)(height * 10.5f);
            if (n > notes)
            {
                notes = n;
                Sfx.Play("plink_" + Mathf.Clamp(notes + 2, 1, 16).ToString("00"), puck.position, 0.45f, 1, 0, 0.01f);
            }
            if (k < 1)
                return;
            if (ringing)
            {
                Ring();
                return;
            }
            misses++;
            MissCount++;
            zone = Mathf.Min(0.30f, First + misses * 0.03f);
            hang = top > 0.86f ? 0.4f : 0.06f;
            Say(
                top > 0.86f ? Pick(Near)
                : top > 0.42f ? Pick(Middling)
                : Pick(Weak)
            );
            if (top > 0.86f)
            {
                Sfx.Play("haggle_miss", transform.position, 0.6f);
                if (bell)
                    bellV += 60;
            }
            else
                Sfx.Play("slack_bad", transform.position, 0.35f);
            To(Step.Fall);
        }

        void Ring()
        {
            rings++;
            var pays = Pays;
            misses = Mathf.Max(0, misses - 3);
            zone = Mathf.Max(0.10f, First + misses * 0.03f - Mathf.Min(rings, 3) * 0.01f);
            var at = bell ? bell.position : transform.TransformPoint(0, 5.2f, 0);
            bellV += 900;
            flash = 3.2f;
            bursts = 3;
            wait = 2.5f;
            To(Step.Cheer);
            height = 1;
            Say(Pick(Rings));
            Sfx.Play("striker_bell", at, 1, 1, 0, 0.02f, 90);
            Sfx.Play("chord_20", null, 0.6f);
            Bus.Shake(0.5f);
            Fx.Glow(at, Gold, 6, 0.25f);
            Fx.Glow(at, Color.white, 2.5f, 0.12f);
            Fx.Sparks(at, Vector3.up, 40, Gold);
            Fx.Confetti(at, 60, 8);
            Fx.Sparkle(at, Gold, 20, 0.8f);
            if (pays)
            {
                paidAt = Clock;
                E.Earn(EventKit.Pay(10, 4), "High Striker", at);
                Sfx.Play("cash_big", null, 0.6f);
            }
            Game.I.Ribbon("bell");
            Bus.Did(Deed.Break, "striker");
        }

        void Firework()
        {
            var at = transform.TransformPoint(new Vector3(Random.Range(-3.4f, 3.4f), Random.Range(7.5f, 10.5f), Random.Range(-5f, -2f)));
            var c = Loose.ColorOf(Mat.Wool, Random.Range(0, 8));
            Sfx.Play("firework", at, 0.7f, 1.05f, 0.08f, 0.02f, 120);
            Fx.Glow(at, c, 7, 0.3f);
            Fx.Glow(at, Color.white, 2, 0.12f);
            int n = Game.Light ? 22 : 44;
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                Fx.Sparks(at + d * 0.2f, d, 1, i % 3 == 0 ? Color.Lerp(c, Color.white, 0.5f) : c);
            }
            Fx.Sparkle(at, c, 26, 1.6f);
        }

        static string last = "";

        static string Pick(string[] from)
        {
            string s;
            do s = from[Random.Range(0, from.Length)];
            while (s == last && from.Length > 1);
            return last = s;
        }

        // ---- things that move ----------------------------------------------------------------------------------------------------------------------------
        void Springs(float dt)
        {
            bellV += (-bellA * 260 - bellV * 2.6f) * dt;
            bellA = Mathf.Clamp(bellA + bellV * dt, -38, 38);
            if (bell)
                bell.localRotation = bellHome * Quaternion.Euler(bellA * 0.35f, 0, bellA);
            padV += (-pad * 420 - padV * 14) * dt;
            pad = Mathf.Clamp(pad + padV * dt, -0.12f, 0.06f);
            kick = Mathf.MoveTowards(kick, 0, dt * 5);
        }

        void Camera(float dt)
        {
            var cam = Player.I.Cam;
            if (!cam)
                return;
            var follow = part is Step.Rise or Step.Fall or Step.Cheer ? height : 0;
            lit = Mathf.Lerp(lit, follow, 1 - Mathf.Exp(-5 * dt));
            var eye = transform.TransformPoint(new Vector3(0, 1.75f, 3.55f));
            var at = transform.TransformPoint(new Vector3(0, 2.46f + lit * 0.8f, 0));
            var tall = cam.aspect < 1 ? 0.6f : 0;
            eye += transform.forward * tall;
            var q = Quaternion.LookRotation(at - eye) * Quaternion.Euler(kick * kick * 2.4f, 0, Mathf.Sin(Time.time * 60) * kick * 0.7f);
            float breath = Mathf.Sin(Time.time * 1.6f) * 0.012f;
            cam.transform.SetPositionAndRotation(Vector3.Lerp(eye0, eye + Vector3.up * breath, cameraK), Quaternion.Slerp(look0, q, cameraK));
            cam.fieldOfView = Mathf.Lerp(fov0, 78, cameraK);
        }

        // the mallet is told where the hands and the head should be, and hurries after both. 0 = at rest, 1 = high behind the head, 2 = on the pad
        static Vector3 Fist(int pose) =>
            pose switch
            {
                1 => new(0.22f, 1.72f, 2.72f),
                2 => new(0.10f, 1.12f, 1.50f),
                _ => new(0.46f, 1.02f, 2.62f),
            };

        static Vector3 Dir(int pose) =>
            (
                pose switch
                {
                    1 => new Vector3(0.14f, 0.92f, 0.42f),
                    2 => new Vector3(-0.08f, -0.30f, -0.95f),
                    _ => new Vector3(0.10f, 0.96f, -0.30f),
                }
            ).normalized * Handle;

        void Mallet(float dt)
        {
            int pose =
                part == Step.Aim && held > 0 || part == Step.Swing && t < (tap ? 0.10f : 0.03f) ? 1
                : part == Step.Swing || part == Step.Rise && t < 0.22f ? 2
                : 0;
            var f = Fist(pose);
            var d = Dir(pose);
            if (pose == 0)
            {
                f += new Vector3(Mathf.Sin(Time.time * 1.8f) * 0.012f, Mathf.Sin(Time.time * 2.6f) * 0.014f - (part == Step.Aim ? level * 0.03f : 0), 0);
            }
            if (part == Step.Back)
                f += Vector3.down * 1.6f;
            if (part == Step.Walk)
                f += Vector3.down * (1.2f * (1 - EventKit.Overshoot(t / 0.5f)));
            if (pose == 2 && part == Step.Swing)
            {
                var k = Mathf.Clamp01((t - (tap ? 0.10f : 0.03f)) / 0.13f);
                k = k * k;
                f = Vector3.Lerp(Fist(1), f, k);
                d = Vector3.Slerp(Dir(1), d, k);
                fist = f;
                head = f + d;
                fistV = headV = Vector3.zero;
            }
            else
            {
                float stiff = pose == 1 ? 420
                    : pose == 2 ? 900
                    : 110,
                    damp = Mathf.Sqrt(stiff) * 1.45f;
                for (int i = 0; i < 2; i++)
                {
                    float s = dt / 2;
                    fistV += ((f - fist) * stiff - fistV * damp) * s;
                    fist += fistV * s;
                    headV += ((f + d - head) * stiff * 0.8f - headV * damp * 0.8f) * s;
                    head += headV * s;
                }
            }
            var along = head - fist;
            if (along.sqrMagnitude < 0.001f)
                return;
            mallet.localPosition = fist;
            mallet.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.right, along).normalized, along);
        }

        // ---- lights -------------------------------------------------------------------------------------------------------------------------------------------
        void Draw(float dt)
        {
            if (!strip.gameObject.activeSelf)
                return;
            bool aim = part == Step.Aim;
            var p =
                aim || part == Step.Swing ? level
                : part is Step.Back ? 0
                : height;
            var col =
                p > 1 - zone ? Gold
                : p > 0.5f ? Color.Lerp(Amber, Red, (p - 0.5f) * 2)
                : Color.Lerp(Mint, Amber, p * 2);
            var y = part is Step.Rise or Step.Fall or Step.Cheer ? Bottom - Foot + height * (BellY - Bottom) : p * Tall;
            strip.localScale = new Vector3(1, Mathf.Max(y, 0.01f), 1);
            stripMat.SetColor(Tint, col);
            stripMat.SetFloat(Lift, 1.1f + (p > 1 - zone ? 0.9f : 0));
            foreach (var (n, s) in new[] { (needleL, -1), (needleR, 1) })
            {
                n.localPosition = new Vector3(s * (0.50f + Mathf.Sin(Time.time * 9) * 0.015f), Foot + y, 0.02f);
                n.localScale = Vector3.one * (p > 1 - zone ? 1.35f : 1);
            }
            needleMat.SetColor(Tint, col);
            needleMat.SetFloat(Lift, 0.9f);
            band.localPosition = new Vector3(0, Foot + (1 - zone) * Tall, -0.188f);
            band.localScale = new Vector3(1, zone * Tall, 1);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8);
            bandMat.SetColor(Tint, Color.Lerp(Gold, Color.white, 0.2f * pulse));
            if (aim)
                bandMat.SetFloat(Lift, 0.35f + 0.35f * pulse);
            else if (ringing && part == Step.Cheer)
                bandMat.SetFloat(Lift, 1.6f * pulse + 0.4f);
        }

        /// <summary>The bulbs on the tower: a slow wave while it waits for somebody, everything at once after a ring.</summary>
        void Attract(float dt)
        {
            flash -= dt;
            if ((chase -= dt) > 0)
                return;
            chase = flash > 0 ? 0.07f : 0.11f;
            if (!Player.I || (Player.I.Eye - transform.position).sqrMagnitude > 70 * 70)
                return;
            Lights(Place != null && Place.Open ? 1 : 0);
        }

        void Lights(float power)
        {
            if (!bulbs)
                return;
            int step = (int)(Time.time / (flash > 0 ? 0.07f : 0.11f));
            for (int i = 0; i < BulbCount; i++)
            {
                int k = i / 2;
                float v =
                    power <= 0 ? 0
                    : flash > 0
                        ? ((k + step) & 1) == 0 ? 1
                            : 0.1f
                    : part == Step.Idle
                        ? (k - step % 16 + 16) % 16 is 0 or 1 ? 0.8f
                            : 0.14f
                    : height * 10.5f > k || part == Step.Aim && level * 10.5f > k ? 0.85f
                    : 0.12f;
                var c = (Color)Color.Lerp(Gold, Color.white, 0.25f);
                c.a = v * (0.45f + 0.55f * DayLight.Night);
                for (int j = 0; j < 4; j++)
                    bulbColour[i * 4 + j] = c;
            }
            bulbs.SetColors(bulbColour);
        }

        // ---- words ---------------------------------------------------------------------------------------------------------------------------------------------
        void Label()
        {
            if (sign != null && sign.parent != null)
                return;
            if (!Ui.I)
                return;
            sign = new VisualElement { pickingMode = PickingMode.Ignore };
            sign.AddToClassList("layer");
            sign.style.alignItems = Align.Center;
            word = Ui.Text("", "t-title", "t-drop", "c-cream");
            word.style.position = Position.Absolute;
            word.style.top = Length.Percent(52);
            word.style.left = word.style.right = 0;
            word.style.unityTextAlign = TextAnchor.MiddleCenter;
            word.style.whiteSpace = WhiteSpace.Normal;
            word.style.fontSize = 62;
            word.style.opacity = 0;
            word.style.transitionProperty = new System.Collections.Generic.List<StylePropertyName> { "scale", "opacity" };
            word.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new(0.28f), new(0.12f) };
            word.style.transitionTimingFunction = new System.Collections.Generic.List<EasingFunction> { new(EasingMode.EaseOutBack) };
            sign.Add(word);
            hint = new VisualElement { pickingMode = PickingMode.Ignore };
            hint.AddToClassList("row");
            hint.AddToClassList("center");
            hint.style.position = Position.Absolute;
            hint.style.paddingLeft = 14;
            hint.style.paddingRight = 20;
            hint.style.paddingTop = 8;
            hint.style.paddingBottom = 7;
            hint.style.opacity = 0;
            hint.style.transitionProperty = new System.Collections.Generic.List<StylePropertyName> { "opacity" };
            hint.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new(0.15f) };
            hint.generateVisualContent += g =>
            {
                var r = hint.layout;
                new Pen(g.painter2D, new Vector2(5, 6)).Board(0, 0, r.width, r.height, 13, Tone.Shadow, 0, 2, 7);
                new Pen(g.painter2D, Vector2.zero).Board(0, 0, r.width, r.height, 13, Tone.Cream, 4.5f, 2, 7);
            };
            cap = new KeyCap("use", 42);
            cap.style.marginRight = 14;
            hint.Add(cap);
            hintText = Ui.Text("", "t-strong", "c-ink");
            hint.Add(hintText);
            sign.Add(hint);
            Ui.I.Stage.Insert(Mathf.Min(1, Ui.I.Stage.childCount), sign);
        }

        void Say(string s)
        {
            if (word == null)
                return;
            if (s == null)
            {
                word.style.opacity = 0;
                word.style.scale = new Scale(Vector3.one * 0.4f);
                return;
            }
            word.text = s;
            word.style.rotate = new Rotate(Random.Range(-4f, 4f));
            word.style.opacity = 1;
            word.style.scale = new Scale(Vector3.one);
        }

        /// <summary>What to press, beside the tower. On a narrow screen below the middle.</summary>
        void Hint(string s)
        {
            if (hint == null || s == hintNow)
                return;
            hintNow = s;
            hint.style.opacity = s == "" ? 0 : 1;
            if (s == "")
                return;
            bool beside = HudFrame.W > 1150,
                keys = Controls.Device != Device.Touch;
            hintText.text = s;
            hintText.style.fontSize = HudFrame.Type(26);
            cap.Tick();
            cap.style.display = keys ? DisplayStyle.Flex : DisplayStyle.None;
            hint.style.left = beside ? HudFrame.W / 2 + 130 : StyleKeyword.Auto;
            hint.style.top = beside ? HudFrame.H * 0.47f : HudFrame.H * 0.62f;
        }

        // ---- made here -------------------------------------------------------------------------------------------------------------------------------------------
        void Build()
        {
            stripMat = new Material(Lib.I.prop);
            bandMat = new Material(Lib.I.prop);
            needleMat = new Material(Lib.I.prop);
            EventShape Flat(float w) =>
                new EventShape().Quad(new(w, 0, 0), new(w, 1, 0), new(-w, 1, 0), new(-w, 0, 0), Color.white, EventShape.Stuff.Neon, 0.5f);
            strip = Flat(0.046f).Make("Power light", transform, stripMat).transform;
            strip.localPosition = new Vector3(0, Foot, -0.183f);
            band = Flat(0.054f).Make("Target", transform, bandMat).transform;
            Transform Needle(int s) =>
                new EventShape()
                    .Quad(
                        new(s * 0.11f, 0.085f, 0),
                        new(s * 0.11f, -0.085f, 0),
                        new(-s * 0.09f, 0, 0),
                        new(-s * 0.09f, 0, 0),
                        Color.white,
                        EventShape.Stuff.Neon,
                        0.5f
                    )
                    .Quad(
                        new(-s * 0.09f, 0, 0),
                        new(-s * 0.09f, 0, 0),
                        new(s * 0.11f, -0.085f, 0),
                        new(s * 0.11f, 0.085f, 0),
                        Color.white,
                        EventShape.Stuff.Neon,
                        0.5f
                    )
                    .Make("Needle", transform, needleMat)
                    .transform;
            needleL = Needle(-1);
            needleR = Needle(1);
            Show(false);
            Color wood = EventShape.Hex("#CB9360"),
                dark = EventShape.Hex("#6C4330"),
                tomato = EventShape.Hex("#E2482E"),
                cream = EventShape.Hex("#FFF0D2"),
                iron = EventShape.Hex("#5B5F72"),
                ink = EventShape.Hex("#3A1B36");
            var m = new EventShape().Turned(
                new(0, -0.34f, 0),
                new(0, Handle, 0),
                9,
                EventShape.Stuff.Wood,
                (0, 0.002f, dark),
                (0, 0.030f, dark),
                (0.03f, 0.034f, dark),
                (0.20f, 0.027f, dark),
                (0.21f, 0.025f, wood),
                (1, 0.029f, wood)
            );
            var h = Handle;
            m.Turned(
                new(0, h, -0.23f),
                new(0, h, 0.23f),
                14,
                EventShape.Stuff.Paint,
                (0, 0.002f, cream),
                (0, 0.112f, cream),
                (0.06f, 0.126f, cream),
                (0.20f, 0.134f, tomato),
                (0.22f, 0.142f, iron),
                (0.29f, 0.142f, iron),
                (0.30f, 0.136f, tomato),
                (0.70f, 0.136f, tomato),
                (0.71f, 0.142f, iron),
                (0.78f, 0.142f, iron),
                (0.80f, 0.134f, tomato),
                (0.94f, 0.126f, cream),
                (1, 0.112f, cream),
                (1, 0.002f, cream)
            );
            m.Turned(new(0, h + 0.115f, 0), new(0, h + 0.15f, 0), 8, EventShape.Stuff.Wood, (0, 0.04f, wood), (1, 0.034f, wood), (1, 0.002f, ink));
            mallet = m.Make("Mallet", transform).transform;
            mallet.gameObject.SetActive(false);
            var v = new Vector3[BulbCount * 4];
            var uv = new Vector2[v.Length];
            var tri = new int[BulbCount * 6];
            bulbColour = new Color32[v.Length];
            for (int i = 0; i < BulbCount; i++)
            {
                float y = 0.72f + i / 2 * 0.405f,
                    w = (i % 2 == 0 ? -1 : 1) * (0.39f - (y - 0.46f) / 4.74f * 0.115f),
                    r = 0.15f;
                for (int j = 0; j < 4; j++)
                {
                    float a = j is 1 or 2 ? 1 : -1,
                        b = j > 1 ? 1 : -1;
                    v[i * 4 + j] = new Vector3(-w + a * r, y + b * r, -0.10f);
                    uv[i * 4 + j] = new Vector2(a * 0.5f + 0.5f, b * 0.5f + 0.5f);
                }
                int o = i * 4,
                    q = i * 6;
                tri[q] = o;
                tri[q + 1] = o + 1;
                tri[q + 2] = o + 2;
                tri[q + 3] = o;
                tri[q + 4] = o + 2;
                tri[q + 5] = o + 3;
            }
            bulbs = new Mesh
            {
                name = "Striker bulbs",
                vertices = v,
                uv = uv,
                triangles = tri,
            };
            bulbs.MarkDynamic();
            bulbs.RecalculateBounds();
            var g = new GameObject("Bulbs");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = bulbs;
            var rr = g.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Lib.I.glow;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            DayLight.AddLamp(transform, new Vector3(0, 3.2f, 1.2f), new Color(1, 0.72f, 0.35f), 3.2f, 7);
        }
    }
}
