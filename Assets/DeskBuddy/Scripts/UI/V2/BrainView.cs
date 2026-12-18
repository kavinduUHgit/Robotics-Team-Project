using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeskBuddy.UI.V2
{
    /// <summary>Brain conversation: transcript, intent / tool, streamed reply, spoken text, latency waterfall, module states.</summary>
    public class BrainView
    {
        // Waterfall full width (ms): spec targets end-of-speech → first audio ≤ 1.5 s.
        const float WaterfallMs = 2000f;
        readonly ControlPanelV2 _p;
        readonly Label _transcript, _intent, _reply, _modules;
        readonly VisualElement _waterfall;
        string _lastLatencyKey = "";
        int _moduleCount = -1;
        float _nextModules;

        /// <summary>Build into the right column.</summary>
        public BrainView(ControlPanelV2 p, VisualElement col)
        {
            _p = p;
            var cs = UiKit.Section(col, "Conversation");
            _transcript = UiKit.Label(cs);
            _transcript.style.whiteSpace = WhiteSpace.Normal;
            _intent = UiKit.Label(cs, "", "accent");
            _reply = UiKit.Label(cs);
            _reply.style.whiteSpace = WhiteSpace.Normal;
            var ls = UiKit.Section(col, "Latency (ms)");
            _waterfall = new VisualElement();
            ls.Add(_waterfall);
            var ms = UiKit.Section(col, "Brain modules");
            _modules = UiKit.Label(ms, "", "muted");
            _modules.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>Update from the brain's panel data.</summary>
        public void Refresh(bool debug)
        {
            var b = _p.bridge;
            var panel = b != null ? b.Panel : null;
            if (b == null || !b.BrainOnline)
            {
                _transcript.text = "brain offline: built-in voice commands only";
                _intent.text = _reply.text = "";
                _modules.text = "";
                return;
            }
            _transcript.text = panel != null && !string.IsNullOrEmpty(panel.Transcript) ? $"you: “{panel.Transcript}”" : "you: …";
            _intent.text = panel != null && !string.IsNullOrEmpty(panel.Intent) ? panel.Intent : "";
            _reply.text = panel != null && !string.IsNullOrEmpty(panel.ChatLine) ? $"percy: {panel.ChatLine}" : "";
            if (b.BrainModules.Count != _moduleCount || Time.unscaledTime >= _nextModules)
            {
                // Module states change rarely: rebuilt once a second (or when one appears), not at 15 Hz.
                _moduleCount = b.BrainModules.Count;
                _nextModules = Time.unscaledTime + 1f;
                _modules.text = string.Join("  ", b.BrainModules.Select(kv => $"{kv.Key}:{kv.Value}"));
            }
            if (panel == null || panel.Latency == null) return;
            string key = string.Join(",", panel.Latency.Select(kv => kv.Key + kv.Value));
            if (key == _lastLatencyKey) return;
            _lastLatencyKey = key;
            _waterfall.Clear();
            float prev = 0f;
            foreach (var kv in panel.Latency.OrderBy(kv => kv.Value))
            {
                // Each bar starts where the previous stage ended: a waterfall of marks from end of speech.
                var row = new VisualElement();
                row.AddToClassList("wf-row");
                UiKit.Label(row, kv.Key, "wf-label");
                var pad = new VisualElement();
                pad.style.width = Length.Percent(Mathf.Clamp01(prev / WaterfallMs) * 55f);
                row.Add(pad);
                var bar = new VisualElement();
                bar.AddToClassList("wf-bar");
                float seg = Mathf.Max(2f, (float)kv.Value - prev);
                bar.style.width = Length.Percent(Mathf.Clamp01(seg / WaterfallMs) * 55f);
                bar.style.backgroundColor = kv.Value > 1500 ? UiKit.Bad : kv.Value > 1000 ? UiKit.Warn : UiKit.Accent;
                row.Add(bar);
                UiKit.Label(row, $"{kv.Value:0}", "wf-ms");
                _waterfall.Add(row);
                prev = (float)kv.Value;
            }
        }
    }
}
