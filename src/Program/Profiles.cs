// ============================================================================
//  Profiles.cs  -  Which Terminal profile shows which effect
//
//  The truth is always settings.json, the program has no list of its own. Only what an effect
//  has replaced (font, color scheme, ...) is remembered separately, see Saved in LcdLook.cs.
//  Functions that take the text "t" of settings.json return the changed text.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TerminalEffects
{
    /// <summary>The effect of a profile.</summary>
    public enum Look
    {
        /// <summary>No effect.</summary>
        Off,

        /// <summary>The tube monitor.</summary>
        Crt,

        /// <summary>The liquid crystal display.</summary>
        Lcd,

        /// <summary>A shader that does not belong to this program.</summary>
        Custom
    }

    /// <summary>A row in the list of profiles.</summary>
    public class TerminalProfile
    {
        /// <summary>GUID of the profile, or its name if there is none, and the name.</summary>
        public string Id, Name;
        /// <summary>The effect it shows.</summary>
        public Look Look;
        /// <summary>True if it was created by this program and can be deleted here.</summary>
        public bool IsOwn;
        /// <summary>The shell, if it has no visible profile yet.</summary>
        public InstalledShell Missing;
    }

    /// <summary>Reads and changes the effects of the profiles.</summary>
    public static partial class Profiles
    {
        /// <summary>Id of profiles.defaults: later profiles and programs without a profile.</summary>
        public const string Rest = "";
        /// <summary>Setting with the path of the shader.</summary>
        private const string ShaderKey = TerminalSettings.ShaderKey;

        /// <summary>GUID and source of the LCD in version 1, which was a profile from a fragment.</summary>
        private const string PocketLcd = "{08ce53eb-b2f4-548c-a76b-cafe6ad22146}", LegacySource = "wt-crt-effect";

        // --- Reading -----------------------------------------------------------------------------

        /// <summary>The visible profiles, and the shells on this computer that have none yet.</summary>
        public static List<TerminalProfile> Load()
        {
            JsonNode root = JsonText.Parse(File.ReadAllText(TerminalSettings.RequireFiles()[0]));
            List<JsonNode> visible = Entries(root).Where(p => !IsHidden(p) && !string.IsNullOrEmpty(p.GetString("name"))).ToList();
            List<TerminalProfile> list = visible.Select(p => new TerminalProfile
            {
                Id = IdOf(p), Name = p.GetString("name"), Look = Effective(root, p), IsOwn = IsOwn(p)
            }).ToList();
            foreach (InstalledShell s in InstalledShell.All().Where(s => !visible.Any(s.IsIn)))
                list.Add(new TerminalProfile { Id = OwnGuid(s.Name), Name = s.Name, Missing = s });
            return list;
        }

        /// <summary>The effect of everything that has no profile in the list.</summary>
        public static Look RestLook()
        {
            return OwnLook(Find(JsonText.Parse(File.ReadAllText(TerminalSettings.RequireFiles()[0])), Rest)) ?? Look.Off;
        }

        /// <summary>All profiles in settings.json.</summary>
        private static List<JsonNode> Entries(JsonNode root)
        {
            JsonNode list = TerminalSettings.Profiles(root).Get("list");
            return list == null ? new List<JsonNode>() : list.Items;
        }

        /// <summary>GUID of a profile, or its name if there is none.</summary>
        private static string IdOf(JsonNode p) { return p.GetString("guid") ?? p.GetString("name") ?? ""; }

        /// <summary>True if the user has hidden the profile.</summary>
        private static bool IsHidden(JsonNode p)
        {
            JsonNode hidden = p.Get("hidden");
            return hidden != null && hidden.Text == "true";
        }

        /// <summary>A profile by its id. Rest is profiles.defaults.</summary>
        private static JsonNode Find(JsonNode root, string id)
        {
            return id == Rest ? TerminalSettings.Profiles(root).Get("defaults")
                : Entries(root).Find(p => string.Equals(IdOf(p), id, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Null if the profile does not set a shader and therefore inherits it from the defaults.</summary>
        private static Look? OwnLook(JsonNode holder)
        {
            JsonNode shader = holder == null ? null : holder.Get(ShaderKey);
            if (shader == null) return null;
            if (shader.Kind != '"' || shader.Text.Length == 0) return Look.Off;
            return TerminalSettings.SamePath(shader.Text, Paths.Shader("crt")) ? Look.Crt
                : TerminalSettings.SamePath(shader.Text, Paths.Shader("lcd")) ? Look.Lcd : Look.Custom;
        }

        /// <summary>The effect that a profile really shows, including an inherited one.</summary>
        private static Look Effective(JsonNode root, JsonNode profile)
        {
            return OwnLook(profile) ?? OwnLook(Find(root, Rest)) ?? Look.Off;
        }

        // --- Changing ----------------------------------------------------------------------------

        /// <summary>Sets the effect of a profile, or of Rest. All other profiles keep theirs.</summary>
        public static void Set(string id, Look look)
        {
            Change(look, (t, saved) => id == Rest ? SetRest(t, saved, look) : Apply(t, saved, id, look));
        }

        /// <summary>Sets the effect of all profiles and of Rest.</summary>
        public static void SetAll(Look look)
        {
            Change(look, (t, saved) =>
            {
                // The LCD needs its font, which profiles with another effect would inherit
                t = SetRest(t, saved, look == Look.Crt ? Look.Crt : Look.Off);
                foreach (string id in Entries(JsonText.Parse(t)).Select(IdOf).ToList()) t = Apply(t, saved, id, look);
                return t;
            });
        }

        /// <summary>
        /// Brings the profiles in line with the values of the effects: margin, its color and, if wanted,
        /// the font of the LCD. What the user has changed in Terminal is kept.
        /// </summary>
        public static void Update(bool font)
        {
            TerminalSettings.EditAll((file, t) =>
            {
                var saved = new Saved(file);
                List<string> lcds = Entries(JsonText.Parse(t)).Where(p => OwnLook(p) == Look.Lcd).Select(IdOf).ToList();
                if (lcds.Count > 0) LcdLook.InstallFonts();
                if (font) foreach (string id in lcds) t = UpdateFont(t, id);
                t = UpdateCrtFont(UpdateFrame(t, saved, false), saved, null, false);
                saved.Write();
                return t;
            });
            Frame.DeleteOldImages();
        }

        /// <summary>Sets the font of a profile with the LCD, unless the user has chosen another one.</summary>
        private static string UpdateFont(string t, string id)
        {
            Func<JsonNode> node = () => Find(JsonText.Parse(t), id).Get("font");
            if (node() == null || node().Kind != '{' || !LcdLook.IsOurs("font", node(), null)) return t;
            foreach (KeyValuePair<string, string> f in LcdLook.Font.Reverse())
                if (f.Value == null) t = JsonText.RemoveMember(t, node(), f.Key);
                else if (node().Get(f.Key) == null || Raw(t, node().Get(f.Key)) != f.Value) t = JsonText.SetMember(t, node(), f.Key, f.Value);
            return t;
        }

        /// <summary>
        /// Margin and its color. Not set in the defaults, because profiles without an effect would inherit them.
        /// "key.set" remembers our value, so changes by the user are noticed.
        /// </summary>
        private static string UpdateFrame(string t, Saved saved, bool remove)
        {
            Dictionary<string, string> crt = null, lcd = null;
            foreach (string id in Entries(JsonText.Parse(t)).Select(IdOf).ToList())
            {
                JsonNode root = JsonText.Parse(t);
                Look look = remove ? Look.Off : Effective(root, Find(root, id));
                Dictionary<string, string> values = look == Look.Lcd ? lcd ?? (lcd = Frame.Values(look, new LcdEffect().Current))
                    : look == Look.Crt ? crt ?? (crt = Frame.Values(look, new CrtEffect().Current)) : null;
                // Our own picture without a memory of it, e.g. after an old settings.json was put back: not an original
                JsonNode image = Find(root, id).Get("backgroundImage");
                bool leftover = image != null && Frame.IsOurs(image) && !saved.Has(id, "backgroundImage");
                foreach (string key in Frame.Keys)
                {
                    JsonNode p = Find(JsonText.Parse(t), id);
                    string now = p.Get(key) == null ? null : Raw(t, p.Get(key)), ours = saved.Get(id, key + ".set"), want = values == null ? null : values[key];
                    if (want != null)
                    {
                        if (!saved.Has(id, key)) saved.Set(id, key, leftover ? null : now);
                        else if (want == ours || key != "padding" && now != null && !Same(now, ours)) continue;
                        saved.Set(id, key + ".set", want);
                        if (now != want) t = JsonText.SetMember(t, p, key, want);
                    }
                    else if (saved.Has(id, key))
                    {
                        string original = saved.Get(id, key);
                        if (now != null && Same(now, ours)) t = original == null ? JsonText.RemoveMember(t, p, key) : JsonText.SetMember(t, p, key, original);
                        saved.Forget(id, key); saved.Forget(id, key + ".set");
                    }
                }
            }
            return t;
        }

        /// <summary>Creates a profile, or shows it again if it was hidden. Returns its id.</summary>
        public static string Create(InstalledShell shell, string name, Look look)
        {
            string guid = OwnGuid(name);
            Change(look, (t, saved) =>
            {
                Func<JsonNode> profiles = () => TerminalSettings.Profiles(JsonText.Parse(t));
                if (profiles().Get("list") == null) t = JsonText.SetMember(t, profiles(), "list", "[]");
                JsonNode entry = Find(JsonText.Parse(t), guid);
                if (entry == null)
                {
                    string nl = JsonText.NewLine(t), i = nl + new string(' ', 16);
                    t = JsonText.AddItem(t, profiles().Get("list"), "{" + i + "\"commandline\": " + JsonText.Quote(shell.Command) + "," +
                        i + "\"guid\": \"" + guid + "\"," + i + "\"hidden\": false," + i + "\"name\": " + JsonText.Quote(name) + "," +
                        i + "\"startingDirectory\": \"%USERPROFILE%\"" + nl + new string(' ', 12) + "}");
                }
                else if (IsHidden(entry)) t = JsonText.SetMember(t, entry, "hidden", "false");
                return Apply(t, saved, guid, look);
            });
            return guid;
        }

        /// <summary>Creates a further profile for a shell, for example "Command Prompt (LCD)".</summary>
        public static string Add(InstalledShell shell, Look look)
        {
            var names = new HashSet<string>(Load().Where(p => p.Missing == null).Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            string suffix = look == Look.Crt ? "CRT" : "LCD", name = shell.Name + " (" + suffix + ")";
            for (int i = 2; names.Contains(name); i++) name = shell.Name + " (" + suffix + " " + i + ")";
            return Create(shell, name, look);
        }

        /// <summary>Deletes a profile that was created by this program.</summary>
        public static void Remove(string id)
        {
            Change(Look.Off, (t, saved) =>
            {
                JsonNode entry = Find(JsonText.Parse(t), id);
                return entry == null || !IsOwn(entry) ? t : RemoveEntry(t, saved, id);
            });
        }

        /// <summary>Deletes a profile and what is remembered about it.</summary>
        private static string RemoveEntry(string t, Saved saved, string id)
        {
            JsonNode root = JsonText.Parse(t);
            t = JsonText.RemoveItem(t, TerminalSettings.Profiles(root).Get("list"), Find(root, id));
            saved.Forget(id);
            root = JsonText.Parse(t);
            JsonNode next = Entries(root).Find(p => !IsHidden(p));
            // Terminal would complain about a default profile that no longer exists
            return next != null && string.Equals(root.GetString("defaultProfile"), id, StringComparison.OrdinalIgnoreCase)
                ? JsonText.SetMember(t, root, "defaultProfile", JsonText.Quote(IdOf(next))) : t;
        }

        /// <summary>
        /// Frame for all changes of an effect: installs what is needed, changes every settings.json and then
        /// updates border and font.
        /// </summary>
        private static void Change(Look look, Func<string, Saved, string> change)
        {
            TerminalSettings.RequireFiles();
            if (look == Look.Lcd) LcdLook.InstallFonts();
            TerminalSettings.EditAll((file, t) =>
            {
                var saved = new Saved(file);
                t = UpdateCrtFont(UpdateFrame(change(t, saved), saved, false), saved, null, false);
                saved.Write();      // before settings.json, so the originals can never get lost
                return t;
            });
        }

        /// <summary>
        /// Profiles without a shader of their own inherit it from the defaults. They get the value they had so
        /// far, because only the rest is supposed to change.
        /// </summary>
        private static string SetRest(string t, Saved saved, Look look)
        {
            JsonNode root = JsonText.Parse(t), defaults = Find(root, Rest);
            if (defaults == null)
            {
                if (look == Look.Off) return t;
                t = JsonText.SetMember(t, TerminalSettings.Profiles(root), "defaults", "{}");
                defaults = Find(JsonText.Parse(t), Rest);
            }
            if ((OwnLook(defaults) ?? Look.Off) == look) return t;
            string before = defaults.Get(ShaderKey) == null ? "\"\"" : Raw(t, defaults.Get(ShaderKey));
            t = Apply(t, saved, Rest, look);
            foreach (string id in Entries(JsonText.Parse(t)).Select(IdOf).ToList())
            {
                JsonNode p = Find(JsonText.Parse(t), id);
                if (p.Get(ShaderKey) == null) t = JsonText.SetMember(t, p, ShaderKey, before);
                else if (look == Look.Off && OwnLook(p) == Look.Off) t = JsonText.RemoveMember(t, p, ShaderKey);    // not needed any more
            }
            return t;
        }

        /// <summary>A value as it is written in the text.</summary>
        private static string Raw(string t, JsonNode n) { return t.Substring(n.Start, n.End - n.Start); }

        /// <summary>
        /// Sets the effect of one profile: the shader, and with the LCD also the settings in LcdLook.Values.
        /// </summary>
        private static string Apply(string t, Saved saved, string id, Look look)
        {
            Func<JsonNode> entry = () => Find(JsonText.Parse(t), id);
            JsonNode p = entry();
            if (p == null) return t;
            Look? own = OwnLook(p);
            if (own == Look.Custom) saved.Set(id, ShaderKey, Raw(t, p.Get(ShaderKey)));

            // The LCD remembers the whole font, so the one of the CRT has to go first
            if (look == Look.Lcd) t = UpdateCrtFont(t, saved, id, true);
            if (look != Look.Lcd) t = RestoreLook(t, saved, id);
            else if (own != Look.Lcd)
            {
                foreach (KeyValuePair<string, string> k in LcdLook.Values.Reverse())
                {
                    p = entry();
                    if (!saved.Has(id, k.Key)) saved.Set(id, k.Key, p.Get(k.Key) == null ? null : Raw(t, p.Get(k.Key)));
                    t = JsonText.SetMember(t, p, k.Key, k.Value);
                }
            }

            if (look == Look.Crt || look == Look.Lcd)
                return own == look ? t : JsonText.SetMember(t, entry(), ShaderKey, JsonText.Quote(Paths.Shader(look == Look.Crt ? "crt" : "lcd")));
            // Off: an empty path keeps the profile from inheriting an effect
            bool inherits = id != Rest && (OwnLook(Find(JsonText.Parse(t), Rest)) ?? Look.Off) != Look.Off;
            return inherits ? JsonText.SetMember(t, entry(), ShaderKey, "\"\"") : JsonText.RemoveMember(t, entry(), ShaderKey);
        }

        /// <summary>Puts back what the LCD replaced, except for values that were changed since then.</summary>
        private static string RestoreLook(string t, Saved saved, string id)
        {
            if (!saved.Has(id, "font") && OwnLook(Find(JsonText.Parse(t), id)) != Look.Lcd) return t;
            foreach (KeyValuePair<string, string> k in LcdLook.Values)
            {
                JsonNode p = Find(JsonText.Parse(t), id), value = p.Get(k.Key);
                string original = saved.Get(id, k.Key);
                saved.Forget(id, k.Key);
                if (value == null || !LcdLook.IsOurs(k.Key, value, Raw(t, value))) continue;
                t = original == null ? JsonText.RemoveMember(t, p, k.Key) : JsonText.SetMember(t, p, k.Key, original);
            }
            return t;
        }

        // --- Version 1, uninstalling -------------------------------------------------------------

        /// <summary>File of the LCD profile of version 1.</summary>
        private static string Fragment
        {
            get { return Path.Combine(Paths.LocalAppData, @"Microsoft\Windows Terminal\Fragments", LegacySource, "lcd.json"); }
        }

        /// <summary>
        /// Turns the fragment profile of version 1 into a normal profile and repairs missing fonts.
        /// </summary>
        public static void Migrate()
        {
            if (TerminalSettings.Files.Count == 0) return;
            if (File.Exists(Fragment))
            {
                string text = File.ReadAllText(Fragment);
                List<JsonMember> members = JsonText.Parse(text).Get("profiles").Items[0].Members;
                TerminalSettings.EditAll((file, t) =>
                {
                    Func<JsonNode> entry = () => Find(JsonText.Parse(t), PocketLcd);
                    if (entry() == null) return t;
                    foreach (JsonMember m in Enumerable.Reverse(members))
                        if (entry().Get(m.Name) == null) t = JsonText.SetMember(t, entry(), m.Name, Raw(text, m.Value));
                    return JsonText.RemoveMember(t, entry(), "source");
                });
                RemoveFragment();
            }
            Update(false);
            DosFont.RemoveOld();
        }

        /// <summary>Deletes the file of version 1 and its folder if that is empty.</summary>
        private static void RemoveFragment()
        {
            if (File.Exists(Fragment)) File.Delete(Fragment);
            string dir = Path.GetDirectoryName(Fragment);
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }

        /// <summary>Removes the effects and the profiles of this program and restores the originals.</summary>
        public static void Uninstall()
        {
            TerminalSettings.EditAll((file, t) =>
            {
                var saved = new Saved(file);
                t = UpdateCrtFont(UpdateFrame(t, saved, true), saved, null, true);
                foreach (string id in Entries(JsonText.Parse(t)).Select(IdOf).Concat(new[] { Rest }).ToList())
                {
                    JsonNode p = Find(JsonText.Parse(t), id);
                    if (p == null) continue;
                    if (id != Rest && (IsOwn(p) || p.GetString("source") == LegacySource)) { t = RemoveEntry(t, saved, id); continue; }
                    t = RestoreLook(t, saved, id);
                    p = Find(JsonText.Parse(t), id);
                    string original = saved.Get(id, ShaderKey);
                    if (OwnLook(p) == Look.Custom || OwnLook(p) == null && original == null) continue;
                    t = original == null ? JsonText.RemoveMember(t, p, ShaderKey) : JsonText.SetMember(t, p, ShaderKey, original);
                }
                return t;
            });
            RemoveFragment();
            LcdLook.UninstallFonts();
            Frame.DeleteImages();
            Saved.Delete();
        }

        /// <summary>True if the profile was created by this program.</summary>
        private static bool IsOwn(JsonNode profile)
        {
            string guid = profile.GetString("guid");
            return guid != null && profile.GetString("source") == null && (guid == PocketLcd || guid == OwnGuid(profile.GetString("name") ?? ""));
        }

        /// <summary>Always the same GUID for the same name, so a profile is never created twice.</summary>
        private static string OwnGuid(string name)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return new Guid(sha.ComputeHash(Encoding.UTF8.GetBytes("WindowsTerminalEffects.CRT/" + name)).Take(16).ToArray()).ToString("B");
        }
    }
}
