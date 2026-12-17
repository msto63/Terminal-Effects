// ============================================================================
//  Appearance.cs  -  Dark or light colors for the window
//
//  The XAML and the code use the dark colors. In the light mode each of them is replaced by
//  its light partner when a page is built. The choice is kept in the data folder; "System"
//  follows the setting "Choose your app mode" of Windows.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace TerminalEffects
{
    /// <summary>What the user chose on the page Settings.</summary>
    public enum AppearanceMode
    {
        /// <summary>Dark colors, the default.</summary>
        Dark,
        /// <summary>Light colors.</summary>
        Light,
        /// <summary>Like the app mode of Windows.</summary>
        System
    }

    /// <summary>Colors of the window: dark, light or like Windows.</summary>
    public static class Appearance
    {
        /// <summary>Dark color and its light partner. Keys are upper case.</summary>
        private static readonly Dictionary<string, string> LightColors = new Dictionary<string, string>
        {
            { "#0B0E0D", "#F2F4F3" },   // background, fields
            { "#0E1311", "#E7EBE9" },   // tabs and footer
            { "#121715", "#FFFFFF" },   // cards, lists
            { "#151C19", "#FBFCFB" },   // buttons
            { "#18201C", "#D9E0DC" },   // lines, tooltips
            { "#183A2A", "#D3EEDF" },   // pressed, chosen
            { "#1E7A4C", "#9ED8B8" },   // start of a slider
            { "#1F2925", "#D3DBD7" },   // edge of cards
            { "#22302A", "#E2ECE7" },   // chosen segment
            { "#24302B", "#D9E0DC" },   // slider track
            { "#26332D", "#C3CCC7" },   // scroll bar
            { "#2C3A34", "#C3CCC7" },   // edge of lists and tooltips
            { "#3A3320", "#E3C98F" },   // edge of own themes
            { "#3DFF9A", "#08804A" },   // accent: green of the CRT
            { "#5F7268", "#5B6B63" },   // dim text
            { "#D6E5DD", "#18211D" },   // text
            { "#F0FFF6", "#18211D" },   // edge of the chosen color
            { "#FFB547", "#A35C00" },   // amber: changed values, hints
            { "#FF5C5C", "#C62828" },   // errors
            { "#BCCBA6", "#556B3A" },   // accent of the LCD
            { "#5F6B55", "#B5C2A3" },   // start of a slider on the LCD
            { "#343C2F", "#E3E9DA" },   // pressed, chosen on the LCD
        };

        /// <summary>A color in the form #RRGGBB.</summary>
        private static readonly Regex HexColor = new Regex("#[0-9A-Fa-f]{6}\\b");

        /// <summary>What the user chose.</summary>
        public static AppearanceMode Mode { get; private set; }
        /// <summary>True if the window is light now.</summary>
        public static bool IsLight { get; private set; }

        /// <summary>File with the choice: Dark, Light or System.</summary>
        public static string FileName { get { return Path.Combine(Paths.Data, "appearance.txt"); } }

        /// <summary>Reads the choice of the user. Dark if there is none.</summary>
        public static void Load()
        {
            AppearanceMode mode = AppearanceMode.Dark;
            try
            {
                if (File.Exists(FileName) && !Enum.TryParse(File.ReadAllText(FileName).Trim(), true, out mode)) mode = AppearanceMode.Dark;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Mode = mode;
            Update();
        }

        /// <summary>Remembers a new choice. Returns true if the colors change.</summary>
        public static bool Choose(AppearanceMode mode)
        {
            Directory.CreateDirectory(Paths.Data);
            File.WriteAllText(FileName, mode.ToString());
            Mode = mode;
            return Update();
        }

        /// <summary>Checks the setting of Windows again. Returns true if the colors change.</summary>
        public static bool Update()
        {
            bool before = IsLight;
            IsLight = Mode == AppearanceMode.Light || (Mode == AppearanceMode.System && WindowsIsLight());
            return IsLight != before;
        }

        /// <summary>
        /// "Choose your app mode" of Windows. Without the value, as before Windows 10, apps are light.
        /// </summary>
        public static bool WindowsIsLight()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return !(value is int) || (int)value != 0;
                }
            }
            catch (System.Security.SecurityException) { return false; }
        }

        /// <summary>A dark color, or its light partner in the light mode.</summary>
        public static string Color(string dark)
        {
            string light;
            return IsLight && LightColors.TryGetValue(dark.ToUpperInvariant(), out light) ? light : dark;
        }

        /// <summary>
        /// Replaces the colors of a XAML text: first by the accents of a page, then by the light partners.
        /// </summary>
        public static string Apply(string xaml, IDictionary<string, string> accents)
        {
            return HexColor.Replace(xaml, m =>
            {
                string hex = m.Value.ToUpperInvariant(), accent;
                if (accents != null && accents.TryGetValue(hex, out accent)) hex = accent;
                return Color(hex);
            });
        }

        /// <summary>Sets a property of the window frame.</summary>
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Makes the title bar dark or light (attribute 20), where Windows supports it.</summary>
        public static void TitleBar(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            int dark = IsLight ? 0 : 1;
            try { DwmSetWindowAttribute(handle, 20, ref dark, 4); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }
}
