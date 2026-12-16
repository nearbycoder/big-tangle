using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BigTangle
{
    /// <summary>The conductor. Builds the world from nothing, keeps the clock, and decides who is in charge: the player, a panel or a scene.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static Prefs Prefs = new();

        /// <summary>Less of everything, for phones and browsers.</summary>
        public static bool Light;

        /// <summary>Hides the tools (title, endings, photographs).</summary>
        public static bool HideHands;

        public enum Begin
        {
            Title,
            New,
            Continue,
        }

        /// <summary>What the scene should do when it loads next.</summary>
        public static Begin Next = Begin.Title;

        public SaveData Save;
        public Econ Econ;
        public Chores Chores;

        /// <summary>True while a scripted scene runs: nobody loses time, tension or yarn.</summary>
        public bool Scene;
        public bool Ready { get; private set; }

        /// <summary>0..1 while the world is being built.</summary>
        public float Loading { get; private set; }

        /// <summary>Is the player in charge right now?</summary>
        public static bool Playing => I && I.Ready && I.Save.started && !I.Scene && Ui.Now == Panel.None && Time.timeScale > 0;

        float autosave,
            watch,
            sinceChore;
        bool duskDone,
            eveningDone;
        readonly Dictionary<string, float> barkAt = new();
        static readonly HashSet<string> Once = new()
        {
            "start",
            "walkup",
            "twine",
            "cutready",
            "firstoff",
            "hose",
            "cable",
            "knotseen",
            "hum",
            "silk",
            "pearl",
            "slackopen",
            "worsted",
            "tower",
        };

        // ---- waking up ------------------------------------------------------------------------------------------------------------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            Next = Begin.Title;
            HideHands = false;
            Light = false;
            Prefs = new Prefs();
        }

        void Awake()
        {
            I = this;
            Time.timeScale = 1;
            Prefs = SaveFile.ReadPrefs();
            Quality();
            HideHands = Next == Begin.Title;
            var old = Next == Begin.New ? null : SaveFile.Read();
            Save = old ?? new SaveData();
            Econ = new Econ(Save);
            Chores = new Chores(Save, Econ);
        }

        public static void Quality()
        {
            bool small = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer;
            int q =
                Prefs.quality < 0
                    ? small
                        ? 1
                        : 2
                    : Prefs.quality; // 0 low, 1 middle, 2 high
            Light = q == 0 || Application.isMobilePlatform;
            QualitySettings.SetQualityLevel(Mathf.Clamp(q, 0, QualitySettings.count - 1), true);
            Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
            if (
                Application.isMobilePlatform
                && Application.platform != RuntimePlatform.WebGLPlayer
                && UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset is { } pipe
            )
                pipe.renderScale = Mathf.Min(
                    q == 0 ? 0.75f : 1,
                    Mathf.Sqrt(
                        (
                            q == 2 ? 3.2e6f
                            : q == 1 ? 2e6f
                            : 1.2e6f
                        ) / Mathf.Max(1f, (float)Screen.width * Screen.height)
                    )
                ); // phones have more pixels than their graphics chips can fill
        }

        IEnumerator Start()
        {
            T Add<T>(string name)
                where T : Component
            {
                var g = new GameObject(name);
                g.transform.SetParent(transform, false);
                return g.AddComponent<T>();
            }
            Add<Ui>("Interface");
            yield return null;
            Add<Sfx>("Sound");
            Loading = 0.1f;
            yield return null;
            Add<DayLight>("Daylight");
            Add<Fx>("Effects");
            Loading = 0.2f;
            yield return null;
            var ball = Add<Ball>("The Ball");
            ball.yarn = Lib.I.yarn;
            ball.twine = Lib.I.twine;
            ball.Build(Save.seed, Save);
            Loading = 0.5f;
            yield return null;
            Add<Loose>("Loose yarn");
            Add<Tension>("Tension");
            Loading = 0.6f;
            yield return null;
            Add<Town>("Town");
            Loading = 0.8f;
            yield return null;
            Add<Spots>("Lost things");
            Add<Pins>("Pins");
            Add<Guide>("Guide");
            MakePlayer();
            Add<Cats>("Cats");
            Add<Dillos>("Armadillos");
            Add<Moths>("Moths");
            Add<Events>("Events");
            Add<Cocoon>("Cocoon");
            Loading = 0.95f;
            yield return null;
            for (int i = 0; i < Save.loose.Length; i++)
            for (int k = 0, n = Save.loose[i]; n > 0 && k < 60; k++)
            {
                var take = Mathf.Clamp(Mathf.CeilToInt(Save.loose[i] / 60f), 1, 9);
                take = Mathf.Min(take, n);
                n -= take;
                var a = Random.value * 6.283f;
                Loose.I.Spawn((Mat)i, new Vector3(Mathf.Cos(a), 0.06f, Mathf.Sin(a)) * Random.Range(9f, 12f), Vector3.zero, take);
            }
            for (int i = 0; i < Save.lying.Count; i++)
                if (Content.Curio(Save.lying[i]) is { } thing)
                {
                    var g = Lib.Make("curio_" + thing.id, transform);
                    var c = g.AddComponent<Curio>();
                    c.def = thing;
                    var a = Mathf.Atan2(Save.playerAt.z, Save.playerAt.x) + 0.12f * (i + 1);
                    c.Let(new Vector3(Mathf.Cos(a), 0.06f, Mathf.Sin(a)) * 14 + Vector3.up * 0.4f, Vector3.zero);
                }
            duskDone = Hour > 18.5f;
            eveningDone = Hour > 20;
            Ready = true;
            Loading = 1;
            Sfx.Duck(1);
            if (Next == Begin.Title)
            {
                Save.started |= Save.day > 1 || Save.chore > 0;
                Scene = true;
                Ui.Open(Panel.Title);
                Sfx.Music("title");
            }
            else
                Enter();
        }

        void MakePlayer()
        {
            var cam = Camera.main;
            var g = new GameObject("Player");
            g.transform.SetParent(transform, false);
            var p = g.AddComponent<Player>();
            p.Cam = cam;
            var l = new GameObject("Headlamp").AddComponent<Light>();
            l.transform.SetParent(cam.transform, false);
            l.transform.localPosition = new Vector3(0.1f, 0.25f, 0);
            l.type = LightType.Spot;
            l.color = new Color(1, 0.91f, 0.74f);
            l.shadows = LightShadows.None;
            p.Lamp = l;
            g.AddComponent<Hands>();
            if (Save.started && Save.playerAt != Vector3.zero)
                p.Place(Save.playerAt, Save.playerYaw);
            else
                p.Place(Town.Gate, 0);
        }

        /// <summary>From the title (or straight after loading) into the yard.</summary>
        public void Enter()
        {
            HideHands = false;
            Scene = false;
            Player.I.Frozen = false;
            if (!Save.started)
            {
                Save.started = true;
                Player.I.Place(Town.Gate, 0);
                StartCoroutine(Hello());
            }
            else
                Bus.DayStart();
            Music();
            if (Save.perkOffer.Count > 0)
                StartCoroutine(Breakfast());
        }

        IEnumerator Hello()
        {
            Bus.DayStart();
            yield return new WaitForSeconds(0.5f);
            Bus.Banner("Big Tangle", "Population 212");
            yield return new WaitForSeconds(0.9f);
            Bark("start");
        }

        // ---- the clock --------------------------------------------------------------------------------------------------------------
        public float Hour => 7 + 14 * Mathf.Clamp01(Save.clock / Econ.DaySeconds);

        /// <summary>The last three chores happen outside of time.</summary>
        public bool Finale => !Save.finished && Save.chore < Content.Chores.Length && Content.Chores[Save.chore].id is "silk" or "unwind" or "choose";

        void Update()
        {
            if (!Ready)
                return;
            Controls.Read();
            Interactable.Tick(Time.deltaTime);
            Ui.Hotkeys();
            if (Playing)
            {
                float dt = Time.deltaTime;
                Save.stats.seconds += dt;
                Chores.Tick(dt);
                Watch(dt);
                if (!Finale && !Tension.Snapping)
                    Save.clock += dt;
                var h = Hour;
                if (!duskDone && !Finale && h >= 18.5f)
                {
                    duskDone = true;
                    Bus.Dusk();
                    Bark("dusk");
                    Music();
                }
                if (!eveningDone && !Finale && h >= 20)
                {
                    eveningDone = true;
                    Bark("evening");
                }
                if (Save.clock >= Econ.DaySeconds && !Finale)
                    StartCoroutine(Night());
                if ((autosave += dt) > 20)
                    Store();
            }
        }

        /// <summary>The web page says that the browser took the mouse back.</summary>
        [UnityEngine.Scripting.Preserve]
        void MouseGone()
        {
            if (Playing && Controls.Device == Device.Keys)
                Ui.Open(Panel.Pause);
        }

        public void Music()
        {
            if (Ui.Now == Panel.Title)
                Sfx.Music("title");
            else if (Finale && Save.chore > 0 && Content.Chores[Save.chore].id != "silk")
                Sfx.Music("core");
            else if (Hour >= 18.5f)
                Sfx.Music("dusk");
            else
                Sfx.Music(Save.day % 2 == 1 ? "day_1" : "day_2");
        }

        IEnumerator Night()
        {
            Scene = true;
            Sfx.Play("bell_night");
            Bark("night");
            Bus.Banner("Quitting time", "Day " + Save.day);
            Bus.DayEnd();
            yield return new WaitForSeconds(2.6f);
            Ui.Fade(1, 0.7f);
            yield return new WaitForSeconds(0.8f);
            Sfx.Music("motel");
            Ui.Open(Panel.PaySlip);
            Ui.Fade(0, 0.4f);
            while (Ui.Now != Panel.None)
                yield return null;
            Ui.Fade(1, 0.3f);
            yield return new WaitForSecondsRealtime(0.35f);
            NextDay();
            yield return Breakfast();
        }

        void NextDay()
        {
            Save.day++;
            Save.clock = 0;
            Save.earnedToday = Save.todayChores = Save.todayCurios = 0;
            Save.todayMat.Clear();
            Save.todayPay.Clear();
            if (Chores.Now?.deed != Deed.Snapback)
                Save.tension *= 0.4f;
            duskDone = eveningDone = false;
            Ball.I.Wind(0.05f, 1);
            Save.perkOffer.Clear();
            foreach (var p in Econ.OfferPerks(new System.Random(Save.seed * 31 + Save.day * 977 + Save.loops)))
                Save.perkOffer.Add(p.id);
            Save.playerAt = Town.DinerDoor;
            Save.playerYaw = Town.DinerYaw;
            Store();
        }

        /// <summary>Breakfast shows Save.perkOffer. The panel calls Eat with the choice and closes.</summary>
        IEnumerator Breakfast()
        {
            Scene = true;
            if (Save.perkOffer.Count > 0)
            {
                Sfx.Music("motel");
                Ui.Open(Panel.Breakfast);
                Ui.Fade(0, 0.5f);
                while (Ui.Now != Panel.None)
                    yield return null;
                Ui.Fade(1, 0.25f);
                yield return new WaitForSecondsRealtime(0.3f);
                Save.perkOffer.Clear();
            }
            Player.I.Place(Town.DinerDoor, Town.DinerYaw);
            Scene = false;
            Ui.Fade(0, 0.7f);
            Sfx.Play("bell_morning");
            Music();
            Bus.Banner("Day " + Save.day, Save.day == 2 ? "Wool weather" : null);
            Bus.DayStart();
            Bark("morning");
            Store();
        }

        public void Eat(string perk)
        {
            Econ.AddPerk(perk);
            Save.perkOffer.Clear();
            Sfx.Play("eat");
            Bus.Perk(perk);
            Bus.Did(Deed.Breakfast, perk);
        }

        /// <summary>The player goes to bed early (the motel).</summary>
        public void Sleep()
        {
            if (Playing && !Finale)
                StartCoroutine(Night());
        }

        // ---- saving -------------------------------------------------------------------------------------------------------------------------
        public void Store()
        {
            autosave = 0;
            if (!Ready || !Save.started || !Ball.I)
                return;
            Ball.I.Store(Save);
            System.Array.Clear(Save.loose, 0, Save.loose.Length);
            foreach (var a in Loose.I.All)
                if (a.state != Loose.State.Pour)
                    Save.loose[(int)a.mat] += a.n; // what is falling into a hopper has been paid for
            Save.lying.Clear();
            foreach (var c in Curio.Loose)
                if (!c.pearl && c.def != null)
                    Save.lying.Add(c.def.id);
            if (Player.I && !Scene)
            {
                Save.playerAt = Player.I.BootsOn || Ball.I.Depth(Player.I.Body) > -1 ? Town.DishSide(Player.I.Feet) : Player.I.Feet;
                Save.playerYaw = Player.I.Yaw;
            }
            var tight = Save.tension;
            if (Tension.Snapping && Chores.Now?.deed == Deed.Snapback)
                Save.tension = 100;
            SaveFile.Write(Save);
            Save.tension = tight; // whoever leaves in the middle of it gets to see it again
        }

        void OnApplicationPause(bool away)
        {
            if (away)
                Store();
        }

        void OnApplicationFocus(bool here)
        {
            if (!here && Playing)
                Store();
        }

        void OnApplicationQuit() => Store();

        void OnDestroy()
        {
            Chores?.Dispose();
            if (I == this)
                I = null;
        }

        public static void Load(Begin how)
        {
            Time.timeScale = 1;
            Next = how;
            Interactable.All.Clear();
            Hittables.All.Clear();
            SceneManager.LoadScene(0);
        }

        /// <summary>Wind it all up again: same town, new ball, everything pays half as much again. Ribbons, museum, postcards and breakfasts stay.</summary>
        public void WindUpAgain()
        {
            var s = Save;
            var n = new SaveData
            {
                seed = s.seed + 101,
                loops = s.loops + 1,
                museum = s.museum,
                cards = s.cards,
                ribbons = s.ribbons,
                perks = s.perks,
                stats = s.stats,
                barked = s.barked,
                soldMat = s.soldMat,
                started = true,
                sawPearl = true,
            };
            Save = n;
            n.ball = n.straps = "";
            SaveFile.Write(n);
            Ready = false;
            Load(Begin.Continue);
        }

        // ---- talking, ribbons, postcards -----------------------------------------------------------------------------------------------------------
        /// <summary>For films: nobody talks over the picture.</summary>
        public static bool Hush;

        public static void Bark(string key)
        {
            if (Hush || !I || !Content.Barks.TryGetValue(key, out var lines))
                return;
            if (Once.Contains(key))
            {
                if (I.Save.barked.Contains(key))
                    return;
                I.Save.barked.Add(key);
            }
            else
            {
                if (I.barkAt.TryGetValue(key, out var t) && Time.time - t < 30)
                    return;
                I.barkAt[key] = Time.time;
            }
            Bus.Say(
                key == "worsted" ? Speaker.Worsted : Speaker.Dot,
                lines[Random.Range(0, lines.Length)].Replace("{cut}", Controls.Name("cut")).Replace("{take}", Controls.Name("take"))
            );
        }

        public void Ribbon(string id)
        {
            if (Save.ribbons.Contains(id))
                return;
            Save.ribbons.Add(id);
            Sfx.Play("ribbon");
            Bus.Ribbon(id);
        }

        public void Postcard(string id)
        {
            if (Save.cards.Contains(id))
                return;
            Save.cards.Add(id);
            Sfx.Play("postcard");
            Bus.Postcard(id);
            Bus.Did(Deed.Postcard, id);
            Ui.Open(Panel.Postcard, id);
            if (Save.cards.Count == Content.Postcards.Length)
                Ribbon("cards");
        }

        Vector3 entered;
        bool within;
        float deepest;

        /// <summary>Four times a second: ribbons that depend on numbers and places, and a nudge when a chore takes long.</summary>
        void Watch(float dt)
        {
            sinceChore += dt;
            if ((watch -= dt) > 0)
                return;
            watch = 0.25f;
            var s = Save.stats;
            var p = Player.I;
            if (s.straps > 0)
                Ribbon("first");
            if (s.bestRun >= 20)
                Ribbon("run20");
            if (s.bestRun >= 40)
                Ribbon("run40");
            if (s.pets >= 25)
                Ribbon("pets");
            if (s.tins >= 10)
                Ribbon("tins");
            int cats = 0,
                top = 0,
                dillos = 0;
            foreach (var c in Save.cats)
            {
                if (c > 0)
                    cats++;
                top = Mathf.Max(top, c);
            }
            foreach (var d in Save.dillos)
                if (d > 0)
                    dillos++;
            if (cats == 6)
                Ribbon("cats");
            if (dillos == 4)
                Ribbon("dillos");
            if (top >= Content.CatMaxLevel)
                Ribbon("hats");
            if (Save.museum.Count >= 12)
                Ribbon("curio12");
            if (Save.museum.Count >= 24)
                Ribbon("curio24");
            if (s.earned >= 5000)
                Ribbon("rich");
            if (Save.earnedToday >= 1000)
                Ribbon("day");
            if (p.Grounded && p.Feet.y > Ball.Centre.y + 7.9f && new Vector2(p.Feet.x, p.Feet.z).magnitude < 3)
                Bus.Did(Deed.StandOnTop);
            if (p.BootsOn && p.Grounded && p.Feet.y < Ball.Centre.y - 7.2f)
                Ribbon("under");
            var depth = Ball.I.Depth(p.Body);
            if (depth > 0.5f)
            {
                if (!within)
                {
                    within = true;
                    entered = (p.Body - Ball.Centre).normalized;
                    deepest = 0;
                }
                deepest = Mathf.Max(deepest, depth);
            }
            else if (within && depth < 0)
            {
                within = false;
                if (deepest > 4.5f && Vector3.Dot(entered, (p.Body - Ball.Centre).normalized) < -0.6f)
                    Ribbon("through");
            }
            if (deepest > 4.6f && within)
                Bark("hum");
            var chore = Chores.Now;
            if (chore != nagged)
            {
                nagged = chore;
                sinceChore = 0;
            }
            else if (chore != null && sinceChore > 270)
            {
                sinceChore = 0;
                Bus.Say(Speaker.Dot, chore.tip);
            }
        }

        ChoreDef nagged;
    }
}
