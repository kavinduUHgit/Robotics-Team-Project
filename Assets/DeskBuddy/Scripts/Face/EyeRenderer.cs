using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// Draws an <see cref="EyePose"/> into a <see cref="FaceCanvas"/>: rounded eyes cut by lids (straight upper lid with an
    /// angle, straight lower lid, elliptic "happy" arc), optional pupils, squash, slant, whole-face tilt; heart and cross
    /// shapes. Per-pixel tests over each eye's bounding box only: well under 0.3 ms per frame.
    /// </summary>
    public static class EyeRenderer
    {
        /// <summary>Extra openness factors applied at draw time (blink, talking).</summary>
        public struct Modifiers
        {
            /// <summary>0 = open, 1 = closed.</summary>
            public float Blink;
            /// <summary>Vertical squash from talking (fraction, e.g. 0.04).</summary>
            public float TalkSquash;
            /// <summary>Gaze shift (px).</summary>
            public Vector2 Gaze;
        }

        /// <summary>Draw both eyes.</summary>
        public static void Draw(FaceCanvas c, in EyePose p, in Modifiers m)
        {
            float cx = c.Width * 0.5f, cy = c.Height * 0.5f + p.rise;
            float tilt = p.tilt * Mathf.Deg2Rad;
            float half = p.spacing * 0.5f;
            // Whole-face tilt: the eyes move on a line through the face centre.
            var lc = new Vector2(cx - half * Mathf.Cos(tilt), cy - half * Mathf.Sin(tilt)) + m.Gaze;
            var rc = new Vector2(cx + half * Mathf.Cos(tilt), cy + half * Mathf.Sin(tilt)) + m.Gaze;
            DrawEye(c, p.left, lc + p.left.offset, +1f, p.shape, p.tilt, m);
            DrawEye(c, p.right, rc + p.right.offset, -1f, p.shape, p.tilt, m);
            if (p.scanline > 0.01f) c.Scanlines(1f - 0.35f * p.scanline);
        }

        static void DrawEye(FaceCanvas c, in EyeParams e, Vector2 centre, float side, EyeShape shape, float faceTilt, in Modifiers m)
        {
            byte level = (byte)(255f * Mathf.Clamp01(e.brightness));
            float w = Mathf.Max(2f, e.width);
            float open = Mathf.Clamp01(1f - m.Blink);
            float h = Mathf.Max(1f, e.height * Mathf.Max(0.05f, e.squash) * (1f - m.TalkSquash));
            if (shape == EyeShape.Closed || open < 0.08f)
            {
                // Closed: a short curved line where the lids meet.
                int y = Mathf.RoundToInt(centre.y + h * 0.25f);
                for (int x = Mathf.RoundToInt(centre.x - w * 0.5f); x <= Mathf.RoundToInt(centre.x + w * 0.5f); x++)
                {
                    float u = (x - centre.x) / (w * 0.5f);
                    int yy = y - Mathf.RoundToInt(2f * (1f - u * u));
                    c.Set(x, yy, level); c.Set(x, yy + 1, level);
                }
                return;
            }
            if (shape == EyeShape.Heart) { Heart(c, centre, w * 0.55f, level); return; }
            if (shape == EyeShape.Cross) { Cross(c, centre, w * 0.4f, level); return; }

            h *= open;
            float r = Mathf.Min(e.radius, Mathf.Min(w, h) * 0.5f);
            float rot = (e.slant * side + faceTilt) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rot), sin = Mathf.Sin(rot);
            float lidTan = Mathf.Tan(e.lidAngle * Mathf.Deg2Rad) * side;
            float top = -h * 0.5f, bottom = h * 0.5f;
            float lidY = top + h * Mathf.Clamp01(e.upperLid);
            float lowY = bottom - h * Mathf.Clamp01(e.lowerLid);
            float ext = Mathf.Max(w, h) * 0.75f + 2f;
            int x0 = Mathf.FloorToInt(centre.x - ext), x1 = Mathf.CeilToInt(centre.x + ext);
            int y0 = Mathf.FloorToInt(centre.y - ext), y1 = Mathf.CeilToInt(centre.y + ext);
            float hw = w * 0.5f, hh = h * 0.5f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    // Into the eye's own frame (un-rotate).
                    float px = x + 0.5f - centre.x, py = y + 0.5f - centre.y;
                    float lx = px * cos + py * sin, ly = -px * sin + py * cos;
                    if (lx < -hw || lx > hw || ly < -hh || ly > hh) continue;
                    float qx = Mathf.Max(Mathf.Abs(lx) - (hw - r), 0f), qy = Mathf.Max(Mathf.Abs(ly) - (hh - r), 0f);
                    if (qx * qx + qy * qy > r * r) continue;
                    if (ly < lidY + lidTan * lx) continue;          // upper lid
                    if (ly > lowY) continue;                        // lower lid
                    if (e.arc > 0.01f)
                    {
                        // Happy arc: cut an ellipse from below, leaving a ^ shape.
                        float ax = lx / (hw * 1.15f), ay = (ly - hh * (1.4f - e.arc)) / (hh * 1.1f);
                        if (ax * ax + ay * ay < 1f) continue;
                    }
                    if (e.pupilRadius > 0.5f)
                    {
                        float dx = lx - e.pupil.x, dy = ly - e.pupil.y;
                        if (dx * dx + dy * dy < e.pupilRadius * e.pupilRadius) continue;
                    }
                    c.Set(x, y, level);
                }
        }

        static void Heart(FaceCanvas c, Vector2 centre, float s, byte v)
        {
            int x0 = Mathf.FloorToInt(centre.x - s * 1.3f), x1 = Mathf.CeilToInt(centre.x + s * 1.3f);
            int y0 = Mathf.FloorToInt(centre.y - s * 1.3f), y1 = Mathf.CeilToInt(centre.y + s * 1.3f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x + 0.5f - centre.x) / s, w = -(y + 0.5f - centre.y) / s + 0.2f;
                    float a = u * u + w * w - 1f;
                    if (a * a * a - u * u * w * w * w <= 0f) c.Set(x, y, v);
                }
        }

        static void Cross(FaceCanvas c, Vector2 centre, float s, byte v)
        {
            int x0 = Mathf.RoundToInt(centre.x - s), x1 = Mathf.RoundToInt(centre.x + s);
            int y0 = Mathf.RoundToInt(centre.y - s), y1 = Mathf.RoundToInt(centre.y + s);
            c.Line(x0, y0, x1, y1, v, 3);
            c.Line(x0, y1, x1, y0, v, 3);
        }
    }
}
