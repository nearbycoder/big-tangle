using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Always knows what to do next and where: the line under the chore and the marker on the screen.</summary>
    [DefaultExecutionOrder(-28)] // right after the hands have chosen, so that the list never talks about the last target
    public sealed class Guide : MonoBehaviour
    {
        public static Guide I { get; private set; }

        /// <summary>Where the marker points, or null.</summary>
        public Vector3? Target =>
            Strap == null ? (atStraps && (Hands.I.Clearing || (Player.I.Eye - Ball.Centre).sqrMagnitude < 144) ? null : spot) // beside the ball there is no use in pointing at the ball
            : Hands.I.Target != null ? Hands.I.TargetAt
            : Hands.I.NextAt;

        /// <summary>The next small step, such as "Buy a Bow Rake from Hank ($48)".</summary>
        public string Step { get; private set; } = "";

        /// <summary>Straps are what the player needs now: for the chore, or because nothing else can be done without a rake.</summary>
        public bool WantsStraps { get; private set; }

        /// <summary>The list sends the player away to sell something: straps can wait.</summary>
        public bool Errand { get; private set; }

        /// <summary>The strap the marker points at, or null when it points at something else.</summary>
        public Strap Strap => atStraps ? Hands.I.Target ?? Hands.I.Next : null;
        Vector3? spot;
        float wait,
            hello,
            talked, // how long ago Dot began her line
            praise; // how long the first strap has been off
        ChoreDef was;
        bool atStraps,
            lesson; // the list goes through the job step by step
        string said; // the last line of the lesson that Dot has said
        int device = -1,
            nudges;
        string snip,
            pull;
        List<Pocket> pockets;
        readonly Vector3[] ring = new Vector3[160];

        void Awake()
        {
            I = this;
            pockets = BallShape.Pockets(Game.I.Save.seed);
            for (int i = 0; i < ring.Length; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / ring.Length,
                    r = Mathf.Sqrt(1 - y * y),
                    a = i * 2.3999632f;
                ring[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
        }

        void Update()
        {
            if (!Game.Playing)
                return;
            if (was != Game.I.Chores.Now)
            { // done, or a new one: not a moment longer the old way
                was = Game.I.Chores.Now;
                wait = 0;
            }
            if ((wait -= Time.deltaTime) <= 0)
            {
                wait = 0.35f;
                atStraps = lesson = false;
                Think();
            }
            if (lesson)
                Step = Lesson();
            Coach();
        }

        void Think()
        {
            var c = Game.I.Chores.Now;
            var e = Game.I.Econ;
            var s = Game.I.Save;
            spot = null;
            Step = "";
            Errand = false;
            bool full = e.BasketCount >= e.BasketSize && e.Open("barn");
            WantsStraps = !full && !Game.I.Finale && (c?.deed is Deed.Pull or Deed.Run || e.Tier("rake") == 0);
            if (c == null)
            { // Dot is still writing the next one down
                if (full && !Game.I.Finale)
                {
                    Errand = true;
                    Set(Sell, Tip);
                }
                return;
            }
            bool sells = c.deed is Deed.SellBasket or Deed.SellBalls or Deed.SellValue;
            if (Hands.I.Carrying && Hands.I.carried.def != null && e.Open("gift"))
            {
                Set("Carry it to the Curio Counter", Town.I.Spot("gift"));
                return;
            }
            if (s.pocket != "" && c.deed == Deed.Curio)
            {
                Set("Show it to the Curio Counter", Town.I.Spot("gift"));
                return;
            }
            Errand = !Game.I.Finale && (full || sells && Has(c));
            if (!Game.I.Finale && full)
            {
                Set(Sell, Tip);
                return;
            }
            if (sells && Has(c))
            {
                Set(Chute.I ? "Tip it in the chute" : "Sell it at the Yarn Barn", Tip);
                return;
            }
            if (c.needs != null && Lacks(c.needs, out var item))
            {
                var price = Game.I.Econ.PriceOf(item, false);
                Set(
                    (s.money >= price ? "Buy: " : "Save up for: ") + item.name + ", $" + price.ToString("0") + ", at Hank's",
                    s.money >= price ? Town.I.Spot("hank") : null
                );
                if (spot == null)
                    spot = e.BasketCount > e.BasketSize / 2 ? Town.I.Spot("barn") : null;
                atStraps = spot == null && WantsStraps;
                return;
            }
            if (c.deed == Deed.SellBasket && WantsStraps && Loose.I.CountNear(Player.I.Eye, 12) < 8)
            {
                Set("The basket isn't full yet. Snip and pull some more", Ball.Centre);
                atStraps = true;
                return;
            }
            atStraps = c.deed is Deed.Pull or Deed.Run;
            lesson = c.deed == Deed.Pull;
            Set(lesson ? Lesson() : c.tip, Find(c.marker));
        }

        static readonly string[] More = { "One more snip.", "One more snip.", "Two more snips.", "Three more snips." };

        /// <summary>Snipping and pulling, one step at a time, in the words on the list. It says what the button under the crosshair says, in the same frame.</summary>
        string Lesson()
        {
            if (device != (int)Controls.Device)
            {
                device = (int)Controls.Device;
                snip = "Snip this strap" + With("cut");
                pull = "It's loose. Pull it off" + With("take");
            }
            var h = Hands.I;
            bool first = Game.I.Save.choreProgress < 1;
            return h.Says switch
            {
                Hands.Sign.Pull => pull,
                Hands.Sign.Snip when h.Target.begun => More[Mathf.Min(Hands.Bites(h.Target), More.Length - 1)],
                Hands.Sign.Snip => snip,
                _ when h.Clearing => "Got it.",
                _ when h.Next is { cut: true } => "Go back to the loose strap.",
                _ => first ? "Walk up to the marked strap."
                : h.Next != null ? "Go to the next marked strap."
                : "Find another strap to snip.",
            };
        }

        /// <summary>": left click" on a mouse, ": RT" on a pad. On a phone the button has the same name as the job.</summary>
        static string With(string action) =>
            Controls.Device switch
            {
                Device.Touch => ".",
                Device.Keys => ": " + Controls.Name(action).ToLowerInvariant() + ".",
                _ => ": " + Controls.Name(action) + ".",
            };

        /// <summary>What Dot says during the first strap: each line when it is of use, and not a moment longer.</summary>
        void Coach()
        {
            int done = Game.I.Save.stats.straps;
            if (done > 2 || Game.I.Chores.Now is not { id: "pull" })
            {
                if (!string.IsNullOrEmpty(said))
                    Over();
                return;
            }
            var h = Hands.I;
            hello += Time.deltaTime;
            talked += Time.deltaTime;
            bool old = said switch
            {
                "start" or "walkup" => h.Target != null,
                "twine" => h.Says == Hands.Sign.Pull || done > 0,
                "cutready" => done > 0,
                "firstoff" => done > 1 || talked > 2.6f && h.Target is { begun: true }, // her panel hangs where the halves will
                _ => false,
            };
            if (old)
                Over();
            if (h.Nudges - nudges >= 3)
            {
                nudges = h.Nudges;
                Hud.I?.Part<HudTalk>()?.Drop();
                Game.Bark("other");
            }
            if (h.Says != Hands.Sign.Pull)
                nudges = h.Nudges;
            praise = done == 1 ? praise + Time.deltaTime : 0;
            if (done == 1)
            { // her panel would hide the basket and the ball of twine
                if (praise > 3 || praise > 0.5f && h.Settled)
                    Now("firstoff");
            }
            else if (done > 1)
                return;
            else if (h.Says == Hands.Sign.Pull)
                Now("cutready");
            else if (h.Says == Hands.Sign.Snip)
                Now("twine");
            else if (hello > 14)
                Now("walkup");
            else
                said ??= "start";
        }

        /// <summary>What she is saying has been done.</summary>
        void Over()
        {
            Hud.I?.Part<HudTalk>()?.Drop(Content.Line(said));
            said = "";
        }

        /// <summary>Says it at once, whatever she was saying: a lesson that comes late is about something else.</summary>
        void Now(string key)
        {
            if (said == key || Game.I.Save.barked.Contains(key))
                return;
            said = key;
            talked = 0;
            Hud.I?.Part<HudTalk>()?.Drop();
            Game.Bark(key);
        }

        static string Sell => Chute.I ? "Basket full. Tip it in the chute" : "Basket full. Sell it at the Yarn Barn";
        static Vector3? Tip => Chute.I ? Chute.At + Vector3.up : Town.I.Spot("barn");

        void Set(string step, Vector3? at)
        {
            Step = step;
            spot = at;
        }

        bool Has(ChoreDef c)
        {
            var s = Game.I.Save;
            var e = Game.I.Econ;
            if (c.deed == Deed.SellBasket)
                return e.BasketCount >= e.BasketSize * 0.95f;
            var i = (int)System.Enum.Parse<Mat>(c.detail);
            float left = c.count - s.choreProgress,
                have = c.deed == Deed.SellValue ? s.basket[i] * e.Price((Mat)i) : s.basket[i];
            return have >= left && left > 0;
        }

        static bool Lacks(string id, out ItemDef item)
        {
            item = Content.Item(id);
            var e = Game.I.Econ;
            return item.repeat ? e.Stock(id) < 1 && !(id == "rocket_1" && (e.Stock("rocket_2") > 0 || e.Stock("rocket_3") > 0)) : e.Tier(item.slot) < item.tier;
        }

        Vector3? Find(string marker)
        {
            var eye = Player.I.Eye;
            switch (marker)
            {
                case "ball":
                    return Ball.Centre;
                case "top":
                    return Ball.Centre + Vector3.up * 9.6f;
                case "middle":
                    return Cocoon.I ? Cocoon.I.Opening : Ball.Centre;
                case "curio":
                    return Spots.I.Best(eye, false) ?? Surface(Mat.Wool, eye);
                case "tin":
                    return Spots.I.Best(eye, true) ?? Surface(Mat.Hose, eye);
                case "moth":
                    return Moths.I.Nearest(eye);
                case "lights":
                    return PocketOf(Mat.Lights, eye);
                case "braid":
                    return PocketOf(Mat.Braid, eye);
                case "tape":
                    return PocketOf(Mat.Tape, eye);
                case "hose":
                    return Surface(Mat.Hose, eye);
                case "cable":
                    return Surface(Mat.Cable, eye);
                case "knot":
                    return Surface(Mat.Knot, eye);
                case "choice":
                    return Cocoon.I.Choice();
                default:
                    return Town.I.Spot(marker);
            }
        }

        /// <summary>A place where a material shows, close to the player, or the deepest hole that leads there.</summary>
        Vector3? Surface(Mat m, Vector3 from)
        {
            Vector3? best = null,
                deep = null;
            float bd = 1e9f,
                dd = 1e9f;
            foreach (var d in ring)
            {
                var o = d * 9.4f;
                if (!Ball.I.field.Cast(o, -d, 9, out var p, out _))
                    continue;
                var w = (Vector3)p + Ball.Centre;
                if (Ball.I.field.MatAt(p - (float3)d * 0.1f) == m)
                {
                    var q = (w - from).sqrMagnitude;
                    if (q < bd)
                    {
                        bd = q;
                        best = w;
                    }
                }
                var r = math.length(p) + (w - from).magnitude * 0.05f;
                if (r < dd)
                {
                    dd = r;
                    deep = w;
                }
            }
            return best ?? deep;
        }

        Vector3? PocketOf(Mat m, Vector3 from)
        {
            Vector3? best = null;
            float bd = 1e9f;
            foreach (var k in pockets)
            {
                if (k.mat != m || Ball.I.field.At(k.at) < 0.05f || Ball.I.field.MatAt(k.at) != m)
                    continue;
                var w = (Vector3)k.at + Ball.Centre;
                var open = Ball.I.field.At(k.at);
                var q = (w - from).magnitude + open * 9 + (Player.I.BootsOn ? 0 : Mathf.Max(0, w.y - 5) * 2.5f);
                if (q < bd)
                {
                    bd = q;
                    best = w;
                }
            }
            return best;
        }
    }
}
