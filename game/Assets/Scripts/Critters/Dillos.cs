using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All four armadillos. Watches Save.dillos (0 = still at the ranch) and keeps the yarn they carry on their shells.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Dillos : MonoBehaviour
    {
        public static Dillos I { get; private set; }
        public readonly Dillo[] All = new Dillo[4];
        readonly int[] load = new int[4],
            pieces = new int[4],
            pick = new int[4];
        readonly Vector3[] spread = new Vector3[4];
        internal readonly List<Vector4> Crowd = new();

        void Awake()
        {
            I = this;
            Bus.OnSnapback += Snap;
            Bus.OnDayStart += Morning;
            Bus.OnDayEnd += Evening;
        }

        void Start()
        {
            for (int i = 0; i < 4; i++)
            {
                All[i] = new Dillo(i, transform);
                Crowd.Add(default);
            }
            Loose.I.OwnerAt = Where;
        }

        void OnDestroy()
        {
            Bus.OnSnapback -= Snap;
            Bus.OnDayStart -= Morning;
            Bus.OnDayEnd -= Evening;
            if (Loose.I && Loose.I.OwnerAt == Where)
                Loose.I.OwnerAt = null;
            if (I == this)
                I = null;
        }

        (Vector3 p, Quaternion q) Where(int owner)
        {
            var d = All[Mathf.Clamp(owner - 1, 0, 3)];
            return (d.Middle, d.Lie);
        }

        /// <summary>How many have a job.</summary>
        public int Working
        {
            get
            {
                int n = 0;
                foreach (var d in All)
                    if (d != null && d.Hired)
                        n++;
                return n;
            }
        }

        /// <summary>An armadillo in its own colours, for panels and pictures.</summary>
        public static GameObject Model(int id, bool curled, Transform parent)
        {
            var r = new DilloRig(id, parent);
            r.Curl(curled, true);
            r.Snap(DilloPose.Stand);
            r.Tick(0.02f, Vector3.zero, 0, Quaternion.identity, r.Shell);
            r.root.localPosition = Vector3.zero;
            return r.root.gameObject;
        }

        /// <summary>Nobody standing at this place in front of the hopper, and nobody on the way to it?</summary>
        internal bool Free(Vector3 p, Dillo me)
        {
            if (Player.I && (Player.I.Feet - p).sqrMagnitude < 1.5f * 1.5f)
                return false;
            foreach (var d in All)
                if (d != me && d.Hired && ((d.At - p).sqrMagnitude < 1.4f || d.Spot.HasValue && (d.Spot.Value - p).sqrMagnitude < 1.4f))
                    return false;
            return true;
        }

        /// <summary>A rocket went off.</summary>
        internal void Blast(Vector3 at, float reach)
        {
            foreach (var d in All)
                d?.Blast(at, reach);
        }

        void Snap(bool start)
        {
            if (start)
                foreach (var d in All)
                    d?.Fright();
        }

        void Morning()
        {
            foreach (var d in All)
                d?.Morning();
        }

        void Evening()
        {
            foreach (var d in All)
                d?.Drop();
        }

        void Update()
        {
            if (!Game.I || !Game.I.Ready || All[3] == null)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            bool playing = Game.Playing;
            Dillo loud = null;
            float near = 45 * 45;
            for (int i = 0; i < 4; i++)
            {
                var d = All[i];
                Crowd[i] = d.Hired ? new Vector4(d.At.x, d.At.y, d.At.z, d.rig.Curled ? d.rig.Shell + 0.12f : 0.3f) : default;
            }
            foreach (var d in All)
            {
                d.Tick(dt, playing);
                if (!d.Rolling || !playing || !Player.I)
                    continue;
                var m = (d.At - Player.I.Eye).sqrMagnitude;
                if (m < near)
                {
                    near = m;
                    loud = d;
                }
            }
            if (loud != null)
                Sfx.Loop("armadillo_roll", 0.15f + 0.45f * Mathf.Clamp01(loud.Pace / 5), 0.75f + loud.Pace * 0.06f, loud.At, 26);
            Stick(dt);
        }

        /// <summary>Yarn that stuck somewhere moves to its place on the shell, and makes room for its neighbours.</summary>
        void Stick(float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                load[i] = pieces[i] = 0;
                pick[i]++;
                spread[i] = Vector3.zero;
            }
            var all = Loose.I.All;
            var k = 1 - Mathf.Exp(-9 * dt);
            int count = all.Count;
            for (int o = 0; o < 4; o++)
                if (All[o].Load > 0)
                {
                    int n = 0;
                    foreach (var a in all)
                        if (a.state == Loose.State.Stuck && a.owner == o + 1)
                            n++;
                    if (n > 0)
                        pick[o] %= n;
                }
            for (int pass = 0; pass < 2; pass++) // first find the one whose turn it is, then push the others away from it
            {
                for (int i = 0; i < 4; i++)
                    if (pass == 1)
                        pieces[i] = 0;
                for (int i = 0; i < count; i++)
                {
                    var a = all[i];
                    if (a.state != Loose.State.Stuck || a.owner is < 1 or > 4)
                        continue;
                    int o = a.owner - 1,
                        n = pieces[o]++;
                    if (pass == 0)
                    {
                        load[o] += a.n;
                        if (n == pick[o])
                            spread[o] = a.hold.normalized;
                        continue;
                    }
                    var d = a.hold.normalized;
                    if (spread[o] != Vector3.zero && n != pick[o])
                    {
                        var off = d - spread[o];
                        var m = off.sqrMagnitude;
                        if (m < 0.30f)
                            d = (d + (off + Random.insideUnitSphere * 0.01f).normalized * ((0.55f - Mathf.Sqrt(m)) * 0.35f)).normalized;
                    }
                    a.hold = Vector3.Slerp(a.hold, d * (All[o].rig.Shell + (n >= 24 ? 0.24f : 0.07f) + 0.04f * a.size), k);
                    all[i] = a;
                }
            }
            for (int i = 0; i < 4; i++)
                All[i].Load = load[i];
        }
    }
}
