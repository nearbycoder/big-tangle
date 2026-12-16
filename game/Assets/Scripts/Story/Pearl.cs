using UnityEngine;

namespace BigTangle
{
    /// <summary>The smallest person in the game. Breathes, blinks, looks, listens, and says everything with two feathers.</summary>
    public sealed class Pearl : MonoBehaviour
    {
        public static Pearl I { get; private set; }

        public enum Mood
        {
            Asleep,
            Calm,
            Held,
            Wings,
            Falling,
        }

        public Mood Now = Mood.Calm;

        /// <summary>What she looks at (null = whoever is looking at her), and where her antennae would like to go.</summary>
        public Vector3? Gaze,
            Hint;

        /// <summary>0..1 each: how frightened, how hard she flaps, how far the arms are up, how tightly the eyes are shut.</summary>
        public float Fear,
            Flap,
            Arms,
            Shut,
            Nod,
            Tilt;

        /// <summary>Held: from the hands up to the shoulder, for ladders.</summary>
        public float Shoulder;
        Transform body,
            head,
            eyes,
            shut;
        readonly Transform[] ant = new Transform[2],
            wing = new Transform[2],
            arm = new Transform[2];
        Quaternion headRest;
        readonly Quaternion[] antRest = new Quaternion[2],
            wingRest = new Quaternion[2],
            armRest = new Quaternion[2];
        Vector3 bodyScale,
            eyesScale;
        float blink = 1.5f,
            closed,
            yaw,
            pitch,
            roll,
            flap,
            point,
            still,
            turn,
            turnTo,
            think = 5,
            coo = 4,
            hop = -1,
            fear,
            arms,
            sneeze = -1,
            beat,
            breath;
        Quaternion bodyRest;
        Light glow;
        Transform palm,
            cam;
        Renderer[] looks;
        bool shown = true;
        Material near,
            far;
        bool inHand;
        Vector3 sway;
        public float Scale = 1;
        static readonly int LiftId = Shader.PropertyToID("_Lift");

        /// <summary>How much she shines by herself, for pictures from far away.</summary>
        public float Lift
        {
            set => far.SetFloat(LiftId, value);
        }
        static readonly Color Warm = new(1, 0.83f, 0.58f);

        public static Pearl Make(Transform parent)
        {
            var g = Lib.Make("pearl", parent);
            g.name = "Pearl";
            return g.AddComponent<Pearl>();
        }

        /// <summary>Two cupped hands for a film. The middle of the palms is the middle of the object.</summary>
        public static Transform Palms(Transform cam)
        {
            var t = new GameObject("Palms").transform;
            t.SetParent(cam, false);
            t.localPosition = new Vector3(0, -0.36f, 0.5f);
            var h = Lib.Make("pearl_hands", t, Lib.I.view);
            h.transform.localPosition += Vector3.right * 0.25f;
            h.transform.localRotation = Quaternion.Euler(0, 180, 0) * h.transform.localRotation;
            foreach (var r in h.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return t;
        }

        void Awake()
        {
            I = this;
            Transform P(string n) => Lib.Part(transform, n);
            body = P("body") ?? transform;
            head = P("head") ?? body;
            eyes = P("eyes");
            shut = P("eyes_shut");
            bodyScale = body.localScale;
            bodyRest = body.localRotation;
            headRest = head.localRotation;
            eyesScale = eyes ? eyes.localScale : Vector3.one;
            if (shut)
                shut.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++)
            {
                var s = i == 0 ? "_l" : "_r";
                ant[i] = P("ant" + s);
                wing[i] = P("wing" + s);
                arm[i] = P("arm" + s);
                if (ant[i])
                    antRest[i] = ant[i].localRotation;
                if (wing[i])
                    wingRest[i] = wing[i].localRotation;
                if (arm[i])
                    armRest[i] = arm[i].localRotation;
            }
            glow = new GameObject("Pearl's light").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0.25f, 0.75f, 0.55f);
            glow.color = Warm;
            glow.range = 5.5f;
            glow.intensity = 1.1f;
            glow.shadows = LightShadows.None;
            looks = GetComponentsInChildren<Renderer>(true);
            far = new Material(Lib.I.prop);
            near = new Material(Lib.I.view);
            far.SetColor("_Tint", new Color(0.88f, 0.86f, 0.84f));
            near.SetColor("_Tint", new Color(0.86f, 0.83f, 0.80f));
            near.SetFloat(LiftId, 0.14f);
            foreach (var r in looks)
                r.sharedMaterial = far;
            cam = Player.I ? Player.I.Cam.transform : null;
        }

        void OnDestroy()
        {
            if (I == this)
                I = null;
            Destroy(far);
            Destroy(near);
        }

        public Light Glow => glow;
        public Vector3 Face => head.position + transform.up * (0.09f * Scale);

        /// <summary>Into or out of the hands: things in hand are drawn in front of the world.</summary>
        public void InHand(bool on)
        {
            if (inHand == on)
                return;
            inHand = on;
            foreach (var r in looks)
            {
                r.sharedMaterial = on ? near : far;
                r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = !on;
            }
        }

        public void Coo(float volume = 0.6f, float pitch = 1)
        {
            Sfx.Play("pearl_coo", inHand ? null : transform.position, volume, pitch, 0.04f, 0.15f);
            coo = Random.Range(7f, 14f);
            beat = 1;
        }

        /// <summary>A small jump of joy.</summary>
        public void Hop()
        {
            hop = 0;
        }

        /// <summary>Takes about a second and a half. The fluff comes at 0.8.</summary>
        public void Sneeze()
        {
            sneeze = 0;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0)
                return;
            var time = Time.time;
            var p = Player.I;
            bool play = Game.Playing;
            if (Now == Mood.Held)
                Carried(dt, play);
            bool seen = Now != Mood.Held || !Game.HideHands;
            if (seen != shown)
            {
                shown = seen;
                foreach (var r in looks)
                    r.enabled = seen;
            }
            // ---- the eyes
            bool asleep = Now == Mood.Asleep;
            blink -= dt;
            if (blink < 0)
                blink = Random.value < 0.22f ? 0.24f : Random.Range(1.6f, 5f);
            float want =
                asleep ? 1
                : blink < 0.12f ? 1
                : Shut;
            closed = Mathf.MoveTowards(closed, want, dt * (asleep || Shut > 0.5f ? 5 : 16));
            if (eyes && shut)
            {
                bool line = closed > 0.82f;
                if (shut.gameObject.activeSelf != line)
                {
                    shut.gameObject.SetActive(line);
                    eyes.gameObject.SetActive(!line);
                }
                float wide = 1 + fear * 0.08f + beat * 0.04f;
                eyes.localScale = new Vector3(eyesScale.x * wide * (1 + closed * 0.10f), eyesScale.y * wide * Mathf.Max(0.12f, 1 - closed), eyesScale.z);
            }
            // ---- where to look
            fear = Mathf.Lerp(fear, Fear, EndingKit.Follow(4, dt));
            arms = Mathf.Lerp(arms, Arms, EndingKit.Follow(7, dt));
            beat = Mathf.MoveTowards(beat, 0, dt * 1.6f);
            var at = Gaze ?? (cam ? cam.position : transform.position + transform.forward);
            var d = transform.InverseTransformDirection(at - head.position);
            float y = 0,
                x = 0;
            if (!asleep && d.sqrMagnitude > 1e-4f)
            {
                y = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(d.z, 0.05f)) * Mathf.Rad2Deg, -52, 52);
                x = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -38, 26);
            }
            else
                x = 16 + Mathf.Sin(time * 1.1f) * 3;
            yaw = Mathf.Lerp(yaw, y, EndingKit.Follow(7, dt));
            pitch = Mathf.Lerp(pitch, x + Nod * 24 - fear * 4, EndingKit.Follow(7, dt));
            roll = Mathf.Lerp(roll, Tilt, EndingKit.Follow(6, dt));
            float ah = 0,
                choo = 0;
            if (sneeze >= 0)
            {
                sneeze += dt;
                ah = EndingKit.Ease(sneeze / 0.75f) * (sneeze < 0.8f ? 1 : 0) * (1 + 0.25f * Mathf.Sin(sneeze * 34));
                choo = sneeze > 0.8f ? Mathf.Exp(-(sneeze - 0.8f) * 5) : 0;
                if (sneeze > 2)
                    sneeze = -1;
            }
            var tremble = fear * Mathf.Sin(time * 46) * 1.5f;
            head.localRotation = headRest * Quaternion.Euler(pitch - ah * 24 + choo * 34, yaw + tremble, roll);
            // ---- breathing, hopping, squashing
            breath += dt * (asleep ? 1.5f : 2.4f + fear * 5);
            float b = Mathf.Sin(breath),
                up = 0,
                sq = 0;
            if (hop >= 0)
            {
                hop += dt / 0.42f;
                up = Mathf.Sin(Mathf.Clamp01(hop) * Mathf.PI) * 0.07f;
                sq = Mathf.Cos(Mathf.Clamp01(hop) * Mathf.PI * 2) * -0.10f * (1 - hop);
                if (hop >= 1)
                    hop = -1;
            }
            sq += choo * -0.12f + ah * 0.05f - fear * 0.05f;
            body.localScale = Vector3.Scale(bodyScale, new Vector3(1 - sq * 0.5f + b * 0.010f, 1 + sq + b * 0.018f, 1 - sq * 0.5f + b * 0.014f));
            body.localPosition = new Vector3(0, up, 0);
            transform.localScale = Vector3.one * Scale;
            // ---- two feathers: they listen, they droop, they point
            point = Mathf.Lerp(point, Hint.HasValue ? 1 : 0, EndingKit.Follow(4, dt));
            var h = Hint.HasValue ? head.InverseTransformDirection(Hint.Value - head.position).normalized : Vector3.up;
            for (int i = 0; i < 2; i++)
            {
                if (!ant[i])
                    continue;
                float s = i == 0 ? -1 : 1,
                    jig = Mathf.PerlinNoise(time * 1.3f, i * 7) * 10 - 5 + Mathf.Sin(time * 11 + i * 2) * beat * 9;
                var q = Quaternion.Euler(
                    jig * 0.8f + (asleep ? 24 : 0) + fear * 34 - Shut * 6 + choo * 30 + Mathf.Lerp(0, h.z * 34, point) - ah * 14,
                    jig * 0.5f,
                    s * (fear * 16 + (asleep ? 14 : 0)) - h.x * 26 * point + s * beat * -7
                );
                ant[i].localRotation = Quaternion.Slerp(ant[i].localRotation, antRest[i] * q, EndingKit.Follow(9, dt));
            }
            // ---- wings and arms
            float go = Mathf.Max(Flap, Now is Mood.Wings or Mood.Falling ? 1 : 0);
            flap += dt * Mathf.Lerp(1.1f, 58, go);
            float open = go > 0.02f ? Mathf.Sin(flap) * 42 * go + 8 * go : Mathf.Sin(flap) * 3 + beat * Mathf.Sin(time * 40) * 10;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1 : -1;
                if (wing[i])
                    wing[i].localRotation = wingRest[i] * Quaternion.Euler(0, s * (open - fear * 22), s * go * 10);
                if (arm[i])
                    arm[i].localRotation =
                        armRest[i]
                        * Quaternion.Euler(
                            -arms * 62 + Mathf.Sin(time * 1.9f + i) * 3 - go * 22 + (Now == Mood.Falling ? Mathf.Sin(time * 22 + i * 3) * 24 : 0),
                            s * arms * 8,
                            s * -go * 18
                        );
            }
            glow.intensity =
                (asleep ? 0.8f : 1.05f + beat * 0.7f + 0.12f * Mathf.Sin(time * 2.1f))
                * Mathf.Lerp(0.75f, 1.25f, DayLight.Night)
                * Mathf.Clamp(3 * Mathf.Pow(Scale, 3.2f), 0.45f, 5);
        }

        /// <summary>In two cupped hands. She watches the player, gets curious, gets sleepy, and knows exactly where the sky is.</summary>
        void Carried(float dt, bool play)
        {
            if (!cam)
                return;
            InHand(true);
            var p = Player.I;
            if (!palm)
                palm = cam.Find("Hands/pearl_hands");
            float look = play ? Controls.Look.x : 0,
                speed = p.Velocity.magnitude;
            still = !play || speed > 0.6f || Mathf.Abs(look) > 0.6f ? 0 : still + dt;
            bool climbs = Shoulder > 0.5f;
            Tilt = Mathf.Lerp(Tilt, Mathf.Clamp(-look * 4.5f, -24, 24), EndingKit.Follow(Mathf.Abs(look) > 1 ? 9 : 2.5f, dt));
            bool snug = still > 7 && Fear < 0.2f && !climbs;
            Shut = Mathf.MoveTowards(Shut, snug ? 1 : 0, dt * 2.5f);
            Nod = Mathf.MoveTowards(Nod, snug ? 0.5f : 0, dt);
            if ((coo -= dt) < 0 && play)
            {
                if (snug)
                {
                    Coo(0.28f, 0.78f);
                    coo = 5;
                }
                else
                    Coo(0.42f, Random.Range(0.94f, 1.08f));
            }
            // every now and then she turns to the thing she cannot stop thinking about
            if ((think -= dt) < 0)
            {
                bool dream = turnTo == 0;
                think = dream ? 3.4f : Random.Range(6f, 11f);
                turnTo = dream && !snug ? 1 : 0;
                if (dream && play && !snug)
                    Coo(0.4f, 1.12f);
            }
            var high = Tower.Top + Vector3.up * 22;
            Vector3 to = cam.InverseTransformDirection(high - transform.position);
            bool dreams = turnTo > 0 && Fear < 0.3f;
            turn = Mathf.Lerp(
                turn,
                Fear > 0.3f ? 0
                    : dreams ? Mathf.Clamp(Mathf.DeltaAngle(180, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -115, 115)
                    : 0,
                EndingKit.Follow(3.2f, dt)
            );
            Hint = dreams ? high : null;
            Gaze = dreams ? high : null;
            if (dreams)
            {
                Arms = 0.35f;
            }
            else
                Arms = Fear > 0.4f ? 0.8f : 0;
            sway = Vector3.Lerp(sway, new Vector3(Mathf.Clamp(-look, -5, 5) * 0.004f, Mathf.Clamp(-p.Velocity.y, -5, 5) * 0.006f, 0), EndingKit.Follow(8, dt));
            var seat = palm && palm.gameObject.activeInHierarchy ? palm.TransformPoint(Seat) : cam.TransformPoint(new Vector3(0.25f, -0.36f, 0.5f) + Seat);
            var side = cam.TransformPoint(new Vector3(0.34f, -0.40f, 0.62f));
            float k = EndingKit.Ease(Shoulder);
            transform.SetPositionAndRotation(
                Vector3.Lerp(seat, side, k) + cam.TransformVector(sway),
                cam.rotation * Quaternion.Euler(Mathf.Lerp(14, 4, k), 180 + turn + Mathf.Sin(Time.time * 0.8f) * 3 + k * 24, 0)
            );
            Scale = Mathf.Lerp(0.52f, 0.46f, k);
        }

        /// <summary>The middle of the cupped palms, measured from the grip of pearl_hands.</summary>
        static readonly Vector3 Seat = new(-0.25f, 0.045f, 0.13f);
    }
}
