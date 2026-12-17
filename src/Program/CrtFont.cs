// ============================================================================
//  CrtFont.cs  -  Fonts of the profiles with the CRT
//
//  Each profile keeps its own font, or all of them use one of the DOS fonts that come with
//  this program or an installed font whose characters all have the same width.
//  The last part writes the choice into settings.json and restores it later.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TerminalEffects
{
    /// <summary>A font that comes with this program and the dots of its characters.</summary>
    public class DotFont
    {
        /// <summary>Name in the window.</summary>
        public string Name;
        /// <summary>Tooltip.</summary>
        public string Help;
        /// <summary>Text file with the dots, without extension.</summary>
        public string Glyphs;
        /// <summary>Name of the font family.</summary>
        public string Font;
        /// <summary>Dots per character including gaps.</summary>
        public int Cols = 8, Rows = 8;
        /// <summary>Height of a dot relative to its width.</summary>
        public double Aspect = 1;
        /// <summary>Distance of two dots in the header of the window, in logical pixels.</summary>
        public double HeaderPitch = 3.2;
    }

    /// <summary>Fonts of the display standards of DOS computers.</summary>
    public class DosFont : DotFont
    {
        /// <summary>All DOS fonts in the order of the list.</summary>
        public static readonly DosFont[] All =
        {
            new DosFont { Name = "MDA 9x14", Help = "Monochrome text display of the first PC, 1981", Glyphs = "dos-mda", Font = "WT DOS MDA 9x14", Cols = 9, Rows = 14 },
            new DosFont { Name = "CGA 8x8", Help = "Color display with 200 lines, 1981", Glyphs = "dos-cga", Font = "WT DOS CGA 8x8", Aspect = 2 },
            new DosFont { Name = "CGA Thin 8x8", Help = "The second, thinner font of CGA, 1981", Glyphs = "dos-cga-thin", Font = "WT DOS CGA Alt 8x8", Aspect = 2 },
            new DosFont { Name = "EGA 8x14", Help = "Color display with 350 lines, 1984", Glyphs = "dos-ega", Font = "WT DOS EGA 8x14", Rows = 14 },
            new DosFont { Name = "VGA 8x16", Help = "VGA with 640 dots per line, 1987", Glyphs = "dos-vga8", Font = "WT DOS VGA 8x16", Rows = 16 },
            new DosFont { Name = "VGA 9x16", Help = "VGA text mode, the typical DOS prompt, 1987", Glyphs = "dos-vga9", Font = "WT DOS VGA 9x16", Cols = 9, Rows = 16 },
        };

        /// <summary>
        /// Name of "CGA Thin" in versions 2.3 and 2.4. Windows takes "Thin" for the weight and lists the font
        /// under another name.
        /// </summary>
        private const string OldThin = "WT DOS CGA Thin 8x8";
        /// <summary>Today's name of a font, for shaders and themes of older versions.</summary>
        public static string CurrentName(string font) { return font == OldThin ? "WT DOS CGA Alt 8x8" : font; }
        /// <summary>Uninstalls the font with the old name.</summary>
        public static void RemoveOld() { if (Fonts.IsInstalled("WTDOSCGAThin8x8.ttf")) Fonts.Uninstall("WTDOSCGAThin8x8.ttf", OldThin + " (TrueType)"); }

        /// <summary>The DOS font that is chosen in the values, or null.</summary>
        public static DosFont Of(Values v) { return All.FirstOrDefault(f => f.Font == v.Text(CrtFont.Face)); }

        /// <summary>
        /// The three smallest readable sizes in points at which each dot covers whole pixels. All these fonts
        /// have 16 dots per em.
        /// </summary>
        public static double[] Sizes(double scale)
        {
            int first = Math.Max(1, (int)Math.Ceiling(8 * scale / 12 - 0.01));
            return new[] { first, first + 1, first + 2 }.Select(n => Math.Round(n * 12 / scale, 2)).ToArray();
        }

        /// <summary>File name of the font.</summary>
        public string File { get { return Font.Replace(" ", "") + ".ttf"; } }

        /// <summary>File and registry name of each font, as Fonts.InstallAll() needs them.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Files
        {
            get { return All.Select(f => new KeyValuePair<string, string>(f.File, f.Font + " (TrueType)")); }
        }
    }

    /// <summary>The font that is set on the page of the CRT.</summary>
    public static class CrtFont
    {
        /// <summary>Names of the two values in the shader file.</summary>
        public const string Face = "CRT_FONT", Size = "CRT_FONT_SIZE";

        /// <summary>Members of "font" in a Terminal profile. null = keep what the profile has.</summary>
        public static Dictionary<string, string> Members(Values v)
        {
            DosFont dos = DosFont.Of(v);
            string face = v.Text(Face);
            double size = v.Num(Size);
            return new Dictionary<string, string>
            {
                { "face", face.Length == 0 ? null : JsonText.Quote(dos != null ? face + LcdLook.Fallback : face) },
                { "size", size <= 0 ? null : size.ToString("0.##", CultureInfo.InvariantCulture) },
                { "weight", dos == null ? null : "\"normal\"" },
                { "builtinGlyphs", dos == null ? null : "false" },      // boxes and blocks of the DOS font, not those of Terminal
            };
        }

        /// <summary>Height of a line of text relative to the font size, as Terminal uses it. 0 = unknown.</summary>
        public static double LineHeight(string font)
        {
            DosFont dos = DosFont.All.FirstOrDefault(f => f.Font == font);
            if (dos != null) return dos.Rows * dos.Aspect / 16;
            if (string.IsNullOrEmpty(font)) return 0;
            try
            {
                // Windows replaces a font that is not installed by another one
                var family = new FontFamily(font);
                return family.FamilyNames.Values.Contains(font, StringComparer.OrdinalIgnoreCase) ? family.LineSpacing : 0;
            }
            catch (Exception) { return 0; }
        }

        // --- Installed fonts ---------------------------------------------------------------------

        /// <summary>Starts with the program, so the list is usually ready when the page is opened.</summary>
        private static readonly Task<List<string>> installed = Task.Factory.StartNew<List<string>>(FindMonospaced);

        /// <summary>
        /// Names of the installed monospaced fonts. Reading them takes a moment, so it runs in the background.
        /// </summary>
        public static Task<List<string>> Installed { get { return installed; } }

        /// <summary>Searches all installed fonts for monospaced ones.</summary>
        private static List<string> FindMonospaced()
        {
            var names = new List<string>();
            XmlLanguage english = XmlLanguage.GetLanguage("en-us");
            foreach (FontFamily family in System.Windows.Media.Fonts.SystemFontFamilies)
            {
                try
                {
                    string name;
                    if (!family.FamilyNames.TryGetValue(english, out name)) name = family.Source;
                    // Fonts of this program are listed separately. "Propo" are Nerd Fonts with proportional icons,
                    // "-Ext" are supplements with rare Chinese characters. Terminal separates fonts by commas.
                    if (name.StartsWith("WT LCD ") || name.StartsWith("WT DOS ") || name.EndsWith(" Propo") || name.Contains("-Ext") ||
                        name.IndexOfAny(new[] { ',', '"', '\\' }) >= 0) continue;
                    GlyphTypeface face;
                    if (!new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out face) || face.Symbol) continue;
                    if (IsMonospaced(face)) names.Add(name);
                }
                catch (Exception) { }       // damaged font
            }
            return names.Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>The flag in the font is not reliable, Nerd Fonts with wide icons may lack it.</summary>
        private static bool IsMonospaced(GlyphTypeface face)
        {
            double width = -1;
            foreach (char c in "iWM.0l")
            {
                ushort glyph;
                if (!face.CharacterToGlyphMap.TryGetValue(c, out glyph)) return false;
                double w = face.AdvanceWidths[glyph];
                if (width >= 0 && Math.Abs(w - width) > 0.001) return false;
                width = w;
            }
            return width > 0;
        }

        // --- Text of the header in an installed font ---------------------------------------------

        /// <summary>Protects the two fields below, because the header is drawn in the background.</summary>
        private static readonly object sync = new object();
        /// <summary>What the remembered mask was made of.</summary>
        private static string maskKey;
        /// <summary>
        /// The mask of the last call. It only changes with font, text and size, not with every slider.
        /// </summary>
        private static byte[] mask;

        /// <summary>Coverage (0-255) of each pixel. Each line of text fills an equal part of the height.</summary>
        public static byte[] Mask(string font, string[] lines, int w, int h, double scale)
        {
            lock (sync)
            {
                string key = string.Join("\n", font, w, h, scale, string.Join("\n", lines));
                if (key == maskKey) return mask;
                double left = 16 * scale, top = 8 * scale, line = (h - 2 * top) / lines.Length;
                var visual = new DrawingVisual();
                using (DrawingContext d = visual.RenderOpen())
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var text = new FormattedText(lines[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(font), line * 0.8, Brushes.White, 1)
                        {
                            MaxLineCount = 1, MaxTextWidth = Math.Max(1, w - 2 * left), Trimming = TextTrimming.CharacterEllipsis
                        };
                        d.DrawText(text, new Point(left, top + i * line + (line - text.Height) / 2));
                    }
                var image = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                image.Render(visual);
                var pixels = new byte[w * h * 4];
                image.CopyPixels(pixels, w * 4, 0);
                var result = new byte[w * h];
                for (int i = 0; i < result.Length; i++) result[i] = pixels[i * 4 + 3];
                maskKey = key;
                return mask = result;
            }
        }
    }

    /// <summary>This part of the class sets the font of the profiles with the CRT.</summary>
    public static partial class Profiles
    {
        /// <summary>
        /// Sets or restores the members of "font". Like the margin not in the defaults, and "key.set" remembers
        /// our value, so changes by the user are noticed.
        /// </summary>
        private static string UpdateCrtFont(string t, Saved saved, string only, bool remove)
        {
            const string Prefix = "crt.font.", New = "crt.font.new";
            Dictionary<string, string> members = null;
            foreach (string id in Entries(JsonText.Parse(t)).Select(IdOf).Where(i => only == null || i == only).ToList())
            {
                JsonNode root = JsonText.Parse(t), font = Find(root, id).Get("font");
                if (font != null && font.Kind != '{') continue;
                // Only a profile that really shows the CRT gets the font
                bool crt = !remove && Effective(root, Find(root, id)) == Look.Crt;
                if (crt && members == null)
                {
                    Values v = new CrtEffect().Current;
                    members = CrtFont.Members(v);
                    if (DosFont.Of(v) != null) Fonts.InstallAll(DosFont.Files);
                }
                // Our font without a memory of it, e.g. after an old settings.json was put back: not an original
                bool leftover = font != null && (font.GetString("face") ?? "").StartsWith("WT DOS ") && !saved.Has(id, Prefix + "face");
                foreach (string key in new[] { "builtinGlyphs", "weight", "size", "face" })     // each is inserted at the front
                {
                    string want = crt ? members[key] : null, ours = saved.Get(id, Prefix + key + ".set");
                    font = Find(JsonText.Parse(t), id).Get("font");
                    string now = font == null || font.Get(key) == null ? null : Raw(t, font.Get(key));
                    if (want != null)
                    {
                        if (!saved.Has(id, Prefix + key)) saved.Set(id, Prefix + key, leftover ? null : now);
                        else if (want == ours) continue;
                        saved.Set(id, Prefix + key + ".set", want);
                        if (font == null)
                        {
                            t = JsonText.SetMember(t, Find(JsonText.Parse(t), id), "font", "{}");
                            saved.Set(id, New, "true");
                        }
                        if (!Same(now, want)) t = JsonText.SetMember(t, Find(JsonText.Parse(t), id).Get("font"), key, want);
                    }
                    else if (saved.Has(id, Prefix + key))
                    {
                        string original = saved.Get(id, Prefix + key);
                        if (now != null && Same(now, ours)) t = original == null ? JsonText.RemoveMember(t, font, key) : JsonText.SetMember(t, font, key, original);
                        saved.Forget(id, Prefix + key); saved.Forget(id, Prefix + key + ".set");
                    }
                }
                // Also remove "font" itself if it was added here and is empty now
                if (!saved.Has(id, New)) continue;
                font = Find(JsonText.Parse(t), id).Get("font");
                if (font != null && font.Members.Count > 0) continue;
                if (font != null) t = JsonText.RemoveMember(t, Find(JsonText.Parse(t), id), "font");
                saved.Forget(id, New);
            }
            return t;
        }

        /// <summary>Terminal may write a number differently, e.g. 14.399999618530273 for 14.4.</summary>
        private static bool Same(string a, string b)
        {
            double x, y;
            return a == b || double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out y) && Math.Abs(x - y) < 0.005;
        }
    }
}
