using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>The credits. A few quiet lines over the last picture, then the numbers, then what to do with the rest of your life. Opened with "free" or "sold", or with "again" from the chalkboard in the yard.</summary>
    public sealed class EndingPage : Page
    {
        public override bool CanLeave => kind == "again";
        string kind = "free";
        readonly VisualElement words,
            numbers,
            choice,
            rows;
        readonly Label big,
            small,
            head;
        readonly Button stay,
            again;
        readonly List<VisualElement> row = new();
        float t,
            next;
        int step,
            shown;
        bool chosen,
            sure;
        (string big, string small, float time)[] lines;
        static readonly Color Dark = new(0.10f, 0.03f, 0.11f, 0.95f);

        public EndingPage()
        {
            Root.AddToClassList("page-clear");
            Root.RegisterCallback<PointerDownEvent>(_ => Hurry());
            words = Ui.Box("col", "center", "fill");
            words.pickingMode = PickingMode.Ignore;
            big = Ui.Text("", "t-head", "c-cream", "ta-c", "wrap-text");
            small = Ui.Text("", "t-big", "c-cream", "ta-c", "wrap-text");
            big.style.maxWidth = small.style.maxWidth = 1040;
            small.style.marginTop = 14;
            Shade(big, 3);
            Shade(small, 2);
            words.Add(big);
            words.Add(small);
            Root.Add(words);
            numbers = Ui.Box("col");
            numbers.style.width = 900;
            numbers.style.paddingTop = 24;
            numbers.style.paddingBottom = 18;
            numbers.style.paddingLeft = numbers.style.paddingRight = 40;
            numbers.style.backgroundColor = new Color(0.13f, 0.05f, 0.15f, 0.66f);
            numbers.style.borderTopLeftRadius =
                numbers.style.borderTopRightRadius =
                numbers.style.borderBottomLeftRadius =
                numbers.style.borderBottomRightRadius =
                    26;
            head = Ui.Text("", "t-sub", "c-mustard", "ta-c");
            head.style.marginBottom = 14;
            numbers.Add(head);
            rows = Ui.Box("col");
            numbers.Add(rows);
            Root.Add(numbers);
            choice = Ui.Box("col", "center");
            choice.style.marginTop = 24;
            var both = Ui.Box("row", "center", "wrap");
            stay = Ui.Press("Stay a while", Stay, "btn-teal");
            again = Ui.Press("Wind it all up again", Again, "btn-tomato");
            both.Add(stay);
            both.Add(again);
            choice.Add(both);
            note = Ui.Text("", "t-small", "c-cream", "ta-c", "wrap-text");
            note.style.marginTop = 8;
            note.style.maxWidth = 900;
            Shade(note, 2);
            choice.Add(note);
            Root.Add(choice);
            Glide(numbers, 0.7f);
            Glide(choice, 0.6f);
            Glide(words, 0.9f);
        }

        readonly Label note;

        static void Shade(Label l, float d) =>
            l.style.textShadow = new TextShadow
            {
                offset = new Vector2(d * 0.7f, d),
                blurRadius = d,
                color = Dark,
            };

        static void Glide(VisualElement v, float s)
        {
            v.style.transitionProperty = new List<StylePropertyName> { "opacity" };
            v.style.transitionDuration = new List<TimeValue> { new(s, TimeUnit.Second) };
        }

        public override void Open(object arg)
        {
            kind = arg as string ?? "free";
            t = 0;
            step = -1;
            next = 1.2f;
            shown = 0;
            chosen = sure = false;
            words.style.opacity = 0;
            numbers.style.opacity = 0;
            choice.style.opacity = 0;
            numbers.style.display = DisplayStyle.None;
            choice.style.display = DisplayStyle.None;
            words.style.display = DisplayStyle.Flex;
            Root.EnableInClassList("page-clear", kind != "again");
            again.text = "Wind it all up again";
            stay.text = kind == "again" ? "Not today" : "Stay a while";
            Count();
            string pearl = "Pearl was not an aunt.\nPearl was not a moth, either. Not only.";
            lines = kind switch
            {
                "free" => new[]
                {
                    ("It snowed in Big Tangle for one night.", "The weather office has no record of it.", 5.2f),
                    (pearl, "", 5.0f),
                    ("Population 212.", "For a while there, 213.", 4.6f),
                    ("Dot still sells tickets.", "There is a little less to see, and people stay a little longer.", 5.2f),
                    ("BIG TANGLE", "The end, more or less.", 4.4f),
                },
                "sold" => new[]
                {
                    ("Worsted & Sons paid one million dollars.", "They were very polite about it.", 5.2f),
                    ("The bank stopped calling.", "The roof got fixed. The sign got new bulbs.", 5.0f),
                    ("It is a nice ball of string.", "It does not hum. People say you get used to it.", 5.4f),
                    (
                        S.loops > 0 || S.ribbons.Contains("free")
                            ? "You know what is on top of the water tower."
                            : "The water tower is still open, by the way.",
                        "It always was.",
                        5.0f
                    ),
                    ("BIG TANGLE", "The end, strictly speaking.", 4.4f),
                },
                _ => null,
            };
            if (lines == null)
                Numbers();
        }

        public override void Close()
        {
            kind = "free";
        }

        static SaveData S => Game.I.Save;

        void Hurry()
        {
            if (lines != null && step < lines.Length && t > 0.7f)
                next = 0;
            else if (shown < row.Count)
                while (shown < row.Count)
                    Reveal(shown++);
        }

        public override void Tick(float dt)
        {
            t += dt;
            if (kind != "again" && (Controls.UseDown || Controls.JumpDown))
                Hurry();
            if (lines != null && step < lines.Length)
            {
                if ((next -= dt) > 0)
                {
                    if (next < 0.95f && step >= 0)
                        words.style.opacity = 0;
                    return;
                }
                step++;
                if (step >= lines.Length)
                {
                    Numbers();
                    return;
                }
                t = 0;
                next = lines[step].time;
                bool last = step == lines.Length - 1;
                big.text = lines[step].big;
                big.EnableInClassList("t-title", last);
                big.EnableInClassList("t-head", !last);
                small.text = lines[step].small;
                small.style.display = lines[step].small == "" ? DisplayStyle.None : DisplayStyle.Flex;
                words.style.opacity = 1;
                return;
            }
            if (shown < row.Count && (next -= dt) <= 0)
            {
                next = kind == "again" ? 0.07f : 0.24f;
                Reveal(shown);
                Sfx.Play("ui_tick", null, 0.22f, 0.9f + shown * 0.05f, 0);
                shown++;
            }
        }

        void Reveal(int i)
        {
            row[i].style.opacity = 1;
            row[i].style.translate = new Translate(0, 0);
        }

        void Numbers()
        {
            words.style.opacity = 0;
            words.style.display = DisplayStyle.None;
            numbers.style.display = DisplayStyle.Flex;
            choice.style.display = DisplayStyle.Flex;
            next = kind == "again" ? 0.15f : 0.5f;
            numbers
                .schedule.Execute(() =>
                {
                    numbers.style.opacity = 1;
                    choice.style.opacity = 1;
                    stay.Focus();
                })
                .ExecuteLater(60);
            Explain(false);
        }

        void Explain(bool ask) =>
            note.text =
                ask ? "Sure? The ball gets wound back up, every last yard. Press it again."
                : kind == "again" || S.ending != ""
                    ? "Again: same town, new ball, empty pockets. Ribbons, museum, postcards and breakfasts stay, and everything pays 50% more."
                : "";

        // ---- the numbers --------------------------------------------------------------------------------------------------------------------------
        void Count()
        {
            var s = S.stats;
            rows.Clear();
            row.Clear();
            head.text = S.day == 1 ? "One day's work" : S.day + " days' work";
            int min = Mathf.Max(1, Mathf.RoundToInt(s.seconds / 60));
            Row("Time on the ball", min >= 60 ? min / 60 + " h " + min % 60 + " min" : min + " min", min < 90 ? "Fast hands." : "Dot rounded it up.");
            Row("Straps pulled", s.straps.ToString("#,0"), "Best run: " + s.bestRun + ".");
            Row("Balls of yarn", s.balls.ToString("#,0"), "Somebody is going to want a sweater.");
            Row("Money earned", Ui.Money(s.earned), s.spent > s.earned * 0.75f ? "Most of it went to Hank." : "Hank would like a word.");
            Row(
                "Snapbacks",
                s.snapbacks.ToString(),
                s.snapbacks == 0 ? "Careful. Or lucky."
                    : s.snapbacks == 1 ? "On purpose. Sure."
                    : "The ball says sorry."
            );
            Row("Cats petted", s.pets.ToString(), s.pets == 0 ? "They noticed." : "Not enough, they say.");
            Row(
                "Lost things in the museum",
                S.museum.Count + " of " + Content.Curios.Length,
                S.museum.Count == Content.Curios.Length ? "Nothing is lost." : "The rest is still in there."
            );
            Row(
                "Postcards",
                S.cards.Count + " of " + Content.Postcards.Length,
                S.cards.Count == Content.Postcards.Length ? "All delivered." : "Somebody is still waiting for the mail."
            );
            Row("Moths swatted", s.moths.ToString(), s.moths == 0 ? "They speak well of you." : "They have agreed not to mention it.");
        }

        void Row(string name, string value, string remark)
        {
            var r = Ui.Box("row");
            r.style.marginBottom = 7;
            r.style.opacity = 0;
            r.style.translate = new Translate(0, 14);
            r.style.transitionProperty = new List<StylePropertyName> { "opacity", "translate" };
            r.style.transitionDuration = new List<TimeValue> { new(0.35f, TimeUnit.Second) };
            r.style.transitionTimingFunction = new List<EasingFunction> { new(EasingMode.EaseOutBack) };
            var a = Ui.Text(name, "t-body", "c-cream");
            a.style.width = 300;
            var b = Ui.Text(value, "t-price", "c-mustard", "ta-r");
            b.style.width = 160;
            var c = Ui.Text(remark, "t-small", "t-light", "c-cream");
            c.style.marginLeft = 28;
            c.style.opacity = 0.85f;
            r.Add(a);
            r.Add(b);
            r.Add(c);
            rows.Add(r);
            row.Add(r);
        }

        // ---- and then? -------------------------------------------------------------------------------------------------------------------------------------
        void Stay()
        {
            if (chosen)
                return;
            if (kind == "again")
            {
                Ui.Close();
                return;
            }
            chosen = true;
            choice.style.opacity = 0.4f;
            Ending.I.Stay();
        }

        void Again()
        {
            if (chosen)
                return;
            if (!sure)
            {
                sure = true;
                again.text = "Really? Wind it up";
                Explain(true);
                return;
            }
            chosen = true;
            Sfx.Play("twang_warning", null, 0.4f, 0.7f);
            Ending.I.Again();
        }
    }
}
