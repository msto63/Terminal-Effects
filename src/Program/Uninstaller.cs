// ============================================================================
//  Uninstaller.cs  -  Uninstalling
//
//  A part of Installer that only the program contains, not the setup, because it needs the
//  classes for effects and profiles.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.IO;
using System.Windows;

namespace TerminalEffects
{
    /// <summary>This part restores the settings before the program is removed.</summary>
    public static partial class Installer
    {
        /// <summary>Removes the effects from Windows Terminal, then the program. Own themes are kept.</summary>
        public static int Uninstall(bool silent)
        {
            if (!silent && !Dialog.Confirm(null, AppName, "Uninstall " + AppName + "?\n\nThe effects are removed from Windows Terminal, along with the profiles " +
                "you added with this program. Your other profiles get their previous font and colors back. Your themes are kept.", "Uninstall")) return 1;

            Profiles.Uninstall();
            Environment.CurrentDirectory = Path.GetTempPath();      // a folder in use cannot be deleted
            RemoveProgram(AppName, AppId);

            if (!silent) MessageBox.Show(AppName + " has been uninstalled.", AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
    }
}
