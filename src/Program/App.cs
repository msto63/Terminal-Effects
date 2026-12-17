// ============================================================================
//  App.cs  -  Entry point and command line of the program
//
//  Without arguments the window opens. "/all crt|lcd|off" and "/uninstall" work without it.
//  The version here, in Setup.cs and in build.ps1 has to be the same; ci.ps1 checks that.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Terminal Effects")]
[assembly: AssemblyProduct("Terminal Effects")]
[assembly: AssemblyCompany("Terminal Effects")]
[assembly: AssemblyCopyright("MIT License, fonts CC BY-SA 4.0, see Licenses.txt")]
[assembly: AssemblyVersion(TerminalEffects.App.Version)]
[assembly: AssemblyFileVersion(TerminalEffects.App.Version)]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace TerminalEffects
{
    /// <summary>Starts the program and reads its command line.</summary>
    public static class App
    {
        /// <summary>Version of the program, shown at the bottom of the window.</summary>
        public const string Version = "0.9.1.0";

        /// <summary>Finds the window of a copy that is already running.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowW(string cls, string title);
        /// <summary>Brings a window to the front.</summary>
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr h);
        /// <summary>Restores a minimized window (command 9).</summary>
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr h, int cmd);

        /// <summary>
        /// Without arguments the window opens. /all crt|lcd|off sets the effect of all
        /// profiles without a window, /uninstall [/silent] removes the program.
        /// </summary>
        [STAThread]
        public static int Main(string[] args)
        {
            string command = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            bool silent = Array.IndexOf(args, "/silent") >= 0 || command == "/all";
            // Error messages of .NET in English, like the rest of the program
            CultureInfo.DefaultThreadCurrentUICulture = Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            try
            {
                // Uninstalling works even while the window of another copy is open
                if (command == "/uninstall") return Installer.Uninstall(silent);
                bool first;
                using (new Mutex(true, Installer.AppId + (Paths.TestRoot ?? "").GetHashCode(), out first))
                {
                    // Only one window at a time: show the one that is already open
                    if (!first && command == "")
                    {
                        IntPtr h = FindWindowW(null, Installer.AppName);
                        if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
                        return 0;
                    }
                    // After an update this replaces the shader files and keeps the values of the user
                    Effect crt = new CrtEffect(), lcd = new LcdEffect();
                    crt.Deploy();
                    lcd.Deploy();
                    if (command == "/all")
                    {
                        Profiles.Migrate();
                        Profiles.SetAll((Look)Enum.Parse(typeof(Look), args.Length > 1 ? args[1] : "", true));
                        return 0;
                    }
                    new Application().Run(new MainWindow(crt, lcd).Window);
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent) MessageBox.Show(ex.Message, Installer.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
