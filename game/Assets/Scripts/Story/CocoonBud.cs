using System.Collections;
using UnityEngine;

namespace BigTangle
{
    /// <summary>After the eighth thread: the bud opens, somebody wakes up, sneezes, and climbs into two hands. From here on she goes where the player goes.</summary>
    public sealed partial class Cocoon
    {
        Curio pearlThing;
        float missing,
            settle;
        bool first = true,
            greeted;
        EndingCrowd crowd;
        EndingMoths moths;
        Worsted worsted;

        IEnumerator Wake()
        {
            while (!Game.Playing || !Inside || Hands.I.Carrying && !Hands.I.carried.pearl)
            {
                if (Game.Playing && Inside && Hands.I.Carrying)
                    Hands.I.Drop(1);
                yield return null;
            }
            var g = Game.I;
            var cam = P.Cam.transform;
            g.Scene = true;
            P.Frozen = true;
            Game.HideHands = true;
            P.Velocity = Vector3.zero;
            Sfx.Duck(0.25f);
            var pearl = Pearl.Make(transform);
            var seat = bud ? bud : cocoon;
            pearl.Now = Pearl.Mood.Asleep;
            pearl.Scale = 0.95f;
            pearl.gameObject.SetActive(false);
            Vector3 from = cam.position;
            var turn = cam.rotation;
            float fov = P.Cam.fieldOfView;
            var side = P.Eye - home;
            side.y = 0;
            side.Normalize();
            var mid = home + Vector3.up * (1.15f * Size);
            Vector3 Stand(float far, float up)
            {
                var p = mid + side * far + Vector3.up * up;
                var d = p - C;
                return d.magnitude > 2.5f ? C + d.normalized * 2.5f : p;
            }
            float goal = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg;
            Vector3 at = from,
                look = from + turn * Vector3.forward;
            // ---- the last strand runs off by itself
            for (float t = 0, n = 0; t < 2.6f; t += Time.deltaTime)
            {
                float k = EndingKit.Ease(t / 2.6f);
                at = Vector3.Lerp(from, Stand(1.75f, 0.28f), EndingKit.Ease(t / 2.2f));
                cam.SetPositionAndRotation(at, Quaternion.Slerp(turn, Quaternion.LookRotation(mid - at), EndingKit.Ease(t / 1.6f)));
                cocoon.position = Vector3.Lerp(cocoon.position, home, EndingKit.Follow(4, Time.deltaTime));
                cocoon.rotation = Quaternion.Slerp(
                    cocoon.rotation,
                    Quaternion.Euler(0, goal + 900 * (1 - k) * Mathf.Clamp01(t), 0),
                    EndingKit.Follow(12, Time.deltaTime)
                );
                strand.SetFloat("_Cut", Mathf.Lerp(strandLen, -0.1f, k * k));
                if (core)
                    core.transform.localScale = Vector3.one * (1 - 0.15f * k);
                if (t > n)
                {
                    n += 0.16f;
                    Sfx.Play("plink_" + Mathf.Clamp((int)(t / 2.6f * 16) + 1, 1, 16).ToString("00"), C, 0.3f, 1, 0);
                    Fx.Sparkle(mid + Random.insideUnitSphere * 0.6f, Warm, 4, 0.5f);
                }
                yield return null;
            }
            if (core)
            {
                for (float t = 0; t < 0.5f; t += Time.deltaTime)
                {
                    core.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 0.02f, t / 0.5f);
                    yield return null;
                }
                core.SetActive(false);
                core.transform.localScale = Vector3.one;
            }
            solid.enabled = false;
            Sfx.Duck(0);
            yield return new WaitForSeconds(0.7f);
            // ---- the bud
            S.sawPearl = true;
            pearl.gameObject.SetActive(true);
            var nest = seat.TransformPoint(new Vector3(0, 0.12f, 0.02f));
            pearl.transform.SetPositionAndRotation(nest, Quaternion.Euler(0, goal, 0));
            Sfx.Play("creak", mid, 0.14f, 2.2f);
            Sfx.Play("chord_10", null, 0.35f, 0.5f, 0);
            Fx.Glow(nest, Warm, 4.5f, 1.4f);
            ripple = 1;
            ring = 0.05f;
            touchAt = Vector3.zero;
            var near = Stand(1.02f, -0.12f);
            from = at;
            for (float t = 0; t < 2.9f; t += Time.deltaTime)
            {
                Open(EndingKit.Over(t / 1.5f, 1.2f));
                var k = EndingKit.Ease(t / 2.8f);
                at = Vector3.Lerp(from, near, k);
                cam.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Lerp(mid, pearl.Face, k) - at));
                P.Cam.fieldOfView = Mathf.Lerp(fov, 46, k);
                yield return null;
            }
            void Watch()
            {
                var want = Quaternion.LookRotation(pearl.Face - Vector3.up * 0.05f - cam.position);
                cam.rotation = Quaternion.Slerp(cam.rotation, want, EndingKit.Follow(5, Time.deltaTime));
                cam.position = at + new Vector3(Mathf.Sin(Time.time * 0.6f), Mathf.Sin(Time.time * 0.8f), 0) * 0.006f;
            }
            IEnumerator Still(float s)
            {
                for (float t = 0; t < s; t += Time.deltaTime)
                {
                    Watch();
                    yield return null;
                }
            }
            Sfx.Play("cat_purr", null, 0.10f, 1.5f);
            yield return Still(1.7f);
            pearl.Nod = 0.3f;
            yield return Still(0.25f);
            pearl.Nod = 0;
            yield return Still(0.5f);
            pearl.Now = Pearl.Mood.Calm;
            pearl.Shut = 0.5f;
            pearl.Gaze = pearl.Face + pearl.transform.forward + Vector3.down * 0.5f;
            yield return Still(0.8f);
            pearl.Sneeze();
            Sfx.Play("pearl_coo", null, 0.35f, 1.5f);
            yield return Still(0.8f);
            Sfx.Play("armadillo_pop", null, 0.35f, 1.9f);
            var nose = pearl.Face + pearl.transform.forward * 0.2f;
            Fx.Strands(nose, pearl.transform.forward + Vector3.up * 0.4f, new Color(1, 0.96f, 0.88f), 16);
            Fx.Sparkle(nose, new Color(1, 0.92f, 0.78f), 22, 0.16f);
            pearl.Shut = 0;
            yield return Still(1.1f);
            pearl.Gaze = pearl.Face + pearl.transform.right + Vector3.up * 0.4f;
            yield return Still(0.7f);
            pearl.Gaze = pearl.Face - pearl.transform.right + pearl.transform.forward * 0.5f;
            yield return Still(0.7f);
            pearl.Gaze = null;
            yield return Still(0.7f);
            pearl.Tilt = 17;
            pearl.Coo(0.8f);
            yield return Still(1.5f);
            pearl.Tilt = 0;
            // ---- two hands
            Vector3 low = new(0, -0.75f, 0.45f),
                high = new(0, -0.31f, 0.50f);
            var palms = Pearl.Palms(cam);
            palms.localPosition = low;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                Watch();
                palms.localPosition = Vector3.Lerp(low, high, EndingKit.Over(t / 0.8f, 1));
                yield return null;
            }
            pearl.Arms = 0.6f;
            pearl.Coo(0.5f, 1.15f);
            yield return Still(0.5f);
            Vector3 start = pearl.transform.position;
            var seatAt = cam.TransformPoint(high + new Vector3(0, 0.045f, 0.13f));
            pearl.Hop();
            yield return Still(0.28f);
            Sfx.Play("pearl_wing", null, 0.5f, 1.1f);
            pearl.Flap = 0.8f;
            for (float t = 0; t < 0.75f; t += Time.deltaTime)
            {
                var k = EndingKit.Ease(t / 0.75f);
                seatAt = cam.TransformPoint(high + new Vector3(0, 0.045f, 0.13f));
                pearl.transform.position = Vector3.Lerp(start, seatAt, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.16f);
                pearl.Scale = Mathf.Lerp(0.95f, 0.52f, k);
                pearl.transform.rotation = Quaternion.Slerp(Quaternion.Euler(0, goal, 0), cam.rotation * Quaternion.Euler(14, 180, 0), k);
                Watch();
                yield return null;
            }
            pearl.Flap = 0;
            pearl.Arms = 0;
            pearl.InHand(true);
            Sfx.Play("jump", null, 0.16f, 1.6f);
            pearl.Coo(0.6f, 1.05f);
            Fx.Sparkle(cam.TransformPoint(high), Warm, 8, 0.15f);
            // ---- and back behind the player's own eyes
            from = cam.position;
            turn = cam.rotation;
            var ahead = mid - from;
            P.Feet = new Vector3(from.x, WebY, from.z);
            var flat = new Vector2(P.Feet.x, P.Feet.z);
            if (flat.magnitude > 1.7f)
            {
                flat = flat.normalized * 1.7f;
                P.Feet.x = flat.x;
                P.Feet.z = flat.y;
            }
            P.Up = Vector3.up;
            ahead.y = 0;
            P.Forward = ahead.normalized;
            P.Pitch = 12;
            fov = Game.Prefs.fov;
            float f0 = P.Cam.fieldOfView;
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                var k = EndingKit.Ease(t / 1.1f);
                cam.SetPositionAndRotation(
                    Vector3.Lerp(from, P.Eye, k),
                    Quaternion.Slerp(turn, Quaternion.LookRotation(P.Forward, Vector3.up) * Quaternion.Euler(P.Pitch, 0, 0), k)
                );
                P.Cam.fieldOfView = Mathf.Lerp(f0, fov, k);
                pearl.transform.position = Vector3.Lerp(
                    pearl.transform.position,
                    cam.TransformPoint(high + new Vector3(0, 0.045f, 0.13f)),
                    EndingKit.Follow(30, Time.deltaTime)
                );
                pearl.transform.rotation = cam.rotation * Quaternion.Euler(14, 180, 0);
                yield return null;
            }
            Destroy(palms.gameObject);
            Give(pearl);
            Now = Step.Held;
            Game.HideHands = false;
            P.Frozen = false;
            g.Scene = false;
            Sfx.Duck(1);
            g.Music();
            Bus.Did(Deed.Unwind, null, Bands);
            yield return new WaitForSeconds(2.2f);
            Corridor(false);
            yield return new WaitForSeconds(3.0f);
            Game.Bark("pearl");
        }

        /// <summary>Into the hands. She never gets lost: whatever happens, she comes back.</summary>
        void Give(Pearl p)
        {
            if (!p)
                p = Pearl.Make(transform);
            p.transform.SetParent(transform, true);
            p.Now = Pearl.Mood.Held;
            p.Gaze = p.Hint = null;
            p.Fear = p.Flap = p.Shut = p.Tilt = p.Arms = p.Nod = 0;
            pearlThing = p.TryGetComponent<Curio>(out var c) ? c : p.gameObject.AddComponent<Curio>();
            pearlThing.pearl = true;
            if (Hands.I.Carrying && !Hands.I.carried.pearl)
                Hands.I.Drop(1);
            if (!Hands.I.Carrying)
                pearlThing.Pick();
        }

        /// <summary>The way to the gate, or up the tower.</summary>
        void Keep(float dt)
        {
            if (!Game.I.Save.started || Ui.Now == Panel.Title)
                return;
            if (Game.Playing && !(Hands.I.Carrying && Hands.I.carried.pearl))
            {
                if ((missing += dt) > (first ? 0 : 0.5f))
                {
                    if (!first)
                        Sfx.Play("pearl_wing", null, 0.6f);
                    first = false;
                    Give(Pearl.I);
                    missing = 0;
                }
            }
            else
                missing = 0;
            if (Pearl.I && !P.Frozen)
                Pearl.I.Shoulder = 0;
            else if (Pearl.I && Tower.Climbing)
                Pearl.I.Shoulder = Mathf.MoveTowards(Pearl.I.Shoulder, 1, dt * 3);
            DayLight.Hold = 21;
            if (!crowd)
            {
                crowd = EndingCrowd.Make(transform);
                if (!moths)
                    moths = EndingMoths.Make(transform, Game.Light ? 8 : 16);
                worsted = Worsted.Make(transform);
                Tower.I.gameObject.AddComponent<OpenHands>();
            }
            if ((settle += dt) > 1 && Game.Playing)
            {
                if (Tower.Up(P.Feet))
                    Game.Bark("tower");
                if (!greeted && (P.Feet - Worsted.Spot).sqrMagnitude < 90)
                {
                    greeted = true;
                    if (S.barked.Contains("worsted"))
                        Bus.Say(Speaker.Worsted, "There you are again. The suitcase is getting heavy.");
                    else
                        Game.Bark("worsted");
                }
            }
        }

        /// <summary>Everybody goes home.</summary>
        internal void Clear()
        {
            if (crowd)
                Destroy(crowd.gameObject);
            if (moths)
                Destroy(moths.gameObject);
            if (worsted)
                Destroy(worsted.gameObject);
            crowd = null;
            moths = null;
            worsted = null;
            if (Tower.I && Tower.I.TryGetComponent<OpenHands>(out var o))
                Destroy(o);
        }

        internal EndingCrowd Crowd => crowd;
        internal EndingMoths Flock => moths;
        internal Worsted Buyer => worsted;
    }

    /// <summary>At the rail of the water tower, with Pearl in both hands.</summary>
    public sealed class OpenHands : MonoBehaviour
    {
        Interactable use;

        void OnDestroy()
        {
            if (use)
                Destroy(use);
        }

        void Start()
        {
            use = Interactable.On(
                gameObject,
                Vector3.up * (Tower.Deck + 1.5f),
                () =>
                    Cocoon.I.Now == Cocoon.Step.Held && Tower.Up(Player.I.Feet) && !Tower.Climbing && Hands.I.carried && Hands.I.carried.pearl
                        ? "Open your hands"
                        : null,
                () => Ending.I.Play("free"),
                5,
                1.2f
            );
            use.Size = 0.8f;
        }

        void Update()
        {
            if (!use || !Player.I || !Tower.Up(Player.I.Feet))
                return;
            var p = Player.I;
            var d = p.Feet - Tower.Top;
            d.y = 0;
            var look = p.Look;
            look.y = 0;
            if (look.sqrMagnitude < 0.01f)
                return;
            look.Normalize();
            bool outward = Vector3.Dot(d.normalized, look) > -0.35f;
            use.Offset = transform.InverseTransformPoint(outward ? p.Eye + p.Look * 1.6f : Tower.Rail(p.Feet)); // anywhere at the rail, facing the night
            if (Pearl.I && Interactable.Current == use)
            {
                Pearl.I.Flap = Mathf.Max(Pearl.I.Flap, Interactable.Progress * 0.7f);
                Pearl.I.Arms = Interactable.Progress;
            }
        }
    }
}
