using UnityEngine;
using UnityEngine.InputSystem;

namespace BigTangle
{
    /// <summary>
    /// The gamepad shakes a little when the shears bite, more when a strap gives. Only while the player plays with a gamepad and has not switched
    /// the shaking off. It always stops: after a moment, in a pause, and when the window loses the focus.
    /// </summary>
    public sealed class Rumble : MonoBehaviour
    {
        static Rumble me;
        float left,
            length = 1,
            heavy,
            sharp;
        Gamepad pad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => me = null;

        void Awake() => me = this;

        /// <summary>power 0..1: a short knock of the fine motor, and from the middle on a soft thump of the heavy one.</summary>
        public static void Bite(float power)
        {
            if (!me || !Game.Prefs.shake || Controls.Device != Device.Pad || Gamepad.current == null)
                return;
            me.Stop();
            me.pad = Gamepad.current;
            me.length = me.left = Mathf.Lerp(0.07f, 0.2f, power);
            me.heavy = 0.55f * power * power;
            me.sharp = Mathf.Lerp(0.15f, 0.5f, power);
        }

        void Update()
        {
            if (pad == null)
                return;
            left -= Time.unscaledDeltaTime;
            if (left <= 0 || !Game.Playing || pad != Gamepad.current)
            {
                Stop();
                return;
            }
            var k = left / length;
            pad.SetMotorSpeeds(heavy * k, sharp * k * k);
        }

        void Stop()
        {
            if (pad is { added: true })
                pad.ResetHaptics();
            pad = null;
        }

        void OnApplicationFocus(bool here)
        {
            if (!here)
                Stop();
        }

        void OnApplicationPause(bool away)
        {
            if (away)
                Stop();
        }

        void OnDisable() => Stop();

        void OnDestroy()
        {
            if (me == this)
                me = null;
        }
    }
}
