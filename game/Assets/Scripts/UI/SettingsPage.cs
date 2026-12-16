using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>Sound, view and comfort. Everything works at once and is written down when the page closes.</summary>
    public sealed class SettingsPage : Page
    {
        /// <summary>Where "Done" leads: the title, the pause sign, or nowhere (back into the game).</summary>
        public static Panel Back;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Back = Panel.None;

        public override bool Freezes => Back != Panel.Title;
        public override bool CanLeave => !Ask.Up && leave < 0;
        readonly VisualElement holder,
            sign,
            columns,
            keys;
        readonly System.Collections.Generic.List<KeyCap> cap = new();
        readonly Slider master,
            music,
            effects,
            look,
            fov;
        readonly Toggle invert,
            shake,
            big;
        readonly Button[] quality = new Button[3];
        readonly Button done,
            erase;
        PadFocus focus;
        bool filling;
        float leave = -1,
            sample;
        static Prefs P => Game.Prefs;

        public SettingsPage()
        {
            holder = Ui.Box("center");
            holder.style.flexShrink = 0;
            Root.Add(holder);
            sign = Ui.Box("sign", "pop");
            sign.style.width = 1180;
            holder.Add(sign);
            var head = Ui.Box("sign-head", "sign-teal");
            head.Add(new Icon("gear", 62));
            var name = Ui.Text("Settings", "t-title", "c-cream", "t-drop");
            name.style.fontSize = 56;
            name.style.marginLeft = 16;
            head.Add(name);
            sign.Add(head);
            columns = Ui.Box("row");
            columns.style.alignItems = Align.FlexStart;
            sign.Add(columns);
            VisualElement Column()
            {
                var c = Ui.Box("col");
                c.style.flexGrow = 1;
                c.style.flexBasis = 0;
                columns.Add(c);
                return c;
            }
            var left = Column();
            left.style.marginRight = 48;
            var right = Column();
            Title(left, "Sound");
            master = Slide(left, "speaker", "Everything", 0, 1, Percent, v =>
            {
                P.master = v;
                Sample();
            });
            music = Slide(left, "note", "Music", 0, 1, Percent, v => P.music = v);
            effects = Slide(left, "snap", "Effects", 0, 1, Percent, v =>
            {
                P.sfx = v;
                Sample();
            });
            Title(left, "Picture");
            var q = Row(left, "eye", "Quality");
            var three = Ui.Box("row");
            q.Add(three);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var b = quality[i] = Ui.Press(
                    new[] { "Low", "Medium", "High" }[i],
                    () =>
                    {
                        P.quality = k;
                        Game.Quality();
                        Fill();
                    },
                    "btn-small"
                );
                b.style.marginLeft = 2;
                b.style.marginRight = 4;
                three.Add(b);
            }
            big = Flip(left, "text", "Big text", v =>
            {
                P.bigText = v;
                HudFrame.Refresh(Ui.I.Stage);
            });
            Title(right, "Camera");
            look = Slide(
                right,
                "aim",
                "Look speed",
                0.2f,
                3,
                v => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "x",
                v => P.look = Mathf.Round(v * 20) / 20
            );
            fov = Slide(
                right,
                "camera",
                "Field of view",
                60,
                100,
                v => Mathf.RoundToInt(v).ToString(),
                v =>
                {
                    P.fov = Mathf.Round(v);
                    if (Back != Panel.Title && Player.I && Player.I.Cam && !Player.I.Frozen)
                        Player.I.Cam.fieldOfView = P.fov;
                }
            );
            invert = Flip(right, "invert", "Invert up and down", v => P.invertY = v);
            shake = Flip(right, "shake", "Camera shake", v => P.shake = v);
            keys = Ui.Box("col");
            right.Add(keys);
            Title(keys, "Buttons");
            var caps = Ui.Box("row", "wrap");
            keys.Add(caps);
            foreach (
                var (act, what) in new[]
                {
                    ("cut", "Work"),
                    ("take", "Pull, gather"),
                    ("use", "Use"),
                    ("jump", "Jump"),
                    ("run", "Run"),
                    ("boots", "Boots"),
                    ("cycle", "Swap tools"),
                    ("book", "Notebook"),
                }
            )
            {
                var r = Ui.Box("row");
                r.style.width = Length.Percent(33.3f);
                r.style.minHeight = 48;
                var c = new KeyCap(act, 36);
                c.style.marginRight = 9;
                r.Add(c);
                cap.Add(c);
                r.Add(Ui.Text(what, "t-small", "c-ink"));
                caps.Add(r);
            }
            var foot = Ui.Box("row", "between");
            foot.style.marginTop = 18;
            erase = Ui.Press("Delete save", Erase, "btn-small", "btn-cream");
            foot.Add(erase);
            done = Ui.Press("Done", Leave, "btn-tomato");
            foot.Add(done);
            sign.Add(foot);
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";

        static void Title(VisualElement to, string s)
        {
            var l = Ui.Text(s, "t-script", "c-tomato");
            l.style.fontSize = 32;
            l.style.marginBottom = 2;
            if (to.childCount > 0)
                l.style.marginTop = 12;
            to.Add(l);
        }

        static VisualElement Row(VisualElement to, string art, string name)
        {
            var r = Ui.Box("row");
            r.style.minHeight = 56;
            var i = new Icon(art, 40);
            i.style.marginRight = 14;
            r.Add(i);
            var l = Ui.Text(name, "t-body");
            l.style.flexGrow = 1;
            l.style.flexShrink = 1;
            r.Add(l);
            to.Add(r);
            return r;
        }

        Slider Slide(VisualElement to, string art, string name, float min, float max, Func<float, string> say, Action<float> set)
        {
            var r = Row(to, art, name);
            var s = new Slider(min, max);
            s.style.width = 210;
            r.Add(s);
            var v = Ui.Text("", "t-price", "c-plum", "ta-r");
            v.style.width = 82;
            v.style.fontSize = 22;
            r.Add(v);
            s.RegisterValueChangedCallback(e =>
            {
                v.text = say(e.newValue);
                if (!filling)
                    set(e.newValue);
            });
            s.userData = (Action)(() => v.text = say(s.value));
            return s;
        }

        Toggle Flip(VisualElement to, string art, string name, Action<bool> set)
        {
            var r = Row(to, art, name);
            var t = new Toggle();
            r.Add(t);
            t.RegisterValueChangedCallback(e =>
            {
                if (filling)
                    return;
                set(e.newValue);
                Sfx.Play("ui_tick", null, 0.6f, e.newValue ? 1.15f : 0.9f);
            });
            r.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target == r)
                    t.value = !t.value;
            });
            return t;
        }

        /// <summary>A snip to hear how loud it is now, not more than a few per second.</summary>
        void Sample()
        {
            if (Time.unscaledTime - sample < 0.22f)
                return;
            sample = Time.unscaledTime;
            Sfx.Play("plink_08", null, 0.8f, 1, 0);
        }

        void Fill()
        {
            filling = true;
            master.value = P.master;
            music.value = P.music;
            effects.value = P.sfx;
            look.value = P.look;
            fov.value = P.fov;
            invert.value = P.invertY;
            shake.value = P.shake;
            big.value = P.bigText;
            foreach (var s in new[] { master, music, effects, look, fov })
                ((Action)s.userData)();
            filling = false;
            int q =
                P.quality >= 0 ? P.quality
                : Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer ? 1
                : 2;
            for (int i = 0; i < 3; i++)
            {
                quality[i].EnableInClassList("btn-teal", i == q);
                quality[i].EnableInClassList("btn-cream", i != q);
            }
            erase.SetEnabled(SaveFile.Exists || Game.I.Save.started);
        }

        public override void Open(object arg)
        {
            leave = -1;
            focus.Start();
            Fill();
            Fit();
        }

        public override void Close()
        {
            Ask.Drop();
            SaveFile.WritePrefs(P);
        }

        void Leave()
        {
            if (leave >= 0)
                return;
            if (Back != Panel.None)
                Ui.Open(Back);
            else
                Ui.Close();
        }

        void Erase()
        {
            if (leave >= 0)
                return;
            var s = Game.I.Save;
            Ask.Show(
                "Delete the save?",
                s.started
                    ? "Day " + s.day + ", " + Ui.Money(s.money) + ", every ribbon and every lost thing. It can't be wound back up."
                    : "It can't be wound back up.",
                "Delete it",
                "Keep it",
                () =>
                {
                    Game.I.Save.started = false;
                    SaveFile.Delete();
                    SaveFile.WritePrefs(P);
                    Sfx.Play("snip_cut", null, 0.8f);
                    Ui.Fade(1, 0.4f);
                    leave = 0.5f;
                }
            );
        }

        void Fit()
        {
            HudFrame.Refresh(Ui.I.Stage);
            float wide = HudFrame.W - HudFrame.L - HudFrame.R - 40,
                room = HudFrame.H - HudFrame.T - HudFrame.B - 40;
            float tall = sign.layout.height > 100 ? sign.layout.height : 640,
                k = Mathf.Min(1, room / tall, wide / 1200);
            holder.style.scale = new Scale(new Vector2(k, k));
        }

        public override void Tick(float dt)
        {
            Fit();
            foreach (var c in cap)
                c.Tick();
            keys.style.display = Controls.Device == Device.Touch ? DisplayStyle.None : DisplayStyle.Flex;
            Ask.Tick();
            focus.Tick(Root, done);
            if (leave >= 0 && (leave -= dt) < 0)
            {
                leave = 0.5f;
                Game.Load(Game.Begin.Title);
            }
        }
    }
}
