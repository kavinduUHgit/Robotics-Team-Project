using DeskBuddy.Firmware;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Manual neck control (Appendix B): J / L pan left / right, I / K tilt up / down, O centres.
    /// It sends requests to the firmware's neck controller, which applies the servo limits.
    /// </summary>
    public class NeckKeyboardSource : MonoBehaviour
    {
        [Tooltip("The firmware's neck controller.")] public NeckFirmware neck;
        [Tooltip("Keyboard command source (only for the help panel's key list).")] public KeyboardCommandSource keyboard;

        void Start()
        {
            if (keyboard == null) return;
            keyboard.Bind(Key.J, "look left (hold)", () => { });
            keyboard.Bind(Key.L, "look right (hold)", () => { });
            keyboard.Bind(Key.I, "look up (hold)", () => { });
            keyboard.Bind(Key.K, "look down (hold)", () => { });
            keyboard.Bind(Key.O, "centre the neck", () => { if (neck != null) neck.RequestPose(0f, 0f); });
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || neck == null || InputGate.TextInputActive || InputGate.AutomationActive) return;
            float pan = 0f, tilt = 0f;
            if (kb.jKey.isPressed) pan -= 1f;
            if (kb.lKey.isPressed) pan += 1f;
            if (kb.iKey.isPressed) tilt += 1f;
            if (kb.kKey.isPressed) tilt -= 1f;
            if (pan == 0f && tilt == 0f) return;
            float step = neck.hardware.neck.manualJogDps * Time.unscaledDeltaTime;
            neck.Jog(pan * step, tilt * step);
        }
    }
}
