using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Everything the player does with two buttons. Left works (the right tool comes up by itself), right pulls straps and gathers yarn.</summary>
    [DefaultExecutionOrder(-30)] // after the player has moved, before anything that shows what the hands are at
    public sealed partial class Hands : MonoBehaviour
    {
        public static Hands I { get; private set; }
        public const float Reach = 3.3f;

        /// <summary>"auto", or a thing to throw, plant or listen with: rocket_1..3, pins, mothballs, can.</summary>
        public string Special { get; private set; } = "auto";
        static readonly string[] Order = { "auto", "rocket_1", "rocket_2", "rocket_3", "can", "pins", "mothballs" };
        public bool Carrying => carried != null;
        public Curio carried { get; private set; }

        /// <summary>What the crosshair is on, for the HUD.</summary>
        public BallHit Aim;
        public bool HasAim;
        public Strap AimStrap;
        public string Hint { get; private set; } = "";
        public int RunSteps { get; private set; }
        public float RunLeft { get; private set; }
        public float RunMul => 1 + Mathf.Min(Run.RunMax - 1, RunSteps * 0.05f);
        Econ Run => Game.I.Econ;

        sealed class Tool
        {
            public Mesh balls;
            public int[] ballOf;
            public Color32[] dye,
                bare;
            public int painted = -1;
            public GameObject go;
            public Transform a,
                b,
                fill,
                needle;
            public Quaternion zero;
            public Vector3 home;
            public string name;
        }

        readonly Dictionary<string, Tool> tools = new();
        Tool now;
        Transform rig;
        string want = "";
        float raise,
            swing = -1,
            swingTime = 0.4f,
            pullWait,
            basketUp,
            lean,
            catchPop,
            denyWait,
            listenWait,
            spin,
            gatherFor,
            gaveWait; // above 0: the last strap has only just parted
        bool struck;
        Vector3 swayV;
        Vector2 swayLook;
        static readonly List<Strap> near = new();

        /// <summary>The hands are busy with something else (a ladder): whatever they hold goes down out of sight.</summary>
        public bool Stow;

        /// <summary>Holds the basket out and tips it for a while; it looks emptier and emptier. The stations call this when they take the yarn.</summary>
        public void Pour(float seconds)
        {
            pourTime = pourLeft = seconds;
            pourFrom = Mathf.Max(0.35f, lastFull);
        }

        float pourTime = 1,
            pourLeft,
            pourFrom,
            lastFull;
        Econ E => Game.I.Econ;
        SaveData S => Game.I.Save;
        Player P => Player.I;

        void Awake() => I = this;

        void Start()
        {
            rig = new GameObject("Hands").transform;
            rig.SetParent(P.Cam.transform, false);
            Loose.I.Caught += Caught;
        }

        static Vector3 Home(string n) =>
            n.StartsWith("basket") ? new Vector3(0, -0.46f, 0.66f)
            : n.StartsWith("rake_4") ? new Vector3(0.16f, -0.36f, 0.48f)
            : n.StartsWith("rake") ? new Vector3(0.27f, -0.31f, 0.46f)
            : n is "empty_hands" or "pearl_hands" ? new Vector3(0.25f, -0.36f, 0.5f)
            : n is "shears_3" or "shears_4" ? new Vector3(0.14f, -0.31f, 0.42f)
            : new Vector3(0.25f, -0.28f, 0.45f);

        Tool Get(string n)
        {
            if (!tools.TryGetValue(n, out var t))
                tools[n] = t = Build(n);
            return t;
        }

        Tool Build(string n)
        {
            var holder = new GameObject(n).transform;
            holder.SetParent(rig, false);
            var g = Lib.Make(n, holder, Lib.I.view);
            g.transform.localRotation = Quaternion.Euler(0, 180, 0) * g.transform.localRotation;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            var kind = n.Split('_')[0];
            var t = new Tool
            {
                go = holder.gameObject,
                name = n,
                home = Home(n),
                a = Lib.Part(
                    g.transform,
                    kind == "rake" ? "drum"
                        : kind == "grinder" ? "disc"
                        : "blade_l"
                ),
                b = Lib.Part(g.transform, "blade_r"),
                fill = Lib.Part(g.transform, "fill"),
                needle = Lib.Part(g.transform, kind == "can" ? "dial" : "needle"),
            };
            if (t.needle)
                t.zero = t.needle.localRotation;
            if (t.fill)
                t.fill.gameObject.SetActive(false);
            holder.gameObject.SetActive(false);
            return t;
        }

        void Show(string n)
        {
            want = n;
        }

        string Shears => "shears_" + E.Tier("shears");
        string Rake => "rake_" + Mathf.Max(1, E.Tier("rake"));
        string Basket => "basket_" + E.Tier("basket");
        string Grinder => "grinder_" + Mathf.Max(1, E.Tier("grinder"));

        // ---- things in the belt ----------------------------------------------------------------------------------------------------------------
        public bool Owns(string s) => s == "auto" || (s == "can" ? E.Tier("can") > 0 : E.Stock(s) > 0);

        public void Select(string s)
        {
            if (!Owns(s))
                return;
            Special = s;
            Sfx.Play("ui_tick", null, 0.5f);
        }

        void CycleBy(int by)
        {
            int i = System.Array.IndexOf(Order, Special);
            for (int k = 0; k < Order.Length; k++)
            {
                i = (i + by + Order.Length) % Order.Length;
                if (Owns(Order[i]))
                {
                    Select(Order[i]);
                    return;
                }
            }
        }

        void Update()
        {
            if (!Ball.I || !Ball.I.Ready || !P || Game.I == null)
                return;
            float dt = Time.deltaTime;
            pullWait -= dt;
            denyWait -= dt;
            listenWait -= dt;
            gatherFor -= dt;
            gaveWait -= dt;
            if (RunLeft > 0 && (RunLeft -= dt) <= 0)
            {
                RunSteps = 0;
                Bus.Run(0, 1);
            }
            if (!Game.Playing || P.Frozen)
            {
                if (Carrying && carried.pearl)
                    Show("pearl_hands");
                HasAim = false;
                Hint = "";
                Choose(-1);
                Animate(dt);
                return;
            }
            if (Controls.Cycle != 0)
                CycleBy(Controls.Cycle);
            if (Controls.Slot >= 0 && Controls.Slot < Order.Length)
                Select(Order[Controls.Slot]);
            if (!Owns(Special))
                Special = "auto";
            HasAim = Ball.I.Raycast(P.Eye, P.Look, 7, out Aim);
            AimStrap = HasAim && Aim.strap != null ? Aim.strap : null;
            Choose(dt);
            Hint = "";
            Claim();
            bool tools = false;
            if (Carrying)
                Holding();
            else
            {
                if (Cocoon.I && Cocoon.I.Hush)
                {
                    Show("empty_hands");
                    Hint = Cocoon.I.Hint;
                }
                else if (Special != "auto")
                    Specials(dt);
                else
                {
                    tools = true;
                    Work();
                }
                Taking(dt);
                if (pourLeft > 0 && !Carrying)
                {
                    pourLeft -= dt;
                    gatherFor = Mathf.Max(gatherFor, 0.12f);
                    Show(Basket);
                }
            }
            if (E.Tier("balloon") >= 2 && !Carrying && !(Cocoon.I && Cocoon.I.Hush) && (hatWait -= dt) < 0)
            {
                hatWait = 0.12f;
                int room = E.BasketSize - E.BasketCount;
                if (room > 0)
                    Loose.I.Gather(P.Eye, P.Look, 2.6f, room, 1);
            } // the Static Hat works by itself
            Animate(dt);
            if (tools)
                Hint = Word(); // last, because the shears may have closed just now
        }

        /// <summary>The button that counts now, and what it does.</summary>
        string Word() =>
            Says == Sign.Pull ? Words("take", "pull")
            : Says == Sign.Snip ? Words("cut", "snip")
            : Digging
                ? Seen.mat == Mat.Silk ? Words("take", "touch")
                    : Words("cut", Seen.mat == Mat.Cable ? "cut" : "rake")
            : clearing <= 0 && HasSeen && Seen.dist < Reach && Seen.strap == null ? Missing(Seen.mat) ?? ""
            : "";

        float hatWait;

        // ---- left button -----------------------------------------------------------------------------------------------------------------------------
        void Work()
        {
            bool close = HasSeen && Seen.dist < Reach,
                wool = close && Seen.strap == null;
            if (swing < 0)
                Show(
                    Whole != null ? Shears
                    : AtPrey && !close ? (E.Tier("rake") > 0 ? Rake : Shears)
                    : wool ? ToolFor(Seen.mat)
                    : close || E.Tier("rake") == 0 || !HasSeen ? Shears
                    : now?.name is { } n && !n.StartsWith("basket") ? n
                    : Shears
                );
            if (Says == Sign.Pull)
            { // the loose one first: the left button only points at it
                again = false;
                if (Controls.CutDown)
                {
                    Nudges++;
                    spent = true;
                    Sfx.Play("deny", null, 0.22f, 1.25f);
                }
                return;
            }
            if (swing > 0.25f && Controls.CutDown && biting == null)
                again = true; // a quick finger does not wait for the shears
            if (clearing > 0 && Whole == null)
            {
                again |= Controls.CutDown; // nor for the last strap to be out of the way
                return;
            }
            bool press = Controls.CutDown || again;
            if (gatherFor > 0 && press && Whole != null && pourLeft <= 0)
                gatherFor = 0; // whoever wants to snip has finished gathering
            if (Whole is { begun: false } && spent && !press)
                return; // whoever still holds the button since the last one does not want to start the next
            if (swing >= 0 || !Controls.Cut && !again || gatherFor > 0)
                return;
            again = false;
            var tool = want;
            if (Whole == null && !Digging && !AtPrey)
            {
                if (press)
                {
                    if (wool && Slack == null && denyWait <= 0)
                    {
                        denyWait = 2.5f;
                        Sfx.Play("deny", null, 0.6f);
                        Game.Bark(
                            Seen.mat switch
                            {
                                Mat.Wool or Mat.Lights => "needrake",
                                Mat.Hose or Mat.Braid => "needhose",
                                Mat.Tape => "needtape",
                                Mat.Cable => "needcable",
                                _ => "needknot",
                            }
                        );
                    }
                    Swing(tool, 0.4f);
                }
                return;
            }
            biting = Whole;
            Swing(
                tool,
                tool.StartsWith("rake") ? E.RakeTime
                    : tool.StartsWith("grinder") ? 0.13f
                    : 0.36f / (tool.StartsWith("shears") ? 1 + E.Bonus("snip") : 1)
            );
        }

        static readonly Dictionary<(string, string), string> words = new();

        /// <summary>"Left click: snip". Put together once, then kept.</summary>
        static string Words(string action, string does)
        {
            var key = (Controls.Name(action), does);
            if (!words.TryGetValue(key, out var s))
                words[key] = s = key.Item1 + ": " + does;
            return s;
        }

        string ToolFor(Mat m) =>
            m switch
            {
                Mat.Twine => Shears,
                Mat.Cable => E.Tier("grinder") > 0 ? Grinder : Rake,
                Mat.Silk => "empty_hands",
                _ => E.Tier("rake") > 0 ? Rake : Shears,
            };

        /// <summary>What the player lacks for a material, or null.</summary>
        string Missing(Mat m) =>
            m switch
            {
                Mat.Wool or Mat.Lights => E.Tier("rake") < 1 ? "Needs a rake" : null,
                Mat.Hose or Mat.Braid => E.Tier("rake") < 2 ? "Needs a bow rake" : null,
                Mat.Tape => E.Tier("rake") < 3 ? "Needs the Thresher" : null,
                Mat.Cable => E.Tier("grinder") < 1 ? "Needs an angle grinder" : null,
                Mat.Knot => "Needs the Reverend",
                _ => null,
            };

        void Swing(string tool, float time)
        {
            swing = 0;
            swingTime = time;
            struck = false;
            if (tool.StartsWith("shears"))
                Sfx.Play("snip", null, 0.55f, 1 + E.Bonus("snip")); // the blades have to kiss when Strike comes
            S.stats.swings++;
        }

        void Strike()
        {
            struck = true;
            var prey = Hittables.Aim(P.Eye, P.Look, Reach);
            float power = 1 + E.Tier("rake") + E.Tier("shears") * 0.5f;
            if (prey != null && Before(prey))
            {
                prey.Hit(power, P.Eye);
                catchPop = 0.3f;
                return;
            }
            if (biting != null)
            {
                if (biting == Whole)
                    Snip(biting, whole.at, whole.outward);
                biting = null;
                return;
            }
            if (!HasSeen || Seen.strap != null || Seen.dist > Reach + 0.3f)
                return;
            var h = Seen;
            var tool = now?.name ?? "";
            bool grind = tool.StartsWith("grinder");
            if (!grind && !tool.StartsWith("rake"))
                return;
            float strength = grind ? E.Grind : E.Rake,
                radius = grind ? 0.48f + 0.16f * E.Tier("grinder") : E.RakeRadius;
            int level = grind ? 4 : Mathf.Min(3, E.Tier("rake"));
            float quick =
                tool == "rake_4" ? 0.34f
                : grind ? 0.32f
                : 1;
            var res = Ball.I.Dig(h.point - h.normal * (radius * 0.30f), radius, strength, level, P.Eye, quick, 1.0f * Tension.Yield);
            var col = Loose.ColorOf(h.mat == Mat.None ? Mat.Wool : h.mat, Random.Range(0, 8));
            if (grind)
            {
                Fx.Sparks(h.point, h.normal, 10);
            }
            else
                Fx.Strands(h.point, h.normal, col, quick < 1 ? 3 : 8);
            Fx.Dust(h.point, h.normal, Color.Lerp(col, Color.white, 0.35f), quick < 1 ? 1 : 4);
            if (quick >= 1)
            {
                Sfx.Play(
                    h.mat == Mat.Hose ? "rake_hose"
                        : h.mat is Mat.Cable or Mat.Knot ? "rake_cable"
                        : "rake",
                    h.point,
                    0.75f
                );
                Bus.Shake(0.05f);
            }
            else if (Random.value < 0.25f)
                Sfx.Play("rake", h.point, 0.3f);
            if (!res.any && res.blocked != Mat.None)
            {
                Sfx.Play("rake_cable", h.point, 0.4f);
            }
            else if (res.any)
                Bus.Did(Deed.Rake, res.main.ToString(), res.balls);
        }

        /// <summary>One bite: always into the strap that is marked, where it is marked.</summary>
        void Snip(Strap s, Vector3 at, Vector3 outward)
        {
            bool gave = Ball.I.Snip(s, E.Snip, at, side < 0);
            Fx.Snip(biteAt, outward, s, gave);
            Bus.Shake(0.04f);
            if (gave)
            {
                spent = true;
                again = false;
                gaveWait = AllBites > 1 ? 0.5f : 0;
                Sfx.Play("snip_cut", at, 0.9f);
            }
            if (E.Tier("shears") < 4)
                return;
            Ball.I.straps.Near(at - Ball.Centre, 2.6f, near);
            foreach (var k in near)
                if (k != s && !k.cut)
                {
                    Ball.I.Snip(k, E.Snip, at, side < 0);
                    Fx.Crumbs(k, (Vector3)k.Point(0, k.cutV, 0.05f) + Ball.Centre, (Vector3)k.at, 4);
                }
        }

        // ---- right button ----------------------------------------------------------------------------------------------------------------------------
        void Taking(float dt)
        {
            if (!Controls.Take)
                return;
            if (HasSeen && Seen.mat == Mat.Silk && Seen.strap == null && Seen.dist < 3.2f && Cocoon.I)
            {
                Cocoon.I.Touch(Seen.point);
                return;
            }
            if (Cocoon.I && Cocoon.I.TryPull(dt))
            {
                Show("empty_hands");
                return;
            }
            if (Slack != null)
            {
                if (pullWait <= 0)
                    Pull(Slack);
                return;
            }
            int room = E.BasketSize - E.BasketCount;
            if (Loose.I.CountNear(P.Eye, E.GatherReach + 0.5f) > 0 || gatherFor > 0)
            {
                if (swing < 0 && !Hauls)
                {
                    Show(Basket);
                    gatherFor = Mathf.Max(gatherFor, 0.5f);
                }
            }
            if (room <= 0)
            {
                if (Controls.TakeDown)
                {
                    Sfx.Play("deny", null, 0.4f);
                    Bus.Note(E.Open("barn") ? "The basket is full. Sell it at the Yarn Barn" : "The basket is full. Keep pulling straps, then the barn opens");
                    Game.Bark(Full);
                }
                return;
            }
            if (Loose.I.Gather(P.Eye, P.Look, E.GatherReach, room, 3) > 0)
            {
                if (Hauls)
                    return; // the basket is there already, or there is no hand for it
                gatherFor = 0.7f;
                if (swing < 0)
                    Show(Basket);
            }
        }

        /// <summary>Where a pulled strap ends up: in front of the belly, never at the eyes.</summary>
        Vector3 Fist => P.Eye + P.Look * 0.3f - P.Up * 0.45f;

        void Pull(Strap s)
        {
            pullWait = 0.15f;
            gaveWait = 0; // the loose one is off, the next click is meant
            float time = Learning ? 0.62f : 0.5f; // the first ones a little slower, there is something to see
            clearing =
                Learning ? time
                : S.stats.straps < 12 ? 0.36f
                : 0.16f;
            lean = 1;
            RunSteps = RunLeft > 0 ? RunSteps + 1 : 1;
            RunLeft = E.RunTime;
            S.stats.straps++;
            S.stats.bestRun = Mathf.Max(S.stats.bestRun, RunSteps);
            int note = RunSteps <= 16 ? RunSteps : 9 + (RunSteps - 17) % 8;
            int extra = Mathf.RoundToInt((RunMul - 1) * 5 + (Tension.Yield - 1) * 4);
            var at = (Vector3)(s.at * 9) + Ball.Centre;
            pulledAt = at;
            Ball.I.Pull(s, Fist, extra, time);
            Yank(Target == s ? TargetAt : at, s);
            if (Target == s)
                Publish(null, default, 0); // every sign lets go of it in the frame of the click
            Sfx.Play("zip", at, 0.7f, 1 + Mathf.Min(RunSteps, 20) * 0.015f);
            Sfx.Play("pluck_" + note.ToString("00"), null, 0.8f, 1, 0);
            if (RunSteps is 10 or 20 or 30 or 40)
            {
                Sfx.Play("chord_" + Mathf.Min(30, RunSteps), null, 0.9f, 1, 0);
                Bus.Shake(0.2f);
            }
            Bus.Run(RunSteps, RunMul);
            Bus.Did(Deed.Pull);
            Bus.Did(Deed.Run, null, RunSteps);
            Bus.Shake(0.05f);
            if (E.Tier("gloves") < 1)
                return;
            Ball.I.straps.Near(s.at * 9, 1.5f, near);
            Strap mate = null;
            foreach (var k in near)
                if (k != s)
                {
                    if (k.cut)
                        mate ??= k;
                    else
                        Ball.I.Wear(k, 1.1f, at);
                }
            if (E.Tier("gloves") >= 2 && mate != null)
            {
                S.stats.straps++;
                Ball.I.Pull(mate, Fist + P.Cam.transform.right * 0.22f, extra, 0.5f);
                Bus.Did(Deed.Pull);
            }
        }

        void Caught(Loose.Piece a)
        {
            int room = E.BasketSize - E.BasketCount,
                n = Mathf.Min(room, a.n);
            if (n < a.n)
                Loose.I.Spawn(a.mat, P.Eye + P.Look * 0.9f, P.Look * 2 + P.Up * 2, a.n - n);
            if (n <= 0)
                return;
            S.basket[(int)a.mat] += n;
            S.stats.balls += n;
            catchPop = tubPop = 1;
            float full = E.BasketCount / (float)E.BasketSize;
            Sfx.Play(a.mat == Mat.Button ? "button_get" : "plink_" + Mathf.Clamp(1 + (int)(full * 15.9f), 1, 16).ToString("00"), null, 0.55f, 1, 0.01f, 0.012f);
            Bus.Basket(n);
            Bus.Did(Deed.Gather, a.mat.ToString(), n);
            if (E.BasketCount >= E.BasketSize)
            {
                Sfx.Play("basket_full");
                Bus.Note("Basket full: $" + E.BasketValue.ToString("0.00"));
                if (S.stats.baskets < 3)
                    Game.Bark(Full);
            }
        }

        /// <summary>Nobody is sent to a barn that is still locked.</summary>
        string Full => E.Open("barn") ? "full" : "fullearly";

        // ---- lost things -------------------------------------------------------------------------------------------------------------------------------
        public void Carry(Curio c)
        {
            carried = c;
            swing = -1;
            Sfx.Play("curio_found", null, 0.8f);
        }

        public void Drop(float speed)
        {
            if (carried == null)
                return;
            var c = carried;
            carried = null;
            c.Let(P.Eye + P.Look * 0.9f, P.Velocity * 0.6f + P.Look * speed + Vector3.up * (speed > 2 ? 2.2f : 0.5f));
            Sfx.Play("jump", null, 0.5f, 0.8f);
        }

        public void Consume()
        {
            carried = null;
        }

        void Holding()
        {
            Show(carried.pearl ? "pearl_hands" : "empty_hands");
            if (carried.pearl)
                return;
            Hint = Controls.Name("cut") + ": throw    " + Controls.Name("take") + ": put down";
            if (Controls.CutDown)
                Drop(9);
            else if (Controls.TakeDown)
                Drop(1);
        }

        // ---- rockets, pins, mothballs, the can ------------------------------------------------------------------------------------------------------------
        void Specials(float dt)
        {
            if (gatherFor <= 0 && swing < 0)
                Show(
                    Special switch
                    {
                        "pins" => "pin_1",
                        "mothballs" => "mothball_1",
                        "can" => "can_" + E.Tier("can"),
                        _ => Special,
                    }
                );
            bool near2 = HasAim && Aim.dist < 4f && Aim.strap == null;
            Hint =
                Controls.Name("cut")
                + ": "
                + Special switch
                {
                    "pins" => near2 ? "pin this spot open" : "find bare yarn to pin",
                    "mothballs" => "throw",
                    "can" => listenWait > 0 ? "listening..." : "listen",
                    _ => near2 ? "plant and light" : "light and throw",
                };
            if (!Controls.CutDown || gatherFor > 0)
                return;
            switch (Special)
            {
                case "pins":
                    if (!near2)
                    {
                        Sfx.Play("deny", null, 0.5f);
                        return;
                    }
                    E.AddStock("pins", -1);
                    Pins.I.Add(Aim.point, Aim.normal);
                    Sfx.Play("pin", Aim.point);
                    Fx.Sparks(Aim.point, Aim.normal, 8);
                    Bus.Did(Deed.Pin);
                    break;
                case "mothballs":
                    E.AddStock("mothballs", -1);
                    Mothball.Throw(P.Eye + P.Look * 0.6f, P.Look * 11 + P.Up * 2.5f + P.Velocity * 0.5f);
                    Sfx.Play("jump", null, 0.6f);
                    break;
                case "can":
                    if (listenWait > 0)
                        return;
                    listenWait = 3.5f;
                    Spots.I.Listen(HasAim ? Aim.point : P.Eye, E.Tier("can"));
                    break;
                default:
                    E.AddStock(Special, -1);
                    S.stats.rockets++;
                    int tier = Special[^1] - '0';
                    if (near2)
                        Rocket.Plant(tier, Aim.point, Aim.normal);
                    else
                        Rocket.Throw(tier, P.Eye + P.Look * 0.6f, P.Look * 10 + P.Up * 2 + P.Velocity * 0.5f);
                    break;
            }
            swing = 0;
            swingTime = 0.35f;
            struck = true;
        }

        float hand,
            handV;

        // ---- how it looks ----------------------------------------------------------------------------------------------------------------------------------
        void Animate(float dt)
        {
            if (!rig)
                return;
            if (Pose != null)
            {
                want = Pose;
                swing = -1;
            }
            if (want != (now?.name ?? "") && want != "")
            {
                raise -= dt / 0.09f;
                if (raise <= 0 || now == null)
                {
                    if (now != null)
                        now.go.SetActive(false);
                    now = Get(want);
                    now.go.SetActive(true);
                    raise = 0;
                }
            }
            else
                raise = Mathf.MoveTowards(raise, Stow ? 0 : 1, dt / 0.15f);
            float was = swing;
            if (swing >= 0)
            {
                if (biting == null || raise > 0.5f && now.name == want) // the shears come up before they bite
                    swing += dt / swingTime;
                if (!struck && swing >= 0.36f)
                    Strike();
                if (swing >= 1)
                    swing = -1;
            }
            if (Pose != null)
                swing = PoseSwing;
            var t = Mathf.Max(0, swing);
            lean = Mathf.MoveTowards(lean, 0, dt * 4);
            catchPop = Mathf.MoveTowards(catchPop, 0, dt * 7);
            swayLook = Vector2.Lerp(swayLook, Vector2.ClampMagnitude(Controls.Look, 6), 1 - Mathf.Exp(-10 * dt));
            var v = P.Cam.transform.InverseTransformDirection(P.Velocity);
            swayV = Vector3.Lerp(swayV, v, 1 - Mathf.Exp(-7 * dt));
            if (now == null)
                return;
            var pos = now.home;
            var rot = Vector3.zero;
            pos += new Vector3(-swayLook.x * 0.004f - swayV.x * 0.004f, swayLook.y * 0.004f - Mathf.Clamp(swayV.y, -6, 6) * 0.006f, 0);
            rot += new Vector3(swayLook.y * 0.6f, swayLook.x * 0.7f, -swayLook.x * 0.8f - swayV.x * 0.5f);
            var walk = P.Grounded ? Mathf.Clamp01(P.Velocity.magnitude / 6) : 0;
            var b = Time.time * 8.5f;
            pos += new Vector3(Mathf.Sin(b) * 0.008f, -Mathf.Abs(Mathf.Cos(b)) * 0.012f, 0) * walk + Vector3.up * (Mathf.Sin(Time.time * 1.7f) * 0.003f);
            pos.y -= (1 - Mathf.SmoothStep(0, 1, raise)) * 0.45f;
            rot.x += (1 - raise) * 30;
            var n = now.name;
            if (n.StartsWith("shears"))
                Bite(t, dt, ref pos, ref rot);
            else if (n == "rake_4" || n.StartsWith("grinder"))
            {
                bool on = Controls.Cut && Game.Playing && n == want;
                spin = Mathf.Lerp(spin, on ? 1 : 0, dt * 9);
                if (spin > 0.03f)
                    Sfx.Loop(n == "rake_4" ? "motor_loop" : "grind_loop", spin * 0.55f, 0.7f + spin * 0.5f);
                if (now.a)
                    now.a.Rotate(new Vector3(spin * (n == "rake_4" ? 1500 : 2400) * dt, 0, 0), Space.Self);
                pos += Random.insideUnitSphere * (0.006f * spin) + new Vector3(-0.04f, 0.03f, 0.10f) * spin;
            }
            else if (n.StartsWith("rake"))
            { // up, down into the yarn, and a good pull towards the belly
                float up = Mathf.SmoothStep(0, 1, t / 0.2f),
                    down = Mathf.Clamp01((t - 0.2f) / 0.14f),
                    drag = Mathf.SmoothStep(0, 1, (t - 0.36f) / 0.3f),
                    back = Mathf.SmoothStep(0, 1, (t - 0.66f) / 0.34f);
                down *= down;
                if (swing >= 0)
                {
                    pos +=
                        new Vector3(-0.015f, 0.05f, -0.02f) * (up * (1 - down))
                        + new Vector3(-0.05f, 0.015f, 0.10f) * (down * (1 - drag))
                        + new Vector3(-0.02f, -0.045f, -0.075f) * (drag * (1 - back));
                    rot +=
                        new Vector3(-20, 2, -4) * (up * (1 - down))
                        + new Vector3(11, -7, 5) * (down * (1 - drag))
                        + new Vector3(5, -3, 3) * (drag * (1 - back));
                }
            }
            else if (n.StartsWith("basket"))
            {
                float full = E.BasketCount / (float)Mathf.Max(1, E.BasketSize);
                if (pourLeft > 0)
                    full = pourFrom * pourLeft / pourTime;
                else
                    lastFull = full;
                basketUp = Mathf.Lerp(basketUp, pourLeft > 0 ? 1 : 0, 1 - Mathf.Exp(-13 * dt));
                pos += new Vector3(0, -0.04f, 0.12f) * basketUp;
                rot += new Vector3(27 + Mathf.Sin(Time.time * 31) * 2.5f, 0, Mathf.Sin(Time.time * 23) * 2.5f) * basketUp;
                pos.y += catchPop * 0.018f;
                rot.x += -6 + catchPop * 2.5f;
                Fill(now, full, catchPop);
            }
            else
            {
                var k = Mathf.Sin(t * Mathf.PI);
                pos += new Vector3(0, 0.04f, 0.2f) * k;
                rot.x -= 18 * k;
            }
            if (now.needle)
            { // little gauges: how tight the ball is, how fast the motor turns, whether the can is listening
                float to =
                    n.StartsWith("shears") ? Tension.Value / 100
                    : n.StartsWith("can") ? Mathf.Clamp01(listenWait / 3.5f)
                    : spin;
                hand = Mathf.SmoothDamp(hand, to, ref handV, 0.12f);
                now.needle.localRotation =
                    now.zero * Quaternion.AngleAxis(Mathf.Lerp(-55, 75, hand) + (Mathf.PerlinNoise(Time.time * 9, 0.3f) - 0.5f) * 14 * hand, Vector3.forward);
            }
            pos += new Vector3(0.02f, -0.05f, -0.12f) * Mathf.Sin(lean * Mathf.PI);
            rot.x -= Mathf.Sin(lean * Mathf.PI) * 14;
            now.go.transform.localPosition = pos;
            now.go.transform.localRotation = Quaternion.Euler(rot);
            now.go.SetActive(!Game.HideHands);
            if (carried != null)
                carried.Held(P.Cam.transform, pos - now.home, dt);
        }

        /// <summary>The balls in the basket have the colours of what was gathered. Each ball of the mesh is an island of its own.</summary>
        void Dye(Tool t)
        {
            int key = 17;
            foreach (var n in S.basket)
                key = key * 31 + n;
            if (key == t.painted)
                return;
            t.painted = key;
            if (t.balls == null)
            {
                var f = t.fill.GetComponentInChildren<MeshFilter>(true);
                if (!f)
                    return;
                t.balls = f.mesh;
                var v = t.balls.vertices;
                var tri = t.balls.triangles;
                var root = new int[v.Length];
                for (int i = 0; i < root.Length; i++)
                    root[i] = i;
                int Find(int i)
                {
                    while (root[i] != i)
                        i = root[i] = root[root[i]];
                    return i;
                }
                var same = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < v.Length; i++)
                {
                    var k = Vector3Int.RoundToInt(v[i] * 4000);
                    if (same.TryGetValue(k, out var j))
                        root[Find(i)] = Find(j);
                    else
                        same[k] = i;
                }
                for (int i = 0; i < tri.Length; i += 3)
                {
                    root[Find(tri[i + 1])] = Find(tri[i]);
                    root[Find(tri[i + 2])] = Find(tri[i]);
                }
                var names = new Dictionary<int, int>();
                t.ballOf = new int[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var r = Find(i);
                    if (!names.TryGetValue(r, out var n))
                        names[r] = n = names.Count;
                    t.ballOf[i] = n;
                }
                t.bare = t.balls.colors32;
                t.dye = new Color32[v.Length];
            }
            int all = Mathf.Max(1, E.BasketCount),
                count = 0;
            foreach (var b in t.ballOf)
                count = Mathf.Max(count, b + 1);
            var paint = new Color32[count];
            for (int b = 0; b < count; b++)
            {
                int at = (int)((b * 0.618034f % 1f) * all);
                int m = 0;
                while (m < 9 && (at -= S.basket[m]) >= 0)
                    m++;
                paint[b] = Loose.ColorOf((Mat)m, b);
            }
            for (int i = 0; i < t.dye.Length; i++)
            {
                var c = paint[t.ballOf[i]];
                c.a = t.bare[i].a;
                t.dye[i] = c;
            }
            t.balls.colors32 = t.dye;
        }

        /// <summary>For pictures: shows this tool, whatever the crosshair is on, as far into its swing as asked.</summary>
        public static string Pose;
        public static float PoseSwing = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            Pose = null;
            PoseSwing = -1;
        }

        public Transform Fill(string basket) => Get(basket).fill;
    }
}
