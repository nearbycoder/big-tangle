using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>Dot's current chore on a paper note, held by a safety pin: a bobbin that winds up, the next small step, and a stamp when it is done.</summary>
    public sealed class HudChore : HudPart
    {
        enum Step
        {
            Empty,
            In,
            Here,
            Stamped,
            Out,
        }

        /// <summary>The notes hang below the chore, so that nothing can overlap.</summary>
        public readonly VisualElement Column;
        readonly VisualElement card,
            bobbin,
            hintRow;
        readonly Label title,
            count,
            hint,
            stamp,
            head;
        Step step;
        float t,
            wound,
            shownWound = -1,
            stepPop;
        ChoreDef shown;
        string shownHint = "",
            shownCount = "";
        Spring pop,
            wag;
        bool done;
        float pinSway;
        const float Wide = 318;

        public HudChore(VisualElement layer)
        {
            Column = Make(layer, "col");
            Column.style.alignItems = Align.FlexStart;
            Root = Make(Column);
            card = Make(Root, "paper");
            card.style.width = Wide;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 10;
            card.style.paddingLeft = 18;
            card.style.paddingRight = 16;
            card.style.transformOrigin = new TransformOrigin(Length.Percent(12), 0);
            Moves(card);
            var top = Make(card, "row", "between");
            head = Say(top, 0, "t-script", "c-tomato");
            head.text = "Dot's list";
            head.style.marginLeft = 30;
            head.style.marginTop = -6;
            head.style.marginBottom = -4;
            count = Say(top, 0, "t-price", "c-plum");
            title = Say(card, 0, "t-strong", "wrap-text");
            bobbin = Make(card);
            bobbin.style.height = 34;
            bobbin.style.marginTop = 4;
            bobbin.generateVisualContent += DrawBobbin;
            hintRow = Make(card, "row");
            hintRow.style.alignItems = Align.FlexStart;
            hintRow.style.marginTop = 4;
            hint = Say(hintRow, 0, "wrap-text", "c-soft");
            hint.style.flexShrink = 1;
            Moves(hintRow);
            var pin = new Icon("pins", 50);
            pin.style.position = Position.Absolute;
            pin.style.left = -6;
            pin.style.top = -20;
            card.Add(pin);
            Turn(pin, 62);
            stamp = Ui.Text("Done", "stamp");
            card.Add(stamp);
            Place(stamp, null, 26, 18);
            stamp.style.backgroundColor = new Color(1, 0.97f, 0.9f, 0.9f);
            Moves(stamp);
            Show(stamp, false);
            Show(card, false);
            pop.x = 1;
            Bus.OnChoreDone += Finished;
            Bus.OnChoreProgress += Progress;
        }

        public override void Dispose()
        {
            Bus.OnChoreDone -= Finished;
            Bus.OnChoreProgress -= Progress;
        }

        public override void Fit()
        {
            Place(Column, HudFrame.L + 16, HudFrame.T + 138);
            title.style.fontSize = HudFrame.Type(24);
            hint.style.fontSize = HudFrame.Type(18.5f);
            count.style.fontSize = HudFrame.Type(22);
            head.style.fontSize = HudFrame.Type(21);
            stamp.style.fontSize = HudFrame.Type(38);
        }

        public override Rect? Covers => step == Step.Empty ? null : card.worldBound;

        /// <summary>The small line on the list.</summary>
        public string Line => step == Step.Here ? hint.text : "";

        void Finished(ChoreDef c)
        {
            if (c == shown || shown == null)
                done = true;
        }

        void Progress()
        {
            pop.v -= 1.6f;
        }

        static string Number(ChoreDef c, float v) => c.money ? Ui.Money(Mathf.Floor(v)).Replace(".00", "") : Mathf.FloorToInt(v + 0.001f).ToString();

        public override void Tick(float dt)
        {
            var now = Game.I.Chores.Now;
            t += dt;
            switch (step)
            {
                case Step.Empty:
                    if (now == null)
                    {
                        done = false;
                        return;
                    }
                    shown = now;
                    done = false;
                    title.text = now.title;
                    wound = 0;
                    shownHint = null;
                    step = Step.In;
                    t = 0;
                    Show(card, true);
                    Show(stamp, false);
                    wag.v = -60;
                    Sfx.Play("page", null, 0.5f);
                    SetHint(Guide.I.Step == "" ? now.tip : Guide.I.Step);
                    break;
                case Step.In:
                    if (t >= 0.5f)
                    {
                        step = Step.Here;
                        t = 0;
                    }
                    break;
                case Step.Here:
                    if (done || now != shown)
                    {
                        step = done ? Step.Stamped : Step.Out;
                        t = 0;
                        if (done)
                        {
                            Sfx.Play("chore_done", null, 0.9f);
                            struck = false;
                            Show(stamp, true);
                            SetHint("Crossed off the list.");
                        }
                    }
                    break;
                case Step.Stamped:
                    if (t >= 0.16f && !struck)
                    {
                        struck = true;
                        pop.v -= 6;
                        wag.v += 150;
                        var r = card.worldBound;
                        var m = card.parent.worldBound;
                        Hud.Confetti(new Vector2(r.center.x, r.center.y), 34);
                        Sfx.Play("pin", null, 0.5f, 0.6f);
                    }
                    if (t >= 1.9f && (now != null || Game.I.Chores.AllDone) || t >= 5) // it hangs there until the next one is ready
                    {
                        step = Step.Out;
                        t = 0;
                    }
                    break;
                case Step.Out:
                    if (t >= 0.45f)
                    {
                        step = Step.Empty;
                        shown = null;
                        Show(card, false);
                        return;
                    }
                    break;
            }
            float to =
                step == Step.Stamped || step == Step.Out && done ? 1
                : shown == now && now != null ? Mathf.Clamp01(Game.I.Chores.Progress / Mathf.Max(now.count, 0.01f))
                : wound;
            wound = Mathf.Lerp(wound, to, 1 - Mathf.Exp(-6 * dt));
            if (Mathf.Abs(wound - shownWound) > 0.004f)
            {
                shownWound = wound;
                bobbin.MarkDirtyRepaint();
            }
            if (shown != null)
            {
                var have = step is Step.Stamped or Step.Out ? shown.count : Game.I.Chores.Progress;
                var c = shown.count <= 1 && !shown.money ? "" : Number(shown, have) + "/" + Number(shown, shown.count);
                if (c != shownCount)
                {
                    shownCount = c;
                    count.text = c;
                }
                Show(bobbin, shown.count > 1);
            }
            if (step == Step.Here && Guide.I.Step != "")
                SetHint(Guide.I.Step);
            float far =
                step == Step.In ? 1 - Back(t / 0.5f)
                : step == Step.Out ? Mathf.Pow(t / 0.45f, 2)
                : 0;
            Shift(card, -far * (Wide + HudFrame.L + 60), 0);
            if (step == Step.Stamped)
            {
                var k = t < 0.16f ? Mathf.Lerp(3, 1, t / 0.16f) : 1;
                Scale(stamp, k, k);
                stamp.style.opacity = Mathf.Clamp01(t / 0.08f);
            }
            var s = pop.Tick(dt, 1, 3.6f, 0.35f);
            Scale(card, 2 - s, s);
            Turn(card, -1.3f + wag.Tick(dt, 0, 1.5f, 0.2f));
            if (Hands.I.Nudges != nudges)
            {
                nudges = Hands.I.Nudges;
                stepPop = 1; // the list says which button it is
            }
            if (stepPop > 0)
            {
                stepPop = Mathf.Max(0, stepPop - dt * 3);
                Shift(hintRow, Mathf.Sin(stepPop * 9) * stepPop * 8, 0);
                hint.style.color = Color.Lerp(Tone.Mix(Ink, Paper, 0.28f), Tomato, stepPop);
            }
        }

        bool struck;
        int nudges;

        void SetHint(string h)
        {
            if (h == shownHint)
                return;
            bool first = string.IsNullOrEmpty(shownHint);
            shownHint = h;
            hint.text = h;
            stepPop = first ? 0.01f : 1;
        }

        /// <summary>The progress bar: a bobbin on its side that fills with thread from the left.</summary>
        void DrawBobbin(MeshGenerationContext g)
        {
            var p = new Pen(g.painter2D, Vector2.zero);
            float w = bobbin.layout.width,
                x0 = 13,
                x1 = w - 15;
            p.Board(x0, 10, x1 - x0, 14, 2, WoodLight, 3.5f);
            p.Stroke(x0, 14, x1, 14, Tone.Mix(WoodLight, White, 0.4f), 2);
            const float gap = 5.6f;
            int n = Mathf.FloorToInt((x1 - x0 - 10) / gap),
                on = Mathf.RoundToInt(n * shownWound);
            if (shownWound > 0.001f && on == 0)
                on = 1;
            if (on > 0)
            {
                float e = x0 + 7 + (on - 1) * gap;
                p.Line($"M{x0 + 8:0} 17 H{e + 1:0}", Ink, 25);
                for (int i = 0; i < on; i++)
                {
                    float x = x0 + 7 + i * gap;
                    p.Stroke(x - 1.5f, 26, x + 2.5f, 8, i % 2 == 0 ? Tomato : Coral, 4.6f);
                }
                if (on < n)
                    p.Line($"M{e + 3:0} 9 C{e + 14:0} 2 {e + 20:0} 22 {Mathf.Min(e + 34, x1 - 2):0} 12", Ink, 5)
                        .Line($"M{e + 3:0} 9 C{e + 14:0} 2 {e + 20:0} 22 {Mathf.Min(e + 34, x1 - 2):0} 12", Tomato, 2.4f);
            }
            p.Board(3, 2, 11, 30, 4, Wood, 3.5f);
            p.Board(w - 16, 2, 11, 30, 4, Wood, 3.5f);
        }
    }

    /// <summary>Small notes that slip in under the chore. The same note twice only nods.</summary>
    public sealed class HudNotes : HudPart
    {
        sealed class Note
        {
            public VisualElement box;
            public Label text;
            public float t,
                gone;
            public string said;
            public bool on;
        }

        readonly Note[] notes = new Note[3];
        const float Stay = 4.2f;

        public HudNotes(VisualElement column)
        {
            Root = Make(column, "col");
            Root.style.marginTop = 12;
            Root.style.alignItems = Align.FlexStart;
            for (int i = 0; i < notes.Length; i++)
            {
                var b = Make(Root, "paper");
                b.style.paddingTop = 8;
                b.style.paddingBottom = 4;
                b.style.paddingLeft = 14;
                b.style.paddingRight = 14;
                b.style.marginBottom = 8;
                b.style.maxWidth = 318;
                b.style.backgroundColor = new Color(1, 0.89f, 0.60f);
                Moves(b);
                var l = Say(b, 0, "wrap-text");
                Show(b, false);
                notes[i] = new Note { box = b, text = l };
            }
            Bus.OnNote += Add;
        }

        public override void Dispose() => Bus.OnNote -= Add;

        public override void Fit()
        {
            foreach (var n in notes)
                n.text.style.fontSize = HudFrame.Type(19);
        }

        public override Rect? Covers
        {
            get
            {
                foreach (var n in notes)
                    if (n.on)
                        return Root.worldBound;
                return null;
            }
        }

        void Add(string s)
        {
            if (string.IsNullOrEmpty(s))
                return;
            foreach (var n in notes)
                if (n.on && n.said == s)
                {
                    n.t = Mathf.Min(n.t, 0.45f);
                    n.gone = 0.35f;
                    return;
                }
            Note free = null;
            foreach (var n in notes)
                if (!n.on && (free == null))
                    free = n;
            if (free == null)
                foreach (var n in notes)
                    if (free == null || n.t > free.t)
                        free = n;
            free.on = true;
            free.said = s;
            free.t = 0;
            free.gone = 0;
            free.text.text = s;
            Show(free.box, true);
            free.box.BringToFront();
            Sfx.Play("page", null, 0.25f, 1.3f);
        }

        public override void Tick(float dt)
        {
            foreach (var n in notes)
            {
                if (!n.on)
                    continue;
                n.t += dt;
                n.gone = Mathf.Max(0, n.gone - dt);
                float x =
                    n.t < 0.35f ? (Back(n.t / 0.35f) - 1) * 360
                    : n.t > Stay ? -Mathf.Pow((n.t - Stay) / 0.3f, 2) * 400
                    : 0;
                Shift(n.box, x, 0);
                Turn(n.box, 0.8f + Mathf.Sin(n.gone * 40) * n.gone * 9);
                n.box.style.opacity = n.t > Stay ? Mathf.Clamp01(1 - (n.t - Stay) / 0.3f) : 1;
                if (n.t > Stay + 0.3f)
                {
                    n.on = false;
                    Show(n.box, false);
                }
            }
        }
    }
}
