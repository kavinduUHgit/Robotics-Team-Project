using DeskBuddy.Core;
using DeskBuddy.Voice;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// HUD voice panel: microphone state (listening / muted / privacy), level bar, last transcript,
    /// parsed intent with confidence, and latency from releasing V to the intent.
    /// </summary>
    public class VoicePanel : ConfiguredBehaviour
    {
        [Tooltip("The voice pipeline shown.")] public VoiceController voice;

        Text _text;
        Image _level;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            HudFactory.Panel(rt, hud.panelColour);
            float bar = hud.fontSize * 0.6f;
            _level = HudFactory.Bar(HudFactory.Rect("Level", rt, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(hud.padding, -hud.padding), new Vector2(rt.sizeDelta.x - 2f * hud.padding, bar)),
                new Color(1f, 1f, 1f, 0.08f), hud.levelColour);
            var textRt = HudFactory.Fill(HudFactory.Rect("Text", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding);
            textRt.offsetMax = new Vector2(-hud.padding, -(hud.padding * 1.5f + bar));
            _text = HudFactory.Label(textRt, hud, hud.fontSize, TextAnchor.UpperLeft, hud.textColour);
        }

        void LateUpdate()
        {
            if (voice == null || _text == null) return;
            var hud = Cfg.hud;
            _level.fillAmount = voice.Level;
            string state;
            switch (voice.State)
            {
                case VoiceState.Listening: state = $"<color={HudFactory.Hex(hud.levelColour)}>● LISTENING</color>"; break;
                case VoiceState.Thinking: state = "… transcribing"; break;
                case VoiceState.Privacy: state = $"<color={HudFactory.Hex(Cfg.personality.ledPrivacy)}>PRIVACY: mic off (M)</color>"; break;
                case VoiceState.Unavailable: state = $"<color={HudFactory.Hex(hud.vetoColour)}>voice unavailable: use console (`)</color>"; break;
                default: state = "mic ready: hold V to talk"; break;
            }
            var intent = voice.Interpreter?.LastIntent;
            string dim = HudFactory.Hex(hud.dimTextColour);
            _text.text =
                $"{state}\n" +
                $"<color={dim}>heard</color>  {Escape(voice.Transcript)}\n" +
                $"<color={dim}>intent</color>  {(intent == null ? "-" : intent.Type.ToString())}" +
                $"   <color={dim}>conf</color> {(intent == null ? "-" : intent.Confidence.ToString("0.00"))}" +
                $"   <color={dim}>latency</color> {(voice.LatencyMs > 0f ? voice.LatencyMs.ToString("0") + " ms" : "-")}\n" +
                $"<color={dim}>{(voice.SpeechToText != null ? voice.SpeechToText.EngineName : "")}</color>";
        }

        static string Escape(string s) => string.IsNullOrEmpty(s) ? "-" : s.Replace("<", "‹").Replace(">", "›");
    }
}
