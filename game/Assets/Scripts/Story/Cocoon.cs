using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The middle of the ball, and everything that happens after somebody finds it. This part knows how far the story has got; CocoonRoom is the hollow, CocoonThread the eight bands, CocoonBud the one inside.</summary>
    [DefaultExecutionOrder(50)]
    public sealed partial class Cocoon : MonoBehaviour
    {
        public static Cocoon I { get; private set; }

        public enum Step
        {
            Shut,
            Opening,
            Bands,
            Waking,
            Held,
            Film,
            Gone,
        }

        public Step Now { get; private set; }
        public const int Bands = 8;
        public const float Room = 2.85f,
            WebY = 6.62f,
            Size = 0.58f;
        static Vector3 C => Ball.Centre;
        static Player P => Player.I;
        static SaveData S => Game.I.Save;
        static Econ E => Game.I.Econ;
        static readonly Color Warm = new(1, 0.80f, 0.52f);
        static readonly int TouchId = Shader.PropertyToID("_BT_Touch"),
            SilkId = Shader.PropertyToID("_BT_Silk");
        int silkChore;
        Vector3 touchAt;
        float ring,
            ripple,
            glow;
        static bool warned;
        static string Chore => S.chore < Content.Chores.Length ? Content.Chores[S.chore].id : "";

        // ---- what the rest of the game asks -----------------------------------------------------------------------------------------------
        /// <summary>The player is in the hollow (or looks into it from the tunnel): no tools in here.</summary>
        public bool Hush => Now is Step.Opening or Step.Bands or Step.Waking or Step.Held && (Inside || Peeking);
        public bool Inside { get; private set; }
        bool Peeking => Now != Step.Held && Hands.I && Hands.I.HasAim && (P.Body - C).sqrMagnitude < 27 && (Hands.I.Aim.point - C).sqrMagnitude < 3.2f * 3.2f;
        public string Hint => Now == Step.Bands && Aimed ? Controls.Name("take") + ": hold to unwind" : "";

        /// <summary>The marker of the last chore: the way out, then the car or the tower, whichever the player looks at.</summary>
        public Vector3? Choice()
        {
            if (Now != Step.Held)
                return Now is Step.Film or Step.Gone ? null : C;
            if ((P.Body - C).sqrMagnitude < 7.6f * 7.6f)
                return corridor ? Door : C;
            var car = Worsted.Spot;
            var top =
                Tower.Up(P.Feet) ? Tower.Rail(P.Feet + P.Look)
                : Tower.Climbing ? Tower.Top + Tower.I.transform.forward * 3 + Vector3.up
                : (Town.I.Spot("tower") ?? Tower.Top) + Vector3.up * 0.4f;
            float Look(Vector3 at) => Vector3.Dot((at - P.Eye).normalized, P.Look);
            bool wantTower = Look(top) > Look(car) + (towards ? -0.12f : 0.12f);
            return (towards = wantTower) ? top : car;
        }

        /// <summary>Where the Old Knot is open: the marker while there is something to do in the middle. The middle itself when nobody has blasted yet, or from in here.</summary>
        public Vector3 Opening
        {
            get
            {
                Seek();
                return open.HasValue && (P.Body - C).sqrMagnitude > 4.6f * 4.6f ? open.Value : C;
            }
        }
        Vector3? open;
        Vector3 found;
        float foundAt = 99,
            seekAt;
        int seek;

        /// <summary>Looks in a few directions at a time for a hole through the Knot, the one with the least yarn in front of it.</summary>
        void Seek()
        {
            if (Time.time < seekAt)
                return;
            const int all = 240;
            int n = open.HasValue ? 16 : 60;
            seekAt = Time.time + 0.02f;
            for (int k = 0; k < n; k++)
            {
                float y = 1 - 2 * (seek + 0.5f) / all,
                    r = Mathf.Sqrt(1 - y * y),
                    a = seek * 2.3999632f;
                var d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                bool shut = false;
                for (float m = 3.5f; m < 5.3f && !shut; m += 0.3f)
                    shut = Ball.I.Density(C + d * m) > -0.02f;
                if (!shut)
                {
                    float cover = open.HasValue && Vector3.Dot((open.Value - C).normalized, d) > 0.97f ? -0.8f : 0;
                    for (float m = 5.6f; m < 8.9f; m += 0.55f)
                        if (Ball.I.Density(C + d * m) > 0)
                            cover++;
                    if (cover < foundAt)
                    {
                        foundAt = cover;
                        found = C + d * 4.5f;
                    }
                }
                if (++seek < all)
                    continue;
                seek = 0;
                open = foundAt < 90 ? found : null;
                foundAt = 99;
                seekAt = Time.time + 1.5f;
                return;
            }
        }

        bool towards = true,
            carded;

        void Awake()
        {
            I = this;
            Reset();
        }

        void OnDestroy()
        {
            Reset();
            if (I == this)
                I = null;
        }

        static void Reset()
        {
            Shader.SetGlobalVector(TouchId, Vector4.zero);
            Shader.SetGlobalColor(SilkId, Color.black);
            Shader.SetGlobalFloat("_BT_Snow", 0);
        }

        void Start()
        {
            silkChore = System.Array.FindIndex(Content.Chores, c => c.id == "silk");
            BuildRoom();
            BuildCocoon();
            gameObject.AddComponent<Ending>();
            gameObject.AddComponent<EndingAfter>();
            int at = S.chore - silkChore;
            Now =
                S.finished || at > 2 ? Step.Gone
                : at == 2 ? Step.Held
                : at == 1
                    ? S.bands >= Bands ? Step.Waking
                        : Step.Bands
                : RoomOpen ? Step.Bands
                : Step.Shut;
            if (Now is Step.Bands or Step.Waking or Step.Held)
            {
                Carve();
                glow = 1;
            }
            if (Now == Step.Held)
                Corridor(true);
            Dress();
            if (Now == Step.Waking)
                StartCoroutine(Wake());
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0 || !P || !Game.I.Ready)
                return;
            Inside = Now != Step.Shut && (P.Body - C).sqrMagnitude < 3.1f * 3.1f;
            bool here = Now is Step.Opening or Step.Bands or Step.Waking;
            glow = Mathf.MoveTowards(
                glow,
                Now is Step.Shut ? 0
                    : Now is Step.Gone ? 0.25f
                    : 1,
                dt * 0.5f
            );
            ripple = Mathf.MoveTowards(ripple, 0, dt * 2);
            if (ring > 0 && (ring += dt * Mathf.Lerp(2.2f, 5, ring / 8)) > 9)
                ring = 0;
            Shader.SetGlobalVector(TouchId, new Vector4(touchAt.x, touchAt.y, touchAt.z, ring));
            Shader.SetGlobalColor(SilkId, new Color(1, 0.72f, 0.42f) * (glow * (0.55f + 0.2f * Mathf.Sin(Time.time * 1.7f)) + ripple * 0.5f));
            if (Game.Playing)
            {
                Floor(dt);
                if (here && Game.I.Chores.Now?.deed == Deed.TouchSilk && Now != Step.Opening)
                    Bus.Did(Deed.TouchSilk);
                if (here && S.bands >= 4 || Now == Step.Held)
                    DayLight.Stars = 1;
                if (DayLight.Stars > 0.99f)
                {
                    float late = Game.I.Econ.DaySeconds * 0.982f;
                    if (S.clock < late)
                        S.clock = Mathf.Min(late, S.clock + Game.I.Econ.DaySeconds * 0.06f * dt);
                } /* it gets late in there: a quarter to nine, and it stays that */
                if (here && S.bands > 0 && !moths)
                {
                    moths = EndingMoths.Make(transform, Game.Light ? 8 : 16);
                    moths.High = 15;
                }
                // the hum: a worried drone from outside, a voice in here
                var near = Mathf.InverseLerp(14, 2.2f, (P.Eye - C).magnitude);
                if (Now is Step.Bands or Step.Waking or Step.Opening)
                {
                    var clear = S.bands / (float)Bands;
                    Sfx.Loop(
                        "hum_loop",
                        Mathf.Lerp(0.12f, 0.46f, near) * (1 - 0.35f * clear) + pulling * 0.12f,
                        Mathf.Lerp(0.75f, 1.0f, Mathf.Clamp01(clear * 1.1f)) * (1 + 0.004f * Mathf.Sin(Time.time * 5))
                    );
                }
                else if (Now == Step.Held)
                    Sfx.Loop("hum_loop", 0.10f, 1.5f);
                if (Hush && Controls.CutDown && Hands.I.Special.StartsWith("rocket"))
                {
                    Sfx.Play("deny", null, 0.5f);
                    Bus.Note("Not in here.");
                }
                if (Now == Step.Bands && Hush && Controls.Cut && !Hands.I.Carrying)
                    TryPull(dt);
                // a first look at the silk
                if (Now == Step.Shut && Hands.I.HasAim && Hands.I.Aim.mat == Mat.Silk && Hands.I.Aim.strap == null && Hands.I.Aim.dist < 4.5f)
                    Game.Bark("silk");
            }
            if (!carded && Now != Step.Shut && Spots.I && Spots.I.All.Count > 0)
            {
                carded = true;
                OneCard();
            }
            Thread(dt);
            Lamp(dt);
            Mood();
            if (Now == Step.Held)
                Keep(dt);
        }

        // ---- the first touch -------------------------------------------------------------------------------------------------------------------
        /// <summary>The player touches silk with bare hands (right button), every frame while it is held.</summary>
        public void Touch(Vector3 at)
        {
            if (Hush && Now == Step.Bands && Inside && Aimed)
            {
                TryPull(Time.deltaTime);
                return;
            }
            bool fresh = Time.time - touchedAt > 0.7f;
            switch (Now)
            {
                case Step.Shut:
                    StartCoroutine(Open(at));
                    break;
                case Step.Bands or Step.Held when !Inside && !tunnelling && Ball.I.Depth(at) > Ball.R - 3.4f:
                    StartCoroutine(Again(at));
                    break;
                case Step.Bands or Step.Held when fresh:
                    Ripple(at);
                    break;
                case Step.Gone:
                    Harvest(at);
                    break;
            }
        }

        float touchedAt = -9,
            harvest;
        bool tunnelling;

        void Ripple(Vector3 at)
        {
            touchedAt = Time.time;
            touchAt = at - C;
            ring = 0.05f;
            ripple = 1;
            Sfx.Play("plink_" + Random.Range(6, 13).ToString("00"), at, 0.35f, 1, 0);
            if (Random.value < 0.4f)
                Coo(0.4f, 1);
            Fx.Sparkle(at, Warm, 5, 0.2f);
        }

        /// <summary>Afterwards it is only silk. Very good silk.</summary>
        void Harvest(Vector3 at)
        {
            int room = E.BasketSize - E.BasketCount;
            Loose.I.Gather(P.Eye, P.Look, E.GatherReach, room, 3);
            if ((harvest -= Time.deltaTime) > 0)
                return;
            harvest = 0.24f;
            if (room <= 0)
            {
                if (Controls.TakeDown)
                {
                    Sfx.Play("deny", null, 0.4f);
                    Bus.Note("The basket is full. Sell it at the Yarn Barn");
                }
                return;
            }
            Ball.I.Dig(at + P.Look * 0.1f, 0.5f, 99, 6, P.Eye, 0.3f, 1);
            Sfx.Play("rake", at, 0.3f, 1.5f);
            Fx.Strands(at, -P.Look, Content.Of(Mat.Silk).color, 5);
        }

        void Coo(float volume, float pitch) => Sfx.Play("pearl_coo", C, volume, pitch, 0.04f, 0.2f, 60);

        IEnumerator Open(Vector3 at)
        {
            // Everything stops, as if somebody had opened a door in a very quiet house
            Now = Step.Opening;
            touchAt = at - C;
            ring = 0.05f;
            ripple = 1;
            touchedAt = Time.time;
            Sfx.Duck(0);
            Tension.Calm(100);
            Sfx.Play("pluck_06", at, 0.5f, 1, 0);
            Fx.Glow(at, Warm, 1.6f, 0.9f);
            Fx.Sparkle(at, Warm, 14, 0.25f);
            Dress();
            Forward();
            yield return new WaitForSeconds(0.9f);
            Coo(0.75f, 0.86f);
            ripple = 1;
            yield return new WaitForSeconds(1.0f);
            ring = 0.05f;
            ripple = 1;
            Sfx.Play("pluck_09", at, 0.5f, 1, 0);
            Game.Bark("silk");
            yield return new WaitForSeconds(0.7f);
            yield return Passage(at); // and then the silk draws back to all sides, like a curtain that was only ever waiting to be asked
            var dir = touchAt.normalized;
            var spots = Walls();
            System.Array.Sort(spots, (a, b) => Vector3.Dot(b, dir).CompareTo(Vector3.Dot(a, dir)));
            for (int i = 0; i < spots.Length; i++)
            {
                Ball.I.Dig(C + spots[i] * 1.92f, 0.97f, 99, 6, C, 0, 0);
                if (i % 2 == 0)
                    Fx.Sparkle(C + spots[i] * 2.5f, Warm, 5, 0.6f);
                if (i % 4 == 0)
                {
                    Sfx.Play("plink_" + Mathf.Clamp(6 + i / 4, 1, 16).ToString("00"), C + spots[i] * 2, 0.35f, 1, 0);
                    yield return new WaitForSeconds(0.14f);
                }
            }
            Carve();
            yield return new WaitForSeconds(0.3f);
            Pay(60, at);
            Now = Step.Bands;
            Sfx.Music("core");
            Sfx.Duck(1);
            Coo(0.7f, 1);
        }

        /// <summary>A soft way in, from a place on the silk to the middle.</summary>
        IEnumerator Passage(Vector3 at)
        {
            tunnelling = true;
            var from = at - C;
            var dir = from.normalized;
            float far = from.magnitude + 0.15f;
            int n = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                float r = 0.5f + pass * 0.34f;
                for (float d = far; d > 1.35f; d -= 0.42f)
                {
                    var p = C + dir * d;
                    Ball.I.Dig(p, r, 99, 6, C, 0, 0);
                    Fx.Sparkle(p, Warm, 5, r * 0.6f);
                    Fx.Strands(p, -dir, Content.Of(Mat.Silk).color, 3);
                    if (n % 2 == 0)
                        Sfx.Play("plink_" + Mathf.Min(16, 3 + n / 2).ToString("00"), p, 0.4f, 1, 0);
                    n++;
                    yield return new WaitForSeconds(0.085f);
                }
            }
            tunnelling = false;
        }

        IEnumerator Again(Vector3 at)
        {
            touchAt = at - C;
            ring = 0.05f;
            ripple = 1;
            Sfx.Play("pluck_06", at, 0.5f, 1, 0);
            yield return new WaitForSeconds(0.3f);
            yield return Passage(at);
        }

        /// <summary>Found before anybody asked for it? Then the list can wait.</summary>
        void Forward()
        {
            if (S.chore >= silkChore)
                return;
            while (S.chore < silkChore)
            {
                var c = Content.Chores[S.chore++];
                if (c.pay > 0)
                    E.Earn(c.pay * E.Legacy, "Chore done");
                if (c.unlock != null && !S.unlocked.Contains(c.unlock))
                {
                    S.unlocked.Add(c.unlock);
                    Bus.Unlock(c.unlock);
                }
            }
            S.choreOpen = false;
            S.choreProgress = 0;
            Bus.Say(Speaker.Dot, "Never mind the list, hon.");
        }

        void Pay(int balls, Vector3 at)
        {
            var pay = balls * E.Price(Mat.Silk);
            E.Sold(Mat.Silk, balls, pay);
            E.Earn(pay, "Silk", at);
        }

        /// <summary>For the test pilot and the ending: jumps to a place in the story.</summary>
        internal void Go(Step to)
        {
            Now = to;
            Dress();
        }
    }
}
