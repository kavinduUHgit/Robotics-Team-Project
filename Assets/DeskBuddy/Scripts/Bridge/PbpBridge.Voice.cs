using DeskBuddy.Bridge.Protocol;
using DeskBuddy.Commands;
using DeskBuddy.Voice;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Bridge
{
    /// <summary>
    /// Voice hand-off (spec 13): while the brain is online with STT, <c>V</c> push-to-talk and the <c>M</c> mute
    /// state go to the brain as <c>ui.input</c> (panel "voice"); otherwise the in-Unity Whisper keeps working Offline.
    /// </summary>
    public partial class PbpBridge
    {
        bool _wasPrivate;

        /// <summary>The brain listens for us (online, speech-to-text not off).</summary>
        public bool BrainHasVoice => BrainOnline && _modules.TryGetValue("stt", out var s) && s != "off";

        void Start()
        {
            VoiceController.DeferToBrain = () => BrainHasVoice;
        }

        /// <summary>Send a voice control to the brain (ptt_down, ptt_up, mute, unmute).</summary>
        public void SendVoiceInput(string value) =>
            client?.Send(PbpCodec.Make("ui.input", new PbpUiInput { Kind = "button", Panel = "voice", Value = value }, SimMs));

        void UpdateVoiceInput()
        {
            bool priv = brain != null && brain.Ready && brain.BlackBoard.PrivacyMode;
            if (priv != _wasPrivate) { _wasPrivate = priv; SendVoiceInput(priv ? "mute" : "unmute"); }
            if (!BrainHasVoice || priv) return;
            var kb = Keyboard.current;
            if (kb == null || InputGate.Blocked) return;
            if (kb.vKey.wasPressedThisFrame) SendVoiceInput("ptt_down");
            if (kb.vKey.wasReleasedThisFrame) SendVoiceInput("ptt_up");
        }
    }
}
