using System;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// A 128×64 8-bit frame buffer (row 0 = top) with the drawing primitives the face engine needs. Pure C#, so the
    /// same frames render on the OLED in Play mode and in Expression Studio in Edit mode.
    /// </summary>
    public class FaceCanvas
    {
        /// <summary>Panel width (px).</summary>
        public readonly int Width;
        /// <summary>Panel height (px).</summary>
        public readonly int Height;
        /// <summary>Pixels, row-major, top row first.</summary>
        public readonly byte[] Pixels;

        /// <summary>Create a canvas.</summary>
        public FaceCanvas(int width = 128, int height = 64)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height];
        }

        /// <summary>Fill with one level.</summary>
        public void Clear(byte v = 0) => Array.Fill(Pixels, v);

        /// <summary>Set a pixel (ignored outside).</summary>
        public void Set(int x, int y, byte v)
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height) Pixels[y * Width + x] = v;
        }

        /// <summary>Brighten a pixel to at least v.</summary>
        public void Max(int x, int y, byte v)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
            int i = y * Width + x;
            if (Pixels[i] < v) Pixels[i] = v;
        }

        /// <summary>Read a pixel (0 outside).</summary>
        public byte Get(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height ? Pixels[y * Width + x] : (byte)0;

        /// <summary>Fill a rectangle.</summary>
        public void FillRect(int x0, int y0, int w, int h, byte v)
        {
            int xa = Mathf.Max(0, x0), ya = Mathf.Max(0, y0), xb = Mathf.Min(Width, x0 + w), yb = Mathf.Min(Height, y0 + h);
            for (int y = ya; y < yb; y++)
                for (int x = xa; x < xb; x++) Pixels[y * Width + x] = v;
        }

        /// <summary>Outline a rectangle.</summary>
        public void Rect(int x0, int y0, int w, int h, byte v)
        {
            for (int x = x0; x < x0 + w; x++) { Set(x, y0, v); Set(x, y0 + h - 1, v); }
            for (int y = y0; y < y0 + h; y++) { Set(x0, y, v); Set(x0 + w - 1, y, v); }
        }

        /// <summary>Line (Bresenham).</summary>
        public void Line(int x0, int y0, int x1, int y1, byte v, int thickness = 1)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                if (thickness <= 1) Set(x0, y0, v);
                else FillRect(x0 - thickness / 2, y0 - thickness / 2, thickness, thickness, v);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        /// <summary>Filled circle.</summary>
        public void FillCircle(float cx, float cy, float r, byte v)
        {
            int x0 = Mathf.FloorToInt(cx - r), x1 = Mathf.CeilToInt(cx + r), y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float ddx = x + 0.5f - cx, ddy = y + 0.5f - cy;
                    if (ddx * ddx + ddy * ddy <= r * r) Set(x, y, v);
                }
        }

        /// <summary>Arc of a ring from angle a0 to a1 (deg, 0 = up, clockwise).</summary>
        public void Arc(float cx, float cy, float r, float thickness, float a0, float a1, byte v)
        {
            int x0 = Mathf.FloorToInt(cx - r - 1), x1 = Mathf.CeilToInt(cx + r + 1), y0 = Mathf.FloorToInt(cy - r - 1), y1 = Mathf.CeilToInt(cy + r + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float ddx = x + 0.5f - cx, ddy = y + 0.5f - cy, d = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    if (d > r || d < r - thickness) continue;
                    float a = Mathf.Repeat(Mathf.Atan2(ddx, -ddy) * Mathf.Rad2Deg, 360f);
                    if (a >= a0 && a <= a1) Set(x, y, v);
                }
        }

        /// <summary>Draw a 1-bit bitmap given as rows of '1'/'0' (or '#'/'.'), scaled.</summary>
        public void Bitmap(string[] rows, int x0, int y0, int scale, byte v)
        {
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                {
                    char ch = rows[r][c];
                    if (ch == '1' || ch == '#') FillRect(x0 + c * scale, y0 + r * scale, scale, scale, v);
                }
        }

        /// <summary>Text in the 5×7 font (scale 1 = 6 px advance). Returns the width drawn.</summary>
        public int Text(string text, int x, int y, int scale = 1, byte v = 255) => FaceFont.Draw(this, text, x, y, scale, v);

        /// <summary>Dim every odd row (OLED scanline look).</summary>
        public void Scanlines(float factor)
        {
            for (int y = 1; y < Height; y += 2)
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    Pixels[i] = (byte)(Pixels[i] * factor);
                }
        }

        /// <summary>Scale every pixel (brightness).</summary>
        public void Multiply(float k)
        {
            if (k >= 0.999f) return;
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = (byte)(Pixels[i] * k);
        }
    }
}
