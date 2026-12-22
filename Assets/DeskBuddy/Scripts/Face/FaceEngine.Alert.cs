using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// FaceEngine part: the full-screen alert (mode <c>alert</c>, args "kind|title|detail"). A looping pixel animation on the
    /// left (timer = hourglass, alarm = ringing clock, reminder = swinging bell, message = buzzing phone), the text on the
    /// right. The brain refreshes the mode every 2 s; without a refresh the eyes come back, so a lost brain can't leave the
    /// face stuck on an alert.
    /// </summary>
    public partial class FaceEngine
    {
        /// <summary>Seconds an alert stays up without a refresh from the brain.</summary>
        public const float AlertHoldS = 12f;
        const float AlertCx = 24f, AlertCy = 32f;
        const int AlertTextX = 53, AlertRows = 4, AlertLineH = 10;
        const float AlertPageS = 2.5f, TurnS = 0.5f, DrainS = 2f, FlashEveryS = 1.25f, FlashS = 0.2f;

        float _alertSeen;
        string _alertText;
        string _alertKind = "";
        readonly List<string> _alertBig = new List<string>(), _alertSmall = new List<string>();

        void DrawAlert()
        {
            if (_now - _alertSeen > AlertHoldS) { SetMode(FaceMode.Eyes); DrawEyes(_shown); return; }
            if (_alertText != ModeArgs) LayoutAlert();
            float t = _now - _modeStart;
            switch (_alertKind)
            {
                case "timer": DrawHourglass(t); break;
                case "alarm": DrawAlarmClock(t); break;
                case "message": DrawPhone(t); break;
                default: DrawBell(t); break;
            }
            DrawAlertText(t);
            // Below one flash a second, so it is noticeable without being a strobe.
            if (_alertKind == "timer" && Mathf.Repeat(t, FlashEveryS) < FlashS)
                for (int i = 0; i < Canvas.Pixels.Length; i++) Canvas.Pixels[i] = (byte)(255 - Canvas.Pixels[i]);
        }

        // ------------------------------------------------------------------ text
        void LayoutAlert()
        {
            _alertText = ModeArgs;
            var parts = ModeArgs.Split(new[] { '|' }, 3);
            _alertKind = parts[0];
            string title = parts.Length > 1 ? parts[1] : "", detail = parts.Length > 2 ? parts[2] : "";
            int width = Canvas.Width - AlertTextX, bigCols = width / FaceFont.Advance(2), smallCols = width / FaceFont.Advance(1);
            _alertBig.Clear();
            _alertSmall.Clear();
            Wrap(title, bigCols, _alertBig, out bool split);
            // Large type when the title fits in two lines without breaking a word, otherwise small.
            if (split || _alertBig.Count > 2) { _alertBig.Clear(); Wrap(title, smallCols, _alertSmall, out _); }
            if (detail.Length > 0) Wrap(detail, smallCols, _alertSmall, out _);
        }

        static void Wrap(string text, int cols, List<string> lines, out bool split)
        {
            split = false;
            string line = "";
            foreach (var w in text.Split(' '))
            {
                string word = w;
                if (line.Length > 0 && line.Length + 1 + word.Length > cols) { lines.Add(line); line = ""; }
                while (word.Length > cols) { split = true; lines.Add(word.Substring(0, cols)); word = word.Substring(cols); }
                line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0) lines.Add(line);
        }

        void DrawAlertText(float t)
        {
            const int bigH = 17;
            int rows = _alertBig.Count == 0 ? AlertRows : _alertBig.Count == 1 ? 3 : 2;
            int pages = Mathf.Max(1, Mathf.CeilToInt(_alertSmall.Count / (float)rows));
            int first = (int)(t / AlertPageS) % pages * rows, shown = Mathf.Min(rows, _alertSmall.Count - first);
            int y = (Canvas.Height - _alertBig.Count * bigH - Mathf.Max(0, shown) * AlertLineH) / 2 + 1;
            foreach (var l in _alertBig) { Canvas.Text(l, AlertTextX, y, 2); y += bigH; }
            for (int i = 0; i < shown; i++) { Canvas.Text(_alertSmall[first + i], AlertTextX, y); y += AlertLineH; }
        }

        // ------------------------------------------------------------------ animations
        /// <summary>Sand runs down, then the glass turns over.</summary>
        void DrawHourglass(float t)
        {
            const float halfW = 14f, halfH = 21f, frame = 3f, wall = 1.8f;
            float c = Mathf.Repeat(t, DrainS + TurnS), p = Mathf.Clamp01(c / DrainS);
            float a = c > DrainS ? Mathf.SmoothStep(0f, 180f, (c - DrainS) / TurnS) * Mathf.Deg2Rad : 0f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            for (int y = 4; y < 60; y++)
                for (int x = 0; x < 48; x++)
                {
                    float dx = x + 0.5f - AlertCx, dy = y + 0.5f - AlertCy;
                    float u = Mathf.Abs(dx * cos + dy * sin), v = -dx * sin + dy * cos, d = Mathf.Abs(v);
                    if (d > halfH + frame) continue;
                    if (d > halfH) { if (u < halfW + 2f) Canvas.Set(x, y, 255); continue; }
                    float w = 1.5f + (halfW - 1.5f) * Mathf.Sqrt(d / halfH);
                    if (u > w) continue;
                    // Level measured from the neck: the top empties while the bottom fills.
                    bool sand = v < 0f ? d < halfH * 0.85f * (1f - p) : d > halfH * (1f - 0.75f * p) || (p < 1f && u < 1f);
                    if (u > w - wall || (sand && u < w - wall - 1f) || (sand && u < 1f)) Canvas.Set(x, y, 255);
                }
        }

        /// <summary>A twin-bell clock that rattles in bursts, with sound waves.</summary>
        void DrawAlarmClock(float t)
        {
            var c = Canvas;
            bool ringing = Mathf.Repeat(t, 1.6f) < 1.1f;
            int side = (int)(t * 18f) % 2 == 0 ? 1 : -1;
            float cx = AlertCx + (ringing ? side * 1.5f : 0f), cy = AlertCy + 4f;
            int ix = Mathf.RoundToInt(cx), iy = Mathf.RoundToInt(cy);
            c.FillCircle(cx - 10f, cy - 15f, 6f, 255);
            c.FillCircle(cx + 10f, cy - 15f, 6f, 255);
            c.Line(ix - 9, iy + 13, ix - 13, iy + 19, 255, 3);
            c.Line(ix + 9, iy + 13, ix + 13, iy + 19, 255, 3);
            c.FillCircle(cx, cy, 18f, 0);
            c.Arc(cx, cy, 16.5f, 3f, 0f, 360f, 255);
            c.Line(ix, iy, ix, iy - 9, 255, 2);
            c.Line(ix, iy, ix + 6, iy + 3, 255, 2);
            int hammer = ringing ? side * 4 : 0;
            c.Line(ix, iy - 18, ix + hammer, iy - 24, 255, 2);
            if (!ringing) return;
            for (int i = 0; i < 2; i++)
            {
                if ((int)(t * 6f) % 3 < i) continue;
                c.Arc(AlertCx, cy, 20.5f + 3.5f * i, 1.6f, 65f, 112f, 255);
                c.Arc(AlertCx, cy, 20.5f + 3.5f * i, 1.6f, 248f, 295f, 255);
            }
        }

        /// <summary>A bell swinging from its top, the clapper lagging behind.</summary>
        void DrawBell(float t)
        {
            const float top = 9f, dome = 10f, rimV = 31f, rimH = 4f;
            float swing = 15f * Mathf.Sin(t * 6f) * (Mathf.Repeat(t, 2.4f) < 1.7f ? 1f : 0.25f), a = swing * Mathf.Deg2Rad;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Canvas.Arc(AlertCx, top - 1f, 4.5f, 2f, 0f, 360f, 255);
            for (int y = 6; y < 60; y++)
                for (int x = 0; x < 48; x++)
                {
                    float dx = x + 0.5f - AlertCx, dy = y + 0.5f - top;
                    float u = Mathf.Abs(dx * cos + dy * sin), v = -dx * sin + dy * cos;
                    if (v < 2f || v > rimV + rimH) continue;
                    float w = v < dome ? 10f * Mathf.Sqrt(1f - (dome - v) * (dome - v) / (dome * dome)) : v < rimV ? 10f + 3.5f * (v - dome) / (rimV - dome) : 16f;
                    // A gap between bell and rim keeps the shape readable at this size.
                    if (u <= w && !(v > rimV - 2f && v < rimV)) Canvas.Set(x, y, 255);
                }
            float b = (swing * 1.35f) * Mathf.Deg2Rad;
            Canvas.FillCircle(AlertCx - Mathf.Sin(b) * 40f, top + Mathf.Cos(b) * 40f, 3.5f, 255);
        }

        /// <summary>A phone buzzing in short bursts with a speech bubble on its screen.</summary>
        void DrawPhone(float t)
        {
            var c = Canvas;
            bool buzz = Mathf.Repeat(t, 1.4f) < 0.7f;
            int x = 12 + (buzz ? ((int)(t * 24f) % 2 == 0 ? 1 : -1) : 0);
            c.FillRect(x + 1, 8, 22, 48, 255);
            c.FillRect(x, 9, 24, 46, 255);
            c.FillRect(x + 2, 13, 20, 35, 0);
            c.FillRect(x + 9, 50, 6, 3, 0);
            c.FillRect(x + 5, 21, 14, 11, 255);
            c.Line(x + 7, 32, x + 7, 35, 255, 2);
            int dots = 1 + (int)(t * 3f) % 3;
            for (int i = 0; i < dots; i++) c.FillRect(x + 7 + 4 * i, 26, 2, 2, 0);
            if (!buzz) return;
            c.Arc(AlertCx, AlertCy, 18f, 1.8f, 62f, 118f, 255);
            c.Arc(AlertCx, AlertCy, 18f, 1.8f, 242f, 298f, 255);
            c.Arc(AlertCx, AlertCy, 22.5f, 1.8f, 68f, 112f, 255);
            c.Arc(AlertCx, AlertCy, 22.5f, 1.8f, 248f, 292f, 255);
        }
    }
}
