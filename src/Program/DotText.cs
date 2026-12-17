// ============================================================================
//  DotText.cs  -  Text made of dots, and functions for pixels
//
//  Lays out text like the character cells of the Terminal. The dots of the characters come
//  from the text files in fonts/, which tools/build-*-fonts.py export from the fonts.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TerminalEffects
{
    /// <summary>A few lines of text as dots, for the header of the window.</summary>
    public class DotText
    {
        /// <summary>Characters of the fonts that were already read, by file name.</summary>
        private static readonly Dictionary<string, Dictionary<char, string[]>> loaded = new Dictionary<string, Dictionary<char, string[]>>();

        /// <summary>Size of the picture, distance of two dots and size of a character cell, all in pixels.</summary>
        public readonly int Width, Height, PitchX, PitchY, CellW, CellH;
        /// <summary>
        /// Gaps between the dots and position of the text in pixels; characters per line, lines, and dots per
        /// character without gaps.
        /// </summary>
        private readonly int gapX, gapY, left, top, cols, rows, dotsX, dotsY;
        /// <summary>One large grid without gaps between the characters.</summary>
        private readonly bool grid;
        /// <summary>Rows of dots per character, "#" = lit.</summary>
        private readonly Dictionary<char, string[]> glyphs;
        /// <summary>The text.</summary>
        private readonly string[] lines;

        /// <summary>
        /// Places the text in a picture. Without a display it uses the dots of the pocket computer.
        /// </summary>
        public DotText(string[] lines, int width, int height, double scale, DotFont display = null)
        {
            if (display == null) display = LcdDisplay.All[0];
            lock (loaded) if (!loaded.TryGetValue(display.Glyphs, out glyphs)) loaded[display.Glyphs] = glyphs = Load(display.Glyphs + ".txt");
            grid = display != LcdDisplay.All[0];
            dotsX = grid ? display.Cols : 5; dotsY = grid ? display.Rows : 7;
            this.lines = lines;
            Width = width; Height = height;
            PitchX = Math.Max(2, (int)Math.Round(display.HeaderPitch * scale));
            PitchY = Math.Max(3, (int)Math.Round(display.HeaderPitch * display.Aspect * scale));
            gapX = Math.Max(1, (int)Math.Round(PitchX * 0.2));
            gapY = Math.Max(1, (int)Math.Round(PitchY * 0.2 / display.Aspect));
            CellW = display.Cols * PitchX; CellH = display.Rows * PitchY;
            int margin = (int)Math.Round(16 * scale);
            cols = Math.Max(1, (width - 2 * margin) / CellW);
            rows = Math.Max(1, height / CellH);
            left = margin;
            // As many lines as the display has, the text is in the middle
            if (grid) rows = Math.Max(1, Math.Min(rows, lines.Length));
            top = (height - rows * CellH + (grid ? 0 : PitchY)) / 2;
        }

        /// <summary>
        /// Reads a file with lines such as "0041 .##. #..# ...": code of the character, then its rows.
        /// </summary>
        private static Dictionary<char, string[]> Load(string file)
        {
            var d = new Dictionary<char, string[]>();
            foreach (string line in Paths.ResourceText(file).Split('\n'))
            {
                string[] f = line.Trim().Split(' ');
                if (f.Length > 1)
                    d[(char)int.Parse(f[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = f.Skip(1).ToArray();
            }
            return d;
        }

        /// <summary>Upper edge of the text in pixels.</summary>
        public int Top { get { return top; } }

        /// <summary>0 = between the dots, 1 = unlit dot, 2 = lit dot. row returns the text line.</summary>
        public int At(int x, int y, bool gaps, out int row)
        {
            row = -1;
            int cx = x - left, cy = y - top;
            // Around the text the grid continues with unlit dots
            if (grid && (cx < 0 || cy < 0 || cx >= cols * CellW || cy >= rows * CellH))
                return (cx % PitchX + PitchX) % PitchX >= PitchX - gapX || (cy % PitchY + PitchY) % PitchY >= PitchY - gapY ? 0 : 1;
            if (cx < 0 || cy < 0) return 0;
            int col = cx / CellW;
            row = cy / CellH;
            if (col >= cols || row >= rows) return 0;
            cx %= CellW; cy %= CellH;
            int dx = cx / PitchX, dy = cy / PitchY;
            if (dx >= dotsX || dy >= dotsY) return 0;
            if (gaps && (cx % PitchX >= PitchX - gapX || cy % PitchY >= PitchY - gapY)) return 0;
            string t = row < lines.Length ? lines[row] : "";
            string[] g;
            if (col < t.Length && glyphs.TryGetValue(t[col], out g) && g[dy][dx] == '#') return 2;
            return 1;
        }
    }

    /// <summary>Small functions that HLSL has and C# does not.</summary>
    public static class Pixel
    {
        /// <summary>Limits a value to 0..1, like saturate().</summary>
        public static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        /// <summary>The part after the decimal point, like frac().</summary>
        public static double Frac(double v) { return v - Math.Floor(v); }

        /// <summary>Interleaved gradient noise 0..1. Always the same for the same pixel.</summary>
        public static double Noise(int x, int y)
        {
            return Frac(52.9829189 * Frac(x * 0.06711056 + y * 0.00583715));
        }

        /// <summary>Color as a BGRA pixel. Values outside of 0..1 are cut off.</summary>
        public static int Pack(double r, double g, double b)
        {
            return unchecked((int)0xFF000000) | (int)(Clamp(r) * 255 + 0.5) << 16 | (int)(Clamp(g) * 255 + 0.5) << 8 | (int)(Clamp(b) * 255 + 0.5);
        }
    }
}
