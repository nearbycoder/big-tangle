using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace BigTangle
{
    public enum Panel
    {
        None,
        Title,
        Pause,
        Settings,
        Book,
        Shop,
        Cattery,
        Ranch,
        Breakfast,
        PaySlip,
        Postcard,
        Arcade,
        Ending,
    }

    /// <summary>One full-screen panel. Made once, the first time it is opened. Build the elements in the constructor into Root.</summary>
    public abstract class Page
    {
        public readonly VisualElement Root = new() { name = "page" };

        /// <summary>Stops time while it is open (pause, book).</summary>
        public virtual bool Freezes => false;

        /// <summary>Esc, B or the back button close it.</summary>
        public virtual bool CanLeave => true;

        /// <summary>The HUD stays visible behind it.</summary>
        public virtual bool ShowsHud => false;

        public virtual void Open(object arg) { }

        public virtual void Close() { }

        /// <summary>Every frame while open, in real time.</summary>
        public virtual void Tick(float dt) { }
    }

    /// <summary>Owner of everything on the screen: the HUD, the panels, the curtain. UI Toolkit, built in code, styled by Resources/UI/Style.uss.</summary>
    public sealed class Ui : MonoBehaviour
    {
        public static Ui I { get; private set; }
        public static Panel Now { get; private set; }
        public VisualElement Stage { get; private set; }
        VisualElement hudLayer,
            pageLayer,
            curtain;
        Hud hud;
        TouchPad touch;
        readonly Dictionary<Panel, Page> pages = new();
        Page open;
        float curtainNow = 1,
            curtainTo = 1,
            curtainSpeed = 2;
        bool hadLock;
        float unlocked;
        static readonly Dictionary<Panel, Func<Page>> Make = new()
        {
            [Panel.Title] = () => new TitlePage(),
            [Panel.Pause] = () => new PausePage(),
            [Panel.Settings] = () => new SettingsPage(),
            [Panel.Book] = () => new BookPage(),
            [Panel.Shop] = () => new ShopPage(),
            [Panel.Cattery] = () => new CatteryPage(),
            [Panel.Ranch] = () => new RanchPage(),
            [Panel.Breakfast] = () => new BreakfastPage(),
            [Panel.PaySlip] = () => new PaySlipPage(),
            [Panel.Postcard] = () => new PostcardPage(),
            [Panel.Arcade] = () => new ArcadePage(),
            [Panel.Ending] = () => new EndingPage(),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I = null;
            Now = Panel.None;
            LetGo = null;
        }

        /// <summary>A station that holds the player (the crank) takes the pause button for "let go": returns true when it has used it.</summary>
        public static Func<bool> LetGo;

        void Awake()
        {
            I = this;
            Now = Panel.None;
            var d = gameObject.AddComponent<UIDocument>();
            d.panelSettings = Resources.Load<PanelSettings>("UI/Panel");
            Stage = d.rootVisualElement;
            Stage.styleSheets.Add(Resources.Load<StyleSheet>("UI/Style"));
            Stage.AddToClassList("stage");
            Stage.pickingMode = PickingMode.Ignore;
            VisualElement Layer(string n)
            {
                var l = new VisualElement { name = n, pickingMode = PickingMode.Ignore };
                l.AddToClassList("layer");
                Stage.Add(l);
                return l;
            }
            hudLayer = Layer("hud");
            pageLayer = Layer("pages");
            curtain = Layer("curtain");
            curtain.style.backgroundColor = new Color(0.10f, 0.06f, 0.13f);
            hud = new Hud(hudLayer);
            touch = new TouchPad(hudLayer);
        }

        void OnDestroy()
        {
            hud?.Dispose();
            if (I == this)
            {
                I = null;
                Now = Panel.None;
            }
        }

        /// <summary>Opens a panel on top of the game. arg is whatever the panel wants (the id of a postcard, the ending...).</summary>
        public static void Open(Panel p, object arg = null)
        {
            if (!I)
                return;
            if (Now != Panel.None)
                I.Shut();
            if (p == Panel.None)
                return;
            if (!I.pages.TryGetValue(p, out var page))
            {
                page = I.pages[p] = Make[p]();
                page.Root.AddToClassList("page");
            }
            Now = p;
            I.open = page;
            I.pageLayer.Add(page.Root);
            page.Root.EnableInClassList("shown", false);
            page.Open(arg);
            page.Root.schedule.Execute(() => page.Root.EnableInClassList("shown", true)).ExecuteLater(16);
            if (page.Freezes)
                Time.timeScale = 0;
            if (p != Panel.Title)
                Sfx.Play("ui_open", null, 0.5f);
        }

        public static void Close()
        {
            if (!I || Now == Panel.None)
                return;
            Sfx.Play("ui_close", null, 0.4f);
            I.Shut();
        }

        void Shut()
        {
            if (open == null)
                return;
            var o = open;
            open = null;
            Now = Panel.None;
            Time.timeScale = 1;
            o.Close();
            o.Root.RemoveFromHierarchy();
            unlocked = 0;
        }

        /// <summary>The curtain: 1 = all dark, 0 = open.</summary>
        public static void Fade(float to, float seconds)
        {
            if (!I)
                return;
            I.curtainTo = to;
            I.curtainSpeed = Mathf.Abs(to - I.curtainNow) / Mathf.Max(seconds, 0.01f);
        }

        /// <summary>Called by Game after the controls are read.</summary>
        public static void Hotkeys()
        {
            if (!I)
                return;
            if (Now == Panel.None)
            {
                if (!Game.Playing)
                    return;
                if (Controls.PauseDown)
                {
                    if (LetGo == null || !LetGo())
                        Open(Panel.Pause);
                }
                else if (Controls.BookDown)
                    Open(Panel.Book);
                return;
            }
            if (I.open is Board && !(Now == Panel.Book && Controls.BookDown))
                return; // a board looks after its own way out
            bool b =
                !Controls.BotOn
                && I.open is not (Board or ArcadePage)
                && UnityEngine.InputSystem.Gamepad.current is { buttonEast: { wasPressedThisFrame: true } };
            if (I.open != null && I.open.CanLeave && (Controls.PauseDown || b || Controls.BookDown && Now == Panel.Book))
            {
                if (Now == Panel.Settings && SettingsPage.Back != Panel.None)
                    Open(SettingsPage.Back);
                else
                    Close();
            }
        }

        /// <summary>How long this frame is for the interface. It lives by the real clock, also while the game stands still; a film has a clock of its own.</summary>
        public static float Step => Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        void Update()
        {
            float dt = Step;
            curtainNow = Mathf.MoveTowards(curtainNow, curtainTo, curtainSpeed * dt);
            curtain.style.opacity = curtainNow;
            curtain.style.display = curtainNow > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            bool g = Game.I && Game.I.Ready;
            bool show = g && Game.I.Save.started && !Game.HideHands && (open == null || open.ShowsHud);
            hudLayer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show)
            {
                hud.Tick(dt);
                touch.Tick(dt);
            }
            open?.Tick(dt);
            Pointer();
        }

        /// <summary>The mouse belongs to the game while playing. A browser can take it back at any time: that pauses.</summary>
        void Pointer()
        {
            if (Controls.BotOn || Controls.Device != Device.Keys)
            {
                if (Cursor.lockState != CursorLockMode.None && Controls.Device == Device.Touch)
                    Cursor.lockState = CursorLockMode.None;
                Cursor.visible = Controls.Device == Device.Keys || Now != Panel.None;
                return;
            }
            bool want = Game.Playing;
            if (want)
            {
                if (Cursor.lockState != CursorLockMode.Locked)
                {
                    if (hadLock && (unlocked += Time.unscaledDeltaTime) > 0.25f)
                    {
                        hadLock = false;
                        unlocked = 0;
                        Open(Panel.Pause);
                        return;
                    }
                    Cursor.lockState = CursorLockMode.Locked;
                }
                else
                {
                    hadLock = true;
                    unlocked = 0;
                }
                Cursor.visible = false;
            }
            else
            {
                hadLock = false;
                if (!Game.I || !Game.I.Scene || Now != Panel.None)
                {
                    if (Cursor.lockState != CursorLockMode.None)
                        Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
        }

        // ---- a small kit, so that all panels look like the same town -------------------------------------------------------------------------------------
        public static VisualElement Box(params string[] classes)
        {
            var v = new VisualElement();
            foreach (var c in classes)
                v.AddToClassList(c);
            return v;
        }

        public static Label Text(string text, params string[] classes)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes)
                l.AddToClassList(c);
            return l;
        }

        /// <summary>A chunky sign button. Clicks, taps, Enter and the A button all work.</summary>
        public static Button Press(string text, Action act, params string[] classes)
        {
            var b = new Button { text = text, focusable = true };
            b.clicked += () =>
            {
                Sfx.Play("ui_tick", null, 0.6f);
                act();
            };
            b.AddToClassList("btn");
            foreach (var c in classes)
                b.AddToClassList(c);
            return b;
        }

        public static string Money(float v) =>
            v >= 1000 ? "$" + v.ToString("#,0")
            : v >= 100 ? "$" + v.ToString("0")
            : "$" + v.ToString("0.00");
    }
}
