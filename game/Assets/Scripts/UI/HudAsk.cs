using System;
using UnityEngine.UIElements;

namespace BigTangle
{
    /// <summary>A question that wants an answer before something is lost. Lies on top of any panel. A page that may ask should say CanLeave => !Ask.Up, call Ask.Tick() in its Tick and Ask.Drop() in its Close.</summary>
    public static class Ask
    {
        static VisualElement root;
        static int since;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => root = null;

        public static bool Up => root != null;

        /// <summary>yes does it and is red; no only closes the question.</summary>
        public static void Show(string title, string line, string yes, string no, Action act)
        {
            Drop();
            if (!Ui.I)
                return;
            since = UnityEngine.Time.frameCount;
            root = Ui.Box("page", "fill");
            var sign = Ui.Box("sign", "tilt-r1", "pop");
            sign.style.width = 640;
            sign.style.maxWidth = Length.Percent(92);
            root.Add(sign);
            var head = Ui.Box("sign-head", "sign-mustard");
            head.Add(Ui.Text(title, "t-head", "c-ink", "wrap-text", "fit"));
            sign.Add(head);
            sign.Add(Ui.Text(line, "t-big", "c-ink", "wrap-text"));
            var row = Ui.Box("row", "end", "wrap");
            row.style.marginTop = 22;
            sign.Add(row);
            var keep = Ui.Press(no, Drop, "btn-teal");
            row.Add(keep);
            row.Add(
                Ui.Press(
                    yes,
                    () =>
                    {
                        Drop();
                        act();
                    },
                    "btn-tomato"
                )
            );
            var stage = Ui.I.Stage;
            stage.Insert(stage.IndexOf(stage.Q("curtain")), root);
            var r = root;
            r.schedule.Execute(() => r.AddToClassList("shown")).ExecuteLater(16);
            if (Controls.Device != Device.Touch)
                keep.schedule.Execute(() => keep.Focus()).ExecuteLater(40);
            Sfx.Play("ui_open", null, 0.5f);
        }

        public static void Drop()
        {
            root?.RemoveFromHierarchy();
            root = null;
        }

        /// <summary>Esc and B mean no.</summary>
        public static void Tick()
        {
            if (
                Up
                && UnityEngine.Time.frameCount > since + 1
                && (Controls.PauseDown || UnityEngine.InputSystem.Gamepad.current is { buttonEast: { wasPressedThisFrame: true } })
            )
            {
                Sfx.Play("ui_close", null, 0.4f);
                Drop();
            }
        }
    }

    /// <summary>Puts the focus on the first button as soon as somebody uses a pad or the arrow keys, so that panels work without a mouse.</summary>
    public struct PadFocus
    {
        bool ready;

        public void Tick(VisualElement root, VisualElement first)
        {
            if (Ask.Up || root.panel == null)
                return;
            var now = Controls.Device;
            var k = UnityEngine.InputSystem.Keyboard.current;
            bool arrows =
                k != null
                && (
                    k.upArrowKey.wasPressedThisFrame
                    || k.downArrowKey.wasPressedThisFrame
                    || k.leftArrowKey.wasPressedThisFrame
                    || k.rightArrowKey.wasPressedThisFrame
                );
            bool wants =
                now == Device.Pad && (!ready || root.focusController?.focusedElement == null) || arrows && root.focusController?.focusedElement == null;
            ready = true;
            if (wants)
                first?.Focus();
        }

        public void Start() => ready = false;
    }
}
