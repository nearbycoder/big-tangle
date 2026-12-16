using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using static Unity.Mathematics.math;

namespace BigTangle
{
    public sealed class Strap
    {
        public int id,
            sector,
            first;
        public float3 at,
            along,
            across;
        public float len,
            wid,
            lift,
            tint,
            hp,
            grow = 1,
            hurt;
        public bool on = true,
            cut;
        public float cutAt;

        /// <summary>The kind of twine it is made of, 0..Straps.Kinds-1. Straps that lie across each other are of different kinds.</summary>
        public int kind;

        /// <summary>Where along it (-1..1) it is cut, or will be. The first snip decides; after that it stays.</summary>
        public float cutV;

        /// <summary>Where across it (-1..1) the first bite came. The strands there go first.</summary>
        public float cutU;
        public bool begun;

        /// <summary>The share of its strands that are through, 0..1.</summary>
        public float Damage => cut ? 1 : saturate(1 - hp / 3);

        /// <summary>How many of its strands are through.</summary>
        public int Through => Order.Through(Twines.Strands(kind), Damage);

        /// <summary>In which order its strands go.</summary>
        public Order Order => new(Twines.Strands(kind), cutU, flip);

        /// <summary>As good as new: whole, and nobody has begun to cut it.</summary>
        public void Mend()
        {
            cut = false;
            hp = 3;
            begun = false;
            cutV = frac(id * 0.6180340f) * 0.5f - 0.25f;
        }

        public float HalfWidth(float v) => wid * 0.5f * (1 - 0.55f * v * v * v * v);

        /// <summary>The top of the twine. u across -1..1, v along -1..1; rise lifts it.</summary>
        public float3 Point(float u, float v, float rise = 0)
        {
            var l = Lay;
            return l.Dir(u, v) * (l.Top(u, v) + rise);
        }

        /// <summary>The shears come from the side where the last strand lies, not the first.</summary>
        public bool flip;

        /// <summary>Drawn as real strands at the moment, not as a ribbon.</summary>
        public bool shown;
        internal bool stale,
            dim;

        /// <summary>The same as plain numbers, for the jobs.</summary>
        public Lay Lay =>
            new()
            {
                at = at,
                along = along,
                across = across,
                len = len,
                wid = wid,
                lift = lift,
                cutV = cutV,
                cutU = cutU,
                grow = grow,
                damage = Damage,
                turns = Twines.Turns(kind),
                id = id,
                n = Twines.Strands(kind),
                kind = kind,
                on = on,
                cut = cut,
                flip = flip,
                shown = shown,
            };
    }

    /// <summary>The outside of the ball: a few hundred overlapping ribbons of twine, drawn as ribbons from afar and as real strands close to the player.</summary>
    public sealed class Straps
    {
        public const int Count = 400,
            Sectors = 8;
        public readonly List<Strap> All = new();
        readonly List<int>[] touching = new List<int>[Count];
        readonly List<Strap> stale = new(Count);
        readonly Queue<Strap> dim = new(Count);
        readonly Ribbons ribbons;
        readonly StrapStage stage;

        public int Left
        {
            get
            {
                int n = 0;
                foreach (var s in All)
                    if (s.on)
                        n++;
                return n;
            }
        }

        public Straps(int seed, Transform parent, Material mat)
        {
            Twines.Tell();
            Arrange(seed);
            Touching();
            Dye(seed);
            ribbons = new Ribbons(All, touching, parent, mat);
            stage = new StrapStage(this, ribbons, parent);
            foreach (var s in All)
                Touch(s);
            Flush(true);
        }

        public void Dispose()
        {
            stage.Dispose();
            ribbons.Dispose();
        }

        /// <summary>Spreads the ribbons evenly. Each one pushes its neighbours away, more along its length than across it.</summary>
        void Arrange(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 31337u + 11u);
            var home = new float3[16];
            var axis = new float3[16];
            for (int i = 0; i < 16; i++)
            {
                home[i] = g.NextFloat3Direction();
                axis[i] = g.NextFloat3Direction();
            }
            void Aim(Strap s)
            {
                int best = 0;
                float bd = -9;
                for (int i = 0; i < 16; i++)
                {
                    var v = dot(s.at, home[i]) + BallShape.Wave(s.at * 5 + i) * 0.06f;
                    if (v > bd)
                    {
                        bd = v;
                        best = i;
                    }
                }
                var t = cross(axis[best], s.at);
                s.along = lengthsq(t) < 0.01f ? normalize(cross(s.at, float3(0.3f, 1, 0.1f))) : normalize(t);
                s.across = cross(s.at, s.along);
            }
            for (int i = 0; i < Count; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / Count,
                    r = sqrt(1 - y * y),
                    a = i * 2.3999632f;
                var s = new Strap { id = i, at = normalize(float3(cos(a) * r, y, sin(a) * r) + g.NextFloat3(-0.02f, 0.02f)) };
                s.len = g.NextFloat(3.1f, 4.1f);
                s.wid = g.NextFloat(0.95f, 1.2f);
                s.lift = g.NextFloat(8.72f, 8.94f);
                s.tint = g.NextFloat();
                s.Mend();
                Aim(s);
                All.Add(s);
            }
            var push = new float3[Count];
            for (int it = 0; it < 26; it++)
            {
                for (int i = 0; i < Count; i++)
                    push[i] = 0;
                for (int i = 0; i < Count; i++)
                for (int j = i + 1; j < Count; j++)
                {
                    var A = All[i];
                    var B = All[j];
                    if (dot(A.at, B.at) < 0.90f)
                        continue;
                    var e = (B.at - A.at) * BallShape.R;
                    float Near(Strap s)
                    {
                        float x = dot(e, s.along) / 3.1f,
                            y = dot(e, s.across) / 0.82f;
                        return sqrt(x * x + y * y);
                    }
                    var k = min(Near(A), Near(B));
                    if (k >= 1)
                        continue;
                    var f = e - A.at * dot(e, A.at);
                    var w = (1 - k) * 0.16f;
                    var dirA = A.across * sign(dot(f, A.across)) * 0.75f + normalizesafe(f) * 0.25f;
                    push[i] -= dirA * w;
                    push[j] += dirA * w;
                }
                for (int i = 0; i < Count; i++)
                {
                    var s = All[i];
                    s.at = normalize(s.at + push[i] / BallShape.R);
                    Aim(s);
                }
            }
            foreach (var s in All)
                s.sector = (s.at.x > 0 ? 1 : 0) + (s.at.y > 0 ? 2 : 0) + (s.at.z > 0 ? 4 : 0);
        }

        /// <summary>Which straps lie across each other.</summary>
        void Touching()
        {
            for (int i = 0; i < Count; i++)
                touching[i] = new List<int>();
            for (int i = 0; i < Count; i++)
            for (int j = i + 1; j < Count; j++)
                if (dot(All[i].at, All[j].at) > 0.89f && (Cross(All[i], All[j]) || Cross(All[j], All[i])))
                {
                    touching[i].Add(j);
                    touching[j].Add(i);
                }
        }

        static bool Cross(Strap a, Strap b)
        {
            for (int v = -5; v <= 5; v++)
            for (int u = -1; u <= 1; u++)
                if (Over(b, normalize(a.Point(u, v * 0.2f)), 0.12f))
                    return true;
            return false;
        }

        /// <summary>Gives every strap a kind of twine that none of its neighbours has (or hardly any), each kind as often as it should be.</summary>
        void Dye(int seed)
        {
            var g = new Unity.Mathematics.Random((uint)seed * 7723u + 5u);
            var order = new List<int>();
            for (int i = 0; i < Count; i++)
                order.Insert(g.NextInt(0, order.Count + 1), i);
            var many = new int[Kinds];
            foreach (var s in All)
                s.kind = -1;
            for (int round = 0; round < 4; round++)
                foreach (var i in order)
                {
                    var s = All[i];
                    if (s.kind >= 0)
                        many[s.kind]--;
                    int best = 0;
                    float bs = -1e9f;
                    for (int k = 0; k < Kinds; k++)
                    {
                        float score = (Twines.Share(k) * Count - many[k]) / (Twines.Share(k) * Count);
                        foreach (var j in touching[i])
                            if (All[j].kind == k)
                                score -= 4 * dot(All[j].at, s.at);
                            else if (k >= Natural && All[j].kind >= Natural)
                                score -= 0.25f;
                        if (score > bs)
                        {
                            bs = score;
                            best = k;
                        }
                    }
                    s.kind = best;
                    many[best]++;
                }
        }

        // ---- looking for straps ---------------------------------------------------------------------------------------------
        static bool Over(Strap s, float3 q, float slack) => Over(s, q, slack, out _, out _);

        static bool Over(Strap s, float3 q, float slack, out float u, out float v)
        {
            u = v = 0;
            var c = dot(q, s.at);
            if (c < 0.94f)
                return false;
            v = atan2(dot(q, s.along), c) * BallShape.R / (s.len * 0.5f);
            if (abs(v) > 0.98f + slack)
                return false;
            u = asin(clamp(dot(q, s.across), -1, 1)) * BallShape.R / s.HalfWidth(clamp(v, -1, 1));
            return abs(u) < 1 + slack;
        }

        /// <summary>The strap that can be seen over a point (relative to the centre), or null.</summary>
        public Strap At(float3 p, float slack = 0) => At(p, out _, slack);

        /// <summary>The same; height is how far from the centre its top is there.</summary>
        public Strap At(float3 p, out float height, float slack = 0)
        {
            var q = normalizesafe(p, float3(0, 1, 0));
            Strap best = null;
            height = 0;
            foreach (var s in All)
                if (s.on && s.grow > 0.6f && Over(s, q, slack, out var u, out var v))
                {
                    var h = Lay.Top(s.lift, clamp(u, -1, 1), clamp(v, -1, 1));
                    if (best != null && h <= height)
                        continue;
                    best = s;
                    height = h;
                }
            return best;
        }

        /// <summary>How far along a strap a point lies, -1..1 (more outside of it).</summary>
        public static float Along(Strap s, float3 p) => atan2(dot(p, s.along), dot(p, s.at)) * BallShape.R / (s.len * 0.5f);

        /// <summary>How far across a strap a point lies, -1..1 (more beside it).</summary>
        public static float Beside(Strap s, float3 p) =>
            asin(clamp(dot(normalizesafe(p), s.across), -1, 1)) * BallShape.R / s.HalfWidth(clamp(Along(s, p), -1, 1));

        /// <summary>The middle of the strands that the next bite of this power takes, across the strap, -1..1: the blades go there. aim: where the player looks, for the first bite.</summary>
        public static float NextU(Strap s, float power, float aim)
        {
            int n = Twines.Strands(s.kind),
                from = s.begun ? s.Through : 0,
                to = Order.Through(n, saturate(s.Damage + power / 3));
            return (s.begun ? s.Order : new Order(n, clamp(aim, -1, 1), s.flip)).Middle(min(from, n - 1), max(to, min(from, n - 1) + 1));
        }

        /// <summary>The middle of one half (-1 or 1) of a loose strap as it hangs at this moment, relative to the centre of the ball: a sign that means the strap belongs there. hangs: how many metres hang there.</summary>
        public float3 Middle(Strap s, int half, out float hangs)
        {
            var room = new NativeArray<Hank.Node>(Hank.Nodes, Allocator.Temp);
            var lay = s.Lay;
            var hank = new Hank(lay, half, Hank.Held(lay, half, ribbons.lays, ribbons.near, ribbons.range[s.id]), stage.View(s)?.Since ?? Hank.Rest, room);
            hangs = hank.slack;
            var p = hank.Point(hank.slack * 0.6f, 0, 0);
            room.Dispose();
            return p;
        }

        /// <summary>How many kinds of twine there are, and the colour of a strap for effects.</summary>
        public const int Kinds = 6;
        const int Natural = 4; // the kinds after these are the striped ones

        public static Color ColorOf(Strap s) => Twines.Tone(s.kind);

        /// <summary>The colour of a single ply, two of three times the common one: for bits that fly off one by one.</summary>
        public static Color PlyOf(Strap s) => Twines.Ply(s.kind, UnityEngine.Random.value < 0.34f);

        // ---- the marks for the player -----------------------------------------------------------------------------------------------
        /// <summary>What the hands would work on now and where along it the shears bite, and the strap to go for next. Any of them may be null.</summary>
        public Strap Target { get; private set; }
        public float TargetV { get; private set; }
        public Strap Next { get; private set; }

        public void Mark(Strap target, float v, Strap next)
        {
            Target = target;
            TargetV =
                target == null ? 0
                : target.begun || target.cut ? target.cutV
                : clamp(v, -MaxCut, MaxCut);
            Next = next;
        }

        /// <summary>Nobody cuts a strap closer to its ends than this.</summary>
        public const float MaxCut = 0.6f;

        public void Near(float3 p, float metres, List<Strap> into)
        {
            into.Clear();
            var q = normalizesafe(p);
            foreach (var s in All)
                if (s.on && distance(q, s.at) * BallShape.R < metres)
                    into.Add(s);
        }

        // ---- changing them -----------------------------------------------------------------------------------------------------
        /// <summary>Something about this strap is different now: it will be drawn anew.</summary>
        public void Touch(Strap s)
        {
            if (s.stale)
                return;
            s.stale = true;
            stale.Add(s);
        }

        static readonly ProfilerMarker Cost = new("Straps");

        public void Update(float dt)
        {
            using var cost = Cost.Auto();
            foreach (var s in All)
            {
                if (s.on && s.grow < 1)
                {
                    s.grow = min(1, s.grow + dt / 1.6f);
                    Touch(s);
                }
                if (s.hurt > 0)
                {
                    s.hurt = max(0, s.hurt - dt * 5);
                    Touch(s);
                }
            }
            stage.Update(dt);
            Flush(false);
        }

        /// <summary>Takes a strap off the ball and hauls it to `to` (relative to the centre). Its strands arrive there after `time` seconds.</summary>
        public void Pull(Strap s, float3 to, float time)
        {
            stage.Pull(s, to, time);
            s.on = false;
            Touch(s);
        }

        /// <summary>Where a strap that is being pulled winds up, relative to the centre, as long as it can be seen: in front of the player that place goes with the eyes.</summary>
        public bool Winds(Strap s, out float3 at) => stage.Winds(s, out at);

        /// <summary>The strands of a strap near the player, for looking at them.</summary>
        internal StrapView View(Strap s) => stage.View(s);

        void Flush(bool all)
        {
            for (int i = 0; i < stale.Count; i++)
            {
                var s = stale[i];
                var was = ribbons.lays[s.id];
                ribbons.lays[s.id] = s.Lay;
                if ((was.on != s.on || was.cut != s.cut || was.grow < 0.5f != s.grow < 0.5f) && !all)
                    foreach (var k in touching[s.id])
                        if (!All[k].dim)
                        {
                            All[k].dim = true;
                            dim.Enqueue(All[k]); // it gets more light now, or less
                        }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                stale[i].stale = false;
                ribbons.Write(stale[i]);
            }
            stale.Clear();
            for (int budget = 6; budget > 0 && dim.Count > 0; budget--)
            {
                var s = dim.Dequeue();
                s.dim = false;
                if (s.shown)
                {
                    stage.Relight(s);
                    budget = 0; // that is much more work
                }
                else
                    ribbons.Write(s);
            }
        }

        public string Pack()
        {
            var b = new byte[(Count + 3) / 4];
            foreach (var s in All)
            {
                int v =
                    !s.on ? 2
                    : s.cut ? 1
                    : 0;
                b[s.id / 4] |= (byte)(v << s.id % 4 * 2);
            }
            return Convert.ToBase64String(b);
        }

        public void Unpack(string t)
        {
            stage.Drop();
            foreach (var s in All)
            {
                s.on = true;
                s.Mend();
                s.grow = 1;
                Touch(s);
            }
            if (!string.IsNullOrEmpty(t))
                try
                {
                    var b = Convert.FromBase64String(t);
                    foreach (var s in All)
                    {
                        if (s.id / 4 >= b.Length)
                            break;
                        int v = b[s.id / 4] >> s.id % 4 * 2 & 3;
                        s.on = v != 2;
                        s.cut = v == 1;
                        s.hp = s.cut ? 0 : 3;
                    }
                }
                catch (FormatException) { }
            Flush(true);
        }
    }
}
