// ============================================================================
//  Terminal.cs  -  Files of Windows Terminal and of this program
//
//  Folders, settings.json with its backups, and the fonts of the user. Every change of
//  settings.json goes through TerminalSettings.Edit(), which checks the result and creates
//  the backups.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TerminalEffects
{
    /// <summary>Folders and embedded files.</summary>
    public static class Paths
    {
        /// <summary>Set WTE_TEST_ROOT to run against a copy instead of the real user profile.</summary>
        public static readonly string TestRoot = Environment.GetEnvironmentVariable("WTE_TEST_ROOT");
        /// <summary>%LOCALAPPDATA%, or the folder for tests.</summary>
        public static readonly string LocalAppData = string.IsNullOrEmpty(TestRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : TestRoot;
        /// <summary>
        /// Remembers the settings that were replaced. Exists from the first change until uninstalling.
        /// </summary>
        public static string Originals { get { return Path.Combine(Data, "originals.json"); } }
        /// <summary>Folder with shaders, themes, pictures and remembered settings.</summary>
        public static readonly string Data = Path.Combine(LocalAppData, "Terminal Effects");

        /// <summary>Shader file of an effect ("crt" or "lcd").</summary>
        public static string Shader(string id) { return Path.Combine(Data, id + ".hlsl"); }

        /// <summary>Content of a file that build.ps1 has embedded.</summary>
        public static byte[] Resource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) throw new FileNotFoundException("Missing resource: " + name);
                var m = new MemoryStream();
                s.CopyTo(m);
                return m.ToArray();
            }
        }

        /// <summary>The same as text.</summary>
        public static string ResourceText(string name)
        {
            return new StreamReader(new MemoryStream(Resource(name)), Encoding.UTF8).ReadToEnd();
        }
    }

    /// <summary>
    /// Edits settings.json. Windows Terminal does not watch shader files, it only
    /// recompiles when the configured path changes. Reload() therefore switches the
    /// file extension between lower and upper case, which is the same file on NTFS.
    /// </summary>
    public static class TerminalSettings
    {
        /// <summary>Setting with the path of the shader. Microsoft calls it experimental, so it may change.</summary>
        public const string ShaderKey = "experimental.pixelShaderPath";
        /// <summary>Files that were already backed up since the program was started.</summary>
        private static readonly HashSet<string> backedUp = new HashSet<string>();

        /// <summary>
        /// Every settings.json: of Windows Terminal, its preview version, and one without the Store.
        /// </summary>
        public static List<string> Files
        {
            get
            {
                return new[]
                {
                    @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json",
                    @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json",
                    @"Microsoft\Windows Terminal\settings.json",
                }.Select(p => Path.Combine(Paths.LocalAppData, p)).Where(File.Exists).ToList();
            }
        }

        /// <summary>Time of the last change; a running Terminal needs a moment to read it.</summary>
        public static DateTime LastChange { get; private set; }

        /// <summary>
        /// Edits every settings.json. The function gets the file name and the text and returns the new text.
        /// </summary>
        public static void EditAll(Func<string, string, string> change)
        {
            // Nothing remembered: the first change ever, or the first after uninstalling
            bool first = !File.Exists(Paths.Originals);
            foreach (string f in Files) Edit(f, t => change(f, t), first);
        }

        /// <summary>Changes one settings.json. Does nothing if the text stays the same.</summary>
        private static void Edit(string file, Func<string, string> change, bool first = false)
        {
            byte[] raw = File.ReadAllBytes(file);
            bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            string text = File.ReadAllText(file);
            string changed = change(text);
            if (changed == text) return;
            JsonText.Parse(changed);    // never write something Terminal cannot read
            KeepFirst(file, first);
            if (backedUp.Add(file)) File.Copy(file, file + ".terminal-effects.bak", true);
            File.WriteAllText(file, changed, new UTF8Encoding(bom));
            LastChange = DateTime.UtcNow;
        }

        /// <summary>The other backup is replaced in each session. This one is never overwritten or deleted.</summary>
        private static void KeepFirst(string file, bool first)
        {
            string prefix = Path.GetFileName(file) + ".terminal-effects-first-", dir = Path.GetDirectoryName(file);
            if (!first && Directory.EnumerateFiles(dir, prefix + "*.bak").Any()) return;
            string copy = Path.Combine(dir, prefix + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".bak");
            if (!File.Exists(copy)) File.Copy(file, copy);
        }

        /// <summary>
        /// True if a path in the settings is this shader. It may contain variables such as %LOCALAPPDATA%.
        /// </summary>
        public static bool SamePath(string configured, string shader)
        {
            if (string.IsNullOrEmpty(configured)) return false;
            try
            {
                string full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured));
                return string.Equals(full, shader, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        /// <summary>The section "profiles".</summary>
        public static JsonNode Profiles(JsonNode root)
        {
            JsonNode p = root.Get("profiles");
            if (p == null || p.Kind != '{') throw new InvalidDataException("settings.json has no \"profiles\" section.");
            return p;
        }

        /// <summary>All shader values in profiles.defaults and profiles.list that point to our file.</summary>
        private static List<JsonNode> OurValues(string text, string shader)
        {
            JsonNode profiles = Profiles(JsonText.Parse(text));
            var holders = new List<JsonNode>();
            if (profiles.Get("defaults") != null) holders.Add(profiles.Get("defaults"));
            if (profiles.Get("list") != null) holders.AddRange(profiles.Get("list").Items);
            return holders.Select(h => h.Get(ShaderKey))
                .Where(v => v != null && v.Kind == '"' && SamePath(v.Text, shader)).ToList();
        }

        /// <summary>Writes the path of the shader with another extension wherever it is used.</summary>
        private static string ReplacePaths(string text, string shader, Func<string, string> extension)
        {
            foreach (JsonNode v in OurValues(text, shader).OrderByDescending(n => n.Start))
            {
                string path = shader.Substring(0, shader.Length - 5) + extension(v.Text.Substring(v.Text.Length - 5));
                text = text.Substring(0, v.Start) + JsonText.Quote(path) + text.Substring(v.End);
            }
            return text;
        }

        /// <summary>Makes a running Terminal load the shader again.</summary>
        public static void Reload(string shader)
        {
            foreach (string f in Files) Edit(f, t => ReplacePaths(t, shader, e => e == ".hlsl" ? ".HLSL" : ".hlsl"));
        }

        /// <summary>Writes the extension in lower case again.</summary>
        public static void Normalize(string shader)
        {
            foreach (string f in Files) Edit(f, t => ReplacePaths(t, shader, e => ".hlsl"));
        }

        /// <summary>The same as Files, but with an error if Terminal is not installed.</summary>
        public static List<string> RequireFiles()
        {
            List<string> files = Files;
            if (files.Count == 0)
                throw new FileNotFoundException("Windows Terminal was not found. Please start it once and try again.");
            return files;
        }
    }

    /// <summary>Installs fonts for the current user.</summary>
    public static class Fonts
    {
        /// <summary>Registry key with the fonts of the user.</summary>
        private const string Key = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";

        /// <summary>Makes a font available without signing in again.</summary>
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceW(string file);
        /// <summary>The opposite.</summary>
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool RemoveFontResourceW(string file);
        /// <summary>Sends a message to all windows without waiting for those that hang.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeoutW(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

        /// <summary>Where a font file is installed.</summary>
        private static string Target(string file)
        {
            return Path.Combine(Paths.LocalAppData, @"Microsoft\Windows\Fonts", file);
        }

        /// <summary>True if the font file is there.</summary>
        public static bool IsInstalled(string file) { return File.Exists(Target(file)); }

        /// <summary>A running program only knows the fonts that were installed before it was started.</summary>
        public static bool IsNewerThan(string file, string process)
        {
            if (!IsInstalled(file)) return false;
            DateTime installed = File.GetLastWriteTime(Target(file));
            foreach (Process p in Process.GetProcessesByName(process))
                using (p)
                {
                    try { if (p.StartTime < installed) return true; }
                    catch (Exception) { }           // closed in the meantime, or started as administrator
                }
            return false;
        }

        /// <summary>True if Terminal has to be restarted before it can use the font.</summary>
        public static bool IsUnknownToTerminal(string file)
        {
            return file != null && string.IsNullOrEmpty(Paths.TestRoot) && IsNewerThan(file, "WindowsTerminal");
        }

        /// <summary>Installs the fonts that are missing: file and name of each.</summary>
        public static void InstallAll(IEnumerable<KeyValuePair<string, string>> fonts)
        {
            List<KeyValuePair<string, string>> missing = fonts.Where(f => !IsInstalled(f.Key)).ToList();
            if (missing.Count == 0) return;
            foreach (KeyValuePair<string, string> f in missing) Install(f.Key, f.Value);
            Broadcast();
        }

        /// <summary>Installs one font: its file among the embedded ones and its name in the registry.</summary>
        public static void Install(string file, string name)
        {
            string target = Target(file);
            byte[] data = Paths.Resource(file);
            if (!File.Exists(target) || !File.ReadAllBytes(target).SequenceEqual(data))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                try { File.WriteAllBytes(target, data); }
                catch (IOException) { if (!File.Exists(target)) throw; }   // older version still in use: keep it
            }
            if (!string.IsNullOrEmpty(Paths.TestRoot)) return;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, target);
            AddFontResourceW(target);
        }

        /// <summary>Uninstalls one font.</summary>
        public static void Uninstall(string file, string name)
        {
            string target = Target(file);
            if (string.IsNullOrEmpty(Paths.TestRoot))
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key, true)) if (k != null) k.DeleteValue(name, false);
                RemoveFontResourceW(target);
            }
            try { File.Delete(target); }
            catch (IOException) { }                     // still in use by Terminal; harmless leftover
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Tells the running programs that fonts were added or removed.</summary>
        public static void Broadcast()
        {
            if (!string.IsNullOrEmpty(Paths.TestRoot)) return;
            IntPtr r;
            SendMessageTimeoutW((IntPtr)0xFFFF, 0x001D, IntPtr.Zero, IntPtr.Zero, 2, 500, out r);   // WM_FONTCHANGE
        }
    }
}
