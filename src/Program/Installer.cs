// ============================================================================
//  Installer.cs  -  Installation for the current user
//
//  Works without administrator rights. The setup program uses Install(), the installed program
//  itself is the uninstaller (Uninstaller.cs). Both contain this file.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;

namespace TerminalEffects
{
    /// <summary>Installs and removes the program.</summary>
    public static partial class Installer
    {
        /// <summary>Files in the folder of the program: the licenses and the manual.</summary>
        private const string LicenseName = "Licenses.txt", ManualName = "Manual.html";
        /// <summary>Name of the program, and its name in the registry.</summary>
        public const string AppName = "Terminal Effects", AppId = "TerminalEffects";

        /// <summary>The first version, 1.x, was two programs; installing this one replaces them.</summary>
        private static readonly string[,] Replaced = { { "CRT Effect", "WindowsTerminalEffects.CRT" }, { "LCD Effect", "WindowsTerminalEffects.LCD" } };

        /// <summary>True while the tests run: registry and shortcuts are then separate from the real ones.</summary>
        private static bool Testing { get { return !string.IsNullOrEmpty(Paths.TestRoot); } }

        /// <summary>Registry key of a program in the list of installed apps.</summary>
        private static string UninstallKey(string id)
        {
            return (Testing ? @"Software\WTE_TEST\" : @"Software\Microsoft\Windows\CurrentVersion\Uninstall\") + id;
        }

        /// <summary>Folder of a program.</summary>
        public static string Folder(string app) { return Path.Combine(Paths.LocalAppData, "Programs", app); }

        /// <summary>File of a shortcut in the Start menu or on the desktop.</summary>
        private static string Shortcut(Environment.SpecialFolder folder, string app)
        {
            string dir = Testing ? Path.Combine(Paths.TestRoot, folder.ToString()) : Environment.GetFolderPath(folder);
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, app + ".lnk");
        }

        /// <summary>A running program cannot be overwritten or deleted, but it can be moved away.</summary>
        private static void MoveAway(string exe)
        {
            if (!File.Exists(exe)) return;
            try { File.Delete(exe); }
            catch (Exception)
            {
                string trash = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tmp");
                File.Move(exe, trash);
            }
        }

        /// <summary>True if a program of version 1 is still installed.</summary>
        public static bool ReplacesOld
        {
            get { return Enumerable.Range(0, 2).Any(i => File.Exists(Path.Combine(Folder(Replaced[i, 0]), Replaced[i, 0] + ".exe"))); }
        }

        /// <summary>Licenses of the program and its fonts, next to the installed program.</summary>
        public static string LicenseFile()
        {
            string dir = Folder(AppName);
            if (!Directory.Exists(dir)) dir = Path.GetTempPath();       // started without being installed
            string file = Path.Combine(dir, LicenseName);
            byte[] text = Paths.Resource("licenses.txt");
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(text)) File.WriteAllBytes(file, text);
            return file;
        }

        /// <summary>The manual, next to the running program. Only the setup contains it, not the program itself.</summary>
        public static string ManualFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ManualName); } }

        /// <summary>Installs or updates the program and returns its path.</summary>
        public static string Install(string version, byte[] program, bool desktop)
        {
            const string app = AppName, id = AppId;
            string dir = Folder(app), exe = Path.Combine(dir, app + ".exe");
            Directory.CreateDirectory(dir);
            MoveAway(exe);
            File.WriteAllBytes(exe, program);
            LicenseFile();
            byte[] manual = Paths.Resource("manual.html");
            File.WriteAllBytes(Path.Combine(dir, ManualName), manual);

            CreateShortcut(Shortcut(Environment.SpecialFolder.Programs, app), exe, dir);
            if (desktop) CreateShortcut(Shortcut(Environment.SpecialFolder.DesktopDirectory, app), exe, dir);

            // Entry in Settings > Apps > Installed apps
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey(id)))
            {
                k.SetValue("DisplayName", app);
                k.SetValue("DisplayVersion", version);
                k.SetValue("Publisher", "Terminal Effects");
                k.SetValue("DisplayIcon", exe);
                k.SetValue("InstallLocation", dir);
                k.SetValue("UninstallString", "\"" + exe + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + exe + "\" /uninstall /silent");
                k.SetValue("EstimatedSize", (program.Length + manual.Length) / 1024, RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            for (int i = 0; i < Replaced.GetLength(0); i++) RemoveProgram(Replaced[i, 0], Replaced[i, 1]);
            return exe;
        }

        /// <summary>Program, shortcuts and entry in the installed apps, but nothing in Windows Terminal.</summary>
        private static void RemoveProgram(string app, string id)
        {
            foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
                File.Delete(Shortcut(folder, app));
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey(id), false);
            string dir = Folder(app);
            MoveAway(Path.Combine(dir, app + ".exe"));
            if (Directory.Exists(dir)) foreach (string file in new[] { LicenseName, ManualName }) File.Delete(Path.Combine(dir, file));
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }

        /// <summary>Creates a shortcut with the scripting object of Windows, as .NET has no class for it.</summary>
        private static void CreateShortcut(string file, string exe, string dir)
        {
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(type);
            object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { file });
            Action<string, object> set = (name, value) => link.GetType().InvokeMember(name, BindingFlags.SetProperty, null, link, new[] { value });
            set("TargetPath", exe);
            set("WorkingDirectory", dir);
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
    }
}
