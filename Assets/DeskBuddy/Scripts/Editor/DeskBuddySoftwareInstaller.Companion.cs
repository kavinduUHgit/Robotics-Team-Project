using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const string WhisperFolder = "Assets/DeskBuddy/Models/ML/";

        /// <summary>Voice: microphone, Whisper (if its files are present), controller; chirps on the robot.</summary>
        static void InstallVoice(DeskBuddyConfig cfg, GameObject app, GameObject robot)
        {
            var mic = Ensure<MicrophoneCapture>(app);
            mic.config = cfg;
            var whisper = Ensure<WhisperSpeechToText>(app);
            whisper.config = cfg;
            string dir = WhisperFolder + cfg.voice.whisperFolder + "/";
            whisper.logMelSpectro = AssetDatabase.LoadAssetAtPath<ModelAsset>(dir + "logmel_spectrogram.onnx");
            whisper.audioEncoder = AssetDatabase.LoadAssetAtPath<ModelAsset>(dir + "encoder_model.onnx");
            whisper.audioDecoder1 = AssetDatabase.LoadAssetAtPath<ModelAsset>(dir + "decoder_model.onnx");
            whisper.audioDecoder2 = AssetDatabase.LoadAssetAtPath<ModelAsset>(dir + "decoder_with_past_model.onnx");
            whisper.vocab = AssetDatabase.LoadAssetAtPath<TextAsset>(dir + "vocab.json");
            var voice = Ensure<VoiceController>(app);
            voice.config = cfg;
            voice.brain = app.GetComponent<RobotBrain>();
            voice.microphone = mic;
            voice.whisper = whisper;
            voice.keyboard = app.GetComponent<KeyboardCommandSource>();

            if (robot != null)
            {
                var chirps = Ensure<ChirpSynth>(ChirpHost(robot));
                chirps.config = cfg;
            }
        }

        /// <summary>Toasts, console, voice panel, help overlay, and the EventSystem the console needs.</summary>
        static void InstallCompanionHud(DeskBuddyConfig cfg, GameObject systems, GameObject app)
        {
            var hud = EnsureChild(systems, "HUD");
            var hc = cfg.hud;

            var es = EnsureChild(systems, "EventSystem");
            Ensure<EventSystem>(es);
            Ensure<InputSystemUIInputModule>(es);

            var toast = Place(EnsureChild(hud, "Toasts"), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(900f, 60f));
            Ensure<ToastPanel>(toast).config = cfg;

            float logHeight = hc.logLines * hc.fontSize * 1.25f + 2f * hc.padding;
            float consoleHeight = (hc.consoleLines + 1) * hc.fontSize * 1.3f + 3f * hc.padding + 8f;
            var console = Place(EnsureChild(hud, "Console"), new Vector2(0f, 0f), new Vector2(16f, 24f + logHeight),
                new Vector2(hc.consoleWidth, consoleHeight));
            var cp = Ensure<ConsolePanel>(console);
            cp.config = cfg;
            cp.voice = app.GetComponent<VoiceController>();

            var voicePanel = Place(EnsureChild(hud, "Voice"), new Vector2(1f, 0f), new Vector2(-16f, 16f), hc.voicePanelSize);
            var vp = Ensure<VoicePanel>(voicePanel);
            vp.config = cfg;
            vp.voice = app.GetComponent<VoiceController>();

            var help = Place(EnsureChild(hud, "Help"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 760f));
            var hp = Ensure<HelpPanel>(help);
            hp.config = cfg;
            hp.keyboard = app.GetComponent<KeyboardCommandSource>();
            help.transform.SetAsLastSibling();
        }

        static GameObject Place(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Ensure<RectTransform>(go);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }
    }
}
