using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>A breather: today's photograph of the ball with the facts of the day, and the way back to work.</summary>
    public sealed class PausePage : Page
    {
        public override bool Freezes => true;
        public override bool CanLeave => !Ask.Up && leave < 0;
        readonly VisualElement photo,
            flash,
            facts,
            pictureCard,
            row;
        readonly Label caption,
            motto;
        readonly Button go;
        PadFocus focus;
        RenderTexture film;
        float leave = -1,
            t;
        static readonly string[] Mottos = { "The ball can wait", "Rest your thumbs", "Coffee's on", "It isn't going anywhere", "Nobody touch anything" };
        int motto0;

        public PausePage()
        {
            row = Ui.Box("row", "center", "wrap");
            Root.Add(row);
            var sign = Ui.Box("sign", "tilt-l1", "pop");
            sign.style.width = 430;
            sign.style.marginRight = 54;
            row.Add(sign);
            var head = Ui.Box("sign-head", "sign-teal", "col");
            head.style.alignItems = Align.FlexStart;
            head.style.flexDirection = FlexDirection.Column;
            head.Add(Ui.Text("Paused", "t-title", "c-cream", "t-drop"));
            motto = Ui.Text("", "t-script", "c-mustard");
            motto.style.fontSize = 29;
            motto.style.marginTop = -8;
            head.Add(motto);
            sign.Add(head);
            go = Ui.Press("Back to work", () => Ui.Close(), "btn-tomato");
            go.style.fontSize = 33;
            go.style.minHeight = 80;
            sign.Add(go);
            sign.Add(Ui.Press("Notebook", () => Ui.Open(Panel.Book), "btn"));
            sign.Add(
                Ui.Press(
                    "Settings",
                    () =>
                    {
                        SettingsPage.Back = Panel.Pause;
                        Ui.Open(Panel.Settings);
                    },
                    "btn-teal"
                )
            );
            sign.Add(Ui.Press("I'm stuck", Free, "btn-cream"));
            sign.Add(Ui.Press("Save and quit", Leave, "btn-cream"));
            pictureCard = Ui.Box("paper", "tilt-r2", "pop-late");
            pictureCard.style.width = 500;
            pictureCard.style.paddingLeft = pictureCard.style.paddingRight = 20;
            pictureCard.style.paddingTop = 20;
            pictureCard.style.paddingBottom = 16;
            row.Add(pictureCard);
            photo = Ui.Box();
            photo.style.height = 345;
            photo.style.borderTopWidth = photo.style.borderLeftWidth = photo.style.borderRightWidth = photo.style.borderBottomWidth = 3;
            photo.style.borderTopColor = photo.style.borderLeftColor = photo.style.borderRightColor = photo.style.borderBottomColor = Ink;
            photo.style.overflow = Overflow.Hidden;
            pictureCard.Add(photo);
            flash = Ui.Box("fill");
            flash.pickingMode = PickingMode.Ignore;
            flash.style.backgroundColor = White;
            photo.Add(flash);
            var pin = new Icon("pins", 74);
            pin.style.position = Position.Absolute;
            pin.style.left = 205;
            pin.style.top = -36;
            pin.style.rotate = new Rotate(Angle.Degrees(40));
            pictureCard.Add(pin);
            caption = Ui.Text("", "t-script", "c-plum");
            caption.style.fontSize = 32;
            caption.style.marginTop = 6;
            pictureCard.Add(caption);
            facts = Ui.Box("col");
            facts.style.marginTop = 4;
            pictureCard.Add(facts);
        }

        /// <summary>Out of any hole or corner, back to the edge of the dish.</summary>
        void Free()
        {
            var p = Player.I;
            if (leave >= 0 || !p || p.Frozen || Game.I.Scene)
            {
                Sfx.Play("ui_tick", null, 0.5f, 0.6f);
                return;
            }
            Ui.Close();
            var at = Town.DishSide(p.Feet);
            p.BootsOn = false;
            p.Velocity = Vector3.zero;
            p.Place(at, Quaternion.LookRotation(-at).eulerAngles.y);
            Sfx.Play("jump");
            Bus.Note("Somebody gave you a hand out");
        }

        void Leave()
        {
            if (leave >= 0)
                return;
            leave = 0.5f;
            Game.I.Store();
            Ui.Fade(1, 0.42f);
        }

        public override void Open(object arg)
        {
            Game.I.Store();
            leave = -1;
            t = 0;
            focus.Start();
            motto.text = Mottos[motto0++ % Mottos.Length];
            Picture();
            var s = Game.I.Save;
            var now = Game.I.Chores.Now;
            caption.text = "Day " + s.day + ", " + Spoken(Game.I.Hour);
            facts.Clear();
            Fact("Earned today", Ui.Money(s.earnedToday));
            Fact("Ball unwound", Share());
            Fact("Best run", s.stats.bestRun.ToString());
            Fact("Lost things returned", s.museum.Count + " of " + Content.Curios.Length);
            if (now != null)
                Fact("On the list", now.title);
            Fit();
        }

        public override void Close()
        {
            Ask.Drop();
            if (leave >= 0)
            {
                leave = -1;
                Ui.Fade(0, 0.2f);
            }
        }

        void Fact(string a, string b)
        {
            var r = Ui.Box("row", "between");
            r.style.marginTop = 3;
            r.Add(Ui.Text(a, "t-body", "c-soft"));
            var l = Ui.Text(b, "t-body", "t-strong", "c-ink", "ta-r", "fit", "wrap-text");
            l.style.marginLeft = 16;
            r.Add(l);
            facts.Add(r);
        }

        static string Spoken(float h)
        {
            int q = Mathf.FloorToInt(h * 4 + 0.001f),
                hour = q / 4;
            string Of(int x) =>
                (x % 12 == 0 ? 12 : x % 12) switch
                {
                    1 => "one",
                    2 => "two",
                    3 => "three",
                    4 => "four",
                    5 => "five",
                    6 => "six",
                    7 => "seven",
                    8 => "eight",
                    9 => "nine",
                    10 => "ten",
                    11 => "eleven",
                    _ => hour is 11 or 12 ? "noon" : "twelve",
                };
            return (q % 4) switch
            {
                0 => Of(hour) is "noon" ? "noon" : Of(hour) + " o'clock",
                1 => "quarter past " + Of(hour),
                2 => "half past " + Of(hour),
                _ => "quarter to " + Of(hour + 1),
            };
        }

        /// <summary>How much of the ball is gone, counted over every third cell.</summary>
        static string Share()
        {
            var f = Ball.I.field;
            float all = 0,
                left = 0;
            for (int i = 0; i < f.whole.Length; i += 3)
            {
                float w = f.whole[i];
                if (w <= 0)
                    continue;
                all += w;
                left += Mathf.Clamp(f.d[i], 0, w);
            }
            float gone = all > 0 ? 100 * (1 - left / all) : 0;
            return gone < 0.05f ? "not a thread"
                : gone < 10 ? gone.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%"
                : Mathf.FloorToInt(gone) + "%";
        }

        void Fit()
        {
            HudFrame.Refresh(Ui.I.Stage);
            float room = HudFrame.H - HudFrame.T - HudFrame.B - 60,
                tall = 780,
                wide = HudFrame.W - HudFrame.L - HudFrame.R - 40,
                k = Mathf.Min(1, room / tall, wide / 1010);
            if (wide < 800)
            {
                pictureCard.style.display = DisplayStyle.None;
                k = Mathf.Min(1, wide / 480);
            }
            else
                pictureCard.style.display = DisplayStyle.Flex;
            row.style.scale = new Scale(new Vector2(k, k));
            row.style.width = 1040;
            row.style.flexShrink = 0;
        }

        public override void Tick(float dt)
        {
            Fit();
            t += dt;
            Ask.Tick();
            focus.Tick(Root, go);
            flash.style.opacity = Mathf.Clamp01(1.5f - t * 2.2f);
            if (leave >= 0 && (leave -= dt) < 0)
            {
                leave = 0.5f;
                Game.Load(Game.Begin.Title);
            }
        }

        /// <summary>The photograph: from the side of the ball the player is working on, a little above eye height, without the hands.</summary>
        void Picture()
        {
            var me = Player.I;
            if (!me || !me.Cam)
                return;
            if (!film)
            {
                film = new RenderTexture(690, 513, 24) { name = "Photograph", antiAliasing = 2 };
                film.Create();
            }
            var rig = me.Cam.transform.Find("Hands");
            bool had = rig && rig.gameObject.activeSelf;
            if (rig)
                rig.gameObject.SetActive(false);
            var lamp = me.Lamp && me.Lamp.enabled;
            if (me.Lamp)
                me.Lamp.enabled = false;
            float a = Mathf.Atan2(me.Feet.x, me.Feet.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(a) < 34)
                a = a < 0 ? -34 : 34;
            var at = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 21.5f, 4.6f, Mathf.Cos(a * Mathf.Deg2Rad) * 21.5f);
            var g = new GameObject("Photographer");
            var c = g.AddComponent<Camera>();
            c.enabled = false;
            c.CopyFrom(me.Cam);
            c.fieldOfView = 55;
            c.targetTexture = film;
            c.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(0, 7.6f, 0) - at));
            c.GetUniversalAdditionalCameraData().renderPostProcessing = me.Cam.GetUniversalAdditionalCameraData().renderPostProcessing;
            c.Render();
            c.targetTexture = null;
            Object.Destroy(g);
            if (rig)
                rig.gameObject.SetActive(had);
            if (me.Lamp)
                me.Lamp.enabled = lamp;
            photo.style.backgroundImage = Background.FromRenderTexture(film);
            Sfx.Play("ui_tick", null, 0.4f, 0.7f);
        }
    }
}
