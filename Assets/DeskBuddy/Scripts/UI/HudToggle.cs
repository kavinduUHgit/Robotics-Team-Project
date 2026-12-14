using DeskBuddy.Commands;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.UI
{
    /// <summary>
    /// H shows or hides the HUD panels, for a clean view of the desk. Toasts, the console,
    /// demo captions and the help overlay stay available.
    /// </summary>
    public class HudToggle : MonoBehaviour
    {
        [Tooltip("Panels hidden by H.")] public GameObject[] panels;

        /// <summary>True while the panels are shown.</summary>
        public bool Visible { get; private set; } = true;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || InputGate.TextInputActive) return;
            if (kb.hKey.wasPressedThisFrame) SetVisible(!Visible);
        }

        /// <summary>Show or hide the panels.</summary>
        public void SetVisible(bool visible)
        {
            Visible = visible;
            foreach (var p in panels) if (p != null) p.SetActive(visible);
        }
    }
}
