// ============================================================================
//  LcdLook.cs  -  What a profile needs besides the shader to look like an LCD
//
//  The kinds of displays with their fonts, the settings of a profile with the LCD, and the
//  memory for the settings that an effect has replaced.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace TerminalEffects
{
    /// <summary>
    /// A kind of device: its font and the grid of its dots. The index is LCD_DISPLAY in the shader.
    /// </summary>
    public class LcdDisplay : DotFont
    {
        /// <summary>Distance of two dots at medium size, in logical pixels.</summary>
        public double Pitch;

        /// <summary>All displays in the order of the buttons.</summary>
        public static readonly LcdDisplay[] All =
        {
            new LcdDisplay { Name = "Pocket", Help = "Pocket computer like the Sharp PC-1401: 5x7 dots with gaps between the characters",
                Glyphs = "5x7", Font = "WT LCD 5x7", Cols = 6, Aspect = 1.6, Pitch = 2, HeaderPitch = 4 },
            new LcdDisplay { Name = "Portable", Help = "Early portables like the TRS-80 Model 100 or the Cambridge Z88: 6x8 square dots in one large grid",
                Glyphs = "6x8", Font = "WT LCD 6x8", Cols = 6, Pitch = 2, HeaderPitch = 5.2 },
            new LcdDisplay { Name = "DOS Thin", Help = "DOS laptop with 640x200 dots like the Toshiba T1000: 8x8 tall dots, thin strokes",
                Glyphs = "8x8-single", Font = "WT LCD 8x8 Single", Aspect = 2, Pitch = 1.2, HeaderPitch = 3.2 },
            new LcdDisplay { Name = "DOS Bold", Help = "DOS laptop with 640x200 dots like the Toshiba T1000: 8x8 tall dots, bold strokes",
                Glyphs = "8x8-double", Font = "WT LCD 8x8 Double", Aspect = 2, Pitch = 1.2, HeaderPitch = 3.2 },
            new LcdDisplay { Name = "Late Laptop", Help = "Laptop of the late 1980s with 640x400 dots: 8x16 fine dots, the easiest to read",
                Glyphs = "8x16", Font = "WT LCD 8x16", Rows = 16, Pitch = 1.2, HeaderPitch = 3.2 },
        };

        /// <summary>The display that is chosen in the values.</summary>
        public static LcdDisplay Of(Values v)
        {
            return All[Math.Max(0, Math.Min(All.Length - 1, (int)Math.Round(v.Num("LCD_DISPLAY"))))];
        }

        /// <summary>
        /// Small, medium and large font size in points. The dots are whole pixels wide, otherwise they look
        /// uneven.
        /// </summary>
        public double[] Sizes(double scale)
        {
            double medium = Math.Max(2, Math.Round(Pitch * scale, MidpointRounding.AwayFromZero)), step = Math.Max(1, Math.Round(medium * 0.2));
            return new[] { medium - step, medium, medium + step }.Select(p => Math.Round(p * Aspect * Rows / scale * 0.75, 2)).ToArray();
        }
    }

    /// <summary>What a profile needs besides the shader to look like an LCD.</summary>
    public static class LcdLook
    {
        /// <summary>Result of Fallback, because looking for the fonts takes a moment.</summary>
        private static string fallback;

        /// <summary>File and name of all fonts.</summary>
        private static IEnumerable<KeyValuePair<string, string>> FontFiles
        {
            get
            {
                return from d in LcdDisplay.All from style in new[] { "Regular", "Italic" }
                       select new KeyValuePair<string, string>(d.Font.Replace(" ", "") + "-" + style + ".ttf",
                           d.Font + (style == "Regular" ? "" : " " + style) + " (TrueType)");
            }
        }

        /// <summary>
        /// Further fonts for characters that the fonts of this program lack, appended to their name.
        /// A Nerd Font covers prompt icons.
        /// </summary>
        public static string Fallback
        {
            get
            {
                if (fallback == null)
                {
                    string nerd;
                    using (var fonts = new InstalledFontCollection())
                        nerd = fonts.Families.Select(f => f.Name).FirstOrDefault(n => n.EndsWith(" NFM") || n.EndsWith("Nerd Font Mono"));
                    fallback = (nerd == null ? "" : ", " + nerd) + ", Cascadia Mono";
                }
                return fallback;
            }
        }

        /// <summary>Members of "font" for the display and size that are set in the shader. null = remove.</summary>
        public static Dictionary<string, string> Font
        {
            get
            {
                Values v = new LcdEffect().Current;
                LcdDisplay display = LcdDisplay.Of(v);
                return new Dictionary<string, string>
                {
                    { "face", JsonText.Quote(display.Font + Fallback) },
                    { "size", v.Num("LCD_FONT_SIZE").ToString("0.##", CultureInfo.InvariantCulture) },
                    { "weight", "\"normal\"" },
                    // The other fonts have boxes and blocks made of dots, Terminal would draw solid ones
                    { "builtinGlyphs", display == LcdDisplay.All[0] ? null : "false" },
                };
            }
        }

        /// <summary>Settings of a profile with the LCD as JSON text.</summary>
        public static Dictionary<string, string> Values
        {
            get
            {
                return new Dictionary<string, string>
                {
                    { "font", "{ " + string.Join(", ", Font.Where(f => f.Value != null).Select(f => JsonText.Quote(f.Key) + ": " + f.Value)) + " }" },
                    { "colorScheme", "\"Campbell\"" },
                    { "intenseTextStyle", "\"bright\"" },       // no synthetic bold, it would smear the dots
                    { "antialiasingMode", "\"grayscale\"" },
                    { "cursorShape", "\"vintage\"" },
                    { "cursorHeight", "15" },
                    { "opacity", "100" },
                    { "useAcrylic", "false" },
                };
            }
        }

        /// <summary>
        /// True if a value in settings.json was set by this program and not changed by the user since then.
        /// </summary>
        public static bool IsOurs(string key, JsonNode value, string raw)
        {
            return key == "font" ? LcdDisplay.All.Any(d => (value.GetString("face") ?? "").StartsWith(d.Font)) : raw == Values[key];
        }

        /// <summary>Installs the fonts of all displays.</summary>
        public static void InstallFonts() { Fonts.InstallAll(FontFiles); }

        /// <summary>Uninstalls all fonts of this program, also those of the CRT.</summary>
        public static void UninstallFonts()
        {
            foreach (KeyValuePair<string, string> f in FontFiles.Concat(DosFont.Files)) Fonts.Uninstall(f.Key, f.Value);
            DosFont.RemoveOld();
            Fonts.Broadcast();
        }
    }

    /// <summary>This part of the class is the memory for replaced settings.</summary>
    public static partial class Profiles
    {
        /// <summary>
        /// Original values of one settings.json, as JSON text per profile and key (null = was not set).
        /// </summary>
        private class Saved
        {
            /// <summary>The file, shared by all settings.json.</summary>
            private static string FileName { get { return Paths.Originals; } }
            /// <summary>Beginning of the keys that belong to this settings.json.</summary>
            private readonly string prefix;
            /// <summary>Content of the file.</summary>
            private readonly Dictionary<string, object> all = new Dictionary<string, object>();
            /// <summary>True if the file has to be written.</summary>
            private bool changed;

            /// <summary>Reads what is remembered for a settings.json.</summary>
            public Saved(string settings)
            {
                prefix = settings.ToLowerInvariant() + "|";
                if (File.Exists(FileName))
                    all = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(FileName)) ?? all;
            }

            /// <summary>Key in the file: path of settings.json, profile and setting.</summary>
            private string Key(string id, string key) { return prefix + id.ToLowerInvariant() + "|" + key; }
            /// <summary>True if an original value is remembered.</summary>
            public bool Has(string id, string key) { return all.ContainsKey(Key(id, key)); }
            /// <summary>The original value, or null if it was not set.</summary>
            public string Get(string id, string key) { object v; return all.TryGetValue(Key(id, key), out v) ? (string)v : null; }
            /// <summary>Remembers an original value.</summary>
            public void Set(string id, string key, string json) { all[Key(id, key)] = json; changed = true; }
            /// <summary>Forgets a value after it was restored.</summary>
            public void Forget(string id, string key) { if (all.Remove(Key(id, key))) changed = true; }
            /// <summary>Forgets everything about a profile that was deleted.</summary>
            public void Forget(string id)
            {
                foreach (string k in all.Keys.Where(k => k.StartsWith(Key(id, ""))).ToList()) { all.Remove(k); changed = true; }
            }

            /// <summary>Writes the file if something has changed.</summary>
            public void Write()
            {
                if (!changed) return;
                Directory.CreateDirectory(Paths.Data);
                File.WriteAllText(FileName, new JavaScriptSerializer().Serialize(all), new UTF8Encoding(false));
            }

            /// <summary>Deletes the file when the program is uninstalled.</summary>
            public static void Delete() { File.Delete(FileName); }
        }
    }
}
