// ============================================================================
//  CrtEffect.cs  -  The CRT effect: its parameters, themes and preview
//
//  The parameters have the names of the constants in shaders/crt.hlsl. RenderHeader() repeats
//  the formulas of that shader on the CPU, so that the header of the window looks like the
//  Terminal. A change in one of the two files usually needs the same change in the other one.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace TerminalEffects
{
    /// <summary>The tube monitor with scanlines, glow, curvature and interference.</summary>
    public class CrtEffect : Effect
    {
        /// <inheritdoc/>
        public override string Id { get { return "crt"; } }
        /// <inheritdoc/>
        public override string Name { get { return "CRT Effect"; } }
        /// <inheritdoc/>
        public override Look Look { get { return Look.Crt; } }
        /// <inheritdoc/>
        public override IDictionary<string, string> Accents { get { return new Dictionary<string, string>(); } }

        /// <inheritdoc/>
        public override string FontParam { get { return CrtFont.Face; } }
        /// <inheritdoc/>
        public override string SizeParam { get { return CrtFont.Size; } }

        /// <inheritdoc/>
        public override double[] Sizes(Values v, double scale) { return DosFont.Of(v) == null ? new double[0] : DosFont.Sizes(scale); }

        /// <inheritdoc/>
        public override string FontFile(Values v)
        {
            DosFont dos = DosFont.Of(v);
            return dos == null ? null : dos.File;
        }

        /// <inheritdoc/>
        public override void Written(Values before, Values now)
        {
            if (before.Num(Frame.CrtMargin) != now.Num(Frame.CrtMargin) || Frame.ImagePath(Look.Crt, before) != Frame.ImagePath(Look.Crt, now) ||
                before.Text(CrtFont.Face) != now.Text(CrtFont.Face) || before.Num(CrtFont.Size) != now.Num(CrtFont.Size)) Profiles.Update(false);
        }

        /// <summary>The shader needs the height of a line of text for aligned scanlines.</summary>
        public override string Apply(string text, Values values)
        {
            text = base.Apply(text, values);
            if (!values.ContainsKey(CrtFont.Face)) return text;
            return Replace(text, Declaration("LINE_HEIGHT", false), CrtFont.LineHeight(values.Text(CrtFont.Face)).ToString("F4", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// True if the scanlines follow the lines of text: switched on, and font and size are known.
        /// </summary>
        private static bool Aligned(Values v)
        {
            return v.Num("SCANLINE_ALIGN") > 0.5 && v.Num(CrtFont.Size) > 0 && CrtFont.LineHeight(v.Text(CrtFont.Face)) > 0;
        }

        /// <inheritdoc/>
        public override string Hint(Values v)
        {
            return v.Num("SCANLINE_ALIGN") > 0.5 && !Aligned(v) ? "To align the scanlines, choose a font and a font size above" : null;
        }

        /// <summary>
        /// Defines the parameters in the order of the page, the phosphor color and the built-in themes.
        /// </summary>
        public CrtEffect()
        {
            Params.Add(new Param(CrtFont.Size, "Font", "Font Size", 0, 48, 0.1, 2, 0, "Font size in points of all profiles with the CRT. All the way to the left, each profile keeps its own size")
            {
                NoTheme = true, InOwnThemes = true, Zero = "Profile", Least = 6
            });
            Params.Add(new Param("FISHEYE_STRENGTH", "Geometry", "Curvature", 0, 0.6, 0.01, 2, 0.06, "Spherical curvature of the screen. 0 = flat, ~0.5 = strong bulge"));
            Params.Add(new Param("ZOOM", "Geometry", "Zoom", 0.8, 1.0, 0.01, 2, 1.00, "Shrinks the picture so that the curvature does not cut off the edges"));
            Params.Add(new Param(Frame.CrtMargin, "Geometry", "Margin (mm)", 0, 10, 0.1, 1, Frame.TerminalDefault,
                "Border between the picture and the edge of the window, in the color of the background. 2.1 is the default of Terminal and keeps the padding of your profiles") { NoTheme = true });
            Params.Add(new Param("SCANLINE_STRENGTH", "Scanlines", "Intensity", 0, 1, 0.01, 2, 0.80, "How dark the gaps between the scanlines are"));
            Params.Add(new Param("SCANLINE_DENSITY", "Scanlines", "Density", 0.1, 2, 0.01, 2, 1.0, "Lower = thicker, more visible lines"));
            Params.Add(new Param("SCANLINE_DRIFT", "Scanlines", "Drift", 0, 0.2, 0.005, 3, 0.02, "Lets the moiré rings move slowly (“breathe”). 0 = static"));
            Params.Add(new Param("SCANLINE_DRIFT_SPEED", "Scanlines", "Drift Speed", 0, 1, 0.01, 2, 0.04, "Speed of the breathing. Lower = slower"));
            Params.Add(new Param("SCANLINE_FADE", "Scanlines", "Fade on Text", 0, 1, 0.01, 2, 0, "Makes the gaps weaker on bright text, so it stays bright and readable. 0 = the same everywhere") { AddedLater = true });
            Params.Add(new Param("SCANLINE_ALIGN", "Scanlines", "Align to Text", 0, 1, 1, 0, 0, "The scanlines cross all lines of text at the same places. Needs a font and a font size chosen above. Switches the drift off")
            {
                NoTheme = true, InOwnThemes = true, Choices = new[] { "Off", "On" }
            });
            Params.Add(new Param("SATURATION", "Color", "Saturation", 0, 6, 0.05, 2, 1.65, "1 = unchanged, >1 = stronger colors"));
            Params.Add(new Param("MASK_STRENGTH", "Color", "RGB Mask", 0, 1, 0.01, 2, 0.28, "Strength of the vertical RGB stripes (aperture grille)"));
            Params.Add(new Param("CHROMA_OFFSET", "Color", "Color Fringe", 0, 0.01, 0.0001, 4, 0.0018, "Chromatic aberration: R/G/B slightly shifted against each other"));
            Params.Add(new Param("MONO_AMOUNT", "Monochrome", "Monochrome", 0, 1, 0.01, 2, 0.00, "0 = full color, 1 = single-color phosphor screen"));
            Params.Add(new Param("BLUR_AMOUNT", "Sharpness & Glow", "Blur", 0, 1, 0.01, 2, 0.50, "0 = sharp, 1 = completely blurred"));
            Params.Add(new Param("BLUR_RADIUS", "Sharpness & Glow", "Blur Radius", 0, 4, 0.1, 1, 1.1, "Radius of the blur in pixels"));
            Params.Add(new Param("BLOOM_AMOUNT", "Sharpness & Glow", "Bloom", 0, 3, 0.01, 2, 0.45, "Strength of the glow: bright characters shine into their surroundings in their own color"));
            Params.Add(new Param("BLOOM_RADIUS", "Sharpness & Glow", "Bloom Radius", 0.5, 20, 0.5, 1, 6.0, "How far the glow reaches (logical pixels, multiplied by the display scaling)"));
            Params.Add(new Param("BLOOM_THRESHOLD", "Sharpness & Glow", "Bloom Threshold", 0, 1, 0.01, 2, 0.30, "Brightness from which a pixel glows. 0 = everything, higher = only bright characters"));
            Params.Add(new Param("BLOOM_BALANCE", "Sharpness & Glow", "Bloom Balance", 0, 1, 0.01, 2, 0.50, "Evens out the glow of thin and bold characters. 0 = physical (bold glows much more), 1 = almost equal"));
            Params.Add(new Param("BRIGHTNESS", "Brightness", "Brightness", 0.5, 2.5, 0.01, 2, 1.32, "Overall brightness (makes up for the losses of the other effects)"));
            Params.Add(new Param("SCREEN_GRAY", "Brightness", "Black Level", 0, 0.3, 0.01, 2, 0.05, "0 = deep black background, higher = grayer"));
            Params.Add(new Param("VIGNETTE_POWER", "Brightness", "Vignette", 0, 1, 0.01, 2, 0.22, "How much the edges are darkened"));
            Params.Add(new Param("VIGNETTE_MIN", "Brightness", "Vignette Minimum", 0, 1, 0.01, 2, 0.70, "Minimum brightness at the edges (higher = easier to read)"));
            Params.Add(new Param("FLICKER_AMOUNT", "Interference", "Flicker", 0, 0.3, 0.01, 2, 0.03, "Brightness flicker as with unstable voltage"));
            Params.Add(new Param("GRAIN_AMOUNT", "Interference", "Noise", 0, 0.4, 0.01, 2, 0.06, "Film grain / picture noise"));
            Params.Add(new Param("GLOW_LINE", "Interference", "Glow Line", 0, 1, 0.01, 2, 0, "Bright line that moves down the screen again and again") { AddedLater = true });
            Params.Add(new Param("JITTER", "Interference", "Jitter", 0, 1, 0.01, 2, 0, "The lines of the picture tremble to the left and right") { AddedLater = true });
            Params.Add(new Param("SYNC_LOSS", "Interference", "Sync Loss", 0, 1, 0.01, 2, 0, "Now and then the picture is distorted sideways, as with a bad signal. Higher = stronger and more often") { AddedLater = true });

            Colors.Add(new ColorParam
            {
                Name = "MONO_TINT", Label = "Phosphor Color", After = "MONO_AMOUNT", Enable = "MONO_AMOUNT", Default = "#33FF66",
                Help = "Color of the phosphor in monochrome mode. Enter your own color as #RRGGBB.",
                Swatches = new[,] { { "#33FF66", "Green (P1)" }, { "#FFB000", "Amber (P3)" }, { "#FF7A1A", "Orange" }, { "#E6EEFF", "White (P4)" }, { "#66E0FF", "Cyan" } }
            });

            AddTheme("Original", Defaults);
            AddTheme("Subtle", Preset(0.02, 1.00, 0.35, 1.0, 0, 0.04, 1.15, 0.12, 0.0006, 0, 0.20, 1.0, 0.35, 4, 0.45, 0.40, 1.12, 0.02, 0.15, 0.85, 0, 0.02));
            Values retro = Preset(0.18, 0.95, 0.90, 0.6, 0.03, 0.06, 1.90, 0.40, 0.0040, 0, 0.65, 1.4, 1.00, 8, 0.25, 0.50, 1.50, 0.07, 0.35, 0.55, 0.06, 0.12);
            AddTheme("Retro", new Values(retro));
            Values mono = Preset(0.08, 0.98, 0.75, 0.5, 0.01, 0.04, 1.0, 0.10, 0, 1, 0.55, 1.2, 1.20, 7, 0.20, 0.60, 1.45, 0.04, 0.30, 0.60, 0.03, 0.05);
            AddTheme("Green Monitor", mono.With("MONO_TINT", "#33FF66"));
            AddTheme("Amber Monitor", mono.With("MONO_TINT", "#FFB000", "BRIGHTNESS", 1.55));
            AddTheme("Bad Signal", retro.With("GLOW_LINE", 0.5, "JITTER", 0.3, "SYNC_LOSS", 0.4, "GRAIN_AMOUNT", 0.16));
        }

        /// <summary>
        /// Values in the order of Params, without those that are not part of themes. Those that were added later
        /// get the default.
        /// </summary>
        private Values Preset(params double[] values)
        {
            var v = new Values();
            int i = 0;
            foreach (Param p in Params.Where(p => !p.NoTheme)) v[p.Name] = p.AddedLater ? p.Default : values[i++];
            return v;
        }

        // --- Header: same formulas as shaders/crt.hlsl (one moment of the animations) ------------

        /// <inheritdoc/>
        public override int[] RenderHeader(Values v, string[] lines, int w, int h, double scale)
        {
            // What the Terminal would draw: light gray text, second line in yellow
            DosFont dos = DosFont.Of(v);
            string font = v.Text(CrtFont.Face);
            var text = new DotText(lines, w, h, scale, dos);
            byte[] cover = dos == null && font.Length > 0 ? CrtFont.Mask(font, lines, w, h, scale) : null;
            var src = new float[w * h * 3];
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int row, o = (y * w + x) * 3;
                    float lit = text.At(x, y, false, out row) == 2 ? 1 : 0;
                    if (cover != null) { lit = cover[y * w + x] / 255f; row = y * lines.Length / h; }
                    src[o] = 0.047f + lit * (row == 1 ? 0.929f : 0.853f);
                    src[o + 1] = 0.047f + lit * (row == 1 ? 0.898f : 0.853f);
                    src[o + 2] = 0.047f + lit * (row == 1 ? 0.600f : 0.853f);
                }
            });

            // The values once for all pixels
            double fisheye = v.Num("FISHEYE_STRENGTH"), zoom = v.Num("ZOOM"), chroma = v.Num("CHROMA_OFFSET");
            double blurAmount = v.Num("BLUR_AMOUNT"), blurRadius = v.Num("BLUR_RADIUS");
            double bloom = v.Num("BLOOM_AMOUNT"), radius = v.Num("BLOOM_RADIUS") * scale, threshold = v.Num("BLOOM_THRESHOLD"), balance = v.Num("BLOOM_BALANCE");
            double saturation = v.Num("SATURATION"), gray = v.Num("SCREEN_GRAY"), mono = v.Num("MONO_AMOUNT");
            double scanStrength = v.Num("SCANLINE_STRENGTH"), density = v.Num("SCANLINE_DENSITY"), mask = 1 - v.Num("MASK_STRENGTH");
            double vigPower = v.Num("VIGNETTE_POWER"), vigMin = v.Num("VIGNETTE_MIN"), grain = v.Num("GRAIN_AMOUNT"), brightness = v.Num("BRIGHTNESS");
            double fade = v.Num("SCANLINE_FADE"), scanTop = 0;
            if (Aligned(v))
            {
                // The lines of text in the header have another height than those in Terminal
                double cell = cover != null ? (h - 16 * scale) / lines.Length : text.CellH;
                scanTop = cover != null ? 8 * scale : text.Top;
                density = 2 * Math.Max(Math.Floor(cell * density / 2 + 0.5), 1) / cell;
            }
            double glowLine = v.Num("GLOW_LINE"), jitter = v.Num("JITTER"), syncLoss = v.Num("SYNC_LOSS");
            double[] tint = Hex.ToRgb(v.Hex("MONO_TINT"));
            double knee = Math.Max(1 - threshold, 0.001), core = Math.Min(1.5 * scale, 0.5 * radius), gamma = 1 - 0.6 * balance;

            var pixels = new int[w * h];
            Parallel.For(0, h, y =>
            {
                var c = new double[3];
                var t = new double[3];
                for (int x = 0; x < w; x++)
                {
                    // 1. Curvature: where on the flat picture this point of the tube is
                    double cx = ((x + 0.5) / w * 2 - 1) / zoom, cy = ((y + 0.5) / h * 2 - 1) / zoom, bulge = 1 + fisheye * (cx * cx + cy * cy);
                    double u = cx * bulge * 0.5 + 0.5, q = cy * bulge * 0.5 + 0.5;
                    if (u < 0 || u > 1 || q < 0 || q > 1) { pixels[y * w + x] = Pixel.Pack(0, 0, 0); continue; }
                    double px = u * w, py = q * h;
                    // Sync loss and jitter move the lines sideways
                    px += (0.6 * Math.Sin(q * 9 + 2) + 0.4 * Math.Sin(q * 37)) * syncLoss * 0.03 * w;
                    px += (Pixel.Noise((int)(py / (2 * scale)), 2) - 0.5) * jitter * 4 * scale;

                    // 2. Color fringe: red and blue come from slightly different places
                    double ox = (u - 0.5) * chroma * w, oy = (q - 0.5) * chroma * h;
                    c[0] = Sample(src, w, h, px + ox, py + oy, 0);
                    c[1] = Sample(src, w, h, px, py, 1);
                    c[2] = Sample(src, w, h, px - ox, py - oy, 2);

                    // 3. Blur: average of the 3x3 neighbors
                    if (blurAmount > 0)
                        for (int k = 0; k < 3; k++)
                        {
                            double s = 0;
                            for (int j = -1; j <= 1; j++)
                                for (int i = -1; i <= 1; i++) s += Sample(src, w, h, px + i * blurRadius, py + j * blurRadius, k);
                            c[k] += (s / 9 - c[k]) * blurAmount;
                        }

                    // 4. Saturation
                    double luma = Luma(c);
                    for (int k = 0; k < 3; k++) c[k] = luma + (c[k] - luma) * saturation;

                    // 5. Bloom with half the samples of the shader, which is enough for the header
                    if (bloom > 0)
                    {
                        double rot = 2 * Math.PI * Pixel.Noise(x, y), sum = 0;
                        t[0] = t[1] = t[2] = 0;
                        for (int i = 0; i < 24; i++)
                        {
                            double d = (i + 0.5) / 24, a = i * 2.39996323 + rot, r = Math.Sqrt(d) * radius, weight = Math.Exp(-3 * d);
                            Glow(src, w, h, px + Math.Cos(a) * r, py + Math.Sin(a) * r, weight, threshold, knee, t);
                            sum += weight;
                        }
                        for (int i = 0; i < 8; i++)
                        {
                            double a = (i + 0.5) * Math.PI / 4 + rot;
                            Glow(src, w, h, px + Math.Cos(a) * core, py + Math.Sin(a) * core, 0.6, threshold, knee, t);
                            sum += 0.6;
                        }
                        double l = Math.Max(t[0], Math.Max(t[1], t[2])) / sum;
                        if (l > 1e-5)
                        {
                            // The saturation only changes the color of the halo, not its brightness
                            double f = 0.2 * Math.Pow(l / 0.2, gamma) / l / sum * bloom * 2, haloLuma = Luma(t), top = 1e-9;
                            for (int k = 0; k < 3; k++) top = Math.Max(top, haloLuma + (t[k] - haloLuma) * saturation);
                            double limit = Math.Min(1, l * sum / top);
                            for (int k = 0; k < 3; k++)
                            {
                                double vivid = Math.Max(haloLuma + (t[k] - haloLuma) * saturation, 0) * limit;
                                c[k] += (vivid + (t[k] - vivid) * mono) * f;
                            }
                        }
                    }

                    // 5a. Glow line
                    if (glowLine > 0)
                    {
                        double d = Pixel.Frac(0.55 - q * 0.8), band = Pixel.Clamp(1 - d * 4);
                        band = (band * band + Pixel.Clamp((d - 0.985) / 0.015)) * glowLine;
                        for (int k = 0; k < 3; k++) c[k] = c[k] * (1 + 0.6 * band) + 0.08 * band;
                    }

                    // 5b. Black level
                    for (int k = 0; k < 3; k++) c[k] = gray + c[k] * (1 - gray);
                    luma = Luma(c);

                    // 6. Scanlines
                    double spot = fade * Pixel.Clamp(luma), scan = Math.Sin((q * h - scanTop) * density * Math.PI) * 0.5 + 0.5;
                    scan = Math.Pow(Pixel.Clamp(1 - (1 - scan) * (1 - 0.4 * spot)), 2.2 - 1.2 * spot);
                    double light = 1 + (scan - 1) * scanStrength;
                    // 8. Vignette
                    double vig = Math.Pow(Pixel.Clamp(u * (1 - q) * q * (1 - u) * 15), vigPower);
                    light *= vigMin + (1 - vigMin) * vig;
                    // 5c, 7, 10 and 11: monochrome, RGB mask, noise and brightness
                    double n = Pixel.Frac(Math.Sin(u * 12.9898 + q * 78.233) * 43758.5453) - 0.5;
                    for (int k = 0; k < 3; k++)
                    {
                        double a = c[k] + (luma * tint[k] - c[k]) * mono;
                        a *= light * (x % 3 == k ? 1 : mask);
                        c[k] = (a + n * grain * (1 + (tint[k] - 1) * mono)) * brightness;
                    }
                    pixels[y * w + x] = Pixel.Pack(c[0], c[1], c[2]);
                }
            });
            return pixels;
        }

        /// <summary>Brightness of a color as the eye sees it.</summary>
        private static double Luma(double[] c) { return c[0] * 0.299 + c[1] * 0.587 + c[2] * 0.114; }

        /// <summary>Bilinear sample at a position in pixels.</summary>
        private static double Sample(float[] s, int w, int h, double x, double y, int k)
        {
            x = Math.Max(0, Math.Min(w - 1.001, x - 0.5)); y = Math.Max(0, Math.Min(h - 1.001, y - 0.5));
            int ix = (int)x, iy = (int)y, o = (iy * w + ix) * 3 + k;
            double fx = x - ix, fy = y - iy;
            return (s[o] * (1 - fx) + s[o + 3] * fx) * (1 - fy) + (s[o + w * 3] * (1 - fx) + s[o + w * 3 + 3] * fx) * fy;
        }

        /// <summary>Adds the glow of one pixel to t. Only what is brighter than the threshold counts.</summary>
        private static void Glow(float[] s, int w, int h, double x, double y, double weight, double threshold, double knee, double[] t)
        {
            int ix = Math.Max(0, Math.Min(w - 1, (int)x)), iy = Math.Max(0, Math.Min(h - 1, (int)y)), o = (iy * w + ix) * 3;
            float r = s[o], g = s[o + 1], b = s[o + 2];
            weight *= Pixel.Clamp((Math.Max(r, Math.Max(g, b)) - threshold) / knee);
            t[0] += r * weight; t[1] += g * weight; t[2] += b * weight;
        }
    }
}
