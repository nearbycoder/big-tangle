using System.Text;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The diner is only open for breakfast, but the door has a bell and somebody always answers.</summary>
    public sealed class Diner : Station
    {
        static readonly Vector3 Door = new(1.72f, 1.35f, 1.55f);
        float wait,
            light;
        Light glow;
        int said = -1;
        bool knocked;
        static readonly string[] Hungry =
        {
            "We do breakfast, hon. Seven sharp. Come hungry.",
            "Grill's off. I'm just here for the radio.",
            "You want lunch? In this town?",
        };
        static readonly string[] Fed =
        {
            "You already ate. I watched you.",
            "Kitchen's closed. The pie is decorative till morning.",
            "Nope. Seven o'clock. Same stool.",
            "I can do you a toothpick.",
            "We're out of everything but the menu.",
            "That bell's for emergencies. And for you, apparently.",
        };
        static readonly string[] Dark =
        {
            "Closed, hon. Even the coffee's asleep.",
            "Go to bed. Eggs don't come any sooner.",
            "Moths are in the pie case. Don't ask.",
        };

        protected override void Start()
        {
            base.Start();
            Interactable.On(gameObject, Door, Label, Use, 3.0f).Size = 0.7f;
            glow = Smith.Lamp(transform, Door + new Vector3(0, 0.2f, 0.5f), new Color(1, 0.80f, 0.5f), 4);
        }

        string Label() =>
            wait > 0 ? null
            : Game.I.Hour >= 18.5f ? "Knock at the diner"
            : "Ask about breakfast";

        void Use()
        {
            wait = 2.2f;
            light = 1;
            knocked = true;
            var at = transform.TransformPoint(Door);
            Sfx.Play("door", at, 0.7f, 1.1f);
            Sfx.Play("striker_bell", at, 0.22f, 2.6f, 0.02f, 0, 30);
            Fx.Puff(at + transform.forward * 0.3f, new Color(1, 0.96f, 0.88f), 3, 0.2f, 0.8f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            wait -= dt;
            light = Mathf.MoveTowards(light, wait > 0.6f ? 1 : 0, dt * 3);
            if (glow)
            {
                glow.intensity = light * 3;
                glow.enabled = light > 0.01f;
            }
            if (!knocked || wait > 1.75f)
                return;
            knocked = false;
            if (!Game.Playing)
                return;
            var lines =
                Game.I.Hour >= 18.5f ? Dark
                : S.perks.Count == 0 ? Hungry
                : Fed;
            said = (said + 1) % lines.Length;
            Bus.Say(Speaker.Waitress, lines[said]);
            if (S.perks.Count > 0)
                Bus.Note(Eaten());
        }

        /// <summary>The player's tab: "Eaten so far: Short Stack x2, Cherry Pie".</summary>
        public static string Eaten()
        {
            var t = new StringBuilder("Eaten so far: ");
            int n = 0;
            foreach (var p in Content.Perks)
            {
                var k = E.Perk(p.id);
                if (k == 0)
                    continue;
                if (n++ > 0)
                    t.Append(", ");
                t.Append(p.name);
                if (k > 1)
                    t.Append(" x").Append(k);
            }
            return n == 0 ? "Nothing eaten yet" : t.ToString();
        }
    }
}
