using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BigTangle
{
    /// <summary>The people of Big Tangle who stay where they are: Dot in her folding chair, Hank behind his tailgate, the waitress at the window in the morning. They breathe, look at whoever comes close, and move their mouths when they talk.</summary>
    public sealed class People : MonoBehaviour
    {
        public static People I { get; private set; }

        /// <summary>Where Dot sits, in the world.</summary>
        public static readonly Vector3 DotAt = new(-8.5f, 0, -25.9f);
        const float DotYaw = 126;
        Person dot,
            hank,
            waitress;
        int dotLine = -1,
            hankLine = -1,
            girlLine = -1;
        bool hinted;
        string lastHint = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        static readonly string[] DotLines =
        {
            "My grandmother wound the first yard of that. Nobody told her to stop, so she didn't.",
            "I charge admission. I have not decided for what.",
            "People ask if it's the biggest one in the world. I tell them it's the biggest one in this chair's line of sight.",
            "It hums at night. I hum back. We've never discussed it.",
            "The bank sends me letters. I've started using them as coasters.",
            "I could help you. But then who would sit here?",
            "You get used to the smell. Wool, dust, a little ozone.",
            "This megaphone works fine without batteries. So do I, before ten.",
            "Fifty-one years I've looked at it. It has never once looked back. That I can prove.",
            "That other chair is Earl's. Earl retired in 1994. Nobody has told the chair.",
            "If it rolls, run sideways. It's only ever rolled once and it was very embarrassed.",
            "My mother said: never name it. So of course I won't tell you its name.",
            "You have fluff on you. No, the other side. No. All of the sides, actually.",
            "Last week a man offered me forty dollars for it. It took him three hours to leave.",
        };
        static readonly string[] HankLines =
        {
            "Everything on this truck fell off a better truck.",
            "I give a guarantee. It's verbal, and I've got a terrible memory.",
            "You look like a man with a ball of yarn and a dream. Or the other way round.",
            "No returns. I'd have to remember where I put the money.",
            "That hook? Antique. From Tuesday.",
            "Dot and I have an understanding. She understands me.",
            "I've sold sand in this town. Twice. To the same fellow.",
            "Business is good. That's what I tell the other fellow, anyway.",
            "Careful with the fireworks. Or don't be. I sell bandages too.",
        };
        static readonly string[] GirlLines =
        {
            "Morning, hon. Eggs are on. They're always on.",
            "Coffee's fresh. Fresher than yesterday's, anyhow.",
            "You've got that look. That's a two-pancake look.",
            "Don't let Dot skip breakfast. She'll deny it.",
            "I'd wave, but I'm holding the pot.",
        };

        /// <summary>Is she talking right now (for the pilot).</summary>
        public bool Talking(Speaker who) =>
            who == Speaker.Dot ? dot.Talking
            : who == Speaker.Hank ? hank.Talking
            : waitress.Talking;

        public Transform Of(Speaker who) =>
            who == Speaker.Dot ? dot.Root
            : who == Speaker.Hank ? hank.Root
            : waitress.Root;

        void Awake() => I = this;

        void Start()
        {
            dot = new Person(transform, "dot", DotAt, DotYaw, Speaker.Dot, new(0, 1.25f, 0.1f)) { sits = true };
            Can(DotAt, 0.45f, 1.1f);
            Interactable.On(dot.Root.gameObject, new(0, 1.15f, 0.1f), () => dot.Busy ? null : "Talk to Dot", Dot, 3).Size = 0.55f;
            var truck = Town.Find("hank");
            hank = new Person(truck.go.transform, "hank", new(1.75f, 0, 0.53f), 0, Speaker.Hank, new(0, 1.6f, 0.1f));
            Interactable.On(hank.Root.gameObject, new(0, 1.62f, 0), () => hank.Busy || !truck.Open ? null : "Chat with Hank", Hank, 2.9f).Size = 0.22f;
            var diner = Town.Find("diner");
            waitress = new Person(diner.go.transform, "waitress", new(-1.38f, 0.5f, 0.62f), 8, Speaker.Waitress, new(0, 1.5f, 0.1f));
            Interactable
                .On(
                    waitress.Root.gameObject,
                    new(0, 1.5f, 0.6f),
                    () => waitress.Busy || !waitress.Root.gameObject.activeSelf ? null : "Wave at the waitress",
                    Girl,
                    3.4f
                )
                .Size = 0.5f;
            var earl = new GameObject("Earl's chair");
            earl.transform.position = Town.Find("booth").World(new(-1.18f, 0.6f, 0.85f));
            earl.transform.SetParent(transform, true);
            Interactable
                .On(
                    earl,
                    Vector3.zero,
                    () => dot.Busy ? null : "Sit down",
                    () =>
                    {
                        Sfx.Play("creak", earl.transform.position, 0.35f, 1.7f);
                        Bus.Say(Speaker.Dot, DotLines[9]);
                    },
                    2.2f
                )
                .Size = 0.3f;
            foreach (var one in new[] { dot, hank, waitress })
                Town.I.Coarse(one.Root.gameObject, finest: 0.026f);
            hank.Show(truck.Open, true);
            waitress.Show(Morning, true);
            Bus.OnSay += Say;
            Bus.OnUnlock += Opened;
            Bus.OnChoreDone += Cheer;
            Bus.OnDayStart += Wave;
        }

        void OnDestroy()
        {
            Bus.OnSay -= Say;
            Bus.OnUnlock -= Opened;
            Bus.OnChoreDone -= Cheer;
            Bus.OnDayStart -= Wave;
            if (I == this)
                I = null;
        }

        static void Can(Vector3 at, float r, float h)
        {
            var g = new GameObject("Somebody") { layer = Layers.Solid };
            g.transform.SetParent(Town.I.transform, false);
            g.transform.position = at;
            var c = g.AddComponent<CapsuleCollider>();
            c.radius = r;
            c.height = h + r * 2;
            c.center = new(0, h / 2, 0);
            Town.Obstacles.Add(new(at.x, at.z, r));
        }

        static bool Morning => Game.I.Hour < 11.5f;

        void Say(Speaker who, string text)
        {
            if (who == Speaker.Dot)
                dot.Say(text);
            else if (who == Speaker.Hank)
                hank.Say(text);
            else if (who == Speaker.Waitress)
                waitress.Say(text);
        }

        void Opened(string id)
        {
            if (id == "hank")
                hank.Later(1.5f);
        }

        void Cheer(ChoreDef c) => dot.Gesture(2);

        void Wave() => dot.Gesture(1);

        static string Next(string[] lines, ref int at, int skip = -1)
        {
            if (at < 0)
                at = Random.Range(0, lines.Length);
            do at = (at + 1) % lines.Length;
            while (at == skip);
            return lines[at];
        }

        void Dot()
        {
            var now = Game.I.Chores.Now;
            var tip = now?.tip;
            if (!string.IsNullOrEmpty(tip) && (!hinted || tip != lastHint))
            {
                hinted = true;
                lastHint = tip;
                Bus.Say(Speaker.Dot, tip);
                return;
            }
            hinted = false;
            Bus.Say(Speaker.Dot, Next(DotLines, ref dotLine, 9));
        }

        void Hank() => Bus.Say(Speaker.Hank, Next(HankLines, ref hankLine));

        void Girl()
        {
            waitress.Gesture(1);
            Bus.Say(Speaker.Waitress, Next(GirlLines, ref girlLine));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            waitress.Show(Morning);
            dot.Live(dt);
            hank.Live(dt);
            waitress.Live(dt);
        }

        /// <summary>A figure made of a body, a head, a jaw and two arms.</summary>
        sealed class Person
        {
            public readonly Transform Root;
            readonly Transform body,
                head,
                jaw,
                left,
                right;
            readonly Quaternion q0,
                j0,
                l0,
                r0;
            readonly Vector3 b0,
                h0,
                a0;
            readonly Speaker who;
            readonly Vector3 face;
            public bool sits;
            readonly float seed;
            string text = "";
            float t = 99,
                open,
                yaw,
                pitch,
                tilt,
                look,
                glance,
                glanceYaw,
                idle = 3,
                move = 99,
                show = 1,
                shown = 1,
                later = -1;
            int kind;
            float raise,
                wag;
            public bool Talking => t * 22 < text.Length;

            /// <summary>Talking, or only just done: no use asking again.</summary>
            public bool Busy => t * 22 < text.Length + 12;

            public Person(Transform parent, string model, Vector3 at, float turn, Speaker who, Vector3 face)
            {
                Root = Lib.Make(model, parent).transform;
                Root.localPosition = at;
                Root.localRotation = Quaternion.Euler(0, turn, 0);
                this.who = who;
                this.face = face;
                seed = at.x * 3 + at.z;
                body = Lib.Part(Root, "body");
                head = Lib.Part(Root, "head");
                jaw = Lib.Part(Root, "jaw");
                left = Lib.Part(Root, "arm_l");
                right = Lib.Part(Root, "arm_r");
                if (head)
                {
                    q0 = head.localRotation;
                    h0 = head.localPosition;
                }
                if (jaw)
                    j0 = jaw.localRotation;
                if (left)
                    l0 = left.localRotation;
                if (right)
                {
                    r0 = right.localRotation;
                    a0 = right.localPosition;
                }
                if (body)
                    b0 = body.localScale;
            }

            public void Say(string s)
            {
                text = s ?? "";
                t = 0;
                if (who == Speaker.Dot)
                    Gesture(Player.I && (Player.I.Feet - Root.position).sqrMagnitude > 25 ? 3 : 6);
                else if (move > 2)
                    Gesture(Random.Range(0, 2) == 0 ? 1 : 4);
            }

            /// <summary>1 waves, 2 cheers, 3 shouts through the megaphone, 4 shrugs, 5 scratches or looks at something, 6 talks with her hands.</summary>
            public void Gesture(int k)
            {
                kind = k;
                move = 0;
            }

            public void Show(bool on, bool now = false)
            {
                show = on ? 1 : 0;
                if (now)
                {
                    shown = show;
                    Root.gameObject.SetActive(on);
                    Root.localScale = Vector3.one;
                }
                else if (on && !Root.gameObject.activeSelf)
                {
                    Root.gameObject.SetActive(true);
                    shown = 0;
                }
            }

            public void Later(float s) => later = s;

            static float Mouth(char c) =>
                char.ToLowerInvariant(c) switch
                {
                    'a' or 'o' => 1,
                    'e' or 'u' => 0.7f,
                    'i' or 'y' => 0.5f,
                    ' ' or '.' or ',' or '!' or '?' => 0,
                    'm' or 'b' or 'p' => 0,
                    _ => 0.28f,
                };

            public void Live(float dt)
            {
                if (later > 0 && (later -= dt) <= 0)
                {
                    Show(true);
                    Sfx.Play("armadillo_pop", Root.position, 0.5f);
                    Gesture(1);
                }
                if (!Root.gameObject.activeSelf)
                    return;
                if (Mathf.Abs(shown - show) > 0.001f)
                {
                    shown = Mathf.MoveTowards(shown, show, dt * 2.4f);
                    var s = shown + Mathf.Sin(shown * Mathf.PI) * 0.22f * show;
                    Root.localScale = new(Mathf.Lerp(0.7f, 1, shown), Mathf.Max(0.02f, s), Mathf.Lerp(0.7f, 1, shown));
                    if (shown <= 0)
                    {
                        Root.gameObject.SetActive(false);
                        return;
                    }
                    if (shown >= 1)
                        Root.localScale = Vector3.one;
                }
                float now = Time.time + seed,
                    breath = Mathf.Sin(now * 1.55f);
                t += dt;
                move += dt;
                bool talks = Talking;
                var m = talks ? Mouth(text[Mathf.Min(text.Length - 1, (int)(t * 22))]) : 0;
                open = Mathf.Lerp(open, m, 1 - Mathf.Exp(-26 * dt));
                // whom to look at
                var want = 0f;
                float wantYaw = glanceYaw,
                    wantPitch = 0;
                if (Player.I)
                {
                    var d = Root.InverseTransformPoint(Player.I.Eye) - face;
                    var flat = new Vector2(d.x, d.z).magnitude;
                    var a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    if ((flat < 10 || talks && flat < 30) && Mathf.Abs(a) < 118)
                    {
                        want = 1;
                        wantYaw = Mathf.Clamp(a, -76, 76);
                        wantPitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg, -32, 26);
                    }
                }
                if (kind == 3 && move < 1 + text.Length / 22f)
                    wantYaw = Mathf.Clamp(wantYaw, -24, 24);
                look = Mathf.MoveTowards(look, want, dt * 3);
                if (want <= 0 && (glance -= dt) < 0)
                {
                    glance = Random.Range(1.6f, 5f);
                    glanceYaw = Random.value < 0.4f ? 0 : Random.Range(-48f, 48f);
                    if (who == Speaker.Dot && Random.value < 0.4f)
                        glanceYaw = Mathf.DeltaAngle(DotYaw, Mathf.Atan2(-DotAt.x, -DotAt.z) * Mathf.Rad2Deg) is var k && Mathf.Abs(k) < 76 ? k : glanceYaw;
                }
                var ease = 1 - Mathf.Exp(-(want > 0 ? 7 : 3.4f) * dt);
                yaw = Mathf.Lerp(yaw, wantYaw, ease);
                pitch = Mathf.Lerp(pitch, wantPitch + (want > 0 ? 0 : 4 * Mathf.Sin(now * 0.4f)), ease);
                tilt = Mathf.Lerp(tilt, talks ? 7 * Mathf.Sin(now * 2.1f) : 3 * Mathf.Sin(now * 0.5f), ease);
                // what the arms do
                if (!talks && move > 3 && (idle -= dt) < 0)
                {
                    idle = Random.Range(5f, 12f);
                    Gesture(5);
                }
                float long2 = kind switch
                {
                    1 => 1.9f,
                    2 => 1.7f,
                    3 or 6 => Mathf.Max(1.2f, text.Length / 22f + 0.25f),
                    4 => 1.3f,
                    _ => 2.2f,
                };
                var on = move < long2 ? Mathf.SmoothStep(0, 1, move / 0.22f) * Mathf.SmoothStep(0, 1, (long2 - move) / 0.35f) : 0;
                raise = on;
                wag = Mathf.Sin(move * 11) * on;
                float up = kind switch
                    {
                        1 => -118,
                        2 => -128,
                        3 => 0,
                        4 => -26,
                        6 => -22 - 12 * Mathf.Sin(move * 5.3f),
                        _ => -20,
                    },
                    side = kind switch
                    {
                        1 => 22 * wag,
                        2 => 12 * wag,
                        6 => 9 * Mathf.Sin(move * 3.7f),
                        _ => 0,
                    };
                var hop = kind == 2 ? Mathf.Abs(Mathf.Sin(move * 9)) * on : 0;
                if (body)
                    body.localScale = new Vector3(
                        b0.x * (1 + 0.006f * breath),
                        b0.y * (1 + (sits ? 0.008f : 0.011f) * breath + hop * 0.03f),
                        b0.z * (1 + 0.010f * breath)
                    );
                if (head)
                {
                    head.localRotation = q0 * Quaternion.Euler(pitch - open * 3.5f + (kind == 3 ? 3 * on : 0), yaw, tilt);
                    head.localPosition = h0 + Vector3.up * (0.004f * breath + (talks ? open * 0.008f : 0));
                }
                if (jaw)
                    jaw.localRotation = j0 * Quaternion.Euler(open * 15, 0, 0);
                bool both = kind is 2 or 4;
                if (right)
                    right.localRotation = r0 * Quaternion.Euler(up * raise + 1.8f * breath, 0, side + (kind == 4 ? 16 * raise : 0));
                if (who == Speaker.Dot && right)
                {
                    var loud = kind == 3 ? raise : 0;
                    var turn = Quaternion.Euler(0, yaw, 0);
                    var neck = new Vector3(h0.x, 0, h0.z);
                    right.localPosition = Vector3.Lerp(a0, neck + turn * (a0 - neck + new Vector3(-0.09f, 0.16f, 0.02f)), loud);
                    if (loud > 0)
                        right.localRotation = Quaternion.Slerp(right.localRotation, turn * Quaternion.Euler(-10 - open * 4, -26, 0) * r0, loud);
                }
                if (left)
                    left.localRotation =
                        l0
                        * Quaternion.Euler((both ? up * raise : 0) + 1.8f * Mathf.Sin(now * 1.55f + 0.4f), 0, both ? -side - (kind == 4 ? 16 * raise : 0) : 0);
            }
        }
    }
}
