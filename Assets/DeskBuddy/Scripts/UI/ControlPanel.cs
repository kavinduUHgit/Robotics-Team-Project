using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Voice;
using UnityEngine;
using UnityEngine.UI;

namespace DeskBuddy.UI
{
    /// <summary>
    /// The on-screen control centre (bottom-left): a header with the robot's name, a hold-to-talk
    /// button and the E-STOP, tabs (Drive, Buddy, Find, View, System) and a grid of buttons for
    /// everything in ControlActions. Hovering a button shows what to say for it, so the panel
    /// also teaches the voice commands; the keys still work for anyone who knows them. The panel
    /// stays when the other panels are hidden (H), and folds down to its header.
    /// </summary>
    public class ControlPanel : ConfiguredBehaviour
    {
        [Tooltip("The catalogue of actions.")] public ControlActions actions;
        [Tooltip("Robot (name, E-STOP state).")] public RobotBrain brain;
        [Tooltip("Voice (talk button).")] public VoiceController voice;

        // The latched E-STOP shows darker: "stopped, click to release".
        const float LatchedDarken = 0.35f;

        readonly List<(HudButton button, ControlAction action)> _buttons = new List<(HudButton, ControlAction)>();
        readonly List<GameObject> _pages = new List<GameObject>();
        readonly List<(HudButton tab, Image underline)> _tabs = new List<(HudButton, Image)>();
        GameObject _body;
        Text _title, _hint;
        HudButton _fold;
        RectTransform _rt;
        int _page;
        bool _folded;
        float _fullHeight;
        string _hover;

        void Start()
        {
            var hud = Cfg.hud;
            _rt = (RectTransform)transform;
            _fullHeight = _rt.sizeDelta.y;
            HudFactory.Panel(_rt, hud.panelColour, hud.cornerRadius);
            float pad = hud.padding, w = _rt.sizeDelta.x - 2f * pad;
            BuildHeader(hud, pad, w);

            _body = HudFactory.Fill(HudFactory.Rect("Body", _rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
            var body = (RectTransform)_body.transform;
            body.offsetMax = new Vector2(0f, -(pad + hud.controlHeaderHeight));
            BuildTabs(hud, body, pad, w);
            BuildPages(hud, body, pad, w);

            var hintRt = HudFactory.Rect("Hint", body, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(pad, pad * 0.5f), new Vector2(w, hud.fontSize * 2f));
            _hint = HudFactory.Label(hintRt, hud, hud.fontSize - 3, TextAnchor.MiddleLeft, hud.dimTextColour);
            ShowPage(0);
        }

        void BuildHeader(HudConfig hud, float pad, float w)
        {
            float h = hud.controlHeaderHeight, bw = hud.headerButtonWidth, bh = h - pad;
            var titleRt = HudFactory.Rect("Title", _rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pad, -pad * 0.5f), new Vector2(w - 2f * bw - bh - 3f * pad, h));
            _title = HudFactory.Label(titleRt, hud, hud.titleFontSize, TextAnchor.MiddleLeft, hud.textColour);

            var foldRt = HudFactory.Rect("Fold", _rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-pad, -pad), new Vector2(bh, bh));
            _fold = HudButton.Create(foldRt, hud, "–", null, fontSize: hud.titleFontSize);
            _fold.Clicked += () => Fold(!_folded);

            var stopRt = HudFactory.Rect("EStop", _rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-2f * pad - bh, -pad), new Vector2(bw, bh));
            var stop = HudButton.Create(stopRt, hud, "<b>E-STOP</b>", null, hud.estopColour, Color.Lerp(hud.estopColour, Color.black, LatchedDarken));
            stop.IsOn = () => brain != null && brain.robot != null && brain.robot.EStopLatched;
            stop.Clicked += () => actions?.Send(CommandType.EStopToggle);
            stop.Hovered += on => _hover = on ? "Stops the motors at once; click again to release.   Say “emergency stop” / “all clear”   ·   key Space" : null;
            _buttons.Add((stop, new ControlAction { Label = "<b>E-STOP</b>", OnLabel = "<b>RELEASE</b>", IsOn = stop.IsOn }));

            var talkRt = HudFactory.Rect("Talk", _rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-3f * pad - bh - bw, -pad), new Vector2(bw, bh));
            var talk = HudButton.Create(talkRt, hud, "Hold to talk", null, onColour: hud.levelColour);
            talk.IsOn = () => voice != null && voice.State == VoiceState.Listening;
            talk.IsAvailable = () => voice != null && voice.State != VoiceState.Unavailable && voice.State != VoiceState.Privacy;
            talk.Pressed += () => voice?.BeginTalk();
            talk.Released += () => voice?.EndTalk();
            talk.Hovered += on => _hover = on ? "Hold while you speak, then let go (or hold V). Every button here can be said." : null;
            _buttons.Add((talk, new ControlAction { Label = "Hold to talk", OnLabel = "Listening…", IsOn = talk.IsOn }));
        }

        void BuildTabs(HudConfig hud, RectTransform body, float pad, float w)
        {
            var groups = ControlActions.Groups;
            float tw = w / groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                int index = i;
                var rt = HudFactory.Rect("Tab_" + groups[i], body, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pad + i * tw, 0f), new Vector2(tw - 4f, hud.tabHeight));
                var tab = HudButton.Create(rt, hud, groups[i], null);
                tab.Clicked += () => ShowPage(index);
                var line = HudFactory.Panel(HudFactory.Rect("Underline", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(tw - 24f, 3f)),
                    hud.accentColour, 1.5f);
                _tabs.Add((tab, line));
            }
        }

        void BuildPages(HudConfig hud, RectTransform body, float pad, float w)
        {
            int cols = Mathf.Max(1, hud.buttonColumns);
            float gap = hud.buttonSpacing, bw = (w - (cols - 1) * gap) / cols, top = hud.tabHeight + gap * 1.5f;
            foreach (var group in ControlActions.Groups)
            {
                var page = HudFactory.Fill(HudFactory.Rect("Page_" + group, body, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero)).gameObject;
                _pages.Add(page);
                int n = 0;
                foreach (var a in actions.All)
                {
                    if (a.Group != group) continue;
                    int row = n / cols, col = n % cols;
                    n++;
                    var rt = HudFactory.Rect(a.Label, page.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(pad + col * (bw + gap), -(top + row * (hud.buttonHeight + gap))), new Vector2(bw, hud.buttonHeight));
                    var b = HudButton.Create(rt, hud, a.Label, a.Key);
                    var action = a;
                    b.IsOn = a.IsOn;
                    b.IsAvailable = a.IsAvailable;
                    b.Clicked += () => action.Run?.Invoke();
                    b.Hovered += on => _hover = on ? Describe(action) : null;
                    _buttons.Add((b, a));
                }
            }
        }

        static string Describe(ControlAction a) =>
            $"Say “{a.Say}”" + (string.IsNullOrEmpty(a.Key) ? "" : $"   ·   key {a.Key}");

        void ShowPage(int index)
        {
            _page = index;
            for (int i = 0; i < _pages.Count; i++) _pages[i].SetActive(i == index);
        }

        void Fold(bool folded)
        {
            _folded = folded;
            _body.SetActive(!folded);
            _rt.sizeDelta = new Vector2(_rt.sizeDelta.x, folded ? Cfg.hud.controlHeaderHeight + Cfg.hud.padding : _fullHeight);
            _fold.Label = folded ? "+" : "–";
        }

        void LateUpdate()
        {
            if (_title == null) return;
            var hud = Cfg.hud;
            string name = brain != null && brain.Ready ? brain.BlackBoard.Memory.Data.robotName : "Robot";
            _title.text = $"<b>{name}</b>  <size={hud.sectionTitleSize}><color={HudFactory.Hex(hud.dimTextColour)}>CONTROL</color></size>";
            foreach (var (button, action) in _buttons)
                if (action.OnLabel != null) button.Label = action.IsOn != null && action.IsOn() ? action.OnLabel : action.Label;
            for (int i = 0; i < _tabs.Count; i++)
            {
                _tabs[i].underline.enabled = i == _page;
                _tabs[i].tab.Label = i == _page ? $"<b>{ControlActions.Groups[i]}</b>" : ControlActions.Groups[i];
            }
            if (_hint != null)
                _hint.text = _hover ?? "Click a button, press its key, or hold <b>V</b> and say it. Hover a button to see the words.";
        }
    }
}
