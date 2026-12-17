// ============================================================================
//  Effect.cs  -  Model of an effect: parameters, shader file and themes
//
//  The shader file in the data folder is the only place where the values are stored. They are
//  written into its "static const" lines, and read from there when the program starts.
//  A theme is a JSON file with the name of each value.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace TerminalEffects
{
    /// <summary>A number in the shader that the user can change, and how it appears in the window.</summary>
    public class Param
    {
        /// <summary>Name of the constant in the shader.</summary>
        public string Name;
        /// <summary>Heading of the card that contains the row.</summary>
        public string Group;
        /// <summary>Name in the window.</summary>
        public string Label;
        /// <summary>Tooltip.</summary>
        public string Help;
        /// <summary>Range of the slider, its step, and the default value.</summary>
        public double Min, Max, Step, Default;
        /// <summary>Number of digits after the decimal point.</summary>
        public int Decimals;
        /// <summary>Not part of themes, stays the same when one is chosen.</summary>
        public bool NoTheme;
        /// <summary>Together with NoTheme: saved in themes of the user, but not changed by the others.</summary>
        public bool InOwnThemes;
        /// <summary>Not contained in older themes, which then get the default.</summary>
        public bool AddedLater;
        /// <summary>What 0 is called if it stands for something special.</summary>
        public string Zero;
        /// <summary>The smallest value above 0 in this case.</summary>
        public double Least;
        /// <summary>Labels of the values 0, 1, 2, ... They are shown as buttons instead of a slider.</summary>
        public string[] Choices;
        /// <summary>Tooltips of these buttons.</summary>
        public string[] ChoiceHelp;

        /// <summary>Sets what every parameter needs. The special cases are set by name.</summary>
        public Param(string name, string group, string label, double min, double max, double step, int decimals, double def, string help)
        {
            Name = name; Group = group; Label = label; Min = min; Max = max; Step = step;
            Decimals = decimals; Default = def; Help = help;
        }

        /// <summary>The value as it is written into the shader.</summary>
        public string Format(double v)
        {
            return Math.Round(v, Decimals).ToString("F" + Decimals, CultureInfo.InvariantCulture);
        }

        /// <summary>The value as it is shown to the user.</summary>
        public string Show(double v) { return Zero != null && v <= 0 ? Zero : Format(v); }
    }

    /// <summary>A color in the shader that the user can change.</summary>
    public class ColorParam
    {
        /// <summary>Name of the constant in the shader, name in the window, tooltip and default value.</summary>
        public string Name, Label, Help, Default;
        /// <summary>Parameter below which the row appears.</summary>
        public string After;
        /// <summary>Parameter that a click on a color turns on if it is 0.</summary>
        public string Enable;
        /// <summary>Number of digits after the decimal point in the shader.</summary>
        public int Decimals = 3;
        /// <summary>Suggested colors: value and tooltip.</summary>
        public string[,] Swatches;
    }

    /// <summary>Values of a shader: double for parameters, "#RRGGBB" for colors, a name for the font.</summary>
    public class Values : Dictionary<string, object>
    {
        /// <summary>No values yet.</summary>
        public Values() { }
        /// <summary>A copy.</summary>
        public Values(Values other) : base(other) { }
        /// <summary>Value of a parameter.</summary>
        public double Num(string name) { return (double)this[name]; }
        /// <summary>Value of a color.</summary>
        public string Hex(string name) { return (string)this[name]; }
        /// <summary>Value of the font.</summary>
        public string Text(string name) { return (string)this[name]; }
        /// <summary>A copy in which some values are different: name, value, name, value ...</summary>
        public Values With(params object[] pairs)
        {
            var v = new Values(this);
            for (int i = 0; i < pairs.Length; i += 2)
                v[(string)pairs[i]] = pairs[i + 1] is string ? pairs[i + 1] : Convert.ToDouble(pairs[i + 1]);
            return v;
        }
    }

    /// <summary>A named set of values.</summary>
    public class Theme
    {
        /// <summary>Name on the button, and the file. It is null for built-in themes.</summary>
        public string Name, File;
        /// <summary>Only these values change when the theme is chosen.</summary>
        public Values Values;
    }

    /// <summary>Converts colors.</summary>
    public static class Hex
    {
        /// <summary>"#RRGGBB" as three values 0..1, or null if it is not a color.</summary>
        public static double[] ToRgb(string hex)
        {
            string h = (hex ?? "").Trim().TrimStart('#');
            if (!Regex.IsMatch(h, "^[0-9a-fA-F]{6}$")) return null;
            return new[] { 0, 2, 4 }.Select(i => Convert.ToInt32(h.Substring(i, 2), 16) / 255.0).ToArray();
        }

        /// <summary>Three values 0..1 as "#RRGGBB".</summary>
        public static string FromRgb(IEnumerable<double> rgb)
        {
            return "#" + string.Concat(rgb.Select(c => ((int)Math.Round(Math.Max(0, Math.Min(1, c)) * 255)).ToString("X2")));
        }
    }

    /// <summary>Base of the two effects.</summary>
    public abstract class Effect
    {
        /// <summary>"crt" or "lcd". Name of the shader file and of the folder with the themes.</summary>
        public abstract string Id { get; }
        /// <summary>Name in the window.</summary>
        public abstract string Name { get; }
        /// <summary>The same effect as a choice for a profile.</summary>
        public abstract Look Look { get; }
        /// <summary>Colors that are replaced in the XAML of the page: old and new one.</summary>
        public abstract IDictionary<string, string> Accents { get; }
        /// <summary>Parameters in the order of the page.</summary>
        public readonly List<Param> Params = new List<Param>();
        /// <summary>Colors that can be changed.</summary>
        public readonly List<ColorParam> Colors = new List<ColorParam>();
        /// <summary>Themes that come with the program.</summary>
        public readonly List<Theme> Builtin = new List<Theme>();

        /// <summary>Draws the header like the Terminal would look. Returns BGRA pixels.</summary>
        public abstract int[] RenderHeader(Values v, string[] lines, int width, int height, double scale);

        /// <summary>Parameter with the font size if the effect has a font of its own.</summary>
        public virtual string SizeParam { get { return null; } }
        /// <summary>Name of the value with the font if it can be chosen. "" = the font of each profile.</summary>
        public virtual string FontParam { get { return null; } }
        /// <summary>Recommended font sizes (small, medium, large) at a display scale.</summary>
        public virtual double[] Sizes(Values v, double scale) { return new double[0]; }
        /// <summary>File of the font of this program that the values use, or null.</summary>
        public virtual string FontFile(Values v) { return null; }
        /// <summary>What the user still has to do so that the values have an effect, or null.</summary>
        public virtual string Hint(Values v) { return null; }
        /// <summary>Called after values were written to the shader file.</summary>
        public virtual void Written(Values before, Values now) { }

        /// <summary>The shader file that Windows Terminal loads.</summary>
        public string ShaderPath { get { return Paths.Shader(Id); } }
        /// <summary>Folder with the themes of the user.</summary>
        public string ThemeDir { get { return Path.Combine(Paths.Data, "themes", Id); } }

        /// <summary>The default of each value. It is the theme "Original" or "Sharp PC-1401".</summary>
        public Values Defaults
        {
            get
            {
                var v = new Values();
                foreach (Param p in Params) v[p.Name] = p.Default;
                foreach (ColorParam c in Colors) v[c.Name] = c.Default;
                if (FontParam != null) v[FontParam] = "";
                return v;
            }
        }

        /// <summary>Values of the shader file, or the defaults where there are none yet.</summary>
        public Values Current
        {
            get
            {
                Values v = Defaults;
                if (File.Exists(ShaderPath)) foreach (KeyValuePair<string, object> kv in Read()) v[kv.Key] = kv.Value;
                return v;
            }
        }

        /// <summary>Adds a built-in theme, without the values that are not part of themes.</summary>
        protected void AddTheme(string name, Values values)
        {
            foreach (Param p in Params.Where(p => p.NoTheme)) values.Remove(p.Name);
            if (FontParam != null) values.Remove(FontParam);
            Builtin.Add(new Theme { Name = name, Values = values });
        }

        // --- Shader file -------------------------------------------------------------------------

        /// <summary>
        /// Puts the shader into the user's data folder. After an update of the program
        /// the new shader is deployed and the user's values are carried over.
        /// </summary>
        public void Deploy()
        {
            string template = Paths.ResourceText(Id + ".hlsl"), stamp = Path.Combine(Paths.Data, Id + ".version");
            // The stamp tells whether the shader was deployed by this version of the program
            string hash;
            using (SHA256 sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(template))).Replace("-", "");
            Directory.CreateDirectory(Paths.Data);
            bool exists = File.Exists(ShaderPath);
            if (!exists || !File.Exists(stamp) || File.ReadAllText(stamp) != hash)
            {
                if (exists) template = Apply(template, Parse(File.ReadAllText(ShaderPath)));
                File.WriteAllText(ShaderPath, template, new UTF8Encoding(false));
                File.WriteAllText(stamp, hash);
            }
            Directory.CreateDirectory(ThemeDir);
        }

        /// <summary>
        /// Finds the line of a constant in the shader and splits it: text before the value, value, blanks before
        /// the comment.
        /// </summary>
        protected static Regex Declaration(string name, bool color)
        {
            return color
                ? new Regex(@"(?<pre>static\s+const\s+float3\s+" + name + @"\s*=\s*)(?<val>float3\([^)]*\))\s*;(?<ws>[ \t]*)")
                : new Regex(@"(?<pre>static\s+const\s+float\s+" + name + @"\s*=\s*)(?<val>-?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)\s*;(?<ws>[ \t]*)");
        }

        /// <summary>A shader has no texts, so the font is in a comment.</summary>
        private static Regex FontDeclaration(string name)
        {
            return new Regex("(?<pre>//\\s*" + name + "\\s*=\\s*\")(?<val>[^\"\r\n]*)\"");
        }

        /// <summary>
        /// Reads the values from the text of a shader. Constants that are missing there are missing in the
        /// result, too.
        /// </summary>
        public Values Parse(string text)
        {
            var v = new Values();
            if (FontParam != null)
            {
                Match m = FontDeclaration(FontParam).Match(text);
                if (m.Success) v[FontParam] = DosFont.CurrentName(m.Groups["val"].Value);
            }
            foreach (Param p in Params)
            {
                Match m = Declaration(p.Name, false).Match(text);
                if (m.Success) v[p.Name] = double.Parse(m.Groups["val"].Value, CultureInfo.InvariantCulture);
            }
            foreach (ColorParam c in Colors)
            {
                Match m = Declaration(c.Name, true).Match(text);
                if (!m.Success) continue;
                double[] rgb = Regex.Matches(m.Groups["val"].Value.Substring(6), @"-?[0-9]*\.?[0-9]+").Cast<Match>()
                    .Select(x => double.Parse(x.Value, CultureInfo.InvariantCulture)).ToArray();
                if (rgb.Length == 3) v[c.Name] = Hex.FromRgb(rgb);
            }
            return v;
        }

        /// <summary>
        /// Writes values into the text of a shader and returns it. Constants without a value stay as they are.
        /// </summary>
        public virtual string Apply(string text, Values values)
        {
            if (FontParam != null && values.ContainsKey(FontParam))
                text = FontDeclaration(FontParam).Replace(text, m => m.Groups["pre"].Value + values.Text(FontParam) + "\"");
            foreach (Param p in Params.Where(p => values.ContainsKey(p.Name)))
                text = Replace(text, Declaration(p.Name, false), p.Format(values.Num(p.Name)));
            foreach (ColorParam c in Colors.Where(c => values.ContainsKey(c.Name)))
            {
                string format = "F" + c.Decimals;
                text = Replace(text, Declaration(c.Name, true), "float3(" + string.Join(", ",
                    Hex.ToRgb(values.Hex(c.Name)).Select(x => x.ToString(format, CultureInfo.InvariantCulture))) + ")");
            }
            return text;
        }

        /// <summary>Replaces the value of a constant.</summary>
        protected static string Replace(string text, Regex declaration, string literal)
        {
            return declaration.Replace(text, m =>
            {
                // Keep the comments aligned where possible
                int ws = m.Groups["ws"].Length;
                int pad = ws == 0 ? 0 : Math.Max(1, m.Groups["val"].Length + ws - literal.Length);
                return m.Groups["pre"].Value + literal + ";" + new string(' ', pad);
            });
        }

        /// <summary>Reads the values from the shader file.</summary>
        public Values Read() { return Parse(File.ReadAllText(ShaderPath)); }

        /// <summary>Writes the values; returns false if nothing changed.</summary>
        public bool Write(Values values)
        {
            if (!File.Exists(ShaderPath)) Deploy();
            string text = File.ReadAllText(ShaderPath), changed = Apply(text, values);
            if (changed == text) return false;
            File.WriteAllText(ShaderPath, changed, new UTF8Encoding(false));
            return true;
        }

        // --- Themes ------------------------------------------------------------------------------

        /// <summary>Reads the themes of the user. Files that are not a theme are ignored.</summary>
        public List<Theme> LoadThemes()
        {
            var list = new List<Theme>();
            if (!Directory.Exists(ThemeDir)) return list;
            foreach (string file in Directory.GetFiles(ThemeDir, "*.json").OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase))
            {
                try
                {
                    var doc = (IDictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file));
                    var values = new Values();
                    foreach (KeyValuePair<string, object> kv in (IDictionary<string, object>)doc["values"])
                    {
                        if (Params.Any(p => p.Name == kv.Key)) values[kv.Key] = Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture);
                        // The name is written into the shader, so it must not contain anything else
                        else if (kv.Key == FontParam && kv.Value is string && Regex.IsMatch((string)kv.Value, @"^[^\p{C}"",\\]*\z"))
                            values[kv.Key] = DosFont.CurrentName((string)kv.Value);
                        else if (Colors.Any(c => c.Name == kv.Key) && Hex.ToRgb(kv.Value as string) != null) values[kv.Key] = kv.Value;
                    }
                    foreach (Param p in Params.Where(p => p.AddedLater && !values.ContainsKey(p.Name))) values[p.Name] = p.Default;
                    object name;
                    list.Add(new Theme
                    {
                        Name = doc.TryGetValue("name", out name) && name is string ? (string)name : Path.GetFileNameWithoutExtension(file),
                        File = file, Values = values
                    });
                }
                catch (Exception) { }       // not a theme: ignore the file
            }
            return list;
        }

        /// <summary>Saves a theme; returns true if one with that name was overwritten.</summary>
        public bool SaveTheme(string name, Values values)
        {
            string safe = Regex.Replace(name, "[\\\\/:*?\"<>|]", "_").Trim().TrimEnd('.');
            string file = Path.Combine(ThemeDir, safe + ".json");
            var lines = new List<string>();
            if (FontParam != null && values.ContainsKey(FontParam))
                lines.Add("        " + JsonText.Quote(FontParam) + ": " + JsonText.Quote(values.Text(FontParam)));
            foreach (Param p in Params.Where(p => (!p.NoTheme || p.InOwnThemes) && values.ContainsKey(p.Name)))
                lines.Add("        " + JsonText.Quote(p.Name) + ": " + Math.Round(values.Num(p.Name), p.Decimals).ToString(CultureInfo.InvariantCulture));
            foreach (ColorParam c in Colors.Where(c => values.ContainsKey(c.Name)))
                lines.Add("        " + JsonText.Quote(c.Name) + ": " + JsonText.Quote(values.Hex(c.Name)));
            Directory.CreateDirectory(ThemeDir);
            bool existed = File.Exists(file);
            File.WriteAllText(file, "{\r\n    \"name\": " + JsonText.Quote(name) + ",\r\n    \"values\": {\r\n" +
                string.Join(",\r\n", lines) + "\r\n    }\r\n}\r\n", new UTF8Encoding(false));
            return existed;
        }
    }
}
