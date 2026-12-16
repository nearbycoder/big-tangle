using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BigTangle
{
    /// <summary>
    /// The two endings. Each is a small film in which every picture is a function of one clock, so it can be paused, skipped and left at any moment.
    /// Nothing is decided until the credits start: whoever quits before that stands in the yard with Pearl again.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed partial class Ending : MonoBehaviour
    {
        public static Ending I { get; private set; }

        /// <summary>"free", "sold", or nothing.</summary>
        public string Kind { get; private set; } = "";
        public bool Running => Kind != "";

        /// <summary>Seconds since the film began; it follows the music.</summary>
        public float T { get; private set; }
        public bool Credits { get; private set; }
        static Player P => Player.I;
        static SaveData S => Game.I.Save;
        static Vector3 C => Ball.Centre;
        static Cocoon Home => Cocoon.I;
        Transform cam;
        EndingFilm film;
        string straps;
        float was,
            night = -1,
            length,
            noise;
        bool leaving;
        Pearl pearl;
        int shot = -1;
        Vector3 camAt,
            camLook;
        GameObject stage;
        ParticleSystem snow;
        float snowing,
            lift;
        static readonly int[] Ambients = { Shader.PropertyToID("_BT_AmbSky"), Shader.PropertyToID("_BT_AmbSide"), Shader.PropertyToID("_BT_AmbGround") };
        static readonly int NightId = Shader.PropertyToID("_BT_Night"),
            SnowId = Shader.PropertyToID("_BT_Snow");
        static readonly Color Warm = new(1, 0.82f, 0.56f);
        static string nextMorning;

        void Awake()
        {
            I = this;
            Bus.OnDayStart += Morning;
            Shader.SetGlobalFloat(SnowId, 0);
            Cut(0, 0);
        }

        void OnDestroy()
        {
            Bus.OnDayStart -= Morning;
            film?.Drop();
            if (I == this)
                I = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            nextMorning = null;
        }

        void OnApplicationQuit() => Mend();

        void OnApplicationPause(bool away)
        {
            if (away)
                Mend();
        }

        /// <summary>The film takes the ball apart; the save file must not.</summary>
        void Mend()
        {
            if (Running && straps != null && Ball.I)
                Ball.I.straps.Unpack(straps);
        }

        /// <summary>Starts the film: "free" on the tower, "sold" at the gate.</summary>
        public void Play(string kind)
        {
            if (Running || !Home || Home.Now != Cocoon.Step.Held)
                return;
            StartCoroutine(Run(kind));
        }

        IEnumerator Run(string kind)
        {
            Kind = kind;
            T = was = 0;
            shot = -1;
            Credits = false;
            leaving = false;
            var g = Game.I;
            cam = P.Cam.transform;
            straps = Ball.I.straps.Pack();
            g.Scene = true;
            P.Frozen = true;
            P.Velocity = Vector3.zero;
            Game.HideHands = true;
            pearl = Pearl.I;
            Hands.I.Consume();
            Home.Go(Cocoon.Step.Film);
            film = new EndingFilm(S.ribbons.Contains(kind));
            film.Bars(1);
            if (Hud.I != null)
                Hud.I.Part<HudTalk>()?.Hush();
            stage = new GameObject("Film");
            stage.transform.SetParent(transform, false);
            camAt = cam.position;
            camLook = camAt + cam.forward * 4;
            night = 1;
            pearl.Now = Pearl.Mood.Calm;
            pearl.Fear = 0;
            pearl.Shut = pearl.Nod = pearl.Tilt = 0;
            pearl.Shoulder = 0;
            bool free = kind == "free";
            length = free ? 85.5f : 46.5f;
            if (free)
                StartFree();
            else
                StartSold();
            Sfx.Duck(1);
            Sfx.Music("ending_" + kind);
            while (T < length && !film.Skipped)
                yield return null;
            if (film.Skipped)
            {
                Ui.Fade(1, 0.6f);
                yield return new WaitForSeconds(0.7f);
                T = was = length;
                if (free)
                    EndFree();
                else
                    EndSold();
            }
            film.Bars(0);
            Commit();
            Credits = true;
            Ui.Open(Panel.Ending, kind);
            Ui.Fade(0, 1.2f);
        }

        /// <summary>From here on it has happened.</summary>
        void Commit()
        {
            var g = Game.I;
            bool free = Kind == "free";
            S.ending = Kind;
            S.pearlFree = free;
            if (!free)
            {
                var pay = Mathf.Round(1911 * g.Econ.Legacy);
                g.Econ.Earn(pay, "Pearl");
            }
            if (g.Chores.Now != null)
                Bus.Did(Deed.Choose, Kind);
            S.chore = Content.Chores.Length;
            S.choreOpen = false;
            S.finished = true;
            g.Ribbon(Kind);
            nextMorning = free ? "I picked the twine up and put it back. Force of habit." : "Quiet, isn't it.";
            Keep();
        }

        void Keep()
        {
            var now = Ball.I.straps.Pack();
            Mend();
            Game.I.Store();
            Ball.I.straps.Unpack(now);
        }

        void Update()
        {
            if (!Running)
                return;
            film.Tick(Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Time.unscaledDeltaTime);
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            was = T;
            T += dt;
            if (leaving)
                return;
            noise += dt;
            if (Kind == "free")
                Free(dt);
            else
                Sold(dt);
            if (snow)
            {
                Shader.SetGlobalFloat(SnowId, snowing);
                var e = snow.emission;
                e.rateOverTime = (Game.Light ? 70 : 190) * Mathf.Clamp01(snowing * 3);
                snow.transform.position = cam.position + cam.forward * 9 + Vector3.up * 7;
            }
        }

        void LateUpdate()
        {
            if (Running && night >= 0)
                Shader.SetGlobalFloat(NightId, night);
            if (!Running)
                return;
            Dim();
            if (dark < 900)
                foreach (var l in lamps)
                    if (l && new Vector2(l.transform.position.x, l.transform.position.z).magnitude > dark)
                        l.enabled = false;
            if (lift > 0.001f)
                foreach (var id in Ambients)
                    Shader.SetGlobalVector(id, Vector4.Scale(Shader.GetGlobalVector(id), Vector4.one + new Vector4(2.3f, 1.5f, 0.7f) * lift));
            P.Lamp.intensity *= 1 - Mathf.Clamp01(T / 1.5f);
        }

        // ---- small tools for the films ----------------------------------------------------------------------------------------------------
        bool At(float x) => was < x && T >= x;

        float Seg(float a, float b) => EndingKit.Ease(Mathf.InverseLerp(a, b, T));

        /// <summary>One picture: a new number is a cut, the same number moves on softly.</summary>
        void Cam(int id, Vector3 at, Vector3 look, float fov, float soft = 6, float shake = 1)
        {
            float dt = Time.deltaTime;
            bool cut = id != shot;
            if (cut)
            {
                shot = id;
                camAt = at;
                camLook = look;
                if (snow)
                    Sprinkle(60);
            }
            else
            {
                camAt = Vector3.Lerp(camAt, at, EndingKit.Follow(soft * 1.6f, dt));
                camLook = Vector3.Lerp(camLook, look, EndingKit.Follow(soft, dt));
            }
            float N(float o) => (Mathf.PerlinNoise(noise * 0.45f, o) - 0.5f) * shake;
            var d = camLook - camAt;
            if (d.sqrMagnitude < 1e-4f)
                d = Vector3.forward;
            cam.SetPositionAndRotation(
                camAt + new Vector3(N(1), N(5), N(9)) * 0.05f,
                Quaternion.LookRotation(d) * Quaternion.Euler(N(13) * 1.1f, N(17) * 1.1f, N(21) * 0.7f)
            );
            P.Cam.fieldOfView = fov;
        }

        /// <summary>A smooth path through places at given times.</summary>
        static Vector3 Path((float t, Vector3 p)[] k, float t)
        {
            int i = 0;
            while (i < k.Length - 2 && t > k[i + 1].t)
                i++;
            var (a, b) = (k[i], k[i + 1]);
            float w = b.t - a.t,
                u = Mathf.Clamp01((t - a.t) / w);
            Vector3 Slope(int j) =>
                j <= 0 || j >= k.Length - 1
                    ? (k[Mathf.Min(j + 1, k.Length - 1)].p - k[Mathf.Max(j - 1, 0)].p)
                        / Mathf.Max(0.01f, k[Mathf.Min(j + 1, k.Length - 1)].t - k[Mathf.Max(j - 1, 0)].t)
                    : (k[j + 1].p - k[j - 1].p) / (k[j + 1].t - k[j - 1].t);
            float u2 = u * u,
                u3 = u2 * u;
            return a.p * (2 * u3 - 3 * u2 + 1) + Slope(i) * (w * (u3 - 2 * u2 + u)) + b.p * (-2 * u3 + 3 * u2) + Slope(i + 1) * (w * (u3 - u2));
        }

        static Vector3 Ring(float angle, float r, float y) => new(Mathf.Sin(angle) * r, y, Mathf.Cos(angle) * r);

        void Snow()
        {
            if (snow)
                return;
            var g = new GameObject("Snow");
            g.SetActive(false);
            g.transform.SetParent(stage.transform, false);
            snow = g.AddComponent<ParticleSystem>();
            var m = snow.main;
            m.loop = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5, 8);
            m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.10f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.90f, 1, 0.75f), new Color(1, 0.97f, 0.9f, 0.9f));
            m.maxParticles = Game.Light ? 600 : 1600;
            m.playOnAwake = true;
            var s = snow.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(44, 16, 44);
            var e = snow.emission;
            e.rateOverTime = 0;
            var v = snow.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.3f);
            v.y = new ParticleSystem.MinMaxCurve(-1.5f, -0.8f);
            v.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.4f);
            var n = snow.noise;
            n.enabled = true;
            n.strength = 0.35f;
            n.frequency = 0.25f;
            n.quality = ParticleSystemNoiseQuality.Low;
            var z = snow.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(
                1,
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.12f, 1), new Keyframe(0.85f, 1), new Keyframe(1, 0))
            );
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Lib.I.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.maxParticleSize = 0.03f;
            g.SetActive(true);
            snow.Play();
        }

        /// <summary>After a cut the air around the new place needs snow at once.</summary>
        void Sprinkle(int n)
        {
            if (snowing < 0.05f)
                return;
            n = (int)(n * 12 * snowing) / (Game.Light ? 2 : 1);
            snow.transform.position = cam.position + cam.forward * 9 + Vector3.up * 2;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            snow.Emit(p, n);
        }

        // ---- lights going out, house by house -------------------------------------------------------------------------------------------------------
        readonly List<(Renderer[] r, Light[] l, Vector3 at)> houses = new();
        readonly List<float> lit = new();
        MaterialPropertyBlock block;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        bool dimmed;
        static readonly int OutId = Shader.PropertyToID("_BT_Out");
        float dark = 999;
        readonly List<Light> lamps = new();

        /// <summary>The power cut: everything further than r metres from the ball goes dark.</summary>
        void Cut(float on, float r)
        {
            Shader.SetGlobalVector(OutId, new Vector4(on, r));
            dark = on > 0 ? r : 999;
            if (on <= 0)
                lamps.Clear();
            else if (lamps.Count == 0)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.name == "Lamp")
                        lamps.Add(l);
        }

        void Houses()
        {
            if (houses.Count > 0)
                return;
            block ??= new MaterialPropertyBlock();
            foreach (var p in Town.Places)
            {
                if (!p.go || p.id == "arch")
                    continue;
                houses.Add((p.go.GetComponentsInChildren<Renderer>(), p.go.GetComponentsInChildren<Light>(true), p.At));
                lit.Add(1);
            }
        }

        void Dim()
        {
            if (houses.Count == 0 || !dimmed)
                return;
            for (int i = 0; i < houses.Count; i++)
            {
                if (lit[i] > 0.999f)
                    continue;
                block.SetColor(Tint, Color.Lerp(new Color(0.30f, 0.30f, 0.42f), Color.white, lit[i]));
                foreach (var r in houses[i].r)
                    if (r)
                        r.SetPropertyBlock(block);
                if (lit[i] < 0.5f)
                    foreach (var l in houses[i].l)
                        if (l)
                            l.enabled = false;
            }
        }

        void Relight()
        {
            foreach (var h in houses)
            foreach (var r in h.r)
                if (r)
                    r.SetPropertyBlock(null);
            houses.Clear();
            lit.Clear();
            dimmed = false;
        }

        // ---- afterwards ------------------------------------------------------------------------------------------------------------------------------------
        /// <summary>"Stay a while": everything back where it was, and to bed.</summary>
        public void Stay()
        {
            if (Running && !leaving)
                StartCoroutine(Leave(false));
        }

        /// <summary>"Wind it all up again".</summary>
        public void Again()
        {
            if (!leaving)
                StartCoroutine(Leave(true));
        }

        IEnumerator Leave(bool again)
        {
            leaving = true;
            Ui.Fade(1, 0.9f);
            Sfx.Duck(0);
            yield return new WaitForSecondsRealtime(1.0f);
            if (Ui.Now != Panel.None)
                Ui.Close();
            if (again)
            {
                Mend();
                film?.Drop();
                Game.I.WindUpAgain();
                yield break;
            }
            if (!Running)
            {
                leaving = false;
                yield break;
            }
            Mend();
            straps = null;
            film.Drop();
            film = null;
            Relight();
            night = -1;
            snowing = lift = 0;
            Shader.SetGlobalFloat(SnowId, 0);
            Cut(0, 0);
            if (stage)
                Destroy(stage);
            snow = null;
            money = null;
            if (pearl)
                Destroy(pearl.gameObject);
            pearl = null;
            DayLight.Hold = -1;
            DayLight.Stars = 0;
            Home.Go(Cocoon.Step.Gone);
            Home.Clear();
            S.clock = Game.I.Econ.DaySeconds * 0.6f;
            P.Place(Town.Gate, 0);
            P.Cam.fieldOfView = Game.Prefs.fov;
            Kind = "";
            Credits = false;
            leaving = false;
            Game.HideHands = false;
            P.Frozen = false;
            Game.I.Scene = false;
            yield return null;
            S.clock = Game.I.Econ.DaySeconds * 0.99f;
            Sfx.Duck(1);
            Game.I.Sleep(); // one step in the afternoon, behind the curtain: the hands find their tools, and nobody announces the evening
        }

        void Morning()
        {
            if (nextMorning == null || Running)
                return;
            var line = nextMorning;
            nextMorning = null;
            StartCoroutine(Later(line));
        }

        static IEnumerator Later(string line)
        {
            yield return new WaitForSeconds(8);
            Bus.Say(Speaker.Dot, line);
        }
    }
}
