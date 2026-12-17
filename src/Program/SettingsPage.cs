// ============================================================================
//  SettingsPage.cs  -  The page with the settings of the program
//
//  Dark, light or the app mode of Windows for the colors of the window, and what the
//  program is: version, license, thanks and links to the manual and the project.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace TerminalEffects
{
    /// <summary>Settings of the program and what it is.</summary>
    public class SettingsPage : Page
    {
        /// <summary>The address of the project.</summary>
        public const string Website = "https://github.com/msto63/Terminal-Effects";
        /// <summary>Buttons for dark, light and the app mode of Windows.</summary>
        private readonly Dictionary<AppearanceMode, ToggleButton> modes = new Dictionary<AppearanceMode, ToggleButton>();

        /// <summary>Builds the page.</summary>
        public SettingsPage(MainWindow window) : base(window, "SettingsPage.xaml", new Dictionary<string, string>(), "SettingsTab")
        {
            WireMode("DarkBtn", AppearanceMode.Dark, "Dark colors, like a screen in a dark room");
            WireMode("LightBtn", AppearanceMode.Light, "Light colors");
            WireMode("SystemBtn", AppearanceMode.System, "Like other apps: follows \"Choose your app mode\" in the settings of Windows");
            Find<TextBlock>("AboutVersion").Text = "Version " + App.Version.Substring(0, App.Version.LastIndexOf('.'));
            var about = Find<Button>("AboutBtn");
            about.ToolTip = "Open the chapter About in the manual";
            about.Click += delegate { OpenManual("about"); };
            var licenses = Find<Button>("LicenseBtn");
            licenses.ToolTip = "Read the licenses of the program and its fonts";
            licenses.Click += delegate { OpenLicenses(); };
            var repo = Find<Button>("RepoBtn");
            repo.ToolTip = Website;
            repo.Click += delegate { OpenWebsite(Website); };
            SetStatus("Settings of this program", dim);
        }

        /// <summary>Connects a button for the colors of the window.</summary>
        private void WireMode(string name, AppearanceMode mode, string tooltip)
        {
            var b = Find<ToggleButton>(name);
            b.Tag = accent;
            b.ToolTip = tooltip;
            modes[mode] = b;
            b.Click += delegate
            {
                try
                {
                    if (Appearance.Choose(mode)) Main.Recolor();
                    Main.Settings.ShowMode();
                }
                catch (System.Exception ex) { SetStatus("Could not save the setting: " + ex.Message, error); }
            };
        }

        /// <summary>Marks the chosen colors and says what they are.</summary>
        public void ShowMode()
        {
            Refresh();
            string text = Appearance.Mode == AppearanceMode.System ? "like Windows, now " + (Appearance.IsLight ? "light" : "dark") : Appearance.Mode.ToString().ToLowerInvariant();
            SetStatus("Colors: " + text, accent);
        }

        /// <inheritdoc/>
        public override void Refresh()
        {
            base.Refresh();
            foreach (KeyValuePair<AppearanceMode, ToggleButton> m in modes) m.Value.IsChecked = m.Key == Appearance.Mode;
        }

        /// <inheritdoc/>
        public override void Leave() { SetStatus("Settings of this program", dim); }

        /// <inheritdoc/>
        protected override EffectPage HeaderSource { get { return Main.Crt; } }
        /// <inheritdoc/>
        protected override string[] HeaderLines { get { return new[] { "Terminal Effects", "Settings" }; } }
    }
}
