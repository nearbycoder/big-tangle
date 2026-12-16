using UnityEngine;
using UnityEngine.InputSystem;

namespace BigTangle
{
    public enum Device
    {
        Keys,
        Pad,
        Touch,
    }

    /// <summary>One place for every way to play. Call Controls.Read() once per frame (Game does), then look at the fields.</summary>
    public static class Controls
    {
        public static Vector2 Move,
            Look;
        public static bool Cut,
            CutDown,
            Take,
            TakeDown,
            Jump,
            JumpDown,
            Sprint,
            Use,
            UseDown,
            BootsDown,
            PauseDown,
            BookDown,
            LampDown;
        public static int Cycle,
            Slot = -1;
        public static Device Device { get; private set; } = Device.Keys;

        /// <summary>Written by the on-screen controls (TouchPad) or by the test pilot, read here.</summary>
        public struct Extra
        {
            public Vector2 move,
                look;
            public bool cut,
                take,
                jump,
                use,
                boots,
                sprint,
                pause,
                book;
            public int cycle;
        }

        public static Extra Touch,
            Bot;
        public static bool BotOn;
        static Extra was;
        static bool padSprint;
        public static bool TouchScreen => Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null && Device == Device.Touch;

        /// <summary>As if nobody had touched anything yet.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Touch = Bot = was = default;
            BotOn = false;
            pad = null;
            Family = Pads.Xbox;
            Device = Application.isMobilePlatform ? Device.Touch : Device.Keys;
            Clear();
        }

        static void Clear()
        {
            Move = Look = default;
            Cut = CutDown = Take = TakeDown = Jump = JumpDown = Sprint = Use = UseDown = BootsDown = PauseDown = BookDown = LampDown = false;
            Cycle = 0;
            Slot = -1;
        }

        public static void Read()
        {
            Clear();
            var x = BotOn ? Bot : Touch;
            if (!BotOn)
            {
                var k = Keyboard.current;
                var m = Mouse.current;
                var g = Gamepad.current;
                var t = Touchscreen.current;
                if (t != null && t.primaryTouch.press.isPressed)
                    Device = Device.Touch;
                if (k != null)
                {
                    if (k.anyKey.wasPressedThisFrame)
                        Device = Device.Keys;
                    float X(Key a, Key b) => (k[a].isPressed ? 1 : 0) - (k[b].isPressed ? 1 : 0);
                    Move = new Vector2(
                        Mathf.Clamp(X(Key.D, Key.A) + X(Key.RightArrow, Key.LeftArrow), -1, 1),
                        Mathf.Clamp(X(Key.W, Key.S) + X(Key.UpArrow, Key.DownArrow), -1, 1)
                    );
                    Jump = k.spaceKey.isPressed;
                    JumpDown = k.spaceKey.wasPressedThisFrame;
                    Sprint = k.leftShiftKey.isPressed;
                    Use = k.eKey.isPressed;
                    UseDown = k.eKey.wasPressedThisFrame;
                    BootsDown = k.rKey.wasPressedThisFrame;
                    PauseDown = k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame;
                    BookDown = k.tabKey.wasPressedThisFrame;
                    LampDown = k.fKey.wasPressedThisFrame;
                    if (k.qKey.wasPressedThisFrame)
                        Cycle = 1;
                    for (int i = 0; i < 6; i++)
                        if (k[Key.Digit1 + i].wasPressedThisFrame)
                            Slot = i;
                }
                if (m != null && Device != Device.Touch)
                {
                    if (Cursor.lockState == CursorLockMode.Locked)
                    {
                        var by = m.delta.ReadValue();
                        if (Application.platform == RuntimePlatform.WebGLPlayer)
                        {
                            float most = Mathf.Max(600, 60000 * Time.unscaledDeltaTime);
                            if (by.sqrMagnitude > most * most)
                                by = default;
                        } /* some browsers jump */
                        Look = by * (0.075f * Game.Prefs.look);
                        if (Look.sqrMagnitude > 1)
                            Device = Device.Keys;
                        Cut |= m.leftButton.isPressed;
                        CutDown |= m.leftButton.wasPressedThisFrame;
                        Take |= m.rightButton.isPressed;
                        TakeDown |= m.rightButton.wasPressedThisFrame;
                    }
                    var w = m.scroll.ReadValue().y;
                    if (w != 0)
                        Cycle = w > 0 ? 1 : -1;
                }
                if (g != null)
                {
                    var l = g.leftStick.ReadValue();
                    var r = g.rightStick.ReadValue();
                    if (l.magnitude > 0.2f || r.magnitude > 0.2f || g.dpad.ReadValue().sqrMagnitude > 0.2f || Any(g))
                        Device = Device.Pad;
                    if (g != pad)
                    {
                        pad = g;
                        Family = Made(g);
                    }
                    if (l.magnitude > 0.15f)
                        Move = l;
                    if (r.magnitude > 0.12f)
                        Look += r * (r.magnitude * 190f * Game.Prefs.look * Time.unscaledDeltaTime);
                    if (g.leftStickButton.wasPressedThisFrame)
                        padSprint = !padSprint;
                    if (l.magnitude < 0.3f)
                        padSprint = false;
                    Sprint |= padSprint;
                    Cut |= g.rightTrigger.isPressed;
                    CutDown |= g.rightTrigger.wasPressedThisFrame;
                    Take |= g.leftTrigger.isPressed;
                    TakeDown |= g.leftTrigger.wasPressedThisFrame;
                    Jump |= g.buttonSouth.isPressed;
                    JumpDown |= g.buttonSouth.wasPressedThisFrame;
                    Use |= g.buttonWest.isPressed;
                    UseDown |= g.buttonWest.wasPressedThisFrame;
                    BootsDown |= g.buttonNorth.wasPressedThisFrame;
                    PauseDown |= g.startButton.wasPressedThisFrame;
                    BookDown |= g.selectButton.wasPressedThisFrame;
                    if (g.rightShoulder.wasPressedThisFrame)
                        Cycle = 1;
                    if (g.leftShoulder.wasPressedThisFrame)
                        Cycle = -1;
                }
            }
            if (x.move.sqrMagnitude > Move.sqrMagnitude)
                Move = x.move;
            Look += x.look;
            Cut |= x.cut;
            CutDown |= x.cut && !was.cut;
            Take |= x.take;
            TakeDown |= x.take && !was.take;
            Jump |= x.jump;
            JumpDown |= x.jump && !was.jump;
            Use |= x.use;
            UseDown |= x.use && !was.use;
            BootsDown |= x.boots && !was.boots;
            Sprint |= x.sprint;
            PauseDown |= x.pause && !was.pause;
            BookDown |= x.book && !was.book;
            if (x.cycle != 0 && was.cycle == 0)
                Cycle = x.cycle;
            was = x;
            Touch.look = default;
            if (BotOn)
                Bot.look = default;
            if (Game.Prefs.invertY)
                Look.y = -Look.y;
            Move = Vector2.ClampMagnitude(Move, 1);
            if (Device == Device.Touch && Move.magnitude > 0.92f)
                Sprint = true;
        }

        static bool Any(Gamepad g) =>
            g.buttonSouth.isPressed
            || g.buttonEast.isPressed
            || g.buttonWest.isPressed
            || g.buttonNorth.isPressed
            || g.rightTrigger.isPressed
            || g.leftTrigger.isPressed
            || g.rightShoulder.isPressed
            || g.leftShoulder.isPressed
            || g.startButton.isPressed
            || g.selectButton.isPressed;

        // ---- names of buttons --------------------------------------------------------------------------------------------
        public enum Pads
        {
            Xbox,
            Sony,
            Nintendo,
        }

        /// <summary>Who made the gamepad, as far as anybody can tell: they all call their buttons something else.</summary>
        public static Pads Family { get; private set; }
        static Gamepad pad;

        static Pads Made(Gamepad g)
        {
            var n = (g.description.manufacturer + g.description.product + g.layout).ToLowerInvariant();
            if (n.Contains("dual") || n.Contains("sony") || n.Contains("054c"))
                return Pads.Sony;
            return n.Contains("switch") || n.Contains("nintendo") || n.Contains("057e") ? Pads.Nintendo : Pads.Xbox;
        }

        static string Xbox(string action) =>
            action switch
            {
                "cut" => "RT",
                "take" => "LT",
                "use" => "X",
                "jump" => "A",
                "boots" => "Y",
                "cycle" => "RB",
                "back" => "LB",
                "run" => "L3",
                "book" => "View",
                "pause" => "Menu",
                _ => "?",
            };

        static string Sony(string action) =>
            action switch
            {
                "cut" => "R2",
                "take" => "L2",
                "use" => "Square",
                "jump" => "Cross",
                "boots" => "Triangle",
                "cycle" => "R1",
                "back" => "L1",
                "run" => "L3",
                "book" => "Create",
                "pause" => "Options",
                _ => "?",
            };

        static string Nintendo(string action) =>
            action switch
            {
                "cut" => "ZR",
                "take" => "ZL",
                "use" => "Y",
                "jump" => "B",
                "boots" => "X",
                "cycle" => "R",
                "back" => "L",
                "run" => "L3",
                "book" => "Minus",
                "pause" => "Plus",
                _ => "?",
            };

        /// <summary>What is printed on a key: not every keyboard has a Q where the Q is.</summary>
        static string Cap(Key k, string plain)
        {
            var s = Keyboard.current?[k].displayName;
            return s is { Length: 1 } ? s.ToUpperInvariant() : plain;
        }

        /// <summary>The name of a button on the device in use, for prompts.</summary>
        public static string Name(string action) =>
            Device switch
            {
                Device.Pad => Family switch
                {
                    Pads.Sony => Sony(action),
                    Pads.Nintendo => Nintendo(action),
                    _ => Xbox(action),
                },
                Device.Touch => action switch
                {
                    "cut" => "Snip",
                    "take" => "Pull",
                    "use" => "Use",
                    "jump" => "Jump",
                    "boots" => "Boots",
                    "cycle" => "Swap",
                    "run" => "Stick",
                    "book" => "List",
                    "pause" => "Menu",
                    _ => "?",
                },
                _ => action switch
                {
                    "cut" => "Left click",
                    "take" => "Right click",
                    "use" => Cap(Key.E, "E"),
                    "jump" => "Space",
                    "boots" => Cap(Key.R, "R"),
                    "cycle" => Cap(Key.Q, "Q"),
                    "run" => "Shift",
                    "book" => "Tab",
                    "pause" => "Esc",
                    _ => "?",
                },
            };
    }
}
