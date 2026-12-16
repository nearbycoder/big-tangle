using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>What lies over the picture while a film runs: two dark bars, a line of text, a way to skip it the second time, and a pause.</summary>
    public sealed class EndingFilm
    {
        readonly VisualElement root,
            top,
            bottom,
            skip,
            fill,
            rest;
        readonly Label who,
            text,
            hint;
        float bars,
            barsTo,
            shown,
            letters,
            hold,
            blipAt,
            stay;
        string line = "",
            blip = "dot_blip";
        int told;
        bool gone,
            free;

        /// <summary>Held long enough to leave?</summary>
        public bool Skipped { get; private set; }
        public bool CanSkip;
        public bool Paused { get; private set; }

        public EndingFilm(bool canSkip)
        {
            CanSkip = canSkip;
            root = new VisualElement { name = "film", pickingMode = PickingMode.Ignore };
            root.AddToClassList("layer");
            VisualElement Bar()
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.style.position = Position.Absolute;
                b.style.left = b.style.right = -4;
                b.style.backgroundColor = new Color(0.055f, 0.03f, 0.075f);
                root.Add(b);
                return b;
            }
            top = Bar();
            bottom = Bar();
            top.style.top = -2;
            bottom.style.bottom = -2;
            var say = new VisualElement { pickingMode = PickingMode.Ignore };
            say.style.position = Position.Absolute;
            say.style.left = say.style.right = 0;
            say.style.bottom = 104;
            say.style.alignItems = Align.Center;
            root.Add(say);
            who = Ui.Text("", "t-small", "t-strong", "c-mustard");
            text = Ui.Text("", "t-big", "c-cream", "ta-c", "wrap-text");
            text.style.maxWidth = 1000;
            text.style.textShadow = who.style.textShadow = new TextShadow
            {
                offset = new Vector2(1.5f, 2.5f),
                blurRadius = 3,
                color = new Color(0.10f, 0.03f, 0.10f, 0.95f),
            };
            say.Add(who);
            say.Add(text);
            skip = new VisualElement { pickingMode = PickingMode.Ignore };
            skip.style.position = Position.Absolute;
            skip.style.right = 44;
            skip.style.bottom = 26;
            skip.style.flexDirection = FlexDirection.Row;
            skip.style.alignItems = Align.Center;
            hint = Ui.Text("", "t-small", "c-cream");
            skip.Add(hint);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.width = 90;
            track.style.height = 8;
            track.style.marginLeft = 14;
            track.style.backgroundColor = new Color(1, 0.94f, 0.82f, 0.2f);
            Round(track, 4);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = 8;
            fill.style.width = 0;
            fill.style.backgroundColor = new Color(0.95f, 0.69f, 0.20f);
            Round(fill, 4);
            track.Add(fill);
            skip.Add(track);
            skip.style.opacity = 0;
            root.Add(skip);
            rest = new VisualElement { pickingMode = PickingMode.Position };
            rest.AddToClassList("layer");
            rest.AddToClassList("center");
            rest.style.backgroundColor = new Color(0.10f, 0.05f, 0.13f, 0.72f);
            rest.Add(Ui.Text("Take your time.", "t-head", "c-cream"));
            var go = Ui.Press("Go on", () => Rest(false), "btn-mustard");
            go.style.marginTop = 26;
            rest.Add(go);
            rest.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target == rest)
                    Rest(false);
            });
            rest.style.display = DisplayStyle.None;
            root.Add(rest);
            Ui.I.Stage.Insert(Mathf.Min(1, Ui.I.Stage.childCount), root);
        }

        static void Round(VisualElement v, float r)
        {
            v.style.borderTopLeftRadius = v.style.borderTopRightRadius = v.style.borderBottomLeftRadius = v.style.borderBottomRightRadius = r;
        }

        /// <summary>0..1: how far the bars are in.</summary>
        public void Bars(float to) => barsTo = to;

        public void Say(Speaker s, string t, float seconds = 4.2f)
        {
            line = t;
            letters = 0;
            told = 0;
            stay = seconds;
            shown = 0;
            blip = s == Speaker.Worsted ? "worsted_blip" : "dot_blip";
            who.text = s switch
            {
                Speaker.Dot => "DOT",
                Speaker.Worsted => "MR. WORSTED",
                Speaker.Waitress => "WAITRESS",
                Speaker.Hank => "HANK",
                _ => "",
            };
            text.text = "";
        }

        void Rest(bool on)
        {
            if (Paused == on)
                return;
            Paused = on;
            Time.timeScale = on ? 0 : 1;
            AudioListener.pause = on;
            rest.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on)
                UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = on;
        }

        public void Tick(float dt)
        {
            if (gone)
                return;
            if (Controls.PauseDown || !Application.isFocused && !Paused && !Application.isBatchMode && !Controls.BotOn)
                Rest(Controls.PauseDown ? !Paused : true);
            if (Paused)
            {
                if (Controls.UseDown || Controls.JumpDown)
                    Rest(false);
                return;
            }
            bars = Mathf.MoveTowards(bars, barsTo, dt * 0.9f);
            var h = EndingKit.Ease(bars) * 88;
            top.style.height = bottom.style.height = h;
            if (line != "")
            {
                letters += dt * 30;
                int n = Mathf.Min(line.Length, (int)letters);
                if (n != told)
                {
                    told = n;
                    text.text = line[..n] + "<alpha=#00>" + line[n..];
                    if (n < line.Length && line[n - 1] != ' ' && (blipAt -= 1) <= 0)
                    {
                        blipAt = 2;
                        Sfx.Play(blip, null, 0.4f, 1, 0.06f, 0.03f);
                    }
                }
                shown = Mathf.MoveTowards(shown, n >= line.Length && (stay -= dt) < 0 ? 0 : 1, dt * 3);
                if (shown <= 0 && stay < 0)
                {
                    line = "";
                    text.text = who.text = "";
                }
                text.style.opacity = who.style.opacity = shown;
            }
            if (!CanSkip)
                return;
            bool glass = Controls.Device == Device.Touch,
                down = Controls.Use || Controls.Jump || glass && UnityEngine.InputSystem.Touchscreen.current is { } s && s.primaryTouch.press.isPressed;
            if (!down)
                free = true;
            down &= free; /* the hold that started the film does not end it */
            hold = down ? Mathf.Min(1, hold + dt / 1.1f) : Mathf.Max(0, hold - dt * 3);
            hint.text = glass ? "Hold the screen to skip" : "Hold " + Controls.Name("use") + " to skip";
            skip.style.opacity = Mathf.MoveTowards(
                skip.resolvedStyle.opacity,
                bars > 0.5f
                    ? hold > 0
                        ? 1
                        : 0.45f
                    : 0,
                dt * 2
            );
            fill.style.width = 90 * hold;
            if (hold >= 1)
                Skipped = true;
        }

        public void Drop()
        {
            if (gone)
                return;
            gone = true;
            if (Paused)
            {
                Time.timeScale = 1;
                AudioListener.pause = false;
            }
            root.RemoveFromHierarchy();
        }
    }
}
