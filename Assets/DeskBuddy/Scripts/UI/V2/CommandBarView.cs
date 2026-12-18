using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Motion;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>
    /// Manual control (spec goal 5): a "say to Percy" field (typed text goes to the brain like speech, so timers,
    /// to-dos and chat work from the keyboard) and quick-action buttons. The buttons go through the robot's own command
    /// router or action server, so they work offline and every one of them still passes the arbiter and the firmware's
    /// SafetyVeto: nothing here can bypass safety.
    /// </summary>
    public class CommandBarView
    {
        readonly ControlPanelV2 _p;
        readonly TextField _say;

        /// <summary>Build into a column.</summary>
        public CommandBarView(ControlPanelV2 p, VisualElement col)
        {
            _p = p;
            var s = UiKit.Section(col, "Control");
            var row = UiKit.Row(s);
            _say = new TextField { value = "" };
            _say.AddToClassList("grow");
            _say.textEdition.placeholder = "say to Percy… (Enter)";
            _say.RegisterCallback<FocusInEvent>(_ => InputGate.TextInputActive = true);
            _say.RegisterCallback<FocusOutEvent>(_ => InputGate.TextInputActive = false);
            _say.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            row.Add(_say);
            row.Add(new Button(Send) { text = "Send" });

            var buttons = UiKit.Row(s);
            buttons.AddToClassList("wrap");
            Btn(buttons, "■ Stop", () => Command(CommandType.Stop), "btn-stop");
            Btn(buttons, "E-STOP", () => Command(CommandType.EStopToggle), "btn-stop");   // same latch as Space / the pad
            Btn(buttons, "Dock", () => Command(CommandType.Dock));
            Btn(buttons, "Undock", () => Action("undock"));
            Btn(buttons, "Explore", () => Command(CommandType.Explore));
            Btn(buttons, "Spin", () => Command(CommandType.Spin, 360f));
            Btn(buttons, "Dance", () => Command(CommandType.Dance));
            Btn(buttons, "Find phone", () => Command(CommandType.Find, float.NaN, "cell phone"));
        }

        static void Btn(VisualElement row, string text, System.Action click, string cls = null)
        {
            var b = new Button(click) { text = text };
            b.AddToClassList("quick");
            if (cls != null) b.AddToClassList(cls);
            row.Add(b);
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == UnityEngine.KeyCode.Return || e.keyCode == UnityEngine.KeyCode.KeypadEnter)
            {
                Send();
                e.StopPropagation();
            }
            else if (e.keyCode == UnityEngine.KeyCode.Escape) _say.Blur();
        }

        void Send()
        {
            string text = _say.value?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            if (_p.bridge != null && _p.bridge.BrainOnline)
            {
                _p.bridge.SendSay(text);
                Toasts.Show($"→ Percy: {text}", ToastKind.Info);
            }
            else Toasts.Show("Brain offline: typed requests need the brain (the buttons still work).", ToastKind.Alert);
            _say.value = "";
        }

        void Command(CommandType type, float value = float.NaN, string target = null)
        {
            if (_p.brain == null || _p.brain.Router == null) return;
            var c = _p.brain.Router.Submit(new Command(type, CommandSource.Keyboard, value, target));
            Toasts.Show($"{type}: {c.Status}", ToastKind.Info);
        }

        void Action(string type)
        {
            if (_p.actions == null) return;
            bool ok = _p.actions.Submit(RobotAction.Make(type, ActionPriority.User), out string error);
            Toasts.Show(ok ? $"{type}: started" : $"{type}: {error}", ok ? ToastKind.Info : ToastKind.Alert);
        }
    }
}
