using System;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>FaceEngine part: drawing the frame for each mode, idle animation, overlays and captions.</summary>
    public partial class FaceEngine
    {
        const float GazePxPerDeg = 0.35f, MaxGazePx = 10f;
        float _modeStart;

        void Render()
        {
            var c = Canvas;
            c.Clear();
            switch (Mode)
            {
                case FaceMode.Eyes: DrawEyes(_shown); break;
                case FaceMode.Clock: DrawClock(); break;
                case FaceMode.Timer: DrawTimer(); break;
                case FaceMode.IconCaption: DrawIconCaption(); break;
                case FaceMode.Text: DrawText(); break;
                case FaceMode.PhotoCountdown: DrawCountdown(); break;
                case FaceMode.Qr: DrawQr(); break;
                case FaceMode.Game: DrawGame(); break;
                case FaceMode.Alert: DrawAlert(); break;
                case FaceMode.Disconnected:
                    DrawEyes(Dim(_emotions["sad"].pose, 0.5f));
                    FaceIcons.Draw(c, "wifi_off", c.Width - 16, 2);
                    break;
                case FaceMode.Sleeping:
                    var sleep = _emotions["sleepy"].pose;
                    sleep.shape = EyeShape.Closed;
                    DrawEyes(sleep, false);
                    FaceIcons.Draw(c, "zzz", c.Width - 18, 2 + (int)(2f * Mathf.Sin(_now * 2f)));
                    break;
                case FaceMode.Error:
                    var err = EyePose.Neutral;
                    err.shape = EyeShape.Cross;
                    DrawEyes(err, false);
                    c.Text(string.IsNullOrEmpty(ModeArgs) ? "ERROR" : Clip(ModeArgs, 21), 1, c.Height - 8);
                    break;
            }
            if (Mode == FaceMode.Eyes || Mode == FaceMode.Disconnected) DrawOverlayAndCaption();
        }

        void DrawEyes(EyePose p, bool animate = true)
        {
            var mods = new EyeRenderer.Modifiers { Blink = animate ? _blink.Value : 0f };
            if (animate)
            {
                // Talking: squash 2–6 % with the speech envelope, plus a slight bounce.
                float amp = Mathf.Clamp01(TalkAmplitude);
                mods.TalkSquash = amp > 0.02f ? 0.02f + 0.04f * amp : 0f;
                p.rise += -1.5f * amp * Mathf.Abs(Mathf.Sin(_now * 18f));
                Vector2 gaze = _gazeOverride.HasValue ? _gazeOverride.Value * MaxGazePx : GazeDeg * GazePxPerDeg;
                mods.Gaze = Vector2.ClampMagnitude(new Vector2(gaze.x, -gaze.y), MaxGazePx);
                ApplyIdle(ref p, ref mods);
            }
            EyeRenderer.Draw(Canvas, p, mods);
        }

        void ApplyIdle(ref EyePose p, ref EyeRenderer.Modifiers m)
        {
            float t = _now;
            switch (_emotion.idle)
            {
                case IdleAnim.Bob: p.rise += 1.2f * Mathf.Sin(t * 2.2f); break;
                case IdleAnim.Bounce: p.rise += -2f * Mathf.Abs(Mathf.Sin(t * 5f)); break;
                case IdleAnim.Pulse: { float k = 1f + 0.04f * Mathf.Sin(t * 4f); p.left.height *= k; p.right.height *= k; p.left.width *= k; p.right.width *= k; break; }
                case IdleAnim.Droop: p.rise += 1.5f * Mathf.Sin(t * 0.7f) + 1f; break;
                case IdleAnim.Jitter: m.Gaze += new Vector2((float)(_rng.NextDouble() - 0.5), (float)(_rng.NextDouble() - 0.5)) * 1.5f; break;
                case IdleAnim.Sway: p.tilt += 3f * Mathf.Sin(t * 1.3f); break;
                case IdleAnim.Wander: m.Gaze += new Vector2(Mathf.PerlinNoise(t * 0.25f, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, t * 0.2f) - 0.5f) * (6f * Wander); break;
            }
        }

        static EyePose Dim(EyePose p, float k)
        {
            p.left.brightness *= k;
            p.right.brightness *= k;
            return p;
        }

        void DrawOverlayAndCaption()
        {
            var c = Canvas;
            if (_overlay != null && _now < _overlayUntil)
            {
                float phase = (_now - _overlayStart) / Mathf.Max(0.1f, _overlayUntil - _overlayStart);
                int bob = (int)Mathf.Round(1.5f * Mathf.Sin(_now * 4f));
                FaceIcons.Draw(c, _overlay, c.Width - FaceIcons.Size - 3, 3 + bob, 1, phase);
            }
            if (_caption != null && _now < _captionUntil)
            {
                // Black band so the caption reads over the eyes.
                int w = FaceFont.Measure(_caption);
                if (w <= c.Width - 2)
                {
                    c.FillRect(0, c.Height - 10, c.Width, 10, 0);
                    c.Text(_caption, (c.Width - w) / 2, c.Height - 8);
                }
                else Marquee(_caption, c.Height - 8, 1, true);
            }
        }

        void DrawClock()
        {
            var c = Canvas;
            var t = ClockTime;
            string hm = t.ToString(t.Second % 2 == 0 ? "HH:mm" : "HH mm");
            int w = FaceFont.Measure(hm, 3);
            c.Text(hm, (c.Width - w) / 2, 6, 3);
            string date = t.ToString("ddd d MMM").ToUpperInvariant();
            string temp = float.IsNaN(RoomTempC) ? "" : $" {RoomTempC:F0}°C";
            string line = date + temp;
            c.Text(line, (c.Width - FaceFont.Measure(line)) / 2, 40);
        }

        void DrawTimer()
        {
            // Args: "remaining_s/total_s" (or just remaining).
            var c = Canvas;
            ParseTimer(ModeArgs, out float remaining, out float total);
            remaining = Mathf.Max(0f, remaining - (_now - _modeStart));
            int s = Mathf.CeilToInt(remaining);
            string text = $"{s / 60:00}:{s % 60:00}";
            c.Arc(c.Width * 0.5f, c.Height * 0.5f, 30f, 2f, 0f, 360f * (total > 0f ? remaining / total : 1f), 255);
            int w = FaceFont.Measure(text, 2);
            c.Text(text, (c.Width - w) / 2, c.Height / 2 - 7, 2);
        }

        static void ParseTimer(string args, out float remaining, out float total)
        {
            remaining = total = 0f;
            if (string.IsNullOrEmpty(args)) return;
            var parts = args.Split('/');
            float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out remaining);
            total = remaining;
            if (parts.Length > 1) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out total);
        }

        void DrawIconCaption()
        {
            // Args: "icon|caption".
            var c = Canvas;
            var parts = ModeArgs.Split(new[] { '|' }, 2);
            FaceIcons.Draw(c, parts[0], 4, 14, 3, Mathf.Repeat(_now - _modeStart, 1f));
            if (parts.Length > 1) WrapText(parts[1], 44, 18, (c.Width - 46) / FaceFont.Advance(1), 3);
        }

        void DrawText()
        {
            // Two lines; a line longer than the panel scrolls.
            var lines = ModeArgs.Split('\n');
            Marquee(lines[0], 16, 2, false);
            if (lines.Length > 1) Marquee(lines[1], 38, 2, false);
        }

        void Marquee(string text, int y, int scale, bool band)
        {
            var c = Canvas;
            int w = FaceFont.Measure(text, scale);
            if (band) c.FillRect(0, y - 2, c.Width, FaceFont.H * scale + 3, 0);
            if (w <= c.Width) { c.Text(text, (c.Width - w) / 2, y, scale); return; }
            int span = w + 24;
            int offset = (int)((_now - _modeStart) * 30f) % span;
            c.Text(text, c.Width - offset - 24 > 0 ? 4 - offset : -offset, y, scale);
            c.Text(text, span - offset, y, scale);
        }

        void WrapText(string text, int x, int y, int cols, int maxLines)
        {
            var words = text.Split(' ');
            string line = "";
            int n = 0;
            foreach (var word in words)
            {
                if ((line.Length + word.Length + 1) > cols && line.Length > 0)
                {
                    Canvas.Text(line, x, y + n * 10);
                    if (++n >= maxLines) return;
                    line = "";
                }
                line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0) Canvas.Text(line, x, y + n * 10);
        }

        void DrawCountdown()
        {
            var c = Canvas;
            float total = 3f;
            // TryParse writes 0 on failure: keep the default unless the argument is a positive number.
            if (float.TryParse(ModeArgs, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed) && parsed > 0f)
                total = parsed;
            float left = total - (_now - _modeStart);
            if (left <= 0f)
            {
                // Flash for the shot, then back to eyes.
                if (left > -0.25f) c.Clear(255);
                else SetMode(FaceMode.Eyes);
                return;
            }
            string d = Mathf.CeilToInt(left).ToString();
            int w = FaceFont.Measure(d, 6);
            c.Text(d, (c.Width - w) / 2, (c.Height - FaceFont.H * 6) / 2, 6);
            c.Arc(c.Width * 0.5f, c.Height * 0.5f, 30f, 2f, 0f, 360f * (left % 1f), 255);
        }

        bool[,] _qr;
        string _qrText;

        void DrawQr()
        {
            var c = Canvas;
            if (_qrText != ModeArgs) { _qrText = ModeArgs; _qr = QrCode.Encode(ModeArgs); }
            if (_qr == null) { c.Text("TOO LONG", 40, 28); return; }
            // White quiet zone (2 modules) and dark modules at 2 px each: 58 px in all, centred.
            int n = QrCode.Size, s = 2, size = (n + 4) * s, x0 = (c.Width - size) / 2, y0 = (c.Height - size) / 2;
            c.FillRect(x0, y0, size, size, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (_qr[y, x]) c.FillRect(x0 + (x + 2) * s, y0 + (y + 2) * s, s, s, 0);
        }

        void DrawGame()
        {
            // A tiny attract loop: a ball bouncing between two paddles that follow it.
            var c = Canvas;
            float t = _now - _modeStart;
            float bx = Mathf.PingPong(t * 60f, c.Width - 12) + 6, by = Mathf.PingPong(t * 37f, c.Height - 6) + 3;
            c.FillRect((int)bx - 1, (int)by - 1, 3, 3, 255);
            c.FillRect(1, Mathf.Clamp((int)by - 6, 0, c.Height - 12), 2, 12, 255);
            c.FillRect(c.Width - 3, Mathf.Clamp((int)by - 6, 0, c.Height - 12), 2, 12, 255);
            for (int y = 0; y < c.Height; y += 4) c.Set(c.Width / 2, y, 120);
        }

        static string Clip(string s, int max) => s.Length <= max ? s : s.Substring(0, max);
    }
}
