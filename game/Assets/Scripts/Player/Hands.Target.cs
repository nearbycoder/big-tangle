using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace BigTangle
{
    /// <summary>
    /// Which strap the next press works on. Everything that helps the player find it (the marks on the ball, the crosshair, the words, the list, Dot, the shears, the touch
    /// buttons) asks here, after this has run, so all of them say the same in the same frame. The rules:
    /// There is one target. A loose strap comes first; whoever has pulled a few may go for another one by looking straight at it. The target stays what it is until it is gone,
    /// far off, or until the crosshair has moved onto something else and rested there for a moment, or looks straight at another strap for longer. The very first strap, the one that Dot talks about, stays even then, until it is off
    /// or the player has turned his back on it. After a pull there is none for a blink, until the strap that comes off has left its place. Somebody with a full basket has an errand: then nothing is marked until the shears are used.
    /// </summary>
    public sealed partial class Hands
    {
        /// <summary>What every sign says at the moment.</summary>
        public enum Sign
        {
            None,
            Snip,
            Pull,
        }

        public Sign Says =>
            Target == null ? Sign.None
            : Target.cut ? Sign.Pull
            : Sign.Snip;

        /// <summary>The strap the next press works on, or null: a whole one gets snipped (left), a cut one comes off (right).</summary>
        public Strap Target { get; private set; }

        /// <summary>Where on it the shears bite or the hand grabs, in the world, and which way is out of the ball there.</summary>
        public Vector3 TargetAt { get; private set; }
        public Vector3 TargetOut { get; private set; }

        /// <summary>How far the target is from the crosshair, in degrees. 0: exactly under it.</summary>
        public float TargetAway { get; private set; }

        /// <summary>The two edges of the target beside that place, as far as they face the player and nothing lies over them: its sign stays between them.</summary>
        public void Edges(out Vector3 one, out Vector3 other)
        {
            if (closeN < 0)
                Around(P.Eye - Ball.Centre, Mathf.Max(Reach, E.PullReach));
            float v = Ball.I.straps.TargetV;
            one = Edge(Target, v, -1);
            other = Edge(Target, v, 1);
        }

        Vector3 Edge(Strap s, float v, int side)
        {
            float3 eye = P.Eye - Ball.Centre,
                p = default;
            for (int i = 0; i < 10; i++)
            {
                p = s.Point(side * (0.95f - i * 0.1f), v);
                if (Open(s, p, eye))
                    break;
            }
            return (Vector3)p + Ball.Centre;
        }

        /// <summary>The whole strap that the left button would snip now, or null.</summary>
        public Strap Whole => Target is { cut: false } ? Target : null;

        /// <summary>The loose strap that the right button would pull, or null. It may be in reach although the target is another one.</summary>
        public Strap Slack => slack.s;

        /// <summary>Somebody who has not pulled this many straps yet gets no second one to cut before the loose one is off.</summary>
        public const int Lessons = 3;
        bool Learning => S.stats.straps < Lessons;

        /// <summary>Goes up by one whenever the left button was pressed although a loose strap wants to be pulled. The signs jump then.</summary>
        public int Nudges { get; private set; }

        /// <summary>A strap is just leaving its place: there is no target for a blink.</summary>
        public bool Clearing => clearing > 0;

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

        // ---- the target -------------------------------------------------------------------------------------------------------------------
        const float Moved = 7, // degrees: so far the crosshair has to go before it means another strap
            Passed = 25, // on the way: so far the target has to be behind
            Dwell = 0.12f, // seconds it has to rest there
            Sure = 34, // degrees: within these the target stays
            Beside = 16, // the crosshair looks straight at another strap, and the target is as far off as this:
            Stare = 0.7f; // somebody who stands still like that for so long means the one he looks at

        /// <summary>What the crosshair is on instead of the target, and for how long. Yarn to dig counts too.</summary>
        Strap rival;
        float rivalFor,
            lapse, // how long nobody has looked at the whole target while a loose one is waiting
            clearing,
            turning; // degrees per second
        static readonly Strap Yarn = new() { id = -1, on = false };

        /// <summary>Where on the ball the crosshair was when the target was chosen, or the last time it was on it.</summary>
        Vector3 restAt,
            lookWas;

        /// <summary>The place on the whole target, across and along, and how much of a jump is still to be made up for.</summary>
        float2 uv,
            uvWas,
            slip;
        Strap uvOf;
        static readonly Unity.Profiling.ProfilerMarker Picking = new("Choose");

        /// <summary>Picks the target anew. dt below 0: the hands are busy, nothing is picked.</summary>
        void Choose(float dt)
        {
            using var cost = Picking.Auto();
            if (!Controls.Cut)
                spent = false;
            keen = Controls.Cut ? Keen : Mathf.Max(0, keen - Mathf.Max(0, dt)); // dt is below 0 while the hands are busy
            bool busy = dt < 0 || Carrying || Cocoon.I && Cocoon.I.Hush;
            AtPrey = Digging = HasSeen = false;
            if (busy)
            {
                whole = slack = default;
                rival = null;
                again = false;
                if (dt >= 0)
                    biting = pausing = null;
                else if (Target != null)
                    pausing = Target; // a bite that has begun goes on after the pause, on the same strap
                Publish(null, default, -1);
                return;
            }
            float3 eye = P.Eye - Ball.Centre,
                look = P.Look;
            bool outside = length(eye) > Outside;
            clearing -= dt;
            turning = dt > 0 ? Vector3.Angle(lookWas, P.Look) / dt : 0;
            lookWas = P.Look;
            See(eye, look, outside);
            var prey = Hittables.Aim(P.Eye, P.Look, Reach);
            AtPrey = prey != null && Before(prey);
            closeN = -1;
            Lesson(dt);

            // what the crosshair is on, and whether that is meant
            var mine = (Target ?? pausing) is { on: true } held ? held : null;
            pausing = null;
            bool near = HasSeen && Seen.dist < (Seen.strap is { cut: true } ? E.PullReach : Reach) + (Seen.strap != null && Seen.strap == mine ? Slop : 0),
                wool = near && Seen.strap == null && Missing(Seen.mat) == null,
                silk = HasSeen && Seen.dist < E.PullReach && Seen.strap == null && Seen.mat == Mat.Silk;
            var other =
                wool ? Yarn
                : near && Seen.strap != mine && (only == null || Seen.strap == only) ? Seen.strap
                : null;
            bool walks = P.Velocity.sqrMagnitude > 0.25f, // things pass under the crosshair then, that does not mean much
                sweeps = other == Yarn && biting == null && Controls.Cut && !Controls.CutDown && mine is not ({ cut: true } or { begun: true }), // with a rake, past the straps
                moved = sweeps || (walks && mine != null ? Vector3.Angle(TargetAt - P.Eye, P.Look) > Passed : Vector3.Angle(restAt - P.Eye, P.Look) > Moved),
                rests = other != null && other == rival && turning < 80;
            rivalFor = rests ? rivalFor + dt : 0;
            rival = other;
            bool eager = gaveWait <= 0 || moved && !Learning, // a click too many for the last strap, or already one for the next?
                stares =
                    !walks
                    && mine is { cut: false, begun: false }
                    && other is { cut: false }
                    && rivalFor > Stare
                    && Vector3.Angle(TargetAt - P.Eye, P.Look) > Beside,
                asks = Controls.CutDown && eager && !Learning, // pressed right on another one: that one is meant
                goes = other != null && (sweeps || stares || moved && (rivalFor > Dwell || Controls.CutDown && eager) || asks && mine is { cut: true });

            // the loose one
            if (silk)
                slack = default;
            else if (goes && other.cut && Handhold(other, eye, look, out var other2))
                slack = other2;
            else
            { // the one that has just given way is the one to pull, wherever it swings
                var loose = mine is { cut: true } ? mine : slack.s;
                if (loose is not { on: true, cut: true } || !Handhold(loose, eye, look, out slack) || slack.away > (Learning ? Sight : 42))
                    slack = Best(eye, look, true, outside);
            }
            bool dug = digs;
            bool first = slack.s != null && (Learning || !moved && !(goes && asks)); // it comes first

            // the whole one
            Hit same;
            if (swing >= 0 && !struck && biting is { on: true, cut: false } && Follow(biting, eye, look, 50, out same, 0.8f))
                whole = same;
            else if (AtPrey || Special != "auto")
                whole = default;
            else if (keen <= 0 && Guide.I && Guide.I.Errand && mine is not { cut: false, begun: true })
            {
                whole = default;
                Digging = wool;
            }
            else if (goes && !first && !other.cut)
            {
                Digging = other == Yarn;
                whole = Digging ? default : Under(other);
            }
            else if (mine is { cut: false } && Keep(mine, eye, look, out same))
            { // with a loose one in reach somebody has to look at it
                lapse = slack.s == null || Controls.CutDown || Seen.strap == mine && near || Controls.Cut && mine.begun ? 0 : lapse + dt;
                whole = lapse > (mine.begun ? 0.6f : Dwell) ? default : same;
            }
            else if (mine != null && mine == slack.s || first || spent)
            {
                whole = default;
                Digging = wool && !first && spent;
            }
            else
                whole = Anew(eye, look, outside, near, wool, dug);

            bool pull = slack.s != null && whole.s == null && !Digging || slack.s != null && Controls.Take;
            if (Controls.Take && pull)
                Digging = false;
            if (pull)
                whole = default;
            var g = pull ? slack : whole;
            if (g.s != null && !g.s.cut)
                g = whole = Settle(AtCut(g, eye, look), eye, look, dt);
            if (g.s != null && (walks || g.s != mine || HasSeen && Seen.strap == g.s))
                restAt = P.Eye + P.Look * (HasSeen ? Seen.dist : 2);
            digs = Digging;
            Publish(g.s, g, dt);
        }

        bool digs; // in the last frame

        /// <summary>The target when the game was paused.</summary>
        Strap pausing;

        /// <summary>So long after the shears were used somebody still wants to cut, whatever the list says.</summary>
        const float Keen = 2.5f;
        float keen;

        // ---- the first strap -----------------------------------------------------------------------------------------------------------------
        /// <summary>Degrees from the crosshair: farther off a thing is out of the picture.</summary>
        const float Sight = 56;

        /// <summary>The strap of the first lesson, from the first mark until it is off, or null.</summary>
        Strap only;
        float strayed; // how long the player has been looking somewhere else

        /// <summary>Holds on to the strap that was marked first, as long as nobody has pulled one and the player does not turn away from it.</summary>
        void Lesson(float dt)
        {
            if (S.stats.straps > 0 || P.BootsOn || !Guide.I || !Guide.I.WantsStraps)
            {
                only = null;
                return;
            }
            if (only is not { on: true })
            {
                only = Target ?? Next;
                strayed = 0;
            }
            if (only == null)
                return;
            var at =
                only == Target ? TargetAt
                : only == goal ? goalAt
                : (Vector3)(only.at * 8.9f) + Ball.Centre;
            bool there = new Vector2(P.Eye.x, P.Eye.z).magnitude < Stand + 1,
                lost = only != Target || !only.begun && !only.cut && !InPicture(at), // what is marked cannot be seen, and something else is looked at
                elsewhere = lost && HasSeen && Seen.dist < Reach && Seen.strap is { cut: false } other && other != only,
                asked = !there && elsewhere && only != Target && Controls.CutDown; // not at the mark yet, but somebody snips what is in reach here
            elsewhere &= there;
            strayed =
                asked || there && (at - P.Eye).sqrMagnitude > 49 ? 9 // or it is round the corner
                : elsewhere || Vector3.Angle(at - P.Eye, P.Look) > Sight ? strayed + dt
                : 0;
            if (strayed < 1.2f && barred[only.id] <= Time.time)
                return;
            if (goal == only)
                Next = goal = null;
            only = null;
        }

        static bool InPicture(Vector3 world) => HudFrame.Project(world, out var p) && p.x > 0 && p.x < HudFrame.W && p.y > 0 && p.y < HudFrame.H;

        /// <summary>There is no target, or it is lost: the one the player was walking to, the one in the crosshair, or the best one around it.</summary>
        Hit Anew(float3 eye, float3 look, bool outside, bool near, bool wool, bool dug)
        {
            if (clearing > 0)
                return default;
            Hit g = default;
            if (!wool && only != null)
                return Follow(only, eye, look, Sight, out g, 1.4f) && g.dist < Reach ? g : default;
            if (!wool && Next is { on: true, cut: false } && Follow(Next, eye, look, Sure, out g, 1.4f) && !(g.dist > Reach && Controls.CutDown))
                return g.dist < Reach ? g : default; // that one, in a moment
            var way = NextAt - P.Eye;
            if (
                !wool
                && Next != null
                && !Controls.CutDown
                && way.magnitude > Reach
                && Vector3.Dot(P.Velocity, way.normalized) > 1
                && Vector3.Angle(way, P.Look) < Sure
            )
                return default; // still walking towards it
            Digging = wool;
            if (wool || Controls.Cut && !Controls.CutDown && E.Tier("rake") > 0 && !(near && Seen.strap is { cut: false }))
                return default; // sweeping with a rake does not stray into the twine
            if (near && Seen.strap is { cut: false } w)
                return dug && rivalFor < Dwell && !Controls.Cut ? default : Under(w); // at the edge of a hole
            if (turning > 100 && !Controls.CutDown)
                return default; // the head is on its way somewhere
            g = Best(eye, look, false, outside);
            return !near && HasSeen && Seen.strap != null && g.away > 14 ? default : g; // still on the way to the one in the crosshair
        }

        /// <summary>The target of the last frame, where it was marked, as long as the player can see and reach that.</summary>
        bool Keep(Strap s, float3 eye, float3 look, out Hit g)
        {
            g = default;
            if (s.grow < 0.6f)
                return false;
            if (HasSeen && Seen.strap == s && Seen.dist < Reach + Slop)
            {
                g = Under(s);
                return true;
            }
            bool pressed = Controls.CutDown; // what was marked in that moment is what gets cut, even at the edge
            float most = s == only ? Sight
                : s.begun || pressed ? 50
                : Sure,
                slop = pressed ? 0.8f : Slop;
            if (s == uvOf)
            {
                var p = s.Point(uvWas.x, uvWas.y);
                float d = distance(p, eye),
                    a = Away(p, eye, look);
                if (closeN < 0)
                    Around(eye, Mathf.Max(Reach, E.PullReach));
                if (d < Reach + slop && a < most && Open(s, p, eye))
                {
                    g = At(s, p, eye, look);
                    return true;
                }
            }
            return Follow(s, eye, look, most, out g, slop);
        }

        static Hit At(Strap s, float3 p, float3 eye, float3 look) =>
            new()
            {
                s = s,
                at = (Vector3)p + Ball.Centre,
                outward = normalize(p),
                dist = distance(p, eye),
                away = Away(p, eye, look),
            };

        /// <summary>The mark goes along with the eye, but it never jumps along the strap: it runs there.</summary>
        Hit Settle(Hit g, float3 eye, float3 look, float dt)
        {
            float3 p = g.at - Ball.Centre;
            var to = float2(clamp(Straps.Beside(g.s, p), -1, 1), clamp(Straps.Along(g.s, p), -1, 1));
            if (g.s != uvOf)
            {
                uvOf = g.s;
                uv = to;
                slip = 0;
            }
            var jump = uv - to;
            if (length(jump * float2(g.s.wid, g.s.len) * 0.5f) > 0.08f + 4 * dt)
                slip += jump;
            uv = to;
            slip *= exp(-16 * dt);
            if (lengthsq(slip) < 1e-5f)
                slip = 0;
            uvWas = to + slip;
            return lengthsq(slip) == 0 ? g : At(g.s, g.s.Point(uvWas.x, uvWas.y), eye, look);
        }

        /// <summary>Where a hand gets hold of a loose strap: in the middle of one of the halves as it hangs, where one begins to lie on the ball, or a bit farther back. Never in the gap, and rather on the long half than on a stump.</summary>
        bool Handhold(Strap s, float3 eye, float3 look, out Hit g)
        {
            g = default;
            if (!s.on || !s.cut || s.grow < 0.6f)
                return false;
            int at = 0;
            float best = 999,
                most = E.PullReach + (s == Target ? 1.7f : 1.2f); // what the shears could reach the hand can pull, and its loose ends hang towards the player
            for (int k = 0; k < 8; k++)
            {
                float3 p;
                float less = 0;
                if (k < 2)
                {
                    p = Ball.I.straps.Middle(s, k * 2 - 1, out var hangs);
                    less = 16 * saturate(1 - hangs);
                }
                else
                {
                    int h = k % 2 * 2 - 1;
                    float reach = abs(h - s.cutV) * s.len * 0.5f,
                        v = s.cutV + h * lerp(min(1.1f, Hank.Most(s.Lay, h)), reach * 0.85f, (k - 2) / 2 * 0.5f) / (s.len * 0.5f);
                    p = s.Point(0, v, 0.04f);
                }
                var n = normalize(p);
                float d = distance(p, eye);
                if (d > most || k > 1 && (dot(eye - p, n) < -0.35f * d || Ball.I.field.At(p + n * 0.06f) > 0))
                    continue;
                var w = (Vector3)p + Ball.Centre;
                float a = Away(p, eye, look),
                    score = a + (k < 2 ? less : 5 + (k - 2) / 2 * 4) + (s == heldBy && k == heldAt ? -12 : 0) + (Hud.Hides(w) ? 25 : 0) + (InGlove(w) ? 18 : 0);
                if (score >= best)
                    continue;
                best = score;
                at = k;
                g = At(s, p, eye, look);
            }
            if (g.s == null)
                return false;
            heldBy = s;
            heldAt = at;
            return true;
        }

        Strap heldBy;
        int heldAt; // which of the places below

        /// <summary>Behind the own hand with the shears, nobody sees a sign there.</summary>
        static bool InGlove(Vector3 world) =>
            !HudFrame.Touch && HudFrame.Project(world, out var p) && p.x > HudFrame.W * 0.5f && p.x < HudFrame.W * 0.85f && p.y > HudFrame.H * 0.7f;

        /// <summary>In the lower left corner the basket comes up after a pull.</summary>
        static bool BehindTub(Vector3 world) => HudFrame.Project(world, out var p) && p.x < HudFrame.W * 0.5f && p.y > HudFrame.H * 0.68f;

        /// <summary>The basket is there, or on its way.</summary>
        bool Awaited => E.BasketCount < E.BasketSize && (Catching || inAir > 0 || Ball.I.Winding > 0);

        /// <summary>Tells the world. What is published here is what Strike and Taking work on.</summary>
        void Publish(Strap s, in Hit g, float dt)
        {
            var last = Target;
            Target = s;
            TargetAway = s != null ? g.away : 0;
            if (s != null)
            {
                TargetAt = g.at;
                TargetOut = g.outward;
            }
            if (s == null)
                Ahead(dt, last);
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
            return At(g.s, p, eye, look);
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

        /// <summary>The best strap for one of the buttons: near the crosshair, within reach and in plain view. One that is begun wins over a new one, and nobody wants one behind a panel.</summary>
        Hit Best(float3 eye, float3 look, bool cut, bool outside)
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
                rough[i] = Worth(close[i], Away(p, eye, look), distance(p, eye), reach);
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
                if (!Plain(close[k], eye, look, reach, out var g))
                    continue;
                var w = Worth(g.s, g.away, g.dist, reach) + (Hud.Hides(g.at) ? 0.45f : 0) + (!cut && Awaited && BehindTub(g.at) ? 0.4f : 0);
                if (w >= top || Physics.Linecast(P.Eye, Vector3.Lerp(g.at, P.Eye, 0.06f), 1 << Layers.Solid, QueryTriggerInteraction.Ignore))
                    continue;
                top = w;
                best = g;
            }
            return cut && best.s != null && Handhold(best.s, eye, look, out var hold) ? hold : best;
        }

        /// <summary>Below 1: good enough to be the target. The smaller the better.</summary>
        static float Worth(Strap s, float away, float dist, float reach)
        {
            if (dist > reach)
                return 9;
            var k = away / Cone(dist, reach);
            return k > 1 ? 9 : k * 0.7f + dist / reach * 0.25f - (s.begun && !s.cut ? 0.35f : 0);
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
        bool stale; // it was the target just now, nobody has looked yet whether it is the best one to go to
        Vector3 goalAt,
            pulledAt;
        float goalWait,
            vain;
        readonly float[] barred = new float[Straps.Count];

        /// <summary>The search goes through all straps, a few in every frame, and remembers the ones that are closest. Only those are looked at carefully, one in a frame.</summary>
        const int Short = 10;
        readonly Strap[] list = new Strap[Short];
        readonly float[] price = new float[Short];
        int scan,
            listed,
            looked;

        void Aside()
        {
            if (Next == null && goal == null && scan == 0)
                return;
            Next = goal = null;
            goalWait = 0;
            scan = listed = looked = 0;
        }

        /// <summary>
        /// No target: looks for the strap to walk to and keeps it until it is reached or gone, or until the player clearly goes somewhere else. last: what was the target
        /// until now. Whoever steps back from it is shown the way to it, at once.
        /// </summary>
        void Ahead(float dt, Strap last)
        {
            if (!Guide.I || !Guide.I.WantsStraps || dt < 0)
            {
                Aside();
                return;
            }
            if (goal is { on: false })
            {
                Next = goal = null;
                goalWait = 0;
            }
            if (goal == null && (only ?? last) is { on: true } back && barred[back.id] <= Time.time)
            {
                goalAt = back == last ? TargetAt : (Vector3)(back.at * 8.9f) + Ball.Centre;
                goal = back;
                stale = true;
                vain = 0;
                goalWait = 0.3f;
            }
            if ((goalWait -= dt) <= 0)
                Search(P.Eye - Ball.Centre, dt);
            Next = clearing > 0 ? null : goal;
            NextAt = goalAt;
        }

        /// <summary>One more step of the search for a better goal, a bigger one when there are few pictures a second.</summary>
        void Search(float3 eye, float dt)
        {
            var from = Arrival(eye);
            var all = Ball.I.straps.All;
            if (scan < all.Count)
            {
                for (int n = (int)((goal == null ? 90 : 25) * clamp(dt * 60, 1, 4)); n > 0 && scan < all.Count; n--)
                {
                    var s = all[scan++];
                    if (s.on && s.grow > 0.95f && barred[s.id] <= Time.time)
                        Enlist(s, Cost(s, eye, from, false, out _));
                }
                return;
            }
            Strap best = null;
            Vector3 at = default;
            float cost = 1e9f;
            if (looked < listed)
            {
                best = list[looked++];
                cost = Cost(best, eye, from, true, out at);
                if (cost > 1e8f || cost > price[looked - 1] + 2 && looked < listed)
                    return; // covered: the next one, in the next frame
                if (best != goal && !P.BootsOn && !Free(at))
                {
                    barred[best.id] = Time.time + 20;
                    return;
                }
            }
            scan = listed = looked = 0;
            goalWait = 0.15f;
            if (goal != null && (goalAt - P.Eye).sqrMagnitude < 8 && (vain += 0.3f) > 2)
                barred[goal.id] = Time.time + 20; // in front of it and still no target: something is in the way
            var old = goal == null || barred[goal.id] > Time.time ? 1e9f : Cost(goal, eye, from, true, out var still);
            if (
                goal == null
                || old > 1e8f
                || best != null
                    && best != goal
                    && cost
                        + (
                            goal == only ? 12
                            : stale ? 1
                            : 5
                        )
                        < old
            )
            {
                stale = false;
                vain = 0;
                goal = best;
                goalAt = at;
            }
        }

        /// <summary>Puts a strap on the short list, the closest ones first.</summary>
        void Enlist(Strap s, float cost)
        {
            if (cost > 1e8f || listed == Short && cost >= price[Short - 1])
                return;
            int i = listed < Short ? listed++ : Short - 1;
            for (; i > 0 && price[i - 1] > cost; i--)
            {
                price[i] = price[i - 1];
                list[i] = list[i - 1];
            }
            price[i] = cost;
            list[i] = s;
        }

        /// <summary>Where the eye will be if the player just walks on until the ball is there. Looking elsewhere: where it is.</summary>
        float3 Arrival(float3 eye)
        {
            float3 f = P.Forward;
            float b = dot(eye.xz, f.xz),
                c = lengthsq(eye.xz) - Stand * Stand,
                disc = b * b - c;
            return P.BootsOn || c <= 0 || b >= 0 || disc <= 0 ? eye : eye + float3(f.x, 0, f.z) * (-b - sqrt(disc));
        }

        /// <summary>
        /// About how many metres of walking and looking a strap is away. Huge: not reachable at all. from: where the player gets to without turning, so the strap that will
        /// be in the crosshair there costs the least. careful: only places that can be seen.
        /// </summary>
        float Cost(Strap s, float3 eye, float3 from, bool careful, out Vector3 at)
        {
            at = default;
            var mid = s.at * 8.9f;
            float best = 1e9f,
                extra = -(s.cut || s.begun ? 4 : 0);
            if (!P.BootsOn && mid.y + Ball.Centre.y > 6)
                return best;
            float3 look = P.Look;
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
                    var turn = acos(clamp(dot(normalizesafe(from.xz), p.xz / rho), -1, 1));
                    walk = turn * Stand + abs(length(from.xz) - Stand) * 0.3f + abs(y - 1.9f) * 0.6f;
                }
                var off = Away(p, from, look);
                walk += off / 9 + (off > 45 ? 2 : 0) + (off > 95 ? 3 : 0) + extra; // rather one that is in the picture
                if (lengthsq((float3)(pulledAt - Ball.Centre) - p) < 7)
                    walk -= 1;
                if (walk >= best || careful && !s.cut && (Ball.I.field.At(p * 1.006f) > 0 || Top(normalize(p), out _) != s))
                    continue;
                best = walk;
                at = (Vector3)p + Ball.Centre;
            }
            if (careful && best < 1e8f && (Hud.Hides(at) || Awaited && BehindTub(at)))
                best += 2.5f;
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
