using System.Collections.Generic;
using System.Linq;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// The <c>`</c> command palette: type a console command (the same verbs as the console: face, pbp, hw, drive…),
    /// with autocomplete from the registered verbs; ↑/↓ choose, Tab completes, Enter runs, Esc closes.
    /// Commands go through ConsoleCommands, so the same safety rules apply (nothing there can disable safety).
    /// </summary>
    public class CommandPalette
    {
        const int MaxSuggestions = 6;
        readonly VisualElement _box;
        readonly TextField _field;
        readonly VisualElement _list;
        readonly Label _reply;
        readonly List<string> _history = new List<string>();
        List<string> _matches = new List<string>();
        int _sel;

        /// <summary>True while open (hotkeys are gated).</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Build into the palette element.</summary>
        public CommandPalette(VisualElement box)
        {
            _box = box;
            _field = new TextField();
            _box.Add(_field);
            _list = new VisualElement();
            _box.Add(_list);
            _reply = UiKit.Label(_box, "", "muted");
            _reply.style.whiteSpace = WhiteSpace.Normal;
            _field.RegisterValueChangedCallback(e => Suggest(e.newValue));
            _field.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            Close();
        }

        /// <summary>Open or close.</summary>
        public void Toggle() { if (IsOpen) Close(); else Open(); }

        void Open()
        {
            IsOpen = true;
            _box.style.display = DisplayStyle.Flex;
            _field.SetValueWithoutNotify("");
            _reply.text = "type a command · Tab completes · Enter runs · Esc closes";
            Suggest("");
            _field.schedule.Execute(() => _field.Focus());
            InputGate.TextInputActive = true;
        }

        /// <summary>Close and release the keyboard.</summary>
        public void Close()
        {
            IsOpen = false;
            _box.style.display = DisplayStyle.None;
            InputGate.TextInputActive = false;
        }

        /// <summary>Per-frame: keep the input gate in sync.</summary>
        public void Update()
        {
            if (IsOpen) InputGate.TextInputActive = true;
            var kb = Keyboard.current;
            if (IsOpen && kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Suggest(string text)
        {
            string verb = text.Split(' ')[0].ToLowerInvariant();
            var verbs = ConsoleCommands.Verbs.OrderBy(v => v);
            _matches = text.Contains(" ")
                ? _history.Where(h => h.StartsWith(text)).Distinct().Take(MaxSuggestions).ToList()
                : verbs.Where(v => v.StartsWith(verb)).Concat(verbs.Where(v => !v.StartsWith(verb) && v.Contains(verb))).Take(MaxSuggestions).ToList();
            _sel = 0;
            _list.Clear();
            for (int i = 0; i < _matches.Count; i++)
            {
                var l = UiKit.Label(_list, _matches[i], "suggestion");
                l.EnableInClassList("selected", i == _sel);
            }
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == UnityEngine.KeyCode.Tab || (e.keyCode == UnityEngine.KeyCode.RightArrow && _matches.Count > 0 && _field.cursorIndex == _field.value.Length))
            {
                if (_matches.Count > 0) { _field.value = _matches[_sel] + (_matches[_sel].Contains(" ") ? "" : " "); _field.cursorIndex = _field.selectIndex = _field.value.Length; }
                e.StopImmediatePropagation();
                _field.focusController?.IgnoreEvent(e);
            }
            else if (e.keyCode == UnityEngine.KeyCode.DownArrow || e.keyCode == UnityEngine.KeyCode.UpArrow)
            {
                if (_matches.Count == 0) return;
                _sel = (_sel + (e.keyCode == UnityEngine.KeyCode.DownArrow ? 1 : _matches.Count - 1)) % _matches.Count;
                for (int i = 0; i < _list.childCount; i++) _list[i].EnableInClassList("selected", i == _sel);
                e.StopImmediatePropagation();
            }
            else if (e.keyCode == UnityEngine.KeyCode.Return || e.keyCode == UnityEngine.KeyCode.KeypadEnter)
            {
                string line = _field.value.Trim();
                if (line.Length == 0) return;
                _history.Add(line);
                _reply.text = ConsoleCommands.TryRun(line, out var reply) ? reply : $"unknown command '{line.Split(' ')[0]}' (try 'help')";
                _field.SetValueWithoutNotify("");
                Suggest("");
                e.StopImmediatePropagation();
            }
            else if (e.keyCode == UnityEngine.KeyCode.Escape) Close();
        }
    }
}
