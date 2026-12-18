using System;
using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeskBuddy.Commands
{
    /// <summary>
    /// Hotkeys → Commands (Input System, like the rest of the project). WASD is handled by
    /// ManualDriveSource; keys 1–4 stay with CameraSwitcher. Other systems can add their own
    /// keys with <see cref="Bind"/> (the console, voice, HUD, demo and tests do).
    /// </summary>
    public class KeyboardCommandSource : MonoBehaviour
    {
        [Tooltip("Where commands go.")]
        public RobotBrain brain;

        /// <summary>One hotkey, for the HUD help panel.</summary>
        public struct Binding
        {
            /// <summary>Key.</summary>
            public Key Key;
            /// <summary>What it does.</summary>
            public string Description;
            /// <summary>Called when pressed.</summary>
            public Action Action;
        }

        readonly List<Binding> _bindings = new List<Binding>();

        /// <summary>All key bindings (for the help panel).</summary>
        public IReadOnlyList<Binding> Bindings => _bindings;

        void Awake()
        {
            Bind(Key.Space, "E-STOP toggle", () => Send(CommandType.EStopToggle));
            Bind(Key.G, "go to the dock", () => Send(CommandType.Dock));
            Bind(Key.C, "come here", () => Send(CommandType.ComeHere));
            Bind(Key.R, "spin 360°", () => Send(CommandType.Spin, 360f));
            Bind(Key.E, "explore", () => Send(CommandType.Explore));
            Bind(Key.F, "focus 25 min", () => Send(CommandType.Focus, 25f));
            Bind(Key.B, "take a break", () => Send(CommandType.Break));
            Bind(Key.Q, "dance", () => Send(CommandType.Dance));
            Bind(Key.Z, "sleep / wake", () =>
                Send(brain != null && brain.Ready && brain.BlackBoard.Sleeping ? CommandType.Wake : CommandType.Sleep));
            Bind(Key.N, "phone notification (Shift+N: the phone rings, the robot has to hear it)", () =>
            {
                // Shift+N changes only the world (a call rings out loud); plain N is the companion-app notification.
                var phone = DeskBuddy.World.PhoneNotifier.Active;
                if (Keyboard.current.shiftKey.isPressed && phone != null) phone.Ring(0f);
                else Send(CommandType.PhoneNotify);
            });
            Bind(Key.U, "toggle user present / away", () => Send(CommandType.PresenceToggle));
        }

        /// <summary>Add (or replace) a hotkey.</summary>
        public void Bind(Key key, string description, Action action)
        {
            _bindings.RemoveAll(b => b.Key == key);
            _bindings.Add(new Binding { Key = key, Description = description, Action = action });
        }

        /// <summary>Send a keyboard command to the brain.</summary>
        public Command Send(CommandType type, float value = float.NaN)
        {
            if (brain == null || !brain.Ready) return null;
            return brain.Submit(new Command(type, CommandSource.Keyboard, value));
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            // The E-STOP works even during demos/tests; nothing works while typing in the console.
            if (InputGate.TextInputActive) return;
            for (int i = 0; i < _bindings.Count; i++)
            {
                var b = _bindings[i];
                if (InputGate.AutomationActive && b.Key != Key.Space) continue;
                if (kb[b.Key].wasPressedThisFrame) b.Action?.Invoke();
            }
        }
    }
}
