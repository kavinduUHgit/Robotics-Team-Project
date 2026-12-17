using System.Collections.Generic;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Voice;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Text console (backtick): typed sentences go through exactly the same IntentParser and
    /// command path as voice, so this is the guaranteed fallback when the microphone fails.
    /// While it is open, hotkeys and WASD are ignored (InputGate).
    /// </summary>
    public class ConsolePanel : ConfiguredBehaviour
    {
        [Tooltip("Owns the shared text → command interpreter.")] public VoiceController voice;

        readonly List<string> _history = new List<string>();
        InputField _field;
        Text _historyText;
        GameObject _root;

        /// <summary>True while the console is open.</summary>
        public bool Open => _root != null && _root.activeSelf;

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            _root = HudFactory.Fill(HudFactory.Rect("Root", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
            var root = (RectTransform)_root.transform;
            HudFactory.Panel(root, hud.panelColour);

            float line = hud.fontSize * 1.3f;
            float width = rt.sizeDelta.x > 0f ? rt.sizeDelta.x : hud.consoleWidth;   // the layout may give it less room
            var hist = HudFactory.Rect("History", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(hud.padding, -hud.padding),
                new Vector2(width - 2f * hud.padding, hud.consoleLines * line));
            _historyText = HudFactory.Label(hist, hud, hud.fontSize, TextAnchor.LowerLeft, hud.dimTextColour);

            var fieldRt = HudFactory.Rect("Input", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(hud.padding, hud.padding),
                new Vector2(width - 2f * hud.padding, line + 8f));
            var fieldBg = HudFactory.Panel(fieldRt, new Color(1f, 1f, 1f, 0.08f));
            fieldBg.raycastTarget = true;
            var text = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Text", fieldRt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), 4f),
                hud, hud.fontSize, TextAnchor.MiddleLeft, hud.textColour);
            text.supportRichText = false;
            var placeholder = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Placeholder", fieldRt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), 4f),
                hud, hud.fontSize, TextAnchor.MiddleLeft, hud.dimTextColour);
            placeholder.text = "Type a command, e.g. \"go to the mug\" or \"do a 360\", then Enter. Esc or ` closes.";
            _field = fieldRt.gameObject.AddComponent<InputField>();
            _field.textComponent = text;
            _field.placeholder = placeholder;
            _field.targetGraphic = fieldBg;
            _field.lineType = InputField.LineType.SingleLine;
            _field.onValueChanged.AddListener(v => { if (v.Contains("`")) _field.text = v.Replace("`", ""); });
            _field.onSubmit.AddListener(OnSubmit);
            _root.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.backquoteKey.wasPressedThisFrame) SetOpen(!Open);
            else if (Open && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            // Keep the hotkeys off for as long as the field has focus.
            InputGate.TextInputActive = Open && _field.isFocused;
        }

        /// <summary>Open or close the console.</summary>
        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            InputGate.TextInputActive = open;
            if (open) Focus();
            else if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Focus()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_field.gameObject);
            _field.ActivateInputField();
        }

        void OnSubmit(string text)
        {
            text = text.Trim();
            _field.text = "";
            if (text.Length > 0) Run(text);
            Focus();
        }

        /// <summary>Run a sentence as if typed (also used by the demo and tests).</summary>
        public Command Run(string text)
        {
            if (ConsoleCommands.TryRun(text, out _)) return null;   // developer verbs (selftest, fault, ...)
            if (voice == null || voice.Interpreter == null) return null;
            var cmd = voice.Interpreter.Handle(text, CommandSource.Console);
            var intent = voice.Interpreter.LastIntent;
            string result = cmd == null
                ? $"<color={HudFactory.Hex(Cfg.hud.vetoColour)}>didn't catch that ({intent.Confidence:0.00})" +
                  (intent.Suggestions.Length > 0 ? ": try \"" + string.Join("\" or \"", intent.Suggestions) + "\"" : "") + "</color>"
                : $"{intent} → {cmd.Status}{(string.IsNullOrEmpty(cmd.Detail) ? "" : ": " + cmd.Detail)}";
            _history.Add($"<color={HudFactory.Hex(Cfg.hud.textColour)}>› {Escape(text)}</color>   {result}");
            while (_history.Count > Cfg.hud.consoleLines) _history.RemoveAt(0);
            _historyText.text = string.Join("\n", _history);
            return cmd;
        }

        static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");
    }
}
