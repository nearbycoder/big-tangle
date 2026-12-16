using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>
    /// Which strap the next press works on. Everything that helps the player find it (the marks on the ball, the crosshair, the shears, the touch buttons) asks here.
    /// There is one strap for each button, Whole for the left and Slack for the right, and Target is the one of the two the player would go for now.
    /// </summary>
    public sealed partial class Hands
    {
        /// <summary>The strap the next press works on, or null: a whole one gets snipped (left), a cut one comes off (right).</summary>
        public Strap Target { get; private set; }

        /// <summary>Where on it the shears bite or the hand grabs, in the world, and which way is out of the ball there.</summary>
        public Vector3 TargetAt { get; private set; }
        public Vector3 TargetOut { get; private set; }

        /// <summary>How far the target is from the crosshair, in degrees. 0: exactly under it.</summary>
        public float TargetAway { get; private set; }

        /// <summary>What the left button would snip and what the right button would pull. Null: nothing there.</summary>
        public Strap Whole => whole.s;
        public Strap Slack => slack.s;

        /// <summary>The strap to walk to when there is no target, or null, and the place on it that is easiest to reach.</summary>
        public Strap Next { get; private set; }
        public Vector3 NextAt { get; private set; }

        /// <summary>What the crosshair is on as the eye sees it. Aim goes by the rules: to them a strap reaches as far as it was wound, also where its end is deep in the wool.</summary>
        public BallHit Seen;
        public bool HasSeen;

        /// <summary>The left button would hit a moth or something like it.</summary>
        public bool AtPrey { get; private set; }

        /// <summary>The crosshair is on yarn that the player has the tool for: the left button digs there, whatever straps are near.</summary>
        public bool Digging { get; private set; }

        /// <summary>How many bites a strap still needs with these shears, and how many a new one needs.</summary>
        public static int Bites(Strap s) => Mathf.Max(1, Mathf.CeilToInt((s.hp - 0.01f) / Game.I.Econ.Snip));

        public static int AllBites => Mathf.Max(1, Mathf.CeilToInt(2.99f / Game.I.Econ.Snip));

        /// <summary>A strap and the place on it that is nearest to the crosshair.</summary>
        struct Hit
        {
            public Strap s;
            public Vector3 at,
                outward;
            public float dist,
                away;
        }

        Hit whole,
            slack;

        /// <summary>The strap the running swing will bite. It stays the same until the shears have closed.</summary>
        Strap biting;

        /// <summary>The button has been down since the last strap gave way. It does not go for another one by itself then: the loose one wants to be pulled.</summary>
        bool spent;

        /// <summary>The button was pressed while the shears were still closing.</summary>
        bool again;
        bool Cutting => Controls.Cut || again;

        /// <summary>Straps near enough to think about, and how good they look at first sight.</summary>
        readonly Strap[] close = new Strap[96];
        readonly float[] rough = new float[96];
        int closeN;
        const float Outside = 8.6f,
            Slop = 0.45f; // a strap that is the target already may be a little farther away

        /// <summary>How much farther than others the strap of the last frame may be. What the shears could reach the hand can pull, and its loose ends hang towards the player.</summary>
        float Grace(Strap s, Strap last) =>
            s != last && s != Target ? 0
            : s.cut ? 1.2f
            : Slop;

        // ---- the target -------------------------------------------------------------------------------------------------------------------
        /// <summary>Picks the target anew. dt below 0: the hands are busy, nothing is picked.</summary>
        void Choose(float dt)
        {
            if (!Controls.Cut)
                spent = false;
            bool busy = dt < 0 || Carrying || Cocoon.I && Cocoon.I.Hush;
            AtPrey = Digging = HasSeen = false;
            if (busy)
            {
                whole = slack = default;
                biting = null;
                again = false;
                Publish(null, default, -1);
                return;
            }
            float3 eye = P.Eye - Ball.Centre,
                look = P.Look;
            bool outside = length(eye) > Outside;
            See(eye, look, outside);
            var prey = Hittables.Aim(P.Eye, P.Look, Reach);
            AtPrey = prey != null && Before(prey);
            bool near = HasSeen && Seen.dist < Reach + (Seen.strap != null && Seen.strap == whole.s ? Slop : 0),
                silk = HasSeen && Seen.dist < E.PullReach && Seen.strap == null && Seen.mat == Mat.Silk;
            Digging = near && Seen.strap == null && Missing(Seen.mat) == null;
            closeN = -1;
            Hit same;
            if (silk)
                slack = default;
            else if (HasSeen && Seen.strap is { cut: true } s && Seen.dist < E.PullReach)
                slack = Under(s);
            else
                slack = Best(eye, look, true, slack.s, outside);
            if (swing >= 0 && !struck && biting is { on: true, cut: false } && Follow(biting, eye, look, 50, out same, 0.8f))
                whole = same;
            else if (AtPrey || Special != "auto")
                whole = default;
            else if (
                Controls.CutDown
                && Target is { on: true, cut: false } t
                && !(near && Seen.strap is { cut: false } o && o != t)
                && Follow(t, eye, look, 60, out same, 0.8f)
            )
            {
                whole = same; // the finger was already on its way
                Digging = false; // even if the wool has come into reach just now
            }
            else if (Digging)
                whole = default;
            else if (Controls.Cut && whole.s is { on: true, cut: false, begun: true } && Follow(whole.s, eye, look, 5, out same))
                whole = same; // nobody holds the crosshair perfectly still while working
            else if (near && Seen.strap is { cut: false } w)
            {
                if (whole.s == null || whole.s == w || !whole.s.on || whole.s.cut || !Follow(whole.s, eye, look, 1.5f, out same))
                    same = Under(w); // on the edge between two the old one stays
                whole = same;
            }
            else if (spent || whole.s == null && Controls.Cut && !Controls.CutDown && E.Tier("rake") > 0)
                whole = default; // sweeping with a rake does not stray into the twine
            else
            {
                whole = Best(eye, look, false, whole.s, outside);
                if (!near && HasSeen && Seen.strap != null && whole.away > 14)
                    whole = default; // still on the way to the one in the crosshair
            }
            if (whole.s != null)
                whole = AtCut(whole, eye, look);
            bool rests = gaveWait > 0 && whole.s is not { begun: true }, // nothing new is begun now, so nothing new is marked
                cutting = whole.s != null && !rests && (Cutting || swing >= 0 && !struck && biting != null),
                pull = slack.s != null && (Controls.Take || rests || !cutting && (whole.s == null || slack.away < whole.away + (slack.s == Target ? 8 : 4)));
            var g = pull ? slack : whole;
            Publish(g.s, g, dt);
        }

        /// <summary>Tells the world. What is published here is what Strike and Taking work on.</summary>
        void Publish(Strap s, in Hit g, float dt)
        {
            Target = s;
            TargetAway = s != null ? g.away : 0;
            if (s != null)
            {
                TargetAt = g.at;
                TargetOut = g.outward;
            }
            if (s == null)
                Ahead(dt);
            else
                Aside();
            Ball.I.straps.Mark(s, s != null ? Straps.Along(s, g.at - Ball.Centre) : 0, Next);
        }

        /// <summary>Does a moth sit in front of whatever the crosshair is on?</summary>
        bool Before(IHittable prey) => !HasSeen || (prey.HitAt - P.Eye).magnitude - prey.HitSize < Seen.dist + 0.5f;

        Hit Under(Strap s) =>
            new()
            {
                s = s,
                at = Seen.point,
                outward = Seen.normal,
                dist = Seen.dist,
            };

        /// <summary>A strap that somebody has begun to cut is cut there and nowhere else, if the shears get that far. A new one is never cut close to its ends.</summary>
        Hit AtCut(Hit g, float3 eye, float3 look)
        {
            float v = Straps.Along(g.s, g.at - Ball.Centre),
                to = g.s.begun ? g.s.cutV : clamp(v, -Straps.MaxCut, Straps.MaxCut);
            if (abs(v - to) < 0.01f)
                return g;
            var p = g.s.Point(clamp(Side(g.s, (float3)(g.at - Ball.Centre), v), -0.6f, 0.6f), to);
            var d = distance(p, eye);
            if (d > Reach || dot(p - eye, look) < d * 0.6f || dot(eye - p, normalize(p)) < 0.1f)
                return g;
            g.at = (Vector3)p + Ball.Centre;
            g.outward = normalize(p);
            return g;
        }

        /// <summary>How far across a strap a point lies, -1..1.</summary>
        static float Side(Strap s, float3 p, float v) =>
            asin(clamp(dot(normalize(p), s.across), -1, 1)) * BallShape.R / max(0.1f, s.HalfWidth(clamp(v, -1, 1)));

        /// <summary>What is really under the crosshair: the straps as high as they lie, and the wool where it covers them.</summary>
        void See(float3 eye, float3 look, bool outside)
        {
            Seen = Aim;
            HasSeen = HasAim;
            if (!outside || HasAim && Aim.strap != null && Vector3.Dot(Aim.normal, Aim.point - Ball.Centre) < 0)
                return; // through a hole, from below: the rules know best
            float b = dot(eye, look),
                r = 8.95f,
                t = -1;
            Strap top = null;
            for (int k = 0; k < 4; k++)
            {
                float disc = b * b - lengthsq(eye) + r * r;
                if (disc < 0)
                    break;
                t = -b - sqrt(disc);
                if (t < 0)
                    break;
                top = Top((eye + look * t) / r, out var h);
                if (top == null || abs(h - r) < 0.01f)
                    break;
                r = h;
            }
            if (top != null && t > 0 && t < 7 && !Ball.I.field.Cast(eye, look, t - 0.03f, out _, out _))
            {
                var p = eye + look * t;
                HasSeen = true;
                Seen = new BallHit
                {
                    point = (Vector3)p + Ball.Centre,
                    normal = normalize(p),
                    mat = Mat.Twine,
                    strap = top,
                    dist = t,
                };
                return;
            }
            if (!HasAim || Aim.strap == null)
                return;
            HasSeen = Ball.I.field.Cast(eye, look, 7, out var q, out var far);
            if (!HasSeen)
                return;
            var n = Ball.I.field.Out(q);
            Seen = new BallHit
            {
                point = (Vector3)q + Ball.Centre,
                normal = n,
                mat = Ball.I.field.MatAt(q - n * 0.08f),
                dist = far,
            };
        }

        /// <summary>The strap that lies on top in a direction from the centre, and how far out it is there.</summary>
        static Strap Top(float3 q, out float height)
        {
            Strap best = null;
            height = 0;
            foreach (var s in Ball.I.straps.All)
                if (s.on && s.grow > 0.6f && dot(q, s.at) > 0.955f && Height(s, q, out var h) && h > height)
                {
                    best = s;
                    height = h;
                }
            return best;
        }

        /// <summary>How far out a strap lies in a direction from the centre. False: it does not go there.</summary>
        static bool Height(Strap s, float3 q, out float h)
        {
            h = 0;
            float v = atan2(dot(q, s.along), dot(q, s.at)) * BallShape.R / (s.len * 0.5f);
            if (abs(v) > 0.98f)
                return false;
            float u = asin(clamp(dot(q, s.across), -1, 1)) * BallShape.R / s.HalfWidth(v);
            if (abs(u) > 1)
                return false;
            h = length(s.Point(u, v)) + (s.cut ? 0.1f : 0);
            return true;
        }

        // ---- the best one near the crosshair -------------------------------------------------------------------------------------------------
        /// <summary>The straps around the player. Their number is small, so the rest of the search can afford to look closely.</summary>
        void Around(float3 eye, float reach)
        {
            closeN = 0;
            foreach (var s in Ball.I.straps.All)
            {
                if (!s.on || s.grow < 0.7f)
                    continue;
                var far = reach + s.len * 0.5f + 0.3f;
                if (distancesq(s.at * 8.9f, eye) < far * far && closeN < close.Length)
                    close[closeN++] = s;
            }
        }

        /// <summary>How far from the crosshair a strap may be: the closer, the farther.</summary>
        static float Cone(float dist, float reach) => Mathf.Lerp(44, 24, (dist - 1) / (reach - 1));

        /// <summary>The best strap for one of the buttons: near the crosshair, within reach and in plain view. One that is begun wins over a new one, and the one of the last frame over both.</summary>
        Hit Best(float3 eye, float3 look, bool cut, Strap last, bool outside)
        {
            if (!outside || lengthsq(eye) > 225)
                return default;
            float reach = cut ? E.PullReach : Reach;
            if (closeN < 0)
                Around(eye, Mathf.Max(Reach, E.PullReach));
            for (int i = 0; i < closeN; i++)
            {
                rough[i] = 99;
                if (close[i].cut != cut)
                    continue;
                Nearest(close[i], eye, look, out var v, out var u);
                var p = close[i].Point(u, v);
                rough[i] = Worth(close[i], Away(p, eye, look), distance(p, eye), reach, last);
            }
            Hit best = default;
            float top = 1;
            for (int tries = 0; tries < 7; tries++)
            {
                int k = -1;
                float r = top;
                for (int i = 0; i < closeN; i++)
                    if (rough[i] < r)
                    {
                        r = rough[i];
                        k = i;
                    }
                if (k < 0)
                    break;
                rough[k] = 99;
                if (!Plain(close[k], eye, look, reach + Grace(close[k], last), out var g))
                    continue;
                var w = Worth(g.s, g.away, g.dist, reach, last);
                if (w >= top || Physics.Linecast(P.Eye, Vector3.Lerp(g.at, P.Eye, 0.06f), 1 << Layers.Solid, QueryTriggerInteraction.Ignore))
                    continue;
                top = w;
                best = g;
            }
            return best;
        }

        /// <summary>Below 1: good enough to be the target. The smaller the better.</summary>
        float Worth(Strap s, float away, float dist, float reach, Strap last)
        {
            if (dist > reach + Grace(s, last))
                return 9;
            var k = away / Cone(dist, reach);
            if (k > (s == last ? 1.2f : 1))
                return 9;
            return k * 0.7f + dist / reach * 0.25f - (s.begun && !s.cut ? 0.35f : 0) - (s == last ? 0.22f : 0);
        }

        static float Away(float3 p, float3 eye, float3 look)
        {
            var d = p - eye;
            return degrees(atan2(length(cross(d, look)), dot(d, look)));
        }

        /// <summary>Where on a strap the line of sight comes closest, whatever may lie on top of it.</summary>
        static void Nearest(Strap s, float3 eye, float3 look, out float v, out float u)
        {
            float b = dot(eye, look),
                disc = b * b - lengthsq(eye) + 79.2f;
            var q = normalize(eye + look * max(0, -b - (disc > 0 ? sqrt(disc) : 0)));
            v = clamp(Straps.Along(s, q), -0.85f, 0.85f);
            u = clamp(Side(s, q, v), -0.8f, 0.8f);
            float best = Away(s.Point(u, v), eye, look),
                dv = 0.25f,
                du = 0.4f;
            for (int i = 0; i < 5; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    float tv = clamp(
                            v
                                + (
                                    k == 0 ? dv
                                    : k == 1 ? -dv
                                    : 0
                                ),
                            -0.85f,
                            0.85f
                        ),
                        tu = clamp(
                            u
                                + (
                                    k == 2 ? du
                                    : k == 3 ? -du
                                    : 0
                                ),
                            -0.8f,
                            0.8f
                        ),
                        a = Away(s.Point(tu, tv), eye, look);
                    if (a >= best)
                        continue;
                    best = a;
                    v = tv;
                    u = tu;
                }
                dv *= 0.55f;
                du *= 0.55f;
            }
        }

        /// <summary>The place on a strap that is nearest to the crosshair, within reach and not covered by the wool or by other straps.</summary>
        bool Plain(Strap s, float3 eye, float3 look, float reach, out Hit g)
        {
            g = default;
            Nearest(s, eye, look, out var v0, out var u0);
            float best = 999;
            for (int i = 0; i < 9; i++)
            for (int k = 0; k < 3; k++)
            {
                float v = v0 + (i + 1) / 2 * (i % 2 == 0 ? 0.2f : -0.2f),
                    u = k == 0 ? u0
                    : k == 1 ? clamp(-u0, -0.5f, 0.5f)
                    : 0;
                if (abs(v) > 0.86f)
                    continue;
                var p = s.Point(u, v);
                float d = distance(p, eye),
                    a = Away(p, eye, look);
                if (a >= best || d > reach || !Open(s, p, eye))
                    continue;
                best = a;
                g = new Hit
                {
                    s = s,
                    at = (Vector3)p + Ball.Centre,
                    outward = normalize(p),
                    dist = d,
                    away = a,
                };
            }
            return g.s != null;
        }

        /// <summary>Can this point of a strap be seen from there? It faces the eye, and neither wool nor another strap lies on it. Loose ones stick out, they can be seen even where the ball bends away.</summary>
        bool Open(Strap s, float3 p, float3 eye)
        {
            var n = normalize(p);
            if (dot(eye - p, n) < (s.cut ? -0.3f : 0.05f) * distance(eye, p) || Ball.I.field.At(p + n * 0.05f) > 0)
                return false;
            if (s.cut)
                return true;
            var h = length(p) + 0.02f;
            for (int i = 0; i < closeN; i++)
                if (close[i] != s && dot(n, close[i].at) > 0.955f && Height(close[i], n, out var o) && o > h)
                    return false;
            return true;
        }

        /// <summary>The same strap as before, as long as it is within so many degrees of the crosshair.</summary>
        bool Follow(Strap s, float3 eye, float3 look, float most, out Hit g, float slop = Slop)
        {
            if (HasSeen && Seen.strap == s && Seen.dist < Reach + slop)
            {
                g = Under(s);
                return true;
            }
            if (closeN < 0)
                Around(eye, Mathf.Max(Reach, E.PullReach));
            return Plain(s, eye, look, Reach + slop, out g) && g.away < most;
        }

        // ---- the one to go for next ------------------------------------------------------------------------------------------------------------
        /// <summary>Where a person stands to work on the ball: so far from its axis.</summary>
        const float Stand = 7.55f;
        Strap goal;
        Vector3 goalAt,
            pulledAt;
        float goalWait,
            vain;
        readonly float[] barred = new float[Straps.Count];

        void Aside()
        {
            if (Next == null && goal == null)
                return;
            Next = goal = null;
            goalWait = 0;
        }

        /// <summary>No target: a few times a second, finds the strap to walk to and keeps it until it is reached or gone.</summary>
        void Ahead(float dt)
        {
            if (!Guide.I || !Guide.I.WantsStraps || dt < 0)
            {
                Aside();
                return;
            }
            if ((goalWait -= dt) > 0 && goal is { on: true })
                return;
            goalWait = 0.3f;
            if (goal != null && (goalAt - P.Eye).sqrMagnitude < 8 && (vain += 0.3f) > 2)
                barred[goal.id] = Time.time + 20; // in front of it and still no target: something is in the way
            float3 eye = P.Eye - Ball.Centre;
            Strap best = null;
            Vector3 at = default;
            float bc = 1e9f,
                old = 1e9f;
            foreach (var s in Ball.I.straps.All)
            {
                if (!s.on || s.grow < 0.95f || barred[s.id] > Time.time)
                    continue;
                var c = Cost(s, eye, out var p);
                if (s == goal)
                {
                    old = c;
                    goalAt = p;
                }
                if (c < bc)
                {
                    bc = c;
                    best = s;
                    at = p;
                }
            }
            if (goal != null && old < bc + 5 && old < 1e8f)
                best = goal;
            else if (best != null && !P.BootsOn && !Free(at))
            {
                barred[best.id] = Time.time + 20;
                best = null;
                goalWait = 0;
            }
            else if (best != null)
                goalAt = at;
            if (best != goal)
                vain = 0;
            goal = Next = best;
            NextAt = goalAt;
        }

        /// <summary>About how many metres of walking and looking a strap is away. Huge: not reachable at all.</summary>
        float Cost(Strap s, float3 eye, out Vector3 at)
        {
            at = default;
            var mid = s.at * 8.9f;
            float best = 1e9f;
            if (!P.BootsOn && mid.y + Ball.Centre.y > 6)
                return best;
            for (int i = 0; i < 5; i++)
            {
                float v = (i + 1) / 2 * (i % 2 == 0 ? 0.28f : -0.28f);
                var p = s.Point(0, v);
                float y = p.y + Ball.Centre.y,
                    rho = length(p.xz),
                    walk;
                if (P.BootsOn)
                    walk = distance(p, eye);
                else
                {
                    float up = y - Player.Height,
                        away = max(0, Stand - rho),
                        need = s.cut ? E.PullReach - 0.4f : Reach - 0.4f;
                    if (y < 0.5f || up * up + away * away > need * need)
                        continue;
                    var d0 = float2(Stand - rho, Player.Height - y); // from where they will stand, does it face them?
                    if (dot(d0, float2(rho, p.y)) < length(d0) * length(p) * 0.15f)
                        continue;
                    var turn = acos(clamp(dot(normalizesafe(eye.xz), p.xz / rho), -1, 1));
                    walk = turn * Stand + abs(length(eye.xz) - Stand) * 0.3f + abs(y - 1.9f) * 0.9f;
                }
                if (walk > best + 3)
                    continue;
                var d = p - eye;
                float3 f = P.Forward;
                var side = degrees(acos(clamp(dot(normalizesafe(d - (float3)P.Up * dot(d, P.Up)), f), -1, 1)));
                walk += side / 45 + (side > 95 ? 3 : 0) - (s.cut || s.begun ? 4 : 0);
                if (lengthsq((float3)(pulledAt - Ball.Centre) - p) < 7)
                    walk -= 1;
                if (walk >= best || !s.cut && (Ball.I.field.At(p * 1.006f) > 0 || Top(normalize(p), out _) != s))
                    continue;
                best = walk;
                at = (Vector3)p + Ball.Centre;
            }
            return best;
        }

        /// <summary>Can somebody stand in front of it, and see it from there?</summary>
        static bool Free(Vector3 at)
        {
            var d = new Vector3(at.x, 0, at.z).normalized * (Stand + 0.1f);
            const int solid = 1 << Layers.Solid;
            return !Physics.CheckCapsule(d + Vector3.up * 0.7f, d + Vector3.up * 1.3f, 0.3f, solid, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(d + Vector3.up * Player.Height, Vector3.Lerp(at, d, 0.1f), solid, QueryTriggerInteraction.Ignore);
        }
    }
}
