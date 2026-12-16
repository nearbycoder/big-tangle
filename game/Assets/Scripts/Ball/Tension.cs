using UnityEngine;

namespace BigTangle
{
    /// <summary>How tight the ball is, 0..100, and what happens when it cannot take any more.</summary>
    public sealed class Tension : MonoBehaviour
    {
        public static Tension I { get; private set; }
        public static float Value => Game.I ? Game.I.Save.tension : 0;

        /// <summary>A tight ball gives more: the reward for pushing your luck.</summary>
        public static float Yield =>
            Value >= 85 ? 1.35f
            : Value >= 60 ? 1.15f
            : 1f;
        public static bool Snapping => I && I.snap > 0;
        public const float SnapSeconds = 12f;
        public const float SlackOpens = 55f;
        float snap,
            quiet,
            hum,
            bark;
        int level;
        bool inside;
        static readonly System.Random rng = new();

        void Awake() => I = this;

        public static void Add(float amount, float strain = 0)
        {
            if (!I || Snapping || !Game.Playing)
                return;
            var s = Game.I.Save;
            float ease = s.chore < 2 ? 0.45f : 1f;
            s.tension = Mathf.Min(Game.I.Finale ? 90 : 100, s.tension + amount * ease * (1 + strain * 1.2f) * Game.I.Econ.Tightness);
            if (amount > 0.05f)
                I.quiet = 0;
            if (strain > 0.8f && I.bark <= 0)
            {
                I.bark = 45;
                Game.Bark("spot");
            }
        }

        public static void Calm(float amount)
        {
            if (Game.I)
                Game.I.Save.tension = Mathf.Max(0, Game.I.Save.tension - amount);
        }

        void Update()
        {
            if (!Game.Playing || !Ball.I || !Ball.I.Ready)
                return;
            var s = Game.I.Save;
            float dt = Time.deltaTime,
                v = s.tension;
            quiet += dt;
            bark -= dt;
            if (snap > 0)
            {
                Snap(dt);
                return;
            }
            if (quiet > 6 && Game.I.Chores.Now?.deed != Deed.Snapback)
                s.tension = Mathf.Max(0, v - dt * (quiet > 20 ? 0.22f : 0.12f)); // it never lets go while the insurance man is waiting for it
            int now =
                v >= 85 ? 2
                : v >= 60 ? 1
                : 0;
            if (now > level)
            {
                Game.Bark(now == 2 ? "tight" : "taut");
                Sfx.Play("creak", Ball.Centre, 0.8f, 1, 0.1f, 0.5f, 80);
                Bus.Shake(0.15f * now);
            }
            level = now;
            if (!s.slackOpen && v >= SlackOpens)
            {
                s.slackOpen = true;
                Game.I.Chores.Unlock("slack", "The Slack Shack");
                Game.Bark("slackopen");
            }
            // the ball hums, and the hum climbs like a tuning string
            hum = Mathf.Lerp(hum, v / 100, dt * 2);
            var near = Player.I ? Mathf.InverseLerp(40, 6, Vector3.Distance(Player.I.Eye, Ball.Centre)) : 0;
            Sfx.Loop("hum_loop", (0.10f + hum * 0.5f) * (0.25f + 0.75f * near), 0.75f + hum * 0.95f);
            Sfx.Tense = Mathf.InverseLerp(50, 90, v);
            if (v > 70 && Random.value < dt * 0.35f)
                Sfx.Play("creak", Ball.Centre, 0.5f, 1 + hum * 0.4f, 0.1f, 0.5f, 70);
            Shader.SetGlobalFloat("_BT_Tension", hum);
            if (v >= 100 && !Game.I.Finale)
                Begin();
        }

        public void Begin()
        {
            if (snap > 0)
                return;
            snap = SnapSeconds;
            Game.Bark("snap");
            Bus.Snapback(true);
            Sfx.Play("twang_warning", Ball.Centre, 1, 1, 0, 0, 120);
            Game.I.Save.stats.snapbacks++;
            inside = Player.I && Ball.I.Depth(Player.I.Feet) > 0.6f;
        }

        void Snap(float dt)
        {
            var was = SnapSeconds - snap;
            snap -= dt;
            var t = SnapSeconds - snap;
            bool At(float x) => was < x && t >= x;
            Sfx.Loop("hum_loop", 0.7f, 2.1f - Mathf.Clamp01(t / 9) * 1.3f);
            Shader.SetGlobalFloat("_BT_Tension", 1.3f);
            if (At(1.4f))
            {
                Sfx.Play("snapback", Ball.Centre, 1, 1, 0, 0, 160);
                Bus.Shake(1);
                Ball.I.Wind(0.42f, 6.2f);
                Ball.I.Regrow(0.30f);
                Loose.I.Swirl(6.6f);
                if (Player.I)
                {
                    var d = Ball.I.Depth(Player.I.Feet);
                    inside |= d > 0.6f;
                    if (d > -2.5f)
                        Player.I.SpitOut();
                }
            }
            if (t > 1.4f && t < 8)
            {
                Bus.Shake(dt * 1.2f);
                Game.I.Save.tension = Mathf.Lerp(100, 12, (t - 1.4f) / 6.6f);
            }
            if (At(8.2f))
            {
                Sfx.Play("button_burst", Ball.Centre, 1, 1, 0, 0, 120);
                int n = 10 + rng.Next(8);
                for (int i = 0; i < n; i++)
                {
                    var d = Random.onUnitSphere;
                    d.y = Mathf.Abs(d.y) * 0.7f + 0.1f;
                    Loose.I.Spawn(Mat.Button, Ball.Centre + d * 9.4f, d * Random.Range(4f, 9f));
                }
            }
            if (snap > 0)
                return;
            snap = 0;
            level = 0;
            Game.I.Save.tension = 12;
            Bus.Snapback(false);
            Game.Bark("snapend");
            Bus.Did(Deed.Snapback);
            if (inside)
                Game.I.Ribbon("farm");
        }
    }
}
