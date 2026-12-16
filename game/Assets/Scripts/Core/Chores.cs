using UnityEngine;

namespace BigTangle
{
    /// <summary>Dot's list. One chore at a time, done the moment it is done.</summary>
    public sealed class Chores
    {
        readonly SaveData s;
        readonly Econ econ;
        float wait = -1;

        public Chores(SaveData s, Econ econ)
        {
            this.s = s;
            this.econ = econ;
            Bus.OnDid += Did;
        }

        public void Dispose() => Bus.OnDid -= Did;

        public ChoreDef Now => s.choreOpen && s.chore < Content.Chores.Length ? Content.Chores[s.chore] : null;
        public float Progress => s.choreProgress;
        public bool AllDone => s.chore >= Content.Chores.Length;

        public void Tick(float dt)
        {
            if (s.choreOpen || AllDone || !s.started)
                return;
            if (wait < 0)
                wait = s.chore == 0 ? 2.5f : 1.8f;
            if ((wait -= dt) > 0)
                return;
            wait = -1;
            s.choreOpen = true;
            s.choreProgress = 0;
            var c = Content.Chores[s.chore];
            Bus.ChoreStart(c);
            Already(c);
        }

        /// <summary>Some things may have been done before anybody asked.</summary>
        void Already(ChoreDef c)
        {
            float have = c.deed switch
            {
                Deed.BuyCat => Count(s.cats),
                Deed.BuyDillo => Count(s.dillos),
                Deed.CatLevel => Mathf.Max(s.cats),
                Deed.Pin => s.pins.Count,
                Deed.OldKnot => s.knownMats.Contains("Knot") ? 1 : 0,
                Deed.TouchSilk => s.bands > 0 ? 1 : 0,
                Deed.Unwind => s.bands,
                _ => 0,
            };
            if (have > 0)
                Set(Mathf.Min(have, c.count));
        }

        static int Count(int[] a)
        {
            int n = 0;
            foreach (var k in a)
                if (k > 0)
                    n++;
            return n;
        }

        void Did(Deed deed, string detail, float amount)
        {
            var c = Now;
            if (c == null || c.deed != deed)
                return;
            if (c.detail != null && c.detail != detail)
                return;
            switch (deed)
            {
                case Deed.Run:
                case Deed.CatLevel:
                case Deed.Unwind:
                    Set(Mathf.Max(s.choreProgress, amount));
                    break; // the best so far counts
                default:
                    Set(s.choreProgress + amount);
                    break;
            }
        }

        void Set(float v)
        {
            var c = Now;
            if (c == null)
                return;
            s.choreProgress = Mathf.Min(v, c.count);
            Bus.ChoreProgress();
            if (s.choreProgress + 0.001f >= c.count)
                Finish();
        }

        public void Finish()
        {
            var c = Now;
            if (c == null)
                return;
            s.choreOpen = false;
            s.chore++;
            s.choreProgress = 0;
            wait = 2.6f; // the list hangs there with its stamp until then
            Bus.ChoreDone(c);
            if (c.pay > 0)
            {
                var pay = c.pay * econ.Legacy;
                s.todayChores += pay;
                econ.Earn(pay, "Chore done");
            }
            if (c.unlock != null)
                Unlock(c.unlock, c.unlockName);
            Bus.Say(Speaker.Dot, c.done);
        }

        public void Unlock(string id, string name)
        {
            if (s.unlocked.Contains(id))
                return;
            s.unlocked.Add(id);
            Bus.Banner(name, id.StartsWith("shelf") ? "New things for sale" : "Now open");
            Bus.Unlock(id);
        }
    }
}
