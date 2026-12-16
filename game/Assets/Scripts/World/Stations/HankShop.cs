using UnityEngine;

namespace BigTangle
{
    /// <summary>Hank's Tailgate: ring the bell on the counter and he opens his shelves.</summary>
    public sealed class HankShop : Station
    {
        public static HankShop I { get; private set; }
        static readonly Vector3 Counter = new(1.75f, 1.05f, 1.35f),
            Bell = new(1.60f, 1.12f, 1.30f);
        float open = -1,
            wait;
        int shelves;
        Interactable use;

        protected override void Start()
        {
            base.Start();
            I = this;
            shelves = Shelves();
            use = Interactable.On(gameObject, Counter, Label, Use, 3.6f);
            use.Size = 1.0f;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (I == this)
                I = null;
        }

        static int Shelves()
        {
            int n = 0;
            for (int i = 0; i < Content.Shelves.Length; i++)
                if (E.ShelfOpen(i))
                    n++;
            return n;
        }

        /// <summary>Hank has opened a shelf that the player has not looked at yet.</summary>
        public bool Fresh => shelves > 0 && Shelves() > shelves;

        string Label() =>
            !Place.Open || open >= 0 || wait > 0 ? null
            : Fresh ? "See what's new at Hank's"
            : "Ring for Hank";

        void Use()
        {
            open = 0;
            var at = transform.TransformPoint(Bell);
            Sfx.Play("striker_bell", at, 0.42f, 2.35f, 0.01f, 0, 30);
            Fx.Glow(at, new Color(1, 0.85f, 0.45f, 0.8f), 0.45f, 0.35f);
            Fx.Sparkle(at, new Color(1, 0.88f, 0.5f), 5, 0.15f);
        }

        /// <summary>The bell rings out for a moment before the shelves slide open. Walking off or pausing in that moment calls it off.</summary>
        void Update()
        {
            wait -= Time.deltaTime;
            if (open < 0)
                return;
            open += Time.deltaTime;
            if (open < 0.28f)
                return;
            open = -1;
            wait = 0.35f;
            if (!Game.Playing || (Player.I.Feet - transform.TransformPoint(Counter)).magnitude > 6)
                return;
            shelves = Shelves();
            Ui.Open(Panel.Shop);
        }
    }
}
