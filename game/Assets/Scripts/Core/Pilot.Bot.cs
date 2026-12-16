#if UNITY_EDITOR || BT_DEV
using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>The pilot's body: turns, walks and presses buttons like a person would, through the same controls.</summary>
    public sealed partial class Pilot
    {
        static Player P => Player.I;
        static SaveData S => Game.I.Save;
        static Econ E => Game.I.Econ;

        /// <summary>Turns towards a point. True when it is in the crosshair.</summary>
        static bool Face(Vector3 target, float speed = 14)
        {
            var d = Quaternion.Inverse(Quaternion.LookRotation(P.Forward, P.Up)) * (target - P.Eye);
            var yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var pitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            var dp = pitch - P.Pitch;
            Controls.Bot.look = new Vector2(Mathf.Clamp(yaw, -speed, speed), Mathf.Clamp(-dp, -speed, speed));
            return Mathf.Abs(yaw) < 2.5f && Mathf.Abs(dp) < 2.5f;
        }

        static void Idle() => Controls.Bot = default;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Walks on the ground to a place, round the ball if it is in the way.</summary>
        IEnumerator Walk(Vector3 to, float within = 1.2f, float limit = 25)
        {
            float t = 0,
                stuck = 0;
            var last = P.Feet;
            int side = 0;
            while (Flat(P.Feet, to) > within && t < limit)
            {
                if (!Game.Playing)
                {
                    Idle();
                    yield return null;
                    t += Time.deltaTime;
                    continue;
                }
                var a = new Vector2(P.Feet.x, P.Feet.z);
                var b = new Vector2(to.x, to.z);
                var d = b - a;
                var k = Mathf.Clamp01(Vector2.Dot(-a, d) / Mathf.Max(0.01f, d.sqrMagnitude));
                var near = a + d * k;
                const float ring = 11.5f;
                var goal = b;
                if (near.magnitude < ring && k > 0.02f && k < 0.98f)
                {
                    var turn =
                        side != 0 ? side
                        : Cross(a, b) >= 0 ? 1
                        : -1;
                    var ang = Mathf.Atan2(a.y, a.x) + turn * 0.45f;
                    goal = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Mathf.Max(ring + 0.8f, a.magnitude * 0.9f);
                }
                var at = new Vector3(goal.x, 0, goal.y);
                Face(at + Vector3.up * 1.5f, 10);
                Controls.Bot.move = Vector2.up;
                Controls.Bot.sprint = true;
                t += Time.deltaTime;
                stuck += Time.deltaTime;
                if (stuck > 0.8f)
                {
                    if ((P.Feet - last).magnitude < 0.5f)
                    {
                        side = side == 0 ? 1 : -side;
                        for (float s = 0; s < 0.6f; s += Time.deltaTime)
                        {
                            Controls.Bot.move = new Vector2(side, -0.3f);
                            Controls.Bot.jump = s < 0.1f;
                            yield return null;
                        }
                        Controls.Bot.jump = false;
                    }
                    last = P.Feet;
                    stuck = 0;
                }
                yield return null;
            }
            Idle();
            yield return null;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        readonly System.Collections.Generic.Dictionary<Strap, float> bad = new();

        /// <summary>Snips and pulls straps the way a person does: cuts what is in reach, pulls it, steps on when there is nothing left.</summary>
        IEnumerator Straps(int want, float limit)
        {
            float t = 0;
            int start = S.stats.straps;
            while (S.stats.straps - start < want && t < limit && Game.Playing)
            {
                Strap best = null;
                float bd = 1e9f;
                var look = P.Look;
                foreach (var s in Ball.I.straps.All)
                {
                    if (!s.on || s.grow < 0.7f || bad.TryGetValue(s, out var until) && until > S.stats.seconds)
                        continue;
                    var p = (Vector3)(s.at * 8.85f) + Ball.Centre;
                    if (p.y > 4.4f)
                        continue;
                    var d = p - P.Eye;
                    var m = d.magnitude;
                    if (Vector3.Dot(d, (Vector3)s.at) > 0.3f * m)
                        continue;
                    var cost = Mathf.Max(0, m - 2.9f) * 2.2f + Vector3.Angle(look, d) / 70 + (s.cut ? -0.6f : 0);
                    if (cost < bd)
                    {
                        bd = cost;
                        best = s;
                    }
                }
                if (best == null)
                {
                    bad.Clear();
                    var a = Mathf.Atan2(P.Feet.z, P.Feet.x) + 0.7f;
                    yield return Walk(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 9, 0.8f, 6);
                    t += 1.5f;
                    continue;
                }
                var at = (Vector3)(best.at * 8.85f) + Ball.Centre;
                float k = 0;
                for (; k < 3.2f && best.on && Game.Playing; k += Time.deltaTime)
                {
                    t += Time.deltaTime;
                    bool on = Face(at, 22);
                    var now = Hands.I.AimStrap;
                    var far = (at - P.Eye).magnitude;
                    bool loose = Hands.I.Says == Hands.Sign.Pull; // then the other button does nothing
                    Controls.Bot.cut = !loose && now != null && !now.cut && (on || now == best);
                    Controls.Bot.take = loose || now != null && now.cut || best.cut && on;
                    Controls.Bot.sprint = far > 5;
                    Controls.Bot.move =
                        far > 2.9f ? Vector2.up
                        : far < 1.5f ? Vector2.down
                        : Vector2.zero;
                    yield return null;
                }
                Idle();
                if (best.on)
                    bad[best] = S.stats.seconds + 25;
            }
            Idle();
            yield return null;
        }

        IEnumerator Collect(float limit)
        {
            for (float t = 0; t < limit && E.BasketCount < E.BasketSize; t += Time.deltaTime)
            {
                Vector3? best = null;
                float bd = 1e9f;
                foreach (var a in Loose.I.All)
                {
                    if (a.state is not (Loose.State.Free or Loose.State.Rest))
                        continue;
                    var d = (a.p - P.Eye).magnitude;
                    if (d < bd)
                    {
                        bd = d;
                        best = a.p;
                    }
                }
                if (best == null)
                    break;
                Face(best.Value, 18);
                Controls.Bot.take = true;
                Controls.Bot.move = bd > E.GatherReach * 0.8f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            Idle();
            yield return null;
        }

        IEnumerator Work()
        {
            yield return Fresh();
            Hour(10);
            yield return Walk(new Vector3(0, 0, -13), 1);
            Check(Flat(P.Feet, new Vector3(0, 0, -13)) < 2, "walks to the ball");
            yield return Shot("work_0");
            int left = Ball.I.straps.Left;
            var run = Straps(10, 60);
            int n = 0;
            while (run.MoveNext())
            {
                if (n++ % 90 == 60 && n < 600)
                    yield return Shot("work_" + n / 90);
                else
                    yield return run.Current;
            }
            Check(Ball.I.straps.Left <= left - 10, "pulled straps: " + (left - Ball.I.straps.Left));
            yield return Wait(1);
            yield return Shot("work_pulled");
            yield return Collect(15);
            Check(E.BasketCount > 12, "gathered " + E.BasketCount);
            yield return Shot("work_gathered");
            S.items.Add("rake_1");
            P.Place(new Vector3(0, 0, -6.6f), 0);
            for (int i = 0; i < 70; i++)
            {
                Face(Ball.Centre + new Vector3(0, -6.2f, -5), 20);
                Controls.Bot.cut = true;
                if (i == 40)
                    yield return Shot("work_rake");
                yield return null;
            }
            Idle();
            Tension.I.Begin();
            yield return Wait(3);
            P.Frozen = false;
            yield return Shot("work_snap");
            yield return Wait(11);
        }
    }
}
#endif
