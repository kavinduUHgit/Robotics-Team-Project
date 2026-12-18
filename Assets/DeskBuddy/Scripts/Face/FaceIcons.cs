using System.Collections.Generic;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>
    /// 1-bit overlay icons (12×12, drawn programmatically; spec 9.2): hearts, Zzz, sweat, "?", "!", rain cloud, sparkles,
    /// music notes, thermometer, battery levels, mic-off, camera, Wi-Fi off, arrows; plus procedural timer ring and
    /// thinking dots. Sprites in Art/FaceSprites can replace these later with the same names.
    /// </summary>
    public static class FaceIcons
    {
        /// <summary>Icon size (px).</summary>
        public const int Size = 12;

        static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]>
        {
            ["heart"] = new[] { "............", ".###....###.", "#####..#####", "############", "############", "############", ".##########.", "..########..", "...######...", "....####....", ".....##.....", "............" },
            ["zzz"] = new[] { "......######", "..........#.", ".........#..", "........#...", ".......#....", "......######", "####........", "...#........", "..#.........", ".#..........", "####........", "............" },
            ["sweat"] = new[] { ".....#......", ".....#......", "....###.....", "....###.....", "...#####....", "...#####....", "..#######...", "..####.##...", "..####.##...", "...##.##....", "....###.....", "............" },
            ["question"] = new[] { "...######...", "..##....##..", "..##....##..", "........##..", ".......##...", "......##....", ".....##.....", ".....##.....", "............", ".....##.....", ".....##.....", "............" },
            ["exclaim"] = new[] { ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", "............", "............", ".....##.....", ".....##.....", "............" },
            ["rain"] = new[] { "....####....", "..########..", ".##########.", "############", "############", ".##########.", "............", ".#...#...#..", "#...#...#...", "............", "..#...#...#.", ".#...#...#.." },
            ["sparkles"] = new[] { "..#.........", "..#.........", "#####.......", "..#.....#...", "..#.....#...", "......#####.", "........#...", "...#....#...", "...#........", ".#####......", "...#........", "...#........" },
            ["music"] = new[] { "....########", "....########", "....#......#", "....#......#", "....#......#", "....#......#", "....#......#", "..###....###", ".####...####", ".####...####", "..##.....##.", "............" },
            ["thermometer"] = new[] { ".....##.....", "....#..#....", "....#..#....", "....#..#....", "....####....", "....####....", "....####....", "...######...", "..########..", "..########..", "...######...", "....####...." },
            ["mic_off"] = new[] { "#....##.....", ".#..####....", "..#.####....", "...#####....", "....####....", "...#.###.#..", "...##.#..#..", "....###.#...", ".....#..#...", ".....##..#..", "...######.#.", "...........#" },
            ["camera"] = new[] { "............", "...####.....", ".##########.", "#####..#####", "####....####", "###......###", "###......###", "####....####", "#####..#####", ".##########.", "............", "............" },
            ["wifi_off"] = new[] { "#...........", ".#####......", "#..#..###...", ".....#...#..", "..####.#....", ".#.....#....", "....####.#..", "...#.....#..", "......##..#.", ".....####..#", "......##....", "............" },
            ["arrow_up"] = new[] { ".....##.....", "....####....", "...######...", "..########..", ".##########.", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", "............" },
            ["arrow_down"] = new[] { ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".....##.....", ".##########.", "..########..", "...######...", "....####....", ".....##.....", "............" },
            ["arrow_left"] = new[] { "............", "....#.......", "...##.......", "..###.......", ".##########.", "###########.", ".##########.", "..###.......", "...##.......", "....#.......", "............", "............" },
            ["arrow_right"] = new[] { "............", ".......#....", ".......##...", ".......###..", ".##########.", ".###########", ".##########.", ".......###..", ".......##...", ".......#....", "............", "............" },
        };

        /// <summary>All icon names, including the procedural ones.</summary>
        public static IEnumerable<string> Names
        {
            get
            {
                foreach (var k in Icons.Keys) yield return k;
                yield return "battery_0"; yield return "battery_1"; yield return "battery_2"; yield return "battery_3"; yield return "battery_4";
                yield return "timer"; yield return "thinking";
            }
        }

        /// <summary>True if the name is known.</summary>
        public static bool Has(string name) =>
            name != null && (Icons.ContainsKey(name) || name.StartsWith("battery_") || name == "timer" || name == "thinking");

        /// <summary>Draw an icon at (x, y) (top-left), scaled. <paramref name="phase"/> 0..1 animates procedural icons.</summary>
        public static void Draw(FaceCanvas c, string name, int x, int y, int scale = 1, float phase = 0f, byte v = 255)
        {
            if (name == null) return;
            if (Icons.TryGetValue(name, out var rows)) { c.Bitmap(rows, x, y, scale, v); return; }
            if (name.StartsWith("battery_") && int.TryParse(name.Substring(8), out int level)) { Battery(c, x, y, scale, Mathf.Clamp(level, 0, 4), v); return; }
            if (name == "timer") { float h = Size * scale * 0.5f; c.Arc(x + h, y + h, h, 2f * scale, 0f, 360f * Mathf.Clamp01(phase), v); return; }
            if (name == "thinking")
                for (int i = 0; i < 3; i++)
                {
                    bool on = (int)(phase * 3f) % 3 >= i;
                    c.FillCircle(x + (2 + 4 * i) * scale, y + 6 * scale, (on ? 1.6f : 0.8f) * scale, v);
                }
        }

        static void Battery(FaceCanvas c, int x, int y, int s, int level, byte v)
        {
            c.Rect(x, y + 3 * s, 10 * s, 6 * s, v);
            c.FillRect(x + 10 * s, y + 5 * s, s, 2 * s, v);
            for (int i = 0; i < level; i++) c.FillRect(x + (1 + 2 * i) * s + s / 2, y + 4 * s + s / 2, s + s / 2, 3 * s, v);
        }
    }
}
