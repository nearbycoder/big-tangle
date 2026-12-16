using UnityEngine;
using UnityEngine.UIElements;
using static BigTangle.Tone;

namespace BigTangle
{
    /// <summary>The button to press, painted for the device in use: a key cap, a mouse with the right half lit, a pad button. new KeyCap("use", 44). Call Tick now and then: it follows the device.</summary>
    public sealed class KeyCap : VisualElement
    {
        string action;
        Device device;
        Controls.Pads family;
        readonly float size;
        readonly Label text;
        float ring;
        public string Action
        {
            get => action;
            set
            {
                if (action == value)
                    return;
                action = value;
                Refresh();
            }
        }

        /// <summary>0..1: the ring around the cap while a button is being held.</summary>
        public float Ring
        {
            get => ring;
            set
            {
                value = Mathf.Round(Mathf.Clamp01(value) * 60) / 60;
                if (ring == value)
                    return;
                ring = value;
                MarkDirtyRepaint();
            }
        }

        public KeyCap(string action, float size)
        {
            this.action = action;
            this.size = size;
            pickingMode = PickingMode.Ignore;
            style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            text = Ui.Text("", "t-price", "ta-c");
            text.style.fontSize = size * 0.46f;
            Add(text);
            generateVisualContent += Paint;
            Refresh();
        }

        public void Tick()
        {
            if (device != Controls.Device || family != Controls.Family)
                Refresh();
        }

        bool Mouse => device == Device.Keys && action is "cut" or "take";

        void Refresh()
        {
            device = Controls.Device;
            family = Controls.Family;
            var n = Mouse ? "" : Controls.Name(action);
            text.text = n;
            bool round = device == Device.Pad && n.Length == 1;
            style.minWidth = Mouse ? size * 0.8f : size;
            style.paddingLeft = style.paddingRight = Mouse || n.Length < 2 ? 0 : size * 0.26f;
            style.paddingBottom = device == Device.Keys ? size * 0.10f : 0;
            text.style.color = round ? White : Ink;
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext g)
        {
            var r = new Rect(0, 0, layout.width, layout.height);
            var p = new Pen(g.painter2D, new Vector2(r.xMin, r.yMin));
            float w = r.width,
                h = r.height,
                o = size * 0.07f;
            if (Mouse)
            {
                var q = new Pen(g.painter2D, new Vector2(r.center.x - h * 0.375f, r.yMin), h / 64);
                q.Shape("M4 24 C4 6 12 3 24 3 C36 3 44 6 44 24 V40 C44 54 36 61 24 61 C12 61 4 54 4 40 Z", White, 3.5f);
                q.Fill(action == "cut" ? "M5 28 V24 C5 8 12 4 23 4 V28 Z" : "M43 28 V24 C43 8 36 4 25 4 V28 Z", Tomato);
                q.Line("M5 29 H43 M24 4 V29", Ink, 3);
                q.Shape("M21.5 12 H26.5 V21 H21.5 Z", Mustard, 2);
            }
            else if (device == Device.Pad && text.text.Length == 1)
            {
                var c = text.text switch
                {
                    "A" => Teal,
                    "X" => new Color(0.20f, 0.45f, 0.78f),
                    "Y" => MustardDark,
                    _ => Tomato,
                };
                p.Disc(w / 2, h / 2, h / 2, Ink).Disc(w / 2, h / 2, h / 2 - o, c);
            }
            else if (device == Device.Keys)
                p.Board(o, o, w - o * 2, h - o * 2, h * 0.2f, Steel, o).Board(o, o, w - o * 2, h - o * 2 - h * 0.14f, h * 0.2f, White, 0);
            else
                p.Board(o, h * 0.1f, w - o * 2, h * 0.8f, h * 0.24f, Cream, o);
            if (ring > 0)
            {
                float rr = Mathf.Max(w, h) * 0.5f + size * 0.2f;
                p.Ring(w / 2, h / 2, rr, Ink, size * 0.26f).Ring(w / 2, h / 2, rr, Paper, size * 0.13f).Arc(w / 2, h / 2, rr, ring, Tomato, size * 0.13f);
            }
        }
    }
}
