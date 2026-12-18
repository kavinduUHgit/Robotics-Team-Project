using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Bridge
{
    /// <summary>
    /// Bridge hotkeys (spec appendix B): F2 web dashboard, F9 brain link on/off, F10 pi-realistic brain timing,
    /// Shift+1…9 emotions; P goes to the brain's photo skill while online.
    /// </summary>
    public partial class PbpBridge
    {
        [Tooltip("Dashboard URL opened by F2.")] public string dashboardUrl = "http://localhost:8081";
        [Tooltip("How long a Shift+digit emotion holds (s).")] public float hotkeyEmotionSeconds = 3f;

        static readonly string[] HotkeyEmotions = { "happy", "sad", "surprised", "sleepy", "love", "annoyed", "confused", "excited", "thinking" };
        static readonly Key[] Digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        bool _linkDisabled, _piRealistic;

        void HookKeys() => HardwareKeys.PhotoRoute = () =>
        {
            if (!BrainOnline) return false;
            SendUi("camera", "photo");
            return true;
        };

        void UpdateKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive) return;
            if (kb.f2Key.wasPressedThisFrame) Application.OpenURL(dashboardUrl);
            if (kb.f9Key.wasPressedThisFrame) ToggleLink();
            if (kb.f10Key.wasPressedThisFrame)
            {
                _piRealistic = !_piRealistic;
                SendUi("profile", _piRealistic ? "pi_realistic" : "laptop");
                Toasts.Show(_piRealistic ? "Brain timing: Raspberry Pi 5 (slower LLM)" : "Brain timing: laptop", ToastKind.Info);
            }
            if (kb.shiftKey.isPressed && face != null)
                for (int i = 0; i < Digits.Length; i++)
                    if (kb[Digits[i]].wasPressedThisFrame) face.SetEmotion(HotkeyEmotions[i], 1f, hotkeyEmotionSeconds);
        }

        /// <summary>F9: drop or restore the brain link (demo of Offline mode).</summary>
        public void ToggleLink()
        {
            if (client == null) return;
            _linkDisabled = !_linkDisabled;
            if (_linkDisabled) client.Disconnect(); else client.Connect();
            Toasts.Show(_linkDisabled ? "Brain link off (F9)" : "Brain link on: reconnecting", ToastKind.Info);
        }
    }
}
