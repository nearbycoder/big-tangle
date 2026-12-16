using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>All six cats. Watches Save.cats (0 = still at the Cattery), so hiring and training only have to change the number.</summary>
    [DefaultExecutionOrder(-10)]
    public sealed class Cats : MonoBehaviour
    {
        public static Cats I { get; private set; }
        public readonly Cat[] All = new Cat[6];
        readonly List<Rocket> rockets = new();
        readonly System.Func<bool> snapping = () => Tension.Snapping,
            fizzing = () => I && I.rockets.Count > 0;
        int lit;
        float look;
        internal int Hires;

        void Awake()
        {
            I = this;
            Bus.OnSnapback += Snap;
            Bus.OnDayStart += Morning;
            Bus.OnDid += Did;
        }

        void Start()
        {
            for (int i = 0; i < 6; i++)
                All[i] = new Cat(i, transform);
            lit = Game.I.Save.stats.rockets;
        }

        void OnDestroy()
        {
            Bus.OnSnapback -= Snap;
            Bus.OnDayStart -= Morning;
            Bus.OnDid -= Did;
            if (I == this)
                I = null;
        }

        /// <summary>How many have a job.</summary>
        public int Working
        {
            get
            {
                int n = 0;
                foreach (var c in All)
                    if (c != null && c.Hired)
                        n++;
                return n;
            }
        }

        /// <summary>A cat in its own coat and hat, for panels and pictures.</summary>
        public static GameObject Model(int id, int level, Transform parent)
        {
            var r = new CatRig(id, parent);
            r.Wear(level, false);
            r.Snap(CatPose.Sit);
            r.Tick(0.02f);
            return r.root.gameObject;
        }

        void Snap(bool start)
        {
            if (start)
                foreach (var c in All)
                    c?.Fright(Ball.Centre, 40, snapping);
        }

        void Morning()
        {
            foreach (var c in All)
                c?.Morning();
        }

        void Did(Deed what, string detail, float amount)
        {
            if (what != Deed.Blast || rockets.Count == 0)
                return;
            var r = rockets[0];
            rockets.RemoveAt(0);
            if (!r)
                return;
            int tier = detail is { Length: 1 } ? detail[0] - '0' : 1;
            var reach = Content.RocketRadius[Mathf.Clamp(tier, 1, 3)] * Game.I.Econ.RocketSize + 1.1f;
            foreach (var c in All)
                c?.Blast(r.transform.position, reach);
            if (Dillos.I)
                Dillos.I.Blast(r.transform.position, reach + 1);
        }

        void Update()
        {
            if (!Game.I || !Game.I.Ready || All[5] == null)
                return;
            bool playing = Game.Playing;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            var n = Game.I.Save.stats.rockets;
            if (n != lit || rockets.Count > 0 && (look -= dt) < 0) // somebody lit something
            {
                lit = n;
                look = 0.35f;
                rockets.RemoveAll(r => !r);
                foreach (var r in FindObjectsByType<Rocket>())
                    if (!rockets.Contains(r))
                        rockets.Add(r);
                foreach (var r in rockets)
                foreach (var c in All)
                    c.Fright(r.transform.position, 6.5f, fizzing);
            }
            foreach (var c in All)
                c.Tick(dt, playing);
            if (playing)
                for (int i = 0; i < 6; i++)
                for (int j = 0; j < i; j++)
                {
                    Cat a = All[i],
                        b = All[j];
                    if (!a.Hired || !b.Hired)
                        continue;
                    var d = a.At - b.At;
                    var room = 0.36f * (a.rig.Size + b.rig.Size) - d.magnitude;
                    if (room <= 0)
                        continue;
                    if (d.sqrMagnitude < 1e-4f)
                        d = Random.onUnitSphere;
                    var push = Mathf.Min(room, 1.1f * dt);
                    a.Nudge(d, push * 0.5f);
                    b.Nudge(-d, push * 0.5f);
                }
        }
    }
}
