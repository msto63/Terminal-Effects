// ============================================================================
//  ProfilesPage.cs  -  The page with the list of Terminal profiles
//
//  One row per profile with the switch Off | CRT | LCD and buttons to open it, rows for all
//  profiles and for everything else, and below them a way to add profiles.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace TerminalEffects
{
    /// <summary>The list of Terminal profiles with the effect of each.</summary>
    public class ProfilesPage : Page
    {
        /// <summary>Colors of the switch.</summary>
        private readonly Brush crtBrush = UiBrush("#3DFF9A"), lcdBrush = UiBrush("#BCCBA6"), offBrush = UiBrush("#D6E5DD");
        /// <summary>Place of the rows.</summary>
        private readonly StackPanel list;
        /// <summary>Shells for which a profile can be added.</summary>
        private readonly ComboBox shells;
        /// <summary>The profiles that are shown.</summary>
        private List<TerminalProfile> profiles = new List<TerminalProfile>();
        /// <summary>What the rows were built from.</summary>
        private string shown;

        /// <summary>Builds the page.</summary>
        public ProfilesPage(MainWindow window) : base(window, "ProfilesPage.xaml", new Dictionary<string, string>(), "ProfilesTab")
        {
            list = Find<StackPanel>("ProfileList");
            shells = Find<ComboBox>("ShellBox");
            shells.ItemsSource = InstalledShell.All().Select(s => s.Name).ToList();
            shells.SelectedIndex = 0;
            WireAdd("AddCrtBtn", Look.Crt);
            WireAdd("AddLcdBtn", Look.Lcd);
            SetStatus("Choose an effect for each profile", dim);
        }

        /// <summary>Connects a button that adds a profile.</summary>
        private void WireAdd(string button, Look look)
        {
            var b = Find<Button>(button);
            b.ToolTip = "Add another profile with the " + NameOf(look) + " effect, so you can use the shell with and without it";
            b.Click += delegate
            {
                InstalledShell shell = InstalledShell.All().Find(s => s.Name == shells.SelectedItem as string);
                if (shell == null) return;
                Try(() =>
                {
                    string id = Profiles.Add(shell, look);
                    Refresh();
                    SetStatus("Added " + profiles.First(p => p.Id == id).Name, accent);
                });
            };
        }

        /// <summary>Name of an effect on the buttons.</summary>
        private static string NameOf(Look look) { return look == Look.Off ? "Off" : look == Look.Crt ? "CRT" : "LCD"; }

        /// <summary>Does something and shows the message if it fails.</summary>
        private void Try(Action action)
        {
            try { action(); }
            catch (Exception ex) { SetStatus(ex.Message, error); Refresh(); }
        }

        /// <inheritdoc/>
        public override void Leave() { SetStatus("Choose an effect for each profile", dim); }

        /// <inheritdoc/>
        public override void Refresh()
        {
            base.Refresh();
            Look rest = Look.Off;
            try { profiles = Profiles.Load(); rest = Profiles.RestLook(); }
            catch (Exception ex) { profiles = new List<TerminalProfile>(); SetStatus(ex.Message, error); }

            string state = rest + "|" + string.Join("|", profiles.Select(p => p.Id + p.Name + p.Look + (p.Missing != null)));
            if (state == shown) return;
            shown = state;
            list.Children.Clear();
            Find<StackPanel>("AddPanel").IsEnabled = profiles.Count > 0;
            if (profiles.Count == 0) return;

            List<Look> looks = profiles.Where(p => p.Missing == null).Select(p => p.Look).Distinct().ToList();
            Grid all = Row("All profiles", "", "Set the effect of all profiles at once", looks.Count == 1 ? looks[0] : Look.Custom, true, look =>
            {
                Profiles.SetAll(look);
                return look == Look.Off ? "All effects are off" : "All profiles: " + NameOf(look);
            });
            list.Children.Add(all);
            list.Children.Add(Line());
            foreach (TerminalProfile p in profiles) list.Children.Add(ProfileRow(p));
            list.Children.Add(Line());
            list.Children.Add(Row("Everything else", "Profiles added later and programs without a profile", "The LCD is not available here, because it needs a font of its own",
                rest, false, look => { Profiles.Set(Profiles.Rest, look); return "Everything else: " + NameOf(look); }));
            RenderHeader();
        }

        /// <summary>Creates a dividing line.</summary>
        private Border Line() { return new Border { Height = 1, Background = edge, Margin = new Thickness(0, 7, 0, 7) }; }

        /// <summary>Creates the row of a profile with the buttons to open and delete it.</summary>
        private Grid ProfileRow(TerminalProfile p)
        {
            string note = p.Missing != null ? "No profile yet – it is added when you use it" : p.Look == Look.Custom ? "Uses another shader" : "";
            Func<Look, string> set = look =>
            {
                if (p.Missing != null) Profiles.Create(p.Missing, p.Name, look);
                else Profiles.Set(p.Id, look);
                return p.Name + ": " + NameOf(look);
            };
            Grid g = Row(p.Name, note, p.Name, p.Look, true, set);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
            Put(g, buttons, 2);
            foreach (bool newWindow in new[] { false, true })
            {
                bool window = newWindow;
                var b = new Button { Content = window ? "Window" : "Tab", Style = (Style)Root.FindResource("SmallBtn"), Margin = new Thickness(0, 0, 4, 0),
                    ToolTip = window ? "Open in a new Terminal window" : "Open in a new tab of the most recently used Terminal window" };
                b.Click += delegate
                {
                    Try(() =>
                    {
                        if (p.Missing != null) { Profiles.Create(p.Missing, p.Name, p.Look); Refresh(); }
                        OpenTerminal(p.Id, p.Name, window);
                    });
                };
                buttons.Children.Add(b);
            }
            var x = new Button { Style = (Style)Root.FindResource("IconBtn"), Content = "×", FontSize = 15, ToolTip = "Delete this profile",
                Visibility = p.IsOwn ? Visibility.Visible : Visibility.Hidden };
            x.Click += delegate
            {
                if (!Dialog.Confirm(Main.Window, Installer.AppName, "Delete the Terminal profile “" + p.Name + "”?", "Delete")) return;
                Try(() => { Profiles.Remove(p.Id); Refresh(); SetStatus("Deleted " + p.Name, dim); });
            };
            buttons.Children.Add(x);
            return g;
        }

        /// <summary>Name, note and the switch Off | CRT | LCD. set returns the text for the status line.</summary>
        private Grid Row(string name, string note, string tooltip, Look look, bool lcd, Func<Look, string> set)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3), MinHeight = 30 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), ToolTip = tooltip, Background = Brushes.Transparent };
            TextBlock title = Text(name, 13, main);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            label.Children.Add(title);
            if (note.Length > 0)
            {
                TextBlock sub = Text(note, 10.5, dim);
                sub.TextWrapping = TextWrapping.Wrap;
                label.Children.Add(sub);
            }
            Put(g, label, 0);

            var segments = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (Look l in new[] { Look.Off, Look.Crt, Look.Lcd })
            {
                Look value = l;
                var b = new ToggleButton
                {
                    Content = NameOf(l), IsChecked = l == look, IsEnabled = l != Look.Lcd || lcd, Tag = l == Look.Crt ? crtBrush : l == Look.Lcd ? lcdBrush : offBrush,
                    Style = (Style)Root.FindResource("Segment")
                };
                b.Click += delegate
                {
                    Try(() =>
                    {
                        string done = set(value);
                        shown = null;       // rebuild the rows even if nothing has changed
                        Refresh();
                        SetStatus(done, accent);
                    });
                };
                segments.Children.Add(b);
            }
            Put(g, segments, 1);
            return g;
        }

        // --- Header ------------------------------------------------------------------------------

        /// <summary>Number of profiles with an effect.</summary>
        private int Count(Look look) { return profiles.Count(p => p.Look == look); }
        /// <summary>The header shows the effect that is used more often.</summary>
        protected override EffectPage HeaderSource { get { return Main.PageOf(Count(Look.Lcd) > Count(Look.Crt) ? Look.Lcd : Look.Crt); } }
        /// <inheritdoc/>
        protected override string[] HeaderLines
        {
            get
            {
                string summary = string.Join("  ", new[] { Look.Crt, Look.Lcd }.Where(l => Count(l) > 0).Select(l => Count(l) + " " + NameOf(l)));
                return new[] { "Terminal Effects", summary.Length == 0 ? "All off" : summary };
            }
        }
    }
}
