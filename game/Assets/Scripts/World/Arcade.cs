using UnityEngine;

namespace BigTangle
{
    /// <summary>The Moth Panic cabinet in the open lounge of the motel. It plays by itself when somebody is near, and opens Panel.Arcade.</summary>
    public sealed class Arcade : MonoBehaviour
    {
        const string Key = "bigtangle.panic";
        static int best = -1;

        /// <summary>The best score ever on this machine. Stays when the save is wiped: cabinets do not forget.</summary>
        public static int Best
        {
            get
            {
                if (best < 0)
                    best = PlayerPrefs.GetInt(Key, 0);
                return best;
            }
            set
            {
                best = value;
                if (SaveFile.Disabled)
                    return;
                PlayerPrefs.SetInt(Key, value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Where the cabinet stands (null before the town is built).</summary>
        public static Arcade I { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            best = -1;
        }

        Screen8 screen;
        Texture2D glass;
        Material lit;
        MothPanic demo;
        Renderer face;
        float next,
            chirp = 6;

        /// <summary>Puts the cabinet into the lounge.</summary>
        public static void Place(Transform motel)
        {
            if (!motel || !Lib.Has("arcade_cabinet"))
                return;
            var at = motel.TransformPoint(new Vector3(-7.6f, 0.146f, -2.55f));
            Town.I.Put("arcade_cabinet", at, motel.eulerAngles.y, true).AddComponent<Arcade>();
        }

        void Awake()
        {
            I = this;
            Interactable.On(gameObject, new Vector3(0, 1.2f, 0.25f), () => Best > 0 ? "Moth Panic, best " + Best : "Play Moth Panic", Play, 2.6f);
            demo = new MothPanic(11)
            {
                Demo = true,
                Skill = 0.55f,
                Best = Best,
                Prompt = "FREE PLAY",
            };
            var part = Lib.Part(transform, "screen");
            if (!part)
                return;
            face = part.GetComponentInChildren<Renderer>();
            screen = new Screen8();
            glass = new Texture2D(MothPanic.W, MothPanic.H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Moth Panic",
            };
            lit = new Material(Resources.Load<Shader>("Arcade/Screen")) { mainTexture = glass };
            face.sharedMaterial = lit;
            face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            DayLight.AddLamp(transform, new Vector3(0, 1.35f, 0.75f), new Color(0.72f, 0.5f, 1f), 0.9f, 4f);
            demo.Tick(0.02f);
            Show();
        }

        void OnDestroy()
        {
            if (glass)
                Destroy(glass);
            if (lit)
                Destroy(lit);
            if (I == this)
                I = null;
        }

        void Play()
        {
            Sfx.Play("coin", transform.position);
            Ui.Open(Panel.Arcade);
        }

        /// <summary>Twelve pictures a second, and only for somebody who can see them.</summary>
        void Update()
        {
            if (glass == null || !Player.I || !face.isVisible || (next -= Time.deltaTime) > 0)
                return;
            var d = (Player.I.Eye - transform.position).magnitude;
            if (d > 22)
            {
                next = 0.5f;
                return;
            }
            var step = Game.Light ? 0.12f : 0.08f;
            next = step;
            demo.Best = Best;
            for (int i = 0; i < 4; i++)
                demo.Tick(step / 4);
            Show();
            if (d < 7 && Game.Playing && (chirp -= step) < 0)
            {
                chirp = Random.Range(9f, 17f);
                Sfx.Play(Random.value < 0.5f ? "arcade_start" : "arcade_hit", transform.position, 0.22f, Random.Range(0.9f, 1.1f), 0, 0.1f, 9);
            }
        }

        void Show()
        {
            screen.Clear();
            demo.Draw(screen);
            glass.SetPixelData(screen.Pixels, 0);
            glass.Apply(false);
        }

        /// <summary>A little picture in memory to draw the game on.</summary>
        sealed class Screen8 : IPaint
        {
            public readonly Color32[] Pixels = new Color32[MothPanic.W * MothPanic.H];
            readonly Color32[] back;

            public Screen8()
            {
                MothPanic.Backdrop(this);
                back = (Color32[])Pixels.Clone();
            }

            public void Clear() => System.Array.Copy(back, Pixels, back.Length);

            public void Rect(float x, float y, float w, float h, Color32 c)
            {
                int a = Mathf.Max(0, Mathf.RoundToInt(x)),
                    b = Mathf.Max(0, Mathf.RoundToInt(y)),
                    d = Mathf.Min(MothPanic.W, Mathf.RoundToInt(x + w)),
                    e = Mathf.Min(MothPanic.H, Mathf.RoundToInt(y + h));
                int k = c.a,
                    r = 255 - k;
                for (int j = b; j < e; j++)
                {
                    int o = (MothPanic.H - 1 - j) * MothPanic.W;
                    for (int i = a; i < d; i++)
                    {
                        if (k == 255)
                        {
                            Pixels[o + i] = c;
                            continue;
                        }
                        ref var p = ref Pixels[o + i];
                        p = new Color32((byte)((c.r * k + p.r * r) / 255), (byte)((c.g * k + p.g * r) / 255), (byte)((c.b * k + p.b * r) / 255), 255);
                    }
                }
            }
        }
    }
}
