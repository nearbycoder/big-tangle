using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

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

            public Air(StrapStage stage, float3 eye)
            {
                this.stage = stage;
                ribbons = stage.ribbons;
                verts = stage.verts;
                this.eye = eye;
            }
        }

        const int Full = 32,
            Few = 11; // with Game.Light
        const float Far = 9;

        /// <summary>For comparing: no strands, only ribbons.</summary>
        internal static bool Flat;
        static readonly int Coarse = Shader.PropertyToID("_BT_Coarse");
        readonly Straps straps;
        readonly Ribbons ribbons;
        readonly Transform parent;
        readonly NativeArray<StrandJob.Vert> verts;
        readonly List<StrapView> on = new(48),
            off = new(48);
        readonly StrapView[] of = new StrapView[Straps.Count];
        readonly Outline chalk = new();
        NativeArray<int> best,
            count;
        NativeArray<float> score;
        Camera eyes;
        Transform cam;
        float3 eye;
        int tick;

        public StrapStage(Straps straps, Ribbons ribbons, Transform parent)
        {
            this.straps = straps;
            this.ribbons = ribbons;
            this.parent = parent;
            verts = new((Twines.Most * 2 * StrandJob.Rings + Twines.Most * 6 * StrandJob.Tuft) * 6, Allocator.Persistent);
            best = new(Full, Allocator.Persistent);
            score = new(Full, Allocator.Persistent);
            count = new(1, Allocator.Persistent);
        }

        public void Dispose()
        {
            foreach (var v in on)
                v.Dispose();
            foreach (var v in off)
                v.Dispose();
            chalk.Dispose();
            verts.Dispose();
            best.Dispose();
            score.Dispose();
            count.Dispose();
        }

        StrapView Take(Strap s)
        {
            int n = Twines.Strands(s.kind),
                pick = off.Count - 1;
            for (int i = 0; i < off.Count; i++)
                if (off[i].Strands == n && off[i].Light == Game.Light)
                    pick = i;
            StrapView v;
            if (pick >= 0 && off[pick].Light == Game.Light)
            {
                v = off[pick];
                off.RemoveAt(pick);
            }
            else
                v = new StrapView(parent, Lib.I.strand, Game.Light);
            on.Add(v);
            of[s.id] = v;
            v.Take(s, new Air(this, eye));
            straps.Touch(s);
            return v;
        }

        void Leave(int i)
        {
            var v = on[i];
            if (of[v.S.id] == v)
                of[v.S.id] = null;
            if (!v.Flying)
                straps.Touch(v.S);
            v.Leave();
            on.RemoveAt(i);
            if (v.Light == Game.Light)
                off.Add(v);
            else
                v.Dispose(); // the quality was changed
        }

        /// <summary>The strap leaves the ball. With very many at once only the nearest ones can be seen doing it.</summary>
        public void Pull(Strap s, float3 to, float time)
        {
            int flying = 0;
            foreach (var x in on)
                if (x.Flying)
                    flying++;
            var v = of[s.id];
            if (v == null && flying >= (Game.Light ? 6 : 16))
                return;
            v ??= Take(s);
            v.Pull(to, time);
            s.shown = false;
            of[s.id] = null;
        }

        public void Relight(Strap s) => of[s.id]?.Relight(new Air(this, eye));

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

        public void Update(float dt)
        {
            if (!cam)
            {
                eyes = Camera.main;
                cam = eyes ? eyes.transform : null;
            }
            if (cam)
                eye = cam.position - Ball.Centre;
            Choose();
            var air = new Air(this, eye);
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
                v.Update(dt, air, want, want == StrapView.Mark.Cut ? straps.TargetV : s.cutV);
            }
            chalk.Clear(eyes);
            foreach (var v in on)
                if (v.Shown > 0)
                    chalk.Add(v);
        }

        void Choose()
        {
            if (straps.Target is { on: true, grow: >= 1 } t && of[t.id] == null)
                Take(t);
            if (straps.Next is { on: true, grow: >= 1 } x && of[x.id] == null)
                Take(x);
            if (tick++ % 3 != 0 || !cam)
                return;
            Shader.SetGlobalFloat(Coarse, Game.Light ? 1 : 0);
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
            int want = Flat ? 0 : min(count[0], Game.Light ? Few : Full),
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
                for (int k = 0; k < want && !keep && v.Light == Game.Light; k++)
                    keep = best[k] == v.S.id;
                if (keep)
                    continue;
                Leave(i);
                have--;
            }
            int budget = have < want / 2 ? 12 : 2; // somebody has just jumped here from far away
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
