using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;
using Object = UnityEngine.Object;

namespace BigTangle
{
    /// <summary>Finds the straps that are nearest to the eye, best first.</summary>
    [BurstCompile]
    struct NearJob : IJob
    {
        [ReadOnly]
        public NativeArray<Lay> all;
        public float3 eye,
            look;
        public float far;

        [WriteOnly]
        public NativeArray<int> best;
        public NativeArray<float> score;
        public NativeArray<int> count;

        public void Execute()
        {
            int n = 0,
                most = best.Length;
            var ids = new NativeArray<int>(most, Allocator.Temp);
            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i];
                if (!s.on || s.grow < 1)
                    continue;
                float m = 1e9f;
                var to = s.at * 8.85f - eye;
                for (int k = -1; k <= 1; k++)
                    m = min(m, length(s.Dir(0, k * 0.6f) * 8.85f - eye));
                if (m > far)
                    continue;
                if (dot(to, look) < -0.3f)
                    m *= 1.5f;
                if (dot(to, s.at) > 1.5f)
                    m *= 1.5f; // seen from inside
                if (s.shown)
                    m *= 0.86f;
                if (n == most && m >= score[n - 1])
                    continue;
                int at = n < most ? n++ : n - 1;
                while (at > 0 && score[at - 1] > m)
                {
                    score[at] = score[at - 1];
                    ids[at] = ids[at - 1];
                    at--;
                }
                score[at] = m;
                ids[at] = i;
            }
            for (int i = 0; i < n; i++)
                best[i] = ids[i];
            count[0] = n;
        }
    }

    /// <summary>Decides which straps are drawn as real strands: the ones around the player, the marked ones and whatever is coming off just now.</summary>
    sealed class StrapStage
    {
        /// <summary>What a view needs to know about the world.</summary>
        public readonly struct Air
        {
            public readonly StrapStage stage;
            public readonly Ribbons ribbons;
            public readonly NativeArray<StrandJob.Vert> verts;
            public readonly float3 eye;
            public readonly Unity.Mathematics.quaternion look;

            public Air(StrapStage stage)
            {
                this.stage = stage;
                ribbons = stage.ribbons;
                verts = stage.verts;
                eye = stage.eye;
                look = stage.cam ? stage.cam.rotation : Unity.Mathematics.quaternion.identity;
            }
        }

        const int Full = 32,
            Few = 11, // with Game.Light
            Flights = 16, // so many may come off at once
            Flits = 6;
        const float Far = 9;
        const int Large = 3_000_000; // pixels: from here on the dear strands are for the one in hand and the two nearest

        /// <summary>For comparing: no strands, only ribbons.</summary>
        internal static bool Flat;

        /// <summary>For comparing: so many are drawn the dear way. Below 0: as many as are good for this screen.</summary>
        internal static int Deep = -1;
        static readonly int Coarse = Shader.PropertyToID("_BT_Coarse"),
            Wound = Shader.PropertyToID("_BT_Wound"),
            WoundAlong = Shader.PropertyToID("_BT_WoundAlong"),
            WoundAcross = Shader.PropertyToID("_BT_WoundAcross");
        readonly Straps straps;
        readonly Ribbons ribbons;
        readonly Transform parent;
        readonly NativeArray<StrandJob.Vert> verts;
        readonly List<StrapView> on = new(48),
            off = new(48);
        readonly StrapView[] of = new StrapView[Straps.Count];
        readonly Outline chalk;
        bool light; // the views are made for a phone
        Mesh frays,
            skein;
        Color32[] codes;
        ushort[] triangles,
            web;
        NativeArray<int> best,
            count;
        NativeArray<float> score;
        Camera eyes;
        Transform cam;
        float3 eye;
        Vector4 hole;
        float dim;
        int tick,
            spare;

        public StrapStage(Straps straps, Ribbons ribbons, Transform parent)
        {
            this.straps = straps;
            this.ribbons = ribbons;
            this.parent = parent;
            chalk = new Outline(ribbons);
            verts = new(StrandMesh.Corners(StrandJob.Rings, StrandJob.Sides), Allocator.Persistent);
            best = new(Full, Allocator.Persistent);
            score = new(Full, Allocator.Persistent);
            count = new(1, Allocator.Persistent);
            Fill();
        }

        public void Dispose()
        {
            Empty();
            chalk.Dispose();
            verts.Dispose();
            best.Dispose();
            score.Dispose();
            count.Dispose();
        }

        /// <summary>Makes all the views there will ever be, so that nothing has to be made while somebody plays.</summary>
        void Fill()
        {
            light = Game.Light;
            int rings = light ? 12 : StrandJob.Rings,
                sides = light ? 6 : StrandJob.Sides;
            codes = StrandMesh.Codes(rings, sides);
            triangles = StrandMesh.Triangles(rings, sides);
            web = StrandMesh.Web(rings, sides);
            frays = StrandMesh.Frays(light);
            skein = StrandMesh.Ball(light);
            for (int i = light ? Few + Flits + 2 : Full + Flights + 2; i > 0; i--) // and the two that are marked
                off.Add(Make());
        }

        StrapView Make() => new(parent, light, frays, skein, codes, triangles, web);

        void Empty()
        {
            foreach (var v in on)
                v.Dispose();
            foreach (var v in off)
                v.Dispose();
            on.Clear();
            off.Clear();
            Object.Destroy(frays);
            Object.Destroy(skein);
        }

        StrapView Take(Strap s)
        {
            if (off.Count == 0)
                off.Add(Make());
            var v = off[^1];
            off.RemoveAt(off.Count - 1);
            on.Add(v);
            of[s.id] = v;
            v.Take(s, new Air(this));
            straps.Touch(s);
            return v;
        }

        void Leave(int i)
        {
            var v = on[i];
            if (of[v.S.id] == v)
            {
                of[v.S.id] = null;
                v.S.shown = false;
                straps.Touch(v.S);
            }
            v.Leave();
            on.RemoveAt(i);
            off.Add(v);
        }

        /// <summary>All straps have been put back: whatever is still in the air belongs to the past.</summary>
        public void Drop()
        {
            for (int i = on.Count - 1; i >= 0; i--)
                Leave(i);
        }

        /// <summary>The strap leaves the ball. With very many at once only the nearest ones can be seen doing it.</summary>
        public void Pull(Strap s, float3 to, float time)
        {
            int flying = 0,
                slots = 0;
            foreach (var x in on)
                if (x.Flying)
                {
                    flying++;
                    if (x.Mine)
                        slots |= 1 << x.Slot;
                }
            var v = of[s.id];
            if (v == null && flying >= (light ? Flits : Flights))
                return;
            v ??= Take(s);
            bool mine = cam && distance(to, eye) < 1.1f; // into the player's own hands
            if (mine)
            {
                int slot = 0;
                while (slot < 4 && (slots & 1 << slot) != 0)
                    slot++;
                v.Slot = slot;
                v.InView = float3(Places[slot], slot > 2 ? -0.26f : -0.35f, 0.86f);
                to = eye + rotate(cam.rotation, v.InView);
            }
            v.Pull(to, time, mine);
            s.shown = false;
            of[s.id] = null;
            chalk.Forget(s);
        }

        static readonly float[] Places = { -0.06f, 0.24f, -0.36f, 0.10f, -0.2f };

        /// <summary>Where a strap that is being pulled winds up, as long as it can be seen.</summary>
        public bool Winds(Strap s, out float3 at)
        {
            foreach (var v in on)
                if (v.Flying && v.S == s)
                {
                    at = v.Hand;
                    return true;
                }
            at = default;
            return false;
        }

        internal StrapView View(Strap s) => of[s.id];

        public void Relight(Strap s) => of[s.id]?.Relight(new Air(this));

        /// <summary>A strap has let go: the ones around it feel it.</summary>
        public void Jolt(StrapView from)
        {
            var at = from.S.Lay.Core(0, from.S.cutV);
            foreach (var v in on)
                if (v != from && !v.Flying)
                {
                    var d = distance(v.S.at * 8.8f, at);
                    if (d < 2.6f)
                        v.Shove(at, 0.034f * (1 - d / 3.2f));
                }
        }

        /// <summary>To work out anew how a whole strap lies is dear: only two of them in a frame.</summary>
        public bool Spare() => spare-- > 0;

        public void Update(float dt)
        {
            spare = 2;
            if (light != Game.Light)
            { // the quality was changed
                Drop();
                Empty();
                Fill();
            }
            if (!cam)
            {
                eyes = Camera.main;
                cam = eyes ? eyes.transform : null;
            }
            if (cam)
                eye = cam.position - Ball.Centre;
            Choose();
            var air = new Air(this);
            int live = 0;
            foreach (var v in on)
                if (v.Live)
                    live++;
            for (int i = on.Count - 1; i >= 0; i--)
            {
                var v = on[i];
                var s = v.S;
                if (v.Landed || !v.Flying && !s.on)
                {
                    Leave(i);
                    continue;
                }
                var want =
                    v.Flying || Game.HideHands ? StrapView.Mark.None
                    : s == straps.Target
                        ? s.cut ? StrapView.Mark.Pull
                            : StrapView.Mark.Cut
                    : s == straps.Next ? StrapView.Mark.Next
                    : StrapView.Mark.None;
                // with many in motion at once the farther ones move only in every second frame, and of those that are pulled the ones beside the first
                bool idle =
                    live > 3
                    && (tick + i) % 2 == 0
                    && (v.Flying ? !v.Mine || v.Slot > 0 : want == StrapView.Mark.None && distance(eye, s.at * 8.9f) > (light ? 1.5f : 2));
                v.Deep =
                    !light
                    && (
                        Deep >= 0 ? of[s.id] == v && Rank(s.id) < Deep
                        : want == StrapView.Mark.None && !v.Mine ? Rank(s.id) < (eyes && eyes.pixelWidth * eyes.pixelHeight > Large ? 2 : 6)
                        : true
                    );
                v.Update(dt, air, want, want == StrapView.Mark.Cut ? straps.TargetV : s.cutV, idle);
            }
            Dim(dt);
            chalk.Begin(eyes, dt);
            var loud = straps.Target ?? straps.Next;
            if (Game.HideHands)
                loud = null;
            chalk.Loud(loud != null ? of[loud.id] : null, straps.Target == null);
            if (Game.Playing && !Game.HideHands)
                foreach (var v in on)
                    if (v.Loose && !v.Flying && v.S != loud)
                    { // beside the one to pull a second line would only confuse, and where it hangs before that one there must be none at all
                        if (loud is { cut: true } && distance(v.S.at, loud.at) * BallShape.R < 3)
                            chalk.Cover(v);
                        else
                            chalk.Hint(v, eye, cam.forward);
                    }
            foreach (var v in on)
                if (v.Flying)
                    chalk.Cover(v);
            chalk.End();
        }

        /// <summary>How many straps are nearer to the eye than this one, not counting those that are too far away for anybody to see the difference.</summary>
        int Rank(int id)
        {
            for (int i = 0; i < count[0] && score[i] < 2.6f; i++)
                if (best[i] == id)
                    return i;
            return int.MaxValue;
        }

        /// <summary>What lies under a bitten strap is dark, so that the hole can be seen even where the twine below has the same colour.</summary>
        void Dim(float dt)
        {
            var s = straps.Target;
            float3 at = default;
            float wide = 0;
            bool any = s != null && of[s.id] != null && of[s.id].Hole(out at, out wide);
            dim = Mathf.MoveTowards(dim, any ? 0.8f : 0, dt * 8);
            if (any)
            {
                Shader.SetGlobalVector(WoundAlong, (Vector3)s.along / 0.2f);
                Vector4 across = (Vector3)s.across / Mathf.Max(wide, 0.05f);
                across.w = s.id;
                Shader.SetGlobalVector(WoundAcross, across);
                hole = (Vector3)at + Ball.Centre;
            }
            hole.w = dim;
            Shader.SetGlobalVector(Wound, hole);
        }

        void Choose()
        {
            if (straps.Target is { on: true, grow: >= 1 } t && of[t.id] == null)
                Take(t);
            if (straps.Next is { on: true, grow: >= 1 } x && of[x.id] == null)
                Take(x);
            if (++tick % 3 != 0 || !cam)
                return;
            Shader.SetGlobalFloat(Coarse, light ? 1 : 0);
            new NearJob
            {
                all = ribbons.lays,
                eye = eye,
                look = cam.forward,
                far = Far,
                best = best,
                score = score,
                count = count,
            }.Run();
            int want = Flat ? 0 : min(count[0], light ? Few : Full),
                have = 0;
            // first away with those that nobody needs any more
            for (int i = on.Count - 1; i >= 0; i--)
            {
                var v = on[i];
                if (v.Flying)
                    continue;
                have++;
                if (v.Busy)
                    continue;
                bool keep = false;
                for (int k = 0; k < want && !keep; k++)
                    keep = best[k] == v.S.id;
                if (keep)
                    continue;
                Leave(i);
                have--;
            }
            int budget = have < want / 2 ? 4 : 1; // somebody has just jumped here from far away
            for (int k = 0; k < want && budget > 0; k++)
            {
                var s = straps.All[best[k]];
                if (of[s.id] != null || !s.on)
                    continue;
                Take(s);
                budget--;
            }
        }
    }
}
