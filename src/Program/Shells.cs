// ============================================================================
//  Shells.cs  -  The shells on this computer, and opening them
//
//  Finds Command Prompt, PowerShell and the Linux distributions of WSL, and recognizes the
//  profiles that belong to them. The launcher calls wt.exe.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace TerminalEffects
{
    /// <summary>A shell on this computer, with or without a Terminal profile.</summary>
    public class InstalledShell
    {
        /// <summary>Name of the shell, also of a profile that is created for it.</summary>
        public string Name;
        /// <summary>Command line that starts it.</summary>
        public string Command;
        /// <summary>Name of the Linux distribution, or null.</summary>
        public string Distro;
        /// <summary>GUID of the profile that comes with Terminal, or null.</summary>
        public string KnownGuid;

        /// <summary>True if the profile opens this shell without special arguments.</summary>
        public bool IsIn(JsonNode profile)
        {
            if (KnownGuid != null && string.Equals(profile.GetString("guid"), KnownGuid, StringComparison.OrdinalIgnoreCase)) return true;
            string source = profile.GetString("source") ?? "", command = (profile.GetString("commandline") ?? "").Trim();
            if (Distro != null)
                return source.IndexOf("WSL", StringComparison.OrdinalIgnoreCase) >= 0 && profile.GetString("name") == Distro
                    || command.StartsWith("wsl", StringComparison.OrdinalIgnoreCase) && command.Replace("\"", "").Split(' ').Contains(Distro);
            command = command.Replace("\"", "");
            if (command.EndsWith(" -NoLogo", StringComparison.OrdinalIgnoreCase)) command = command.Substring(0, command.Length - 8).TrimEnd();
            string program = Command.Split(' ')[0];
            command = command.Substring(command.LastIndexOf('\\') + 1);
            return string.Equals(command, program, StringComparison.OrdinalIgnoreCase) || string.Equals(command + ".exe", program, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>All shells that were found.</summary>
        public static List<InstalledShell> All()
        {
            var shells = new List<InstalledShell>
            {
                new InstalledShell { Name = "Command Prompt", Command = "cmd.exe", KnownGuid = "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}" },
                new InstalledShell { Name = "Windows PowerShell", Command = "powershell.exe -NoLogo", KnownGuid = "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}" },
            };
            if (OnPath("pwsh.exe"))
                shells.Add(new InstalledShell { Name = "PowerShell 7", Command = "pwsh.exe -NoLogo", KnownGuid = "{574e775e-4f2a-5b96-ac1e-a2962a402336}" });
            // Distributions of the Windows Subsystem for Linux
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss"))
            {
                if (k == null) return shells;
                foreach (string id in k.GetSubKeyNames())
                    using (RegistryKey distro = k.OpenSubKey(id))
                    {
                        string name = distro.GetValue("DistributionName") as string;
                        if (!string.IsNullOrEmpty(name) && !name.StartsWith("docker-desktop"))
                            shells.Add(new InstalledShell { Name = name, Command = "wsl.exe -d " + Launcher.Quote(name) + " --cd ~", Distro = name });
                    }
            }
            return shells;
        }

        /// <summary>True if a program is in one of the folders in PATH.</summary>
        private static bool OnPath(string program)
        {
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
                .Any(p => p.Length > 0 && p.IndexOfAny(Path.GetInvalidPathChars()) < 0 && File.Exists(Path.Combine(p, program)));
        }
    }

    /// <summary>Opens profiles in Windows Terminal.</summary>
    public static class Launcher
    {
        /// <summary>An argument for wt.exe in quotation marks.</summary>
        public static string Quote(string s)
        {
            // wt.exe treats ; as a separator between commands, even inside quotes
            return "\"" + s.Replace("\"", "").Replace(";", "\\;") + "\"";
        }

        /// <summary>Opens a profile in a new tab of the last used window, or in a new window.</summary>
        public static void Open(string profile, bool newWindow)
        {
            string arguments = "-w " + (newWindow ? "new" : "0") + " new-tab -p " + Quote(profile);
            if (!string.IsNullOrEmpty(Paths.TestRoot)) { File.WriteAllText(Path.Combine(Paths.TestRoot, "wt.txt"), arguments); return; }
            string alias = Path.Combine(Paths.LocalAppData, @"Microsoft\WindowsApps\wt.exe");
            Process.Start(new ProcessStartInfo(File.Exists(alias) ? alias : "wt.exe", arguments) { UseShellExecute = true });
        }
    }
}
