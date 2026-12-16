using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>One cat: lives at the Cattery until it gets a job, then on the ball, where "down" is wherever the yarn is. Decides, walks, works, plays, panics and sleeps; CatRig does the acting.</summary>
    public sealed class Cat
    {
        public readonly int id;
        public readonly CatRig rig;
        public string Name => Content.CatNames[id];
        public int Level => level;
        public bool Hired => level > 0;
        public Vector3 At => at;
        public bool OnBall => ball;
        public bool Scared => scared;
        public bool Asleep => rig.asleep;

        /// <summary>The hardest yarn this cat can get its claws into (see MatDef.tool).</summary>
        public int Claws =>
            level >= 5 ? 3
            : level >= 3 ? 2
            : 1;
        static readonly float[] voice = { 1f, 1.16f, 1.05f, 0.94f, 0.86f, 0.68f };
        static readonly Color pink = new(1f, 0.45f, 0.62f);
        readonly Mind mind = new();
        readonly string pet;
        readonly GameObject body;
        Way path;
        IEnumerator next;
        int level;
        bool ball,
            air,
            scared,
            moved,
            told;
        float dt,
            h,
            hWant,
            slope,
            slopeWant,
            feel,
            pace,
            owed,
            cool,
            meow = 3,
            gaze,
            zed,
            tumble,
            whirl;
        Vector3 at,
            up = Vector3.up,
            fwd = Vector3.forward;
        Vector3? stare;
        Vector3 glance,
            aim;
        Strap tug;
        bool keen;

        static Vector3 C => Ball.Centre;
        Vector3 Dir => (at - C).normalized;
        float Size => rig.Size;
        static bool Bedtime => Game.I.Hour >= 20.35f || Game.I.Finale;

        public Cat(int id, Transform parent)
        {
            this.id = id;
            pet = "Pet " + Name;
            rig = new CatRig(id, parent);
            body = rig.root.gameObject;
            level = Game.I.Save.cats[id];
            rig.Wear(level, false);
            meow = Random.Range(4f, 20f);
            Interactable.On(body, new Vector3(0, 0.36f, 0.1f), () => level > 0 && !air && !scared && cool <= 0 ? pet : null, Pet, 2.9f).Size = 0.5f;
            if (level > 0)
                Morning();
            else
                Home();
            rig.root.SetPositionAndRotation(at, Quaternion.LookRotation(fwd, up));
            rig.Tick(0.01f);
        }

        // ---- being a cat ------------------------------------------------------------------------------------------------------------
        /// <summary>time always runs (breathing, blinking), the cat only acts while the player is in charge.</summary>
        public void Tick(float time, bool playing)
        {
            dt = playing ? time : 0;
            moved = false;
            var lv = Game.I.Save.cats[id];
            if (lv != level)
            {
                bool first = level == 0;
                level = lv;
                if (lv == 0)
                {
                    rig.Wear(0, false);
                    Home();
                }
                else
                    New(first ? Hire() : Promote());
            }
            if (playing)
            {
                cool -= dt;
                meow -= dt;
                if (level > 0 && !scared && !rig.asleep)
                    owed = Mathf.Min(owed + Content.CatRate(level) * Game.I.Econ.CatSpeed * dt, 14);
                if (mind.Idle)
                    mind.Do(level > 0 ? Life() : Perch());
                mind.Step();
            }
            if (!moved)
                pace = Mathf.MoveTowards(pace, 0, time * 9);
            if (ball && !air)
                Stick(time);
            else if (!ball && !air && level > 0)
                at.y = Mathf.Lerp(at.y, Way.Floor(at), 1 - Mathf.Exp(-14 * time));
            if (rig.asleep)
                Snore(time);
            Gaze(time);
            rig.pace = pace;
            var q = Quaternion.LookRotation(fwd, up);
            if (tumble != 0 || whirl != 0)
            {
                var mid = up * (0.3f * Size);
                var r = q * Quaternion.Euler(tumble, whirl, 0);
                rig.root.SetPositionAndRotation(at + mid - r * Vector3.up * (0.3f * Size), r);
            }
            else
                rig.root.SetPositionAndRotation(at, q);
            rig.Tick(time);
        }

        /// <summary>Drops what it was doing for something better, as soon as it has landed.</summary>
        void New(IEnumerator plan)
        {
            if (air)
            {
                next = plan;
                return;
            }
            next = null;
            tug = null;
            scared = keen = false;
            stare = null;
            tumble = whirl = 0;
            rig.happy = rig.asleep = false;
            rig.dig = rig.lick = rig.wiggle = rig.puff = 0;
            mind.Do(plan);
        }

        /// <summary>Keeps the paws on the yarn and the belly parallel to it.</summary>
        void Stick(float time)
        {
            var dir = Dir;
            if ((feel -= time) <= 0)
            {
                feel = pace > 0.1f ? 0.04f : 0.16f;
                hWant = Surf.Height(dir);
                var f = 0.24f * Size;
                slopeWant = Mathf.Clamp(
                    (Surf.Height(Surf.Along(dir, Flat(fwd, dir), f, h)) - Surf.Height(Surf.Along(dir, Flat(fwd, dir), -f, h))) / (2 * f),
                    -0.75f,
                    0.75f
                );
            }
            var k = 1 - Mathf.Exp(-13 * time);
            h += (hWant - h) * k;
            slope += (slopeWant - slope) * k;
            up = Vector3.Slerp(up, (dir - Flat(fwd, dir) * slope).normalized, k);
            fwd = Flat(fwd, up);
            at = C + dir * h;
        }

        /// <summary>Two cats never share one place: gives way a little, wherever it is.</summary>
        internal void Nudge(Vector3 away, float metres)
        {
            if (air || level == 0)
                return;
            if (ball)
                at = C + Surf.Along(Dir, Flat(away, Dir), metres, h) * h;
            else if (!Way.Wall(at, Way.Flat(away).normalized, 0.24f, metres))
                at += Way.Flat(away).normalized * metres;
        }

        static Vector3 Flat(Vector3 v, Vector3 n)
        {
            v = Vector3.ProjectOnPlane(v, n);
            if (v.sqrMagnitude < 1e-6f)
                v = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right);
            return v.normalized;
        }

        bool Turn(Vector3 to, float speed)
        {
            to = Vector3.ProjectOnPlane(to, up);
            if (to.sqrMagnitude < 1e-5f)
                return true;
            var a = Vector3.SignedAngle(fwd, to, up);
            fwd = Quaternion.AngleAxis(Mathf.Clamp(a, -speed * dt, speed * dt), up) * fwd;
            return Mathf.Abs(a) < 8;
        }

        void Land(Vector3 dir, float r)
        {
            h = hWant = r;
            at = C + dir * r;
            up = dir;
            fwd = Flat(fwd, up);
            slope = slopeWant = 0;
            ball = true;
        }

        void Gaze(float time)
        {
            if (rig.asleep)
            {
                rig.interest = 0;
                return;
            }
            var eye = Player.I ? Player.I.Eye : at;
            var m = (eye - at).magnitude;
            if ((gaze -= time) <= 0)
            {
                gaze = Random.Range(0.8f, 2.6f);
                keen = Random.value < (level == 0 ? 0.8f : 0.62f);
                glance = at + fwd * 3 + Random.insideUnitSphere * 2.2f + up * 0.5f;
            }
            if (stare.HasValue)
            {
                rig.look = stare.Value;
                rig.interest = 1;
            }
            else if (m < (level == 0 ? 15 : 7.5f) && keen && rig.dig <= 0)
            {
                rig.look = eye;
                rig.interest = 1;
                if (m < 5 && meow <= 0 && level > 0 && !scared)
                {
                    meow = Random.Range(22f, 50f);
                    Meow(0.5f);
                    rig.Nod(0.06f);
                }
            }
            else
            {
                rig.look = glance;
                rig.interest = rig.dig > 0 || pace > 2.5f ? 0.15f : 0.7f;
            }
        }

        void Meow(float volume, float pitch = 1) => Sfx.Play("cat_meow", at, volume, voice[id] * pitch, 0.05f, 0.1f, 28);

        IEnumerator Wait(float s)
        {
            for (; s > 0; s -= dt)
                yield return null;
        }

        // ---- getting around --------------------------------------------------------------------------------------------------------------
        /// <summary>Walks over the ball towards a direction (seen from its centre), jumping over holes and up ledges.</summary>
        IEnumerator Over(Vector3 goal, float speed, float near = 0.2f)
        {
            float look = 0;
            rig.Pose(speed < 0.8f ? CatPose.Prowl : CatPose.Stand);
            for (float left = 16; left > 0 && ball; left -= dt)
            {
                var dir = Dir;
                var far = Vector3.Angle(dir, goal) * Mathf.Deg2Rad * h;
                if (far < near)
                    break;
                var to = Flat(goal - dir, dir);
                if (Player.I)
                {
                    var e = Player.I.Eye - at;
                    var m = e.magnitude;
                    if (m < Room)
                    {
                        if (far < 1.6f && (Player.I.Eye - C - goal * h).sqrMagnitude < Room * Room && m > 1.6f)
                            break;
                        to = Flat(to - Flat(e, dir) * ((Room - m) * 2.2f), dir);
                    }
                }
                bool facing = Turn(to, speed > 3 ? 460 : 300);
                if (facing && (look -= dt) <= 0)
                {
                    look = 0.06f;
                    var here = Surf.Height(dir);
                    var ahead = Surf.Height(Surf.Along(dir, to, 0.5f, h));
                    if (Mathf.Abs(ahead - here) > 0.46f)
                    {
                        yield return Hop(dir, to, far);
                        rig.Pose(CatPose.Stand);
                        continue;
                    }
                }
                pace = Mathf.MoveTowards(pace, speed * Mathf.Clamp01(far * 1.4f + 0.25f) * Mathf.Clamp01(Vector3.Dot(fwd, to) + 0.1f), dt * 9);
                moved = true;
                at = C + Surf.Along(dir, Flat(fwd, dir), pace * dt, h) * h;
                yield return null;
            }
        }

        IEnumerator Hop(Vector3 dir, Vector3 to, float far)
        {
            float best = Mathf.Min(1.3f, far);
            for (float s = 0.8f; s < 3.4f; s += 0.25f)
            {
                if (s > far)
                {
                    best = far;
                    break;
                }
                var a = Surf.Height(Surf.Along(dir, to, s, h));
                if (a > 4.9f && Mathf.Abs(Surf.Height(Surf.Along(dir, to, s + 0.35f, h)) - a) < 0.35f)
                {
                    best = s;
                    break;
                }
            }
            var d = Surf.Along(dir, to, best, h);
            var r = Surf.Height(d);
            yield return Leap(C + d * r, d, true, 0.35f + Mathf.Max(0, r - h) * 0.5f, 0.28f + Mathf.Abs(r - h) * 0.08f + best * 0.05f, 0.12f);
        }

        /// <summary>One jump from here to there, with a crouch before and a landing after. Anything that came up meanwhile starts when the paws are down.</summary>
        IEnumerator Leap(Vector3 to, Vector3 toUp, bool onto, float rise, float time, float wind, float turns = 0, float spins = 0)
        {
            var go = to - at;
            rig.Pose(CatPose.Crouch, 16);
            if (wind > 0.4f)
                rig.wiggle = 1;
            for (var t = 0f; t < wind; t += dt)
            {
                if (Vector3.ProjectOnPlane(go, up).sqrMagnitude > 0.04f)
                    Turn(go, 600);
                yield return null;
            }
            rig.wiggle = 0;
            Vector3 from = at,
                fromUp = up,
                arc = fromUp + toUp;
            if (arc.sqrMagnitude < 0.3f)
                arc = Vector3.ProjectOnPlane(-go, toUp);
            arc.Normalize();
            air = true;
            ball = false;
            pace = 0;
            rig.Pose(CatPose.Fly, 22);
            rig.Kick(-0.22f);
            Sfx.Play("jump", at, 0.28f, 1.5f, 0.1f, 0.05f, 18);
            for (var k = 0f; k < 1; )
            {
                yield return null;
                if (dt <= 0)
                    continue;
                k = Mathf.Min(1, k + dt / time);
                at = Vector3.Lerp(from, to, k) + arc * (4 * rise * k * (1 - k));
                up = Vector3.Slerp(fromUp, toUp, Mathf.SmoothStep(0, 1, k * 1.15f)).normalized;
                var v = go + arc * (4 * rise * (1 - 2 * k));
                var f = Vector3.ProjectOnPlane(v, up);
                fwd = f.sqrMagnitude > 0.02f ? Flat(Vector3.Slerp(fwd, f.normalized, dt * 12), up) : Flat(fwd, up);
                var ease = Mathf.SmoothStep(0, 1, k);
                tumble = 360 * turns * ease;
                whirl = 360 * spins * ease;
            }
            tumble = whirl = 0;
            air = false;
            if (onto)
                Land(Dir, Mathf.Max(3, (at - C).magnitude));
            else
                up = Vector3.up;
            rig.Pose(CatPose.Crouch, 20);
            rig.Kick(0.24f);
            var far = Player.I ? (Player.I.Eye - at).sqrMagnitude : 999;
            if (far < 900)
            {
                Fx.Dust(at, up, onto ? new Color(0.9f, 0.8f, 0.62f) : new Color(0.86f, 0.68f, 0.46f), 4);
                Sfx.Play(onto ? "step_velcro" : "land", at, 0.3f, 1.35f, 0.1f, 0.05f, 18);
            }
            if (next != null)
            {
                var n = next;
                New(n);
                yield break;
            }
            yield return Wait(0.09f);
            rig.Pose(CatPose.Stand);
        }

        IEnumerator Run(Vector3 to, float speed, float near = 0.35f, float limit = 30)
        {
            path.Reset(at);
            rig.Pose(CatPose.Stand);
            for (; limit > 0 && Way.Flat(to - at).magnitude > near; limit -= dt)
            {
                if (dt > 0)
                {
                    var d = path.Go(at, to, 0.26f, 5.1f, dt);
                    Turn(d, speed > 3 ? 540 : 340);
                    pace = Mathf.MoveTowards(pace, speed * Mathf.Clamp(Vector3.Dot(fwd, d), 0.12f, 1), dt * 10);
                    moved = true;
                    var step = pace * dt;
                    if (!Way.Wall(at, fwd, 0.24f, step))
                        at += fwd * step;
                    else
                    {
                        pace *= 0.6f;
                        fwd = Quaternion.AngleAxis(200 * dt, Vector3.up) * fwd;
                    }
                }
                if (path.Stuck >= 4)
                {
                    var d = Way.Flat(to - at);
                    var a = at + Vector3.ClampMagnitude(d, 2.8f);
                    a.y = 0;
                    yield return Leap(a, Vector3.up, false, 1.5f, 0.65f, 0.3f);
                    path.Reset(at);
                    rig.Pose(CatPose.Stand);
                } // a cat does not go round everything
                yield return null;
            }
        }

        /// <summary>From anywhere on the ground onto the belly of the ball: trot up to it, wiggle, jump.</summary>
        IEnumerator ToBall()
        {
            if (ball)
                yield break;
            if (at.y > 0.7f)
                yield return Down(at + fwd * 1.5f);
            var a = Way.Flat(at);
            a = Quaternion.AngleAxis(Random.Range(-28f, 28f), Vector3.up) * (a.sqrMagnitude < 1 ? Vector3.back : a.normalized);
            for (int i = 0; i < 8 && !Way.Clear(a * 7.5f, 0.3f); i++)
                a = Quaternion.AngleAxis(24, Vector3.up) * a;
            yield return Run(a * 7.5f, 2.5f, 0.5f);
            a = Way.Flat(at).normalized;
            var dir = (a * 0.70f + Vector3.down * 0.714f).normalized;
            stare = C + dir * 9;
            yield return Wait(0.15f);
            yield return Leap(C + dir * Surf.Height(dir), dir, true, 0.7f, 0.5f, 0.62f);
            stare = null;
        }

        /// <summary>Jumps to the ground, somewhere free near a point.</summary>
        IEnumerator Down(Vector3 near)
        {
            near.y = 0;
            if (near.magnitude < 5.4f)
                near = (near.sqrMagnitude < 0.1f ? Vector3.back : near.normalized) * 5.6f;
            for (int i = 1; i < 9 && !Way.Clear(near, 0.28f); i++)
                near = Quaternion.AngleAxis(i % 2 == 0 ? i * 7 : -i * 7, Vector3.up) * near * 1.02f;
            yield return Leap(near, Vector3.up, false, 0.5f, 0.34f + Mathf.Sqrt(Mathf.Max(0, at.y)) * 0.15f, 0.2f);
        }

        Vector3 Below(float out_ = 1.6f)
        {
            var f = Way.Flat(at);
            var m = f.magnitude;
            return (m < 0.3f ? Way.Flat(fwd) : f / m) * Mathf.Max(m + out_, 6f);
        }

        // ---- the working day ------------------------------------------------------------------------------------------------------------------
        IEnumerator Life()
        {
            if (!ball)
                yield return ToBall();
            while (ball)
            {
                if (Bedtime)
                {
                    yield return Sleep();
                    continue;
                }
                yield return Over(Patch(), 1.9f);
                yield return Work(Random.Range(20f, 38f));
                if (Bedtime)
                    continue;
                switch (Random.Range(0, 10))
                {
                    case 0:
                    case 1:
                        yield return Wash();
                        break;
                    case 2:
                        yield return Nap(Random.Range(5f, 9f));
                        break;
                    case 3:
                        yield return Stretch();
                        break;
                    case 4:
                    case 5:
                        yield return Chase();
                        if (!ball)
                            yield return ToBall();
                        break;
                    case 6:
                        yield return Sit(Random.Range(2f, 4f));
                        break;
                }
            }
        }

        /// <summary>Looks for a good place to dig: bare yarn that is not too hard, low on the ball, close, and away from the others. Straps if there is nothing else.</summary>
        Vector3 Patch()
        {
            var here = Dir;
            var best = here;
            float bs = -99;
            var mine = Player.I ? Way.Flat(Player.I.Feet).normalized : Vector3.back;
            for (int i = 0; i < 30; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Random.Range(-0.70f, 0.30f);
                var f = Way.Flat(d).normalized * Mathf.Sqrt(1 - d.y * d.y);
                d = new Vector3(f.x, d.y, f.z);
                var ok = Good(d, out var bare);
                if (!ok)
                    continue;
                var s =
                    (bare ? 2.6f : 0)
                    - Vector3.Angle(here, d) * 0.022f
                    + Vector3.Dot(mine, f) * 0.45f
                    + Random.value * 0.7f
                    - (bare ? Mathf.Max(0, 7.6f - Surf.Height(d)) * 0.5f : 0);
                if (Player.I)
                    s -= Mathf.Max(0, 3.2f - Vector3.Distance(Player.I.Eye, C + d * 7.6f)) * 1.6f;
                foreach (var o in Cats.I.All)
                    if (o != null && o != this && o.ball)
                        s -= Mathf.Max(0, 1.4f - Mathf.Min(Vector3.Distance(o.Dir, d), Vector3.Distance(o.aim, d)) * 4) * 2;
                if (s > bs)
                {
                    bs = s;
                    best = d;
                }
            }
            return aim = best;
        }

        /// <summary>Can this cat do anything here?</summary>
        bool Good(Vector3 d, out bool bare)
        {
            var r = Surf.Height(d, out var strap);
            bare = strap == null;
            return !bare ? !strap.cut : r > 5.1f && r < 8.8f && Content.Of(Ball.I.field.MatAt(d * (r - 0.12f))).tool is var t && t >= 1 && t <= Claws;
        }

        IEnumerator Work(float seconds)
        {
            int dry = 0;
            while (seconds > 0 && ball && !Bedtime)
            {
                rig.Pose(CatPose.Dig);
                float burst = Random.Range(2.2f, 4.2f),
                    beat = 0;
                int n = 0;
                while (burst > 0 && tug == null && !Crowded)
                {
                    burst -= dt;
                    seconds -= dt;
                    beat += dt * 3.3f;
                    rig.dig = beat + 0.001f;
                    if ((int)(beat * 2) > n)
                    {
                        n++;
                        dry = Stroke(n) ? 0 : dry + 1;
                    }
                    yield return null;
                }
                rig.dig = 0;
                rig.Pose(CatPose.Stand);
                if (tug != null)
                {
                    yield return Pull();
                    continue;
                }
                if (Crowded)
                {
                    yield return Aside();
                    continue;
                }
                if (dry > 7)
                    yield break;
                for (var t = Random.Range(0.3f, 1.1f); t > 0; t -= dt)
                {
                    seconds -= dt;
                    yield return null;
                }
                var here = Dir;
                var fresh = here;
                float bs = -9;
                for (int i = 0; i < 8; i++)
                {
                    var d = Surf.Along(here, Flat(Random.onUnitSphere, here), Random.Range(0.4f, 1.1f), h);
                    if (!Good(d, out var bare) || d.y > 0.45f)
                        continue;
                    var s = (bare ? 1 : 0) + Random.value * 0.6f + (Surf.Height(d) - h) * 0.25f;
                    if (s > bs)
                    {
                        bs = s;
                        fresh = d;
                    }
                }
                if (bs < -5)
                    yield break;
                yield return Over(fresh, 0.75f, 0.12f);
            }
        }

        /// <summary>One stroke of the claws. Strands fly every time, yarn comes loose whenever the cat has earned some. False when there is nothing here to scratch.</summary>
        bool Stroke(int n)
        {
            var d = Surf.Along(Dir, Flat(fwd, Dir), 0.34f * Size, h);
            var r = Surf.Height(d, out var strap);
            var p = C + d * r;
            var near = Player.I && (Player.I.Eye - p).sqrMagnitude < 30 * 30;
            if (n % 2 == 0)
                Sfx.Play("cat_scratch", p, 0.34f, voice[id] * 1.05f, 0.1f, 0.09f, 24);
            if (strap != null)
            {
                if (strap.cut)
                    return false;
                strap.hurt = 0.7f;
                Ball.I.straps.Touch(strap);
                if (near)
                    Fx.Strands(p, (d - fwd).normalized, Loose.ColorOf(Mat.Twine, 0), 2);
                if (owed >= 5)
                    tug = strap;
                return true;
            }
            var m = Ball.I.field.MatAt(d * (r - 0.12f));
            if (r < 4.4f || Content.Of(m).tool > Claws || Content.Of(m).tool < 1)
                return false;
            if (near)
                Fx.Strands(p, (d - fwd).normalized, Loose.ColorOf(m, Random.Range(0, 8)), 2);
            if (owed < 1.1f)
                return true;
            var res = Ball.I.Dig(p - d * 0.06f, 0.36f + 0.02f * level, 9, Claws, p + d * 2.5f - fwd + Vector3.down * 1.5f, 0.02f);
            if (!res.any)
                return false;
            owed = Mathf.Max(-8, owed - res.balls);
            Game.I.Save.stats.catBalls += res.balls;
            rig.Kick(0.05f);
            if (near)
                Fx.Dust(p, d, Color.Lerp(Loose.ColorOf(m, n), Color.white, 0.35f), 2);
            return true;
        }

        /// <summary>A whole strap: bite, lean back three times, and off it comes.</summary>
        IEnumerator Pull()
        {
            var s = tug;
            tug = null;
            if (!s.on || s.cut)
                yield break;
            Ball.I.Cut(s);
            Sfx.Play("snip_cut", at, 0.5f, 1.2f, 0.05f, 0, 30);
            rig.Pose(CatPose.Bite, 18);
            yield return Wait(0.25f);
            for (int i = 0; i < 3; i++)
            {
                if (!s.on)
                    yield break;
                rig.Kick(0.1f);
                rig.Nod(0.07f);
                s.hurt = 1;
                Ball.I.straps.Touch(s);
                Sfx.Play("creak", at, 0.22f, 1.7f + i * 0.2f, 0.05f, 0.05f, 22);
                yield return Wait(0.24f);
            }
            if (!s.on)
                yield break;
            Ball.I.Pull(s, at + up * 1.8f - fwd * 1.2f, 0, 0.5f, 0.04f);
            Sfx.Play("zip", at, 0.5f, 1.15f, 0.05f, 0, 36);
            owed -= 5;
            Game.I.Save.stats.catBalls += 5;
            var back = Surf.Along(Dir, -Flat(fwd, Dir), 0.8f, h);
            yield return Leap(C + back * Surf.Height(back), back, true, 0.55f, 0.36f, 0, 0, 0.5f);
            rig.Nod(-0.08f);
            yield return Sit(1.2f);
        }

        /// <summary>How far a walking cat stays away from the player's eyes: nobody wants a whole screen of cat.</summary>
        const float Room = 2.3f;

        /// <summary>Somebody big is standing on our spot.</summary>
        bool Crowded => Player.I && ((Player.I.Body - at).sqrMagnitude < 0.95f * 0.95f || (Player.I.Eye - at).sqrMagnitude < 1.3f * 1.3f);

        IEnumerator Aside()
        {
            var eye = Player.I.Eye;
            var away = Vector3.ProjectOnPlane(at - ((eye - at).sqrMagnitude < (Player.I.Body - at).sqrMagnitude ? eye : Player.I.Body), up);
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.Cross(up, fwd);
            if (ball)
                yield return Over(Surf.Along(Dir, Flat(away, Dir), 1.7f, h), 2.8f);
            else
                yield return Run(at + away.normalized * 1.7f, 2.8f, 0.4f, 2);
        }

        // ---- everything else a cat has to do in a day --------------------------------------------------------------------------------------------
        IEnumerator Rest(float s)
        {
            for (; s > 0; s -= dt)
            {
                if (Crowded)
                {
                    rig.lick = 0;
                    rig.asleep = false;
                    yield return Aside();
                    yield break;
                }
                yield return null;
            }
        }

        IEnumerator Sit(float s)
        {
            rig.Pose(CatPose.Sit, 8);
            yield return Rest(s);
            rig.Pose(CatPose.Stand);
            yield return Wait(0.15f);
        }

        IEnumerator Wash()
        {
            rig.Pose(CatPose.Sit, 8);
            yield return Wait(0.5f);
            rig.Pose(CatPose.Wash, 8);
            stare = null;
            rig.interest = 0;
            rig.lick = 1;
            for (var t = 3.6f; t > 0 && !Crowded; t -= dt)
            {
                stare = rig.root.TransformPoint(new Vector3(0.2f, 0.1f, 0.5f));
                yield return null;
            }
            rig.lick = 0;
            stare = null;
            rig.Pose(CatPose.Sit, 8);
            yield return Rest(0.8f);
            rig.Pose(CatPose.Stand);
            yield return Wait(0.2f);
        }

        IEnumerator Stretch()
        {
            rig.Pose(CatPose.Stretch, 6);
            rig.happy = true;
            yield return Wait(1.1f);
            rig.Kick(0.06f);
            yield return Wait(0.5f);
            rig.happy = false;
            rig.Pose(CatPose.Stand, 7);
            yield return Wait(0.35f);
        }

        IEnumerator Nap(float s)
        {
            rig.Pose(CatPose.Loaf, 5);
            yield return Wait(0.7f);
            rig.asleep = true;
            rig.Pose(CatPose.Curl, 3);
            for (; s > 0 && !Crowded; s -= dt)
                yield return null;
            rig.asleep = false;
            rig.Pose(CatPose.Loaf, 5);
            yield return Wait(0.4f);
            yield return Stretch();
        }

        void Snore(float time)
        {
            if ((zed -= time) > 0 || time <= 0)
                return;
            zed = 1.5f;
            Emote.Show(Emote.Kind.Zed, rig.Over, 0.17f * Size, 2.1f, 0.5f);
        }

        /// <summary>Nights are spent on top of the ball, in a circle.</summary>
        IEnumerator Sleep()
        {
            var a = id * 1.047f;
            var bed = new Vector3(Mathf.Cos(a) * 0.135f, 1, Mathf.Sin(a) * 0.135f).normalized;
            yield return Over(bed, 2.2f, 0.25f);
            var mid = C + Vector3.up * 9;
            rig.Pose(CatPose.Sit, 7);
            for (var t = Random.Range(1f, 3f); t > 0 || !Turn(at - mid, 200); t -= dt)
            {
                if (dt > 0)
                    Turn(at - mid, 160);
                yield return null;
                if (t < -2)
                    break;
            }
            rig.Pose(CatPose.Loaf, 4);
            yield return Wait(0.8f);
            rig.asleep = true;
            rig.Pose(CatPose.Curl, 3);
            while (Bedtime)
                yield return null;
            rig.asleep = false;
            yield return Stretch();
        }

        /// <summary>A loose ball of yarn on the ground is an insult. Down, stalk, pounce, bat it about, back to work.</summary>
        IEnumerator Chase()
        {
            var prey = Below();
            if (Dir.y > 0.25f || !Prey(ref prey, 6.5f, out _))
                yield break;
            if (ball)
                yield return Down(prey + Way.Flat(at - prey).normalized * 1.5f + Random.insideUnitSphere * 0.5f);
            for (int n = Random.Range(2, 5); n > 0 && !Bedtime; n--)
            {
                if (!Prey(ref prey, 4.5f, out _))
                    break;
                var d = Way.Flat(at - prey);
                yield return Run(prey + d.normalized * 1.25f, 3.1f, 0.35f, 4);
                stare = prey;
                rig.Pose(CatPose.Crouch);
                rig.wiggle = 1;
                for (var t = Random.Range(0.5f, 0.9f); t > 0; t -= dt)
                {
                    Turn(prey - at, 400);
                    yield return null;
                }
                rig.wiggle = 0;
                if (!Prey(ref prey, 2.5f, out _))
                {
                    stare = null;
                    continue;
                }
                d = Way.Flat(prey - at);
                yield return Leap(at + d - d.normalized * 0.3f, Vector3.up, false, 0.45f, 0.3f, 0);
                if (Prey(ref prey, 1.3f, out var i))
                {
                    var a = Loose.I.All[i];
                    var go = (Way.Flat(fwd) + Vector3.Cross(Vector3.up, fwd) * Random.Range(-0.7f, 0.7f)).normalized;
                    a.v = go * Random.Range(2.6f, 4.4f) + Vector3.up * 2.4f;
                    a.state = Loose.State.Free;
                    a.age = 0.3f;
                    Loose.I.All[i] = a;
                    prey = a.p + go * 1.6f;
                    Sfx.Play("plink_0" + Random.Range(4, 9), at, 0.4f, 1, 0.05f, 0, 20);
                    rig.Nod(0.05f);
                }
                yield return Wait(0.45f);
                stare = null;
            }
            stare = null;
            if (Random.value < 0.5f)
                yield return Sit(1.5f);
        }

        /// <summary>The loose ball closest to where the prey was last seen. Not under the ball, not on somebody's back.</summary>
        static bool Prey(ref Vector3 at, float within, out int index)
        {
            index = -1;
            float bd = within * within;
            var all = Loose.I.All;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a.state is not (Loose.State.Rest or Loose.State.Free) || a.p.y > 0.6f || a.p.x * a.p.x + a.p.z * a.p.z < 5.3f * 5.3f)
                    continue;
                var d = (a.p - at).sqrMagnitude;
                if (d < bd)
                {
                    bd = d;
                    index = i;
                }
            }
            if (index < 0)
                return false;
            at = all[index].p;
            return true;
        }

        // ---- scares --------------------------------------------------------------------------------------------------------------------------------------
        /// <summary>Something terrible happens there. danger says whether it is still going on.</summary>
        public void Fright(Vector3 from, float reach, System.Func<bool> danger)
        {
            if (level == 0 || scared || (from - at).magnitude > reach)
                return;
            New(Flee(from, danger));
        }

        IEnumerator Flee(Vector3 from, System.Func<bool> danger)
        {
            scared = true;
            yield return Wait(Random.Range(0f, 0.3f));
            rig.puff = 1;
            stare = from;
            Emote.Show(Emote.Kind.Bang, rig.Over, 0.32f * Size, 0.9f, 0.5f);
            Meow(0.75f, 1.3f);
            rig.Pose(CatPose.Arch, 28);
            rig.Kick(-0.25f);
            yield return Wait(Random.Range(0.28f, 0.45f));
            if (ball)
            {
                if (Dir.y < 0.35f || from == C)
                    yield return Down(Below(2.6f));
                else
                    yield return Over(Surf.Along(Dir, Flat(at - from, Dir), 9, h), 5.2f);
            }
            if (!ball)
            {
                var away = Way.Flat(at - from);
                away = away.sqrMagnitude < 0.5f ? Way.Flat(at) : away;
                var r = from == C ? Random.Range(22f, 29f) : Way.Flat(at).magnitude + 9;
                var to = Quaternion.AngleAxis(Random.Range(-25f, 25f), Vector3.up) * away.normalized * r;
                if (from != C)
                    to = Vector3.ClampMagnitude(at + away.normalized * 9, 42);
                yield return Run(to, 5.6f, 0.8f, 7);
            }
            for (float t = 0; t < 0.6f || danger(); t += dt)
            {
                Turn(from - at, 320);
                if (pace < 0.3f)
                    rig.Pose(CatPose.Sit, 9);
                yield return null;
                if (t > 20)
                    break;
            }
            rig.puff = 0;
            yield return Wait(Random.Range(0.8f, 2.6f));
            stare = null;
            scared = false;
            if (Random.value < 0.5f && !ball)
                yield return Wash();
        }

        /// <summary>Blown off the ball. Lands on its feet, of course, and takes it personally.</summary>
        public void Blast(Vector3 from, float reach)
        {
            if (level > 0 && (from - at).magnitude < reach && !air)
                New(Fling(from));
        }

        IEnumerator Fling(Vector3 from)
        {
            scared = true;
            rig.puff = 1;
            Meow(0.9f, 1.4f);
            var a = Way.Flat(at - from);
            if (a.sqrMagnitude < 0.2f)
                a = Way.Flat(at);
            var to = Way.Flat(at) + a.normalized * Random.Range(7f, 11f);
            if (to.magnitude < 12)
                to = to.normalized * Random.Range(13f, 17f);
            to = Vector3.ClampMagnitude(to, 40);
            for (int i = 0; i < 9 && !Way.Clear(to, 0.3f); i++)
                to = Quaternion.AngleAxis(13, Vector3.up) * to;
            yield return Leap(to, Vector3.up, false, 2.6f, 1.15f, 0, -2);
            for (int i = 0; i < 3; i++)
            {
                Emote.Show(Emote.Kind.Star, rig.Over + Random.insideUnitSphere * 0.25f, 0.15f, 1.2f, 0.4f);
                yield return Wait(0.12f);
            }
            rig.Pose(CatPose.Sit, 9);
            rig.Nod(0.1f);
            yield return Wait(0.25f);
            rig.Nod(-0.1f);
            rig.puff = 0;
            yield return Wait(1.2f);
            scared = false;
            yield return Wash();
        }

        // ---- people --------------------------------------------------------------------------------------------------------------------------------------------
        public void Pet()
        {
            if (air || scared)
                return;
            cool = 40;
            Game.I.Save.stats.pets++;
            Tension.Calm(4);
            Bus.Did(Deed.Pet, Name);
            New(Purr());
        }

        /// <summary>Sideways on the ball it sits up, so that its face is where the hand is.</summary>
        IEnumerator Purr()
        {
            var eye = Player.I.Eye;
            stare = eye;
            rig.Pose(up.y > 0.6f ? CatPose.Sit : CatPose.Beg, 10);
            rig.Kick(0.12f);
            Sfx.Play("cat_meow", at, 0.55f, voice[id] * 1.12f, 0.04f, 0, 20);
            for (var t = 0f; t < 0.3f; t += dt)
            {
                Turn(eye - at, 460);
                yield return null;
            }
            rig.happy = true;
            float heart = 0;
            for (var t = 0f; t < 3.1f; t += dt)
            {
                eye = Player.I.Eye;
                stare = eye;
                Turn(eye - at, 240);
                Sfx.Loop("cat_purr", 0.85f, voice[id], at, 16);
                if ((heart -= dt) <= 0 && t < 2.6f)
                {
                    heart = 0.3f;
                    Emote.Show(Emote.Kind.Heart, rig.Over + rig.root.right * Random.Range(-0.22f, 0.22f), Random.Range(0.13f, 0.21f) * Size, 1.5f, 0.75f);
                    Fx.Sparkle(rig.Head, pink, 3, 0.3f);
                    rig.Kick(0.03f);
                }
                yield return null;
            }
            rig.happy = false;
            stare = eye;
            yield return Wait(0.5f);
            stare = null;
            rig.Pose(CatPose.Stand);
        }

        // ---- home ------------------------------------------------------------------------------------------------------------------------------------------------
        static readonly (Vector3 at, float yaw)[] perches =
        {
            (new(0.66f, 0.2f, 1.5f), 14),
            (new(-0.95f, 1.56f, 1.36f), 8),
            (new(0.95f, 1.56f, 1.36f), -10),
            (new(1.72f, 0.94f, 1.36f), 30),
            (new(2.22f, 2.66f, 1.72f), 20),
            (new(-2.2f, 2.16f, 1.74f), -16),
        };
        static Transform House => Town.Find("cattery")?.go ? Town.Find("cattery").go.transform : null;

        void Home()
        {
            next = null;
            air = ball = false;
            up = Vector3.up;
            var t = House;
            if (!t)
            {
                at = new Vector3(-20, 0, 16 + id);
                return;
            }
            var (p, yaw) = perches[id];
            at = t.TransformPoint(p);
            fwd = Quaternion.Euler(0, yaw, 0) * t.forward;
            mind.Stop();
        }

        /// <summary>Waiting for a job: looks out, washes, naps. Before the Cattery opens everybody is asleep.</summary>
        IEnumerator Perch()
        {
            if (!Town.Find("cattery").Open)
            {
                rig.asleep = true;
                rig.Pose(CatPose.Curl, 4);
                rig.Snap(CatPose.Curl);
                while (!Town.Find("cattery").Open)
                    yield return null;
                yield return Wait(0.5f + id * 0.35f);
                rig.asleep = false;
                Meow(0.6f);
                Emote.Show(Emote.Kind.Bang, rig.Over, 0.2f, 0.8f, 0.4f);
                rig.Pose(CatPose.Loaf, 7);
                yield return Wait(0.4f);
                yield return Stretch();
            }
            while (level == 0)
            {
                switch (Random.Range(0, 7))
                {
                    case 0:
                    case 1:
                    case 2:
                        rig.Pose(CatPose.Sit, 7);
                        yield return Wait(Random.Range(4f, 9f));
                        break;
                    case 3:
                    case 4:
                        rig.Pose(CatPose.Loaf, 5);
                        yield return Wait(Random.Range(5f, 10f));
                        break;
                    case 5:
                        rig.Pose(CatPose.Wash, 7);
                        rig.lick = 1;
                        yield return Wait(3.5f);
                        rig.lick = 0;
                        break;
                    default:
                        yield return Stretch();
                        break;
                }
            }
        }

        /// <summary>First day at work: off the perch, a stretch, a few dignified steps, a word with the new boss, and then to the ball.</summary>
        IEnumerator Hire()
        {
            rig.Wear(level, false);
            owed = 0;
            var t = House;
            if (t)
            {
                var n = Cats.I.Hires++;
                Meow(0.8f);
                rig.Pose(CatPose.Stand);
                yield return Wait(0.35f);
                var f = t.TransformPoint(new Vector3(perches[id].at.x * 0.75f, 0, 3.0f));
                f.y = 0;
                yield return Leap(f, Vector3.up, false, 0.5f, 0.5f, 0.3f);
                fwd = Flat(fwd, up);
                yield return Stretch();
                yield return Run(at + t.forward * 2.6f + t.right * (n % 3 - 1) * 0.7f, 0.95f, 0.3f, 5);
                rig.Pose(CatPose.Sit, 8);
                if (Player.I)
                    stare = Player.I.Eye;
                yield return Wait(0.7f);
                Meow(0.7f, 1.1f);
                rig.Nod(0.06f);
                Emote.Show(Emote.Kind.Heart, rig.Over, 0.2f, 1.4f);
                yield return Wait(0.7f);
                stare = null;
                rig.Pose(CatPose.Stand);
            }
            yield return ToBall();
        }

        /// <summary>A new level: a pirouette, and at level 3 and up a hat.</summary>
        IEnumerator Promote()
        {
            yield return Wait(0.2f);
            Meow(0.8f, 1.15f);
            rig.Wear(level, true);
            yield return Leap(at, up, ball, 0.85f, 0.62f, 0.16f, 0, 1);
            Fx.Confetti(rig.Over, 16, 4.5f);
            Sfx.Play("plink_12", at, 0.6f, 1, 0, 0, 30);
            Emote.Show(Emote.Kind.Star, rig.Over, 0.26f, 1.5f);
            rig.happy = true;
            yield return Wait(0.9f);
            rig.happy = false;
        }

        /// <summary>A new day (or a loaded game): already at work.</summary>
        public void Morning()
        {
            if (level == 0)
            {
                if (Town.Find("cattery")?.go)
                    Home();
                return;
            }
            air = false;
            New(Life());
            Vector3 d = default;
            for (int i = 0; i < 40; i++)
            {
                float a = id * 1.047f + Random.Range(-0.5f, 0.5f),
                    y = Random.Range(-0.62f, 0.1f),
                    r = Mathf.Sqrt(1 - y * y);
                d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                if (Good(d, out var bare) && (bare || i > 20))
                    break;
            }
            if (Bedtime)
                d = new Vector3(Mathf.Cos(id * 1.047f) * 0.3f, 1, Mathf.Sin(id * 1.047f) * 0.3f).normalized;
            Land(d, Surf.Height(d));
            rig.Snap(CatPose.Stand);
        }
    }
}
