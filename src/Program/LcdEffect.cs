// ============================================================================
//  LcdEffect.cs  -  The LCD effect: its parameters, themes and preview
//
//  The parameters have the names of the constants in shaders/lcd.hlsl. RenderHeader() repeats
//  the formulas of that shader on the CPU, so that the header of the window looks like the
//  Terminal. A change in one of the two files usually needs the same change in the other one.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TerminalEffects
{
    /// <summary>The display of an early portable computer with visible dots.</summary>
    public class LcdEffect : Effect
    {
        /// <inheritdoc/>
        public override string Id { get { return "lcd"; } }
        /// <inheritdoc/>
        public override string Name { get { return "LCD Effect"; } }
        /// <inheritdoc/>
        public override Look Look { get { return Look.Lcd; } }

        /// <inheritdoc/>
        public override IDictionary<string, string> Accents
        {
            get
            {
                return new Dictionary<string, string>
                {
                    { "#3DFF9A", "#BCCBA6" }, { "#1E7A4C", "#5F6B55" }, { "#183A2A", "#343C2F" },
                };
            }
        }

        /// <inheritdoc/>
        public override string SizeParam { get { return "LCD_FONT_SIZE"; } }

        /// <inheritdoc/>
        public override double[] Sizes(Values v, double scale) { return LcdDisplay.Of(v).Sizes(scale); }

        /// <inheritdoc/>
        public override string FontFile(Values v) { return LcdDisplay.Of(v).Font.Replace(" ", "") + "-Regular.ttf"; }

        /// <inheritdoc/>
        public override void Written(Values before, Values now)
        {
            bool font = before.Num("LCD_DISPLAY") != now.Num("LCD_DISPLAY") || before.Num("LCD_FONT_SIZE") != now.Num("LCD_FONT_SIZE");
            if (font || before.Num(Frame.LcdMargin) != now.Num(Frame.LcdMargin) || Frame.ImagePath(Look.Lcd, before) != Frame.ImagePath(Look.Lcd, now)) Profiles.Update(font);
        }

        /// <summary>
        /// Defines the parameters in the order of the page, the two colors and the built-in themes.
        /// </summary>
        public LcdEffect()
        {
            Params.Add(new Param("LCD_DISPLAY", "Device", "Display", 0, LcdDisplay.All.Length - 1, 1, 0, 0, "Kind of device. Sets the font of all profiles with the LCD")
            {
                NoTheme = true, InOwnThemes = true, Choices = LcdDisplay.All.Select(x => x.Name).ToArray(), ChoiceHelp = LcdDisplay.All.Select(x => x.Help).ToArray()
            });
            Params.Add(new Param("LCD_FONT_SIZE", "Device", "Font Size", 6, 48, 0.1, 2, 19.2, "Font size in points of all profiles with the LCD. The sizes above are the sharpest, because each dot covers whole pixels") { NoTheme = true, InOwnThemes = true });
            Params.Add(new Param(Frame.LcdMargin, "Device", "Margin (mm)", 0, 10, 0.1, 1, 4, "Distance of the text from the edges of the display") { NoTheme = true });
            Params.Add(new Param("LCD_INVERT", "Display", "Inverted", 0, 1, 1, 0, 0, "Light text on a dark display. Works with every theme") { NoTheme = true, Choices = new[] { "Off", "On" } });
            Params.Add(new Param("LCD_BRIGHTNESS", "Display", "Brightness", 0.4, 1.5, 0.01, 2, 1.0, "Ambient light falling on the display"));
            Params.Add(new Param("LCD_CONTRAST", "Display", "Contrast", 0.2, 2, 0.01, 2, 1.0, "Like the contrast wheel of the device: below 1 the text fades, above 1 the inactive dots get darker too"));
            Params.Add(new Param("LCD_TEXT_GAIN", "Display", "Gray Text", 1, 6, 0.05, 2, 2.0, "How strong colored or gray text appears. Higher = even pale text becomes fully dark"));
            Params.Add(new Param("LCD_GRID", "Dots", "Inactive Dots", 0, 3, 0.05, 2, 0.8, "Visibility of the inactive dots. 0 = off"));
            Params.Add(new Param("LCD_SHADOW", "Depth", "Shadow", 0, 0.8, 0.01, 2, 0.22, "Shadow that the dark dots cast on the reflector behind the glass"));
            Params.Add(new Param("LCD_SHADOW_OFFSET", "Depth", "Shadow Distance", 0, 5, 0.1, 1, 1.4, "Distance of the shadow in logical pixels. Larger = thicker glass"));
            Params.Add(new Param("LCD_BEZEL", "Depth", "Bezel Shadow", 0, 0.8, 0.01, 2, 0.30, "Shadow of the case at the top and left edge"));
            Params.Add(new Param("LCD_GRAIN", "Depth", "Grain", 0, 0.1, 0.001, 3, 0.012, "Fine, static texture of the reflector"));

            Colors.Add(new ColorParam
            {
                Name = "LCD_GLASS", Label = "Glass Color", After = "LCD_TEXT_GAIN", Default = "#A3AA99",
                Help = "Color of the background. Enter your own color as #RRGGBB.",
                Swatches = new[,] { { "#A3AA99", "Gray-green (Sharp)" }, { "#B4B7B2", "Silver gray" }, { "#9FB23C", "Yellow-green (STN)" }, { "#A8D830", "Green backlight" }, { "#1F4FD8", "Blue backlight" } }
            });
            Colors.Add(new ColorParam
            {
                Name = "LCD_INK", Label = "Dot Color", After = "LCD_TEXT_GAIN", Default = "#26283C",
                Help = "Color of the active dots. Enter your own color as #RRGGBB.",
                Swatches = new[,] { { "#26283C", "Blue-black (Sharp)" }, { "#17181A", "Black" }, { "#1E3A1E", "Dark green" }, { "#2A2F8F", "Blue (STN)" }, { "#F2F6FF", "White" } }
            });

            Values d = Defaults;
            AddTheme("Sharp PC-1401", d.With());
            AddTheme("Silver Gray", d.With("LCD_GLASS", "#B4B7B2", "LCD_INK", "#17181A", "LCD_GRID", 0.5, "LCD_SHADOW", 0.28));
            AddTheme("Yellow-Green", d.With("LCD_GLASS", "#9FB23C", "LCD_INK", "#1E3A1E", "LCD_GRID", 0.9, "LCD_SHADOW", 0.30, "LCD_SHADOW_OFFSET", 1.8));
            AddTheme("Green Backlight", d.With("LCD_GLASS", "#A8D830", "LCD_INK", "#16240C", "LCD_GRID", 1.0, "LCD_SHADOW", 0.10, "LCD_BEZEL", 0.15, "LCD_GRAIN", 0.004));
            AddTheme("Blue Backlight", d.With("LCD_GLASS", "#1F4FD8", "LCD_INK", "#F2F6FF", "LCD_GRID", 1.5, "LCD_SHADOW", 0, "LCD_BEZEL", 0.20, "LCD_GRAIN", 0.004));
        }

        // --- Header: same formulas as shaders/lcd.hlsl -------------------------------------------

        /// <inheritdoc/>
        public override int[] RenderHeader(Values v, string[] lines, int w, int h, double scale)
        {
            LcdDisplay display = LcdDisplay.Of(v);
            var text = new DotText(lines, w, h, scale, display);
            double[] glass = Hex.ToRgb(v.Hex("LCD_GLASS")), ink = Hex.ToRgb(v.Hex("LCD_INK")), unlit = { 0.910, 0.960, 1.030 };
            bool invert = v.Num("LCD_INVERT") > 0.5;
            if (invert) { double[] swap = glass; glass = ink; ink = swap; }
            double contrast = v.Num("LCD_CONTRAST"), lit = Math.Min(contrast, 1), over = Pixel.Clamp(contrast - 1) * 0.5;
            double grid = v.Num("LCD_GRID"), shadow = invert ? 0 : v.Num("LCD_SHADOW") * lit, bezel = v.Num("LCD_BEZEL");
            double light = v.Num("LCD_BRIGHTNESS"), grain = v.Num("LCD_GRAIN");
            // The dots are larger than in the Terminal, so is the shadow
            double zoom = text.PitchX / display.Pitch, off = v.Num("LCD_SHADOW_OFFSET") * zoom, step = Math.Max(0.5 * zoom, 1);

            // 1. Which dots are lit
            var dots = new byte[w * h];
            Parallel.For(0, h, y => { int row; for (int x = 0; x < w; x++) dots[y * w + x] = (byte)text.At(x, y, true, out row); });

            var pixels = new int[w * h];
            Parallel.For(0, h, y =>
            {
                var c = new double[3];
                for (int x = 0; x < w; x++)
                {
                    // 2. How much of the shadow of the lit dots falls on this point
                    int dot = dots[y * w + x];
                    double s = 0;
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            int sx = (int)(x + 0.5 - off + i * step), sy = (int)(y + 0.5 - off + j * step);
                            if (sx >= 0 && sy >= 0 && sx < w && sy < h && dots[sy * w + sx] == 2) s++;
                        }
                    // 3. Shade of the bezel and grain
                    double edge = Math.Exp(-(y + 0.5) / (scale * 13)) + 0.6 * Math.Exp(-(x + 0.5) / (scale * 7));
                    double f = (1 - bezel * Math.Min(edge, 1)) * light, n = (Pixel.Noise(x, y) - 0.5) * grain;
                    for (int k = 0; k < 3; k++)
                    {
                        // 4. Glass, unlit dot, shadow and lit dot on top of each other
                        double a = glass[k];
                        if (dot > 0) { a += grid * (invert ? (ink[k] - a) * 0.1 : a * (unlit[k] - 1)); a += (ink[k] - a) * over; }
                        a *= 1 - shadow * s / 9;
                        if (dot == 2) a += (ink[k] - a) * lit;
                        c[k] = a * f + n;
                    }
                    pixels[y * w + x] = Pixel.Pack(c[0], c[1], c[2]);
                }
            });
            return pixels;
        }
    }
}
