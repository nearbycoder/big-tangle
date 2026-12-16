using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>Something that happens in town for a while: a bus, a dust devil, a golden tumbleweed, a man with a clipboard.</summary>
    public abstract class Happening
    {
        /// <summary>For the strip in the HUD. Empty = it does not get one.</summary>
        public virtual string Title => "";

        /// <summary>How long the player has (or has to bear it).</summary>
        public float Left;

        /// <summary>Everything is gone, the next one may come.</summary>
        public bool Over { get; protected set; }

        /// <summary>True while it matters to the player. Afterwards people may still be walking home.</summary>
        public bool Live { get; protected set; } = true;
        protected readonly Transform Root;
        readonly List<UnityEngine.Object> mine = new();

        protected Happening(string name)
        {
            Root = new GameObject(name).transform;
            Root.SetParent(Events.I.transform, false);
        }

        /// <summary>Every frame while the player is in charge.</summary>
        public abstract void Tick(float dt);

        /// <summary>The player pulled straps quickly, one after another.</summary>
        public virtual void Run(int steps) { }

        public virtual void Snap() { }

        /// <summary>Takes everything away at once (night, loading, the finale).</summary>
        public virtual void Clear()
        {
            Over = true;
            Live = false;
            if (Root)
                UnityEngine.Object.Destroy(Root.gameObject);
            foreach (var o in mine)
                if (o)
                    UnityEngine.Object.Destroy(o);
            mine.Clear();
        }

        /// <summary>A mesh or material that has to go with it.</summary>
        protected T Own<T>(T o)
            where T : UnityEngine.Object
        {
            mine.Add(o);
            return o;
        }
    }

    /// <summary>Decides what happens in town and when. One thing at a time, never twice the same in a row, never in the player's way.</summary>
    public sealed class Events : MonoBehaviour
    {
        public static Events I { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => I = null;

        /// <summary>The id of what is going on ("bus", "devil", "weed", "inspector") or "". For the HUD. Setting it begins that thing, or stops everything.</summary>
        public string Now
        {
            get => now != null && now.Live && now.Title != "" ? id : "";
            set
            {
                if (string.IsNullOrEmpty(value))
                    Stop();
                else if (value != Now)
                    Begin(value);
            }
        }

        /// <summary>Seconds left of it, and how many there were.</summary>
        public float Left
        {
            get => Now == "" ? 0 : Mathf.Max(0, now.Left);
            set
            {
                if (now != null)
                    now.Left = value;
            }
        }
        public float Total { get; private set; }

        /// <summary>One line for the strip in the HUD. Changes while the inspector is here.</summary>
        public string Title => Now == "" ? "" : now.Title;

        /// <summary>Somebody or something is still out there, even when it no longer matters.</summary>
        public bool Busy => now != null;

        /// <summary>What is out there right now, or null.</summary>
        public Happening Current => now;
        public const float First = 40,
            Last = 50;
        const float Soonest = 100,
            Latest = 170,
            Rest = 28;

        /// <summary>What there is, and how long each needs before everybody is home again.</summary>
        static readonly Dictionary<string, (Func<Happening> make, float needs)> Kinds = new()
        {
            ["bus"] = (() => new TourBus(), 110),
            ["devil"] = (() => new DustDevil(), 36),
            ["weed"] = (() => new GoldenWeed(true), 30),
            ["inspector"] = (() => new Inspector(), 84),
            ["tumble"] = (() => new GoldenWeed(false), 40),
        };
        static readonly string[] Regular = { "bus", "devil", "weed", "inspector" };
        Happening now;
        string id = "",
            last = "";
        float wait = 120,
            sinceStart;
        readonly List<string> bag = new();
        int tumbles;

        void Awake()
        {
            I = this;
            var motel = Town.Find("motel");
            Arcade.Place(motel?.go ? motel.go.transform : null);
            Bus.OnDayStart += Morning;
            Bus.OnDayEnd += Evening;
            Bus.OnRun += Run;
            Bus.OnSnapback += Snapped;
        }

        void OnDestroy()
        {
            Bus.OnDayStart -= Morning;
            Bus.OnDayEnd -= Evening;
            Bus.OnRun -= Run;
            Bus.OnSnapback -= Snapped;
            if (Game.I?.Econ != null)
                Game.I.Econ.priceBoost = 1;
            if (I == this)
                I = null;
        }

        void Run(int steps, float _) => now?.Run(steps);

        void Snapped(bool start)
        {
            if (start)
                now?.Snap();
        }

        void Morning()
        {
            Stop();
            wait = UnityEngine.Random.Range(Soonest, Latest);
            tumbles = 0;
        }

        void Evening()
        {
            if (Game.I)
                Game.I.Econ.priceBoost = 1;
            StartCoroutine(Sweep());
        }

        /// <summary>Clears the yard behind the curtain, so that nobody vanishes while you look.</summary>
        IEnumerator Sweep()
        {
            while (!Game.Playing && Ui.Now != Panel.PaySlip)
                yield return null;
            if (!Game.Playing)
                Stop();
        }

        /// <summary>Starts something right now, whatever the clock says. False = there is no such thing.</summary>
        public bool Begin(string what)
        {
            if (!Kinds.TryGetValue(what, out var k))
                return false;
            Stop();
            id = last = what;
            sinceStart = 0;
            wait = UnityEngine.Random.Range(Soonest, Latest);
            now = k.make();
            Total = now.Left;
            return true;
        }

        /// <summary>Ends it on the spot and puts prices back.</summary>
        public void Stop()
        {
            if (now != null)
            {
                now.Clear();
                now = null;
            }
            id = "";
            if (Game.I?.Econ != null)
                Game.I.Econ.priceBoost = 1;
        }

        void Update()
        {
            if (!Game.I || !Game.I.Ready || !Game.Playing)
                return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            sinceStart += dt;
            if (now != null && Game.I.Finale)
                Stop();
            if (now != null)
            {
                now.Tick(dt);
                if (now.Over)
                {
                    now.Clear();
                    now = null;
                    id = "";
                    wait = Mathf.Max(wait, Rest);
                }
                wait = Mathf.Max(wait - dt, 0);
                return;
            }
            if ((wait -= dt) > 0)
                return;
            if (Pick() is { } next)
                Begin(next);
            else
                wait = 4;
        }

        /// <summary>What could start now? null = nothing, ask again later.</summary>
        public string Pick()
        {
            var g = Game.I;
            float clock = g.Save.clock,
                rest = g.Econ.DaySeconds - Last - clock;
            if (clock < First || g.Finale || g.Scene || Tension.Snapping || Tension.Value > 80)
                return null;
            if (g.Save.day < 2)
            {
                if (clock < 300 || tumbles > 1 || rest < Kinds["tumble"].needs)
                    return null;
                tumbles++;
                return "tumble";
            }
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < bag.Count; i++)
                {
                    var w = bag[i];
                    if (w == last || rest < Kinds[w].needs || w == "inspector" && Tension.Value > 42)
                        continue;
                    bag.RemoveAt(i);
                    return w;
                }
                var left = new List<string>(bag);
                bag.Clear();
                foreach (var w in Regular)
                    if (!left.Contains(w))
                        bag.Insert(UnityEngine.Random.Range(0, bag.Count + 1), w);
                bag.InsertRange(0, left);
            }
            return null;
        }
    }
}
