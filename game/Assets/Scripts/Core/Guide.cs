using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Always knows what to do next and where: the line under the chore and the marker on the screen.</summary>
    public sealed class Guide : MonoBehaviour
    {
        public static Guide I { get; private set; }

        /// <summary>Where the marker points, or null.</summary>
        public Vector3? Target { get; private set; }

        /// <summary>The next small step, such as "Buy a Bow Rake from Hank ($48)".</summary>
        public string Step { get; private set; } = "";
        float wait;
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
            if (!Game.Playing || (wait -= Time.deltaTime) > 0)
                return;
            wait = 0.35f;
            var c = Game.I.Chores.Now;
            Target = null;
            Step = "";
            if (c == null)
                return;
            var e = Game.I.Econ;
            var s = Game.I.Save;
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
            if (!Game.I.Finale && e.Open("barn") && e.BasketCount >= e.BasketSize)
            {
                Set(Chute.I ? "Basket full. Tip it in the chute" : "Basket full. Sell it at the Yarn Barn", Tip);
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
                if (Target == null)
                    Target = e.BasketCount > e.BasketSize / 2 ? Town.I.Spot("barn") : null;
                return;
            }
            Set(c.tip, Find(c.marker));
        }

        static Vector3? Tip => Chute.I ? Chute.At + Vector3.up : Town.I.Spot("barn");

        void Set(string step, Vector3? at)
        {
            Step = step;
            Target = at;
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
                    return NearestStrap() ?? Ball.Centre;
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

        Vector3? NearestStrap()
        {
            var eye = Player.I.Eye;
            Vector3? best = null;
            float bd = 1e9f;
            bool run = Game.I.Chores.Now?.deed is Deed.Pull or Deed.Run;
            if (!run)
                return null;
            foreach (var s in Ball.I.straps.All)
            {
                if (!s.on)
                    continue;
                var p = (Vector3)(s.at * 9) + Ball.Centre;
                if (p.y > 4.5f && !Player.I.BootsOn)
                    continue;
                var d = (p - eye).sqrMagnitude;
                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }
            return best;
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
