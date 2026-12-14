using System.Text;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// Help overlay (? / slash key): every hotkey (read live from KeyboardCommandSource, so it never goes out
    /// of date) and example phrases for voice and the console.
    /// </summary>
    public class HelpPanel : ConfiguredBehaviour
    {
        [Tooltip("Hotkeys to list.")] public KeyboardCommandSource keyboard;

        GameObject _root;
        Text _text;

        static readonly string[] Phrases =
        {
            "go home", "come here", "do a 360", "turn left 45 degrees", "forward 20 cm", "explore",
            "find my phone", "go to the mug", "go to the centre", "focus for 25 minutes", "end focus",
            "take a break", "dance", "go to sleep", "wake up", "how's your battery", "what do you see",
            "what do you remember", "privacy mode", "forget everything (then: confirm)", "override ... (works during focus)"
        };

        void Awake()
        {
            var hud = Cfg.hud;
            var rt = (RectTransform)transform;
            _root = HudFactory.Fill(HudFactory.Rect("Root", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
            HudFactory.Panel((RectTransform)_root.transform, hud.panelColour);
            _text = HudFactory.Label(HudFactory.Fill(HudFactory.Rect("Text", _root.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), hud.padding * 2f),
                hud, hud.fontSize, TextAnchor.UpperLeft, hud.textColour);
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _root.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive) return;
            if (kb.slashKey.wasPressedThisFrame) Toggle();
        }

        /// <summary>Show or hide the overlay.</summary>
        public void Toggle()
        {
            _root.SetActive(!_root.activeSelf);
            if (_root.activeSelf) _text.text = Build();
        }

        string Build()
        {
            var hud = Cfg.hud;
            string accent = HudFactory.Hex(hud.behaviourColour);
            string dim = HudFactory.Hex(hud.dimTextColour);
            var sb = new StringBuilder();
            sb.Append($"<size={hud.titleFontSize}><b>DeskBuddy controls</b></size>   <color={dim}>(? to close)</color>\n\n");
            sb.Append($"<color={accent}>WASD / arrows</color>  manual drive (the safety veto still applies)\n");
            if (keyboard != null)
                foreach (var b in keyboard.Bindings)
                    sb.Append($"<color={accent}>{KeyName(b.Key)}</color>  {b.Description}\n");
            sb.Append($"<color={accent}>`</color>  console (type any voice command)\n");
            sb.Append($"<color={accent}>1-4</color>  cameras\n");
            sb.Append($"<color={accent}>H</color>  show / hide the HUD\n");
            sb.Append($"<color={accent}>?</color>  this help\n");
            sb.Append($"<color={accent}>F1</color>  scripted demo (F1 again aborts)\n");
            sb.Append($"<color={accent}>F5</color>  run all test scenarios\n");
            sb.Append($"\n<b>Say (hold V) or type (`)</b>\n<color={dim}>");
            sb.Append(string.Join("  ·  ", Phrases));
            sb.Append("</color>");
            return sb.ToString();
        }

        static string KeyName(Key k) => k == Key.Space ? "Space" : k.ToString();
    }
}
