// ============================================================================
//  MainWindow.cs  -  The window with its four pages
//
//  Each page brings the whole content including header and footer, because the pages have
//  different colors. The window only switches between them. When the colors change from dark
//  to light or back, it builds all pages again.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace TerminalEffects
{
    /// <summary>
    /// The window with its four pages. Each page brings the whole content including
    /// header and footer, because the pages have different colors.
    /// </summary>
    public class MainWindow
    {
        /// <summary>The window itself.</summary>
        public readonly Window Window;
        /// <summary>Pages of the two effects.</summary>
        public EffectPage Crt, Lcd;
        /// <summary>Page with the profiles, which is shown first.</summary>
        public ProfilesPage Profiles;
        /// <summary>Page with the settings of the program.</summary>
        public SettingsPage Settings;
        /// <summary>The page that is shown.</summary>
        private Page current;
        /// <summary>The effects, for building the pages again.</summary>
        private readonly Effect crtEffect, lcdEffect;

        /// <summary>Creates the window and its pages and shows the profiles.</summary>
        public MainWindow(Effect crt, Effect lcd)
        {
            crtEffect = crt; lcdEffect = lcd;
            Appearance.Load();
            Window = new Window
            {
                Title = Installer.AppName, Width = 580, Height = 900, MinWidth = 520, MinHeight = 460,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, UseLayoutRounding = true, FontFamily = new FontFamily("Segoe UI")
            };
            TextOptions.SetTextFormattingMode(Window, TextFormattingMode.Display);

            string problem = null;
            try { TerminalEffects.Profiles.Migrate(); }
            catch (Exception ex) { problem = ex.Message; }
            BuildPages(null, null);
            Show(Profiles);
            if (problem != null) Profiles.ShowError(problem);

            Window.SourceInitialized += delegate { Appearance.TitleBar(Window); };
            // Terminal or its settings may have changed while another window was active
            Window.Activated += delegate { current.Refresh(); };
            Window.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.F1) return;
                current.OpenManual(null);
                e.Handled = true;
            };
            // The app mode of Windows may change while the program is open
            UserPreferenceChangedEventHandler system = (s, e) =>
            {
                if (e.Category != UserPreferenceCategory.General) return;
                Window.Dispatcher.BeginInvoke(new Action(() => { if (Appearance.Update()) Recolor(); }));
            };
            SystemEvents.UserPreferenceChanged += system;
            Window.Closing += delegate
            {
                foreach (EffectPage p in new[] { Crt, Lcd }) p.Close();
            };
            Window.Closed += delegate { SystemEvents.UserPreferenceChanged -= system; };
        }

        /// <summary>
        /// Creates all pages in the current colors. crtStart and lcdStart are the values for the
        /// button Revert, or null for the values in the shader files.
        /// </summary>
        private void BuildPages(Values crtStart, Values lcdStart)
        {
            Window.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Appearance.Color("#0B0E0D")));
            Crt = new EffectPage(this, crtEffect, crtStart);
            Lcd = new EffectPage(this, lcdEffect, lcdStart);
            Profiles = new ProfilesPage(this);
            Settings = new SettingsPage(this);
        }

        /// <summary>Builds all pages again in the new colors and shows the same page as before.</summary>
        public void Recolor()
        {
            Page before = current;
            before.Leave();
            BuildPages(Crt.StartValues, Lcd.StartValues);
            current = null;
            Show(before == Crt ? Crt : before == Lcd ? Lcd : before == Profiles ? Profiles : (Page)Settings);
            Appearance.TitleBar(Window);
        }

        /// <summary>Page of an effect.</summary>
        public EffectPage PageOf(Look look) { return look == Look.Lcd ? Lcd : Crt; }

        /// <summary>Shows a page.</summary>
        public void Show(Page page)
        {
            if (current != null) current.Leave();
            current = page;
            Window.Content = page.Root;
            page.Refresh();
            page.RenderHeader();
        }
    }
}
