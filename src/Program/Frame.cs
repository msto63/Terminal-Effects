// ============================================================================
//  Frame.cs  -  The border around the text
//
//  A shader only draws the area of the text. Terminal itself draws the border ("padding") and
//  would leave it black. A background picture gives it the color of the empty screen.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TerminalEffects
{
    /// <summary>Size and color of the border.</summary>
    public static class Frame
    {
        /// <summary>Names of the parameters in the two shaders.</summary>
        public const string CrtMargin = "CRT_MARGIN", LcdMargin = "LCD_MARGIN";
        /// <summary>8 logical pixels.</summary>
        public const double TerminalDefault = 2.1;
        /// <summary>Beginning of the file names of the pictures.</summary>
        private const string Prefix = "frame-";

        /// <summary>Settings of a Terminal profile that make up the border.</summary>
        public static readonly string[] Keys = { "padding", "backgroundImage", "backgroundImageStretchMode", "backgroundImageAlignment", "backgroundImageOpacity" };

        /// <summary>
        /// JSON values of these settings and creates the picture. null = keep the value of the profile.
        /// </summary>
        public static Dictionary<string, string> Values(Look look, Values v)
        {
            double mm = v.Num(look == Look.Lcd ? LcdMargin : CrtMargin);
            string path = ImagePath(look, v);
            if (!File.Exists(path)) CreateImage(look, v, path);
            return new Dictionary<string, string>
            {
                { "padding", look == Look.Crt && Math.Abs(mm - TerminalDefault) < 0.05 ? null
                    : JsonText.Quote(Math.Round(Math.Max(0, mm) * 96 / 25.4, 2).ToString(CultureInfo.InvariantCulture)) },
                { "backgroundImage", JsonText.Quote(path) },
                { "backgroundImageStretchMode", look == Look.Lcd ? "\"none\"" : "\"fill\"" },
                { "backgroundImageAlignment", "\"topLeft\"" },
                { "backgroundImageOpacity", "1.0" },
            };
        }

        /// <summary>True if a background picture was made by this program.</summary>
        public static bool IsOurs(JsonNode image)
        {
            return image.Kind == '"' && image.Text.StartsWith(Path.Combine(Paths.Data, Prefix), StringComparison.OrdinalIgnoreCase);
        }

        // --- Picture of the empty screen ---------------------------------------------------------

        /// <summary>
        /// The name depends on the content, because Terminal only loads a picture again if its name changes.
        /// </summary>
        public static string ImagePath(Look look, Values v)
        {
            string key;
            if (look == Look.Lcd)
            {
                int w, h;
                ImageSize(out w, out h);
                key = string.Join("|", Glass(v), v.Num("LCD_BRIGHTNESS").ToString("F3"), v.Num("LCD_BEZEL").ToString("F3"), w, h);
            }
            else key = Hex.FromRgb(CrtColor(v));
            using (SHA256 sha = SHA256.Create())
                return Path.Combine(Paths.Data, Prefix + look.ToString().ToLowerInvariant() + "-" +
                    BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key)), 0, 6).Replace("-", "").ToLowerInvariant() + ".png");
        }

        /// <summary>Color of the empty LCD. Inverted, it is the color of the dots.</summary>
        private static string Glass(Values v) { return v.Hex(v.Num("LCD_INVERT") > 0.5 ? "LCD_INK" : "LCD_GLASS"); }

        /// <summary>Draws the empty screen and saves it as PNG.</summary>
        private static void CreateImage(Look look, Values v, string path)
        {
            int w = 16, h = 16;
            double[] color = look == Look.Lcd ? Hex.ToRgb(Glass(v)) : CrtColor(v);
            double light = 1, bezel = 0;
            if (look == Look.Lcd)
            {
                // Same formulas as shaders/lcd.hlsl. One pixel of the picture is one logical pixel of the screen.
                ImageSize(out w, out h);
                light = v.Num("LCD_BRIGHTNESS"); bezel = v.Num("LCD_BEZEL");
            }
            var pixels = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                double top = Math.Exp(-(y + 0.5) / 13);
                for (int x = 0; x < w; x++)
                {
                    // Further right the shade of the left edge is no longer visible
                    if (x > 100) { pixels[y * w + x] = pixels[y * w + x - 1]; continue; }
                    double f = (1 - bezel * Math.Min(top + 0.6 * Math.Exp(-(x + 0.5) / 7), 1)) * light;
                    pixels[y * w + x] = Pixel.Pack(color[0] * f, color[1] * f, color[2] * f);
                }
            }
            Directory.CreateDirectory(Paths.Data);
            var encoder = new PngBitmapEncoder { Interlace = PngInterlaceOption.Off };
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, w * 4)));
            // Terminal must never see an incomplete picture
            string temp = path + ".tmp";
            using (FileStream s = File.Create(temp)) encoder.Save(s);
            File.Move(temp, path);
        }

        /// <summary>
        /// Average color that shaders/crt.hlsl gives the empty background near the edge. Scanlines, mask and
        /// noise are averaged between light and color values, because the eye partly still sees the dark lines.
        /// </summary>
        public static double[] CrtColor(Values v)
        {
            // With curvature the shader itself draws a black border around the picture
            if (v.Num("FISHEYE_STRENGTH") > 0 || v.Num("ZOOM") < 1) return new double[3];
            double gray = v.Num("SCREEN_GRAY"), mono = v.Num("MONO_AMOUNT"), mask = v.Num("MASK_STRENGTH"), strength = v.Num("SCANLINE_STRENGTH");
            double[] tint = Hex.ToRgb(v.Hex("MONO_TINT")), color = new double[3];
            // Middle of an edge, 2 % inside the picture
            double vignette = v.Num("VIGNETTE_MIN") + (1 - v.Num("VIGNETTE_MIN")) * Math.Pow(Pixel.Clamp(0.02 * 0.98 * 0.25 * 15), v.Num("VIGNETTE_POWER"));
            const int Steps = 32;
            for (int k = 0; k < 3; k++)
            {
                double c = gray + (gray * tint[k] - gray) * mono, sum = 0;
                for (int i = 0; i < Steps; i++)
                {
                    double scan = Math.Pow(Math.Sin(2 * Math.PI * (i + 0.5) / Steps) * 0.5 + 0.5, 2.2);
                    double line = c * (1 + (scan - 1) * strength) * vignette;
                    for (int j = 0; j < Steps; j++)
                    {
                        double noise = ((j + 0.5) / Steps - 0.5) * v.Num("GRAIN_AMOUNT") * (1 + (tint[k] - 1) * mono);
                        sum += Light((line + noise) * v.Num("BRIGHTNESS")) / 3 + Light((line * (1 - mask) + noise) * v.Num("BRIGHTNESS")) * 2 / 3;
                    }
                }
                color[k] = Math.Pow(sum / Steps / Steps, 1 / Mix);
            }
            return color;
        }

        /// <summary>1 = color values, 2.2 = light.</summary>
        private const double Mix = 1.5;
        /// <summary>Converts a color value for averaging.</summary>
        private static double Light(double value) { return Math.Pow(Pixel.Clamp(value), Mix); }

        /// <summary>Deletes the pictures that belong to previous values.</summary>
        public static void DeleteOldImages()
        {
            DeleteImages(ImagePath(Look.Crt, new CrtEffect().Current), ImagePath(Look.Lcd, new LcdEffect().Current));
        }

        /// <summary>Deletes all pictures except for some.</summary>
        public static void DeleteImages(params string[] except)
        {
            if (!Directory.Exists(Paths.Data)) return;
            foreach (string file in Directory.GetFiles(Paths.Data, Prefix + "*"))
            {
                if (Array.Exists(except, e => string.Equals(file, e, StringComparison.OrdinalIgnoreCase))) continue;
                try { File.Delete(file); }
                catch (IOException) { }                     // Terminal is just reading it; deleted next time
                catch (UnauthorizedAccessException) { }
            }
        }

        // --- Size of the picture: the largest screen, in logical pixels --------------------------

        /// <summary>RECT of the Windows API.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }
        /// <summary>Called by Windows for each screen.</summary>
        private delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref Rect r, IntPtr data);
        /// <summary>Lists the screens.</summary>
        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        /// <summary>Resolution of a screen. 96 dpi are a scale of 100 %.</summary>
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        /// <summary>Size of a picture that covers a window on the largest screen.</summary>
        private static void ImageSize(out int width, out int height)
        {
            double w = 2560, h = 1600;
            MonitorProc proc = delegate (IntPtr monitor, IntPtr dc, ref Rect r, IntPtr data)
            {
                uint x, y;
                if (GetDpiForMonitor(monitor, 0, out x, out y) != 0 || x == 0) x = 96;
                w = Math.Max(w, (r.Right - r.Left) * 96.0 / x);
                h = Math.Max(h, (r.Bottom - r.Top) * 96.0 / x);
                return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            width = (int)Math.Ceiling(Math.Min(w, 7680)); height = (int)Math.Ceiling(Math.Min(h, 4320));
        }
    }
}
