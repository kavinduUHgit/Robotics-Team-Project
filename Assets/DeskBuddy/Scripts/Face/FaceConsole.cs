using System.Globalization;
using System.Linq;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// Console verbs for the face: <c>face emotion happy [0.8] [3]</c>, <c>face clip greet_hello</c>,
    /// <c>face mode clock</c> / <c>face mode qr WIFI:...</c> / <c>face mode timer 90</c>, <c>face overlay heart 2</c>,
    /// <c>face caption HELLO THERE</c>, <c>face gaze 0.5 0</c> / <c>face gaze off</c>, <c>face list</c>, <c>face latency</c>.
    /// </summary>
    public partial class FaceController
    {
        void OnEnable() => ConsoleCommands.Register("face", RunConsole);

        string RunConsole(string[] a)
        {
            if (a.Length == 0) return "usage: face emotion|clip|mode|overlay|caption|gaze|list|latency ...";
            string rest = a.Length > 2 ? string.Join(" ", a.Skip(2)) : "";
            switch (a[0])
            {
                case "emotion":
                    if (a.Length < 2) return "face emotion <name> [intensity] [seconds]";
                    float k = a.Length > 2 ? F(a[2], 1f) : 1f, d = a.Length > 3 ? F(a[3], 0f) : 0f;
                    return SetEmotion(a[1], k, d) ? $"emotion {a[1]}" : "unknown emotion (face list)";
                case "clip": return a.Length > 1 && PlayClip(a[1]) ? $"playing {a[1]}" : "unknown clip (face list)";
                case "mode": return a.Length > 1 && SetMode(a[1], rest) ? $"mode {a[1]}" : "modes: eyes clock timer icon_caption text photo_countdown qr game disconnected sleeping error";
                case "overlay": return a.Length > 1 && ShowOverlay(a[1], a.Length > 2 ? F(a[2], 2f) : 2f) ? $"overlay {a[1]}" : "icons: " + string.Join(" ", FaceIcons.Names);
                case "caption": Caption(string.Join(" ", a.Skip(1)), 3f); return "ok";
                case "gaze":
                    if (a.Length > 1 && a[1] == "off") { SetGaze(null); return "gaze follows attention"; }
                    SetGaze(new Vector2(a.Length > 1 ? F(a[1], 0f) : 0f, a.Length > 2 ? F(a[2], 0f) : 0f));
                    return "ok";
                case "list": return "emotions: " + string.Join(" ", Engine.Emotions.Keys) + "\nclips: " + string.Join(" ", Engine.ClipLibraryMap.Keys);
                case "latency": return LastLatencyMs < 0f ? "no command measured yet" : $"last command → pixel: {LastLatencyMs:F1} ms";
            }
            return "unknown face verb";
        }

        static float F(string s, float fallback) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }
}
