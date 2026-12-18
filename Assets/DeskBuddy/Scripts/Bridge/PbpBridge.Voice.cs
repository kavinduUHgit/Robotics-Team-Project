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

        /// <summary>Hand the brain a line as if the user said it (ui.input panel "say", kind text; demo and typed chat).</summary>
        public void SendSay(string text) => SendUi("say", text, "text");

        /// <summary>Send a control-panel input to the brain (ui.input).</summary>
        public void SendUi(string panel, string value, string kind = "button") =>
            client?.Send(PbpCodec.Make("ui.input", new PbpUiInput { Kind = kind, Panel = panel, Value = value }, SimMs));

        /// <summary>
        /// Take a photo: with the brain online it runs the photo skill (countdown, QR to the gallery); offline the robot
        /// saves a JPEG itself to Brain/data/photos (git-ignored).
        /// </summary>
        public void TakePhoto()
        {
            if (BrainOnline) { SendUi("camera", "photo"); return; }
            if (robotCamera == null || robotCamera.ShutterClosed) { Core.Toasts.Show("Camera shutter is closed", Core.ToastKind.Alert); return; }
            face?.PlayClip("photo_snap");
            var tex = robotCamera.TakePhoto();
            if (tex == null) return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? ".", "Brain", "data", "photos");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, $"offline-{System.DateTime.Now:yyyyMMdd-HHmmss}.jpg");
            System.IO.File.WriteAllBytes(path, tex.EncodeToJPG(photoQuality));
            Destroy(tex);
            Core.Toasts.Show("Photo saved (offline)", Core.ToastKind.Info);
        }
    }
}
