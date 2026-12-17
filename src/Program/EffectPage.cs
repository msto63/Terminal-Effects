// ============================================================================
//  EffectPage.cs  -  Page of one effect: themes, font and sliders
//
//  Both effects use this page. It is built from Effect.Params and Effect.Colors, so a new
//  parameter does not need any code here. Changes are written to the shader file after a short
//  pause and shown by the Terminal at once.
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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace TerminalEffects
{
    /// <summary>The page "CRT Effect" or "LCD Effect".</summary>
    public class EffectPage : Page
    {
        /// <summary>The controls of a parameter.</summary>
        private class Row { public List<ToggleButton> Choices = new List<ToggleButton>(); public Param P; public Slider Slider; public TextBox Box; public Button Reset; }
        /// <summary>The controls of a color.</summary>
        private class ColorRow { public ColorParam C; public TextBox Box; public Border Preview; public List<Border> Swatches = new List<Border>(); public Button Reset; }

        /// <summary>The effect of this page.</summary>
        public readonly Effect Effect;
        /// <summary>The values as they are shown, also before they are saved.</summary>
        public readonly Values Current;
        /// <summary>The same as Effect, for the code of this class.</summary>
        private readonly Effect effect;
        /// <summary>
        /// The values when the program was opened, for the button that restores them, and the current ones.
        /// </summary>
        private readonly Values startValues, current;
        /// <summary>Rows by the name of the parameter.</summary>
        private readonly Dictionary<string, Row> rows = new Dictionary<string, Row>();
        /// <summary>Rows by the name of the color.</summary>
        private readonly Dictionary<string, ColorRow> colorRows = new Dictionary<string, ColorRow>();
        /// <summary>Saves after a short pause, so moving a slider does not write the file all the time.</summary>
        private readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        /// <summary>Border of the chosen color.</summary>
        private readonly Brush white = UiBrush("#F0FFF6");
        /// <summary>Field for the name of a new theme.</summary>
        private readonly TextBox themeName;
        /// <summary>Small, medium, large.</summary>
        private readonly List<ToggleButton> sizes = new List<ToggleButton>();
        /// <summary>Themes that the user has saved.</summary>
        private List<Theme> userThemes = new List<Theme>();
        /// <summary>Profiles that show the effect.</summary>
        private List<TerminalProfile> users = new List<TerminalProfile>();
        /// <summary>
        /// used: something shows the effect. fillingFonts: the list changes by itself, not by the user. fontHint:
        /// the hint to restart Terminal is shown.
        /// </summary>
        private bool used, fillingFonts, fontHint;
        /// <summary>List of the fonts. Its Tag is set as soon as it contains the installed ones.</summary>
        private ComboBox fontBox;
        /// <summary>Back to the font of each profile.</summary>
        private Button fontReset;
        /// <summary>Row with small, medium and large.</summary>
        private Grid sizeRow;
        /// <summary>Second line of the header: the name of the theme.</summary>
        private string subtitle = "";

        /// <summary>
        /// Builds the page and shows the values of the shader file. start is what the button Revert
        /// restores; null means the values of the shader file.
        /// </summary>
        public EffectPage(MainWindow window, Effect effect, Values start) : base(window, "EffectPage.xaml", effect.Accents, effect.Look == Look.Crt ? "CrtTab" : "LcdTab")
        {
            Effect = this.effect = effect;
            themeName = Find<TextBox>("ThemeName");
            Values saved = effect.Read();
            startValues = start ?? saved;
            Current = current = new Values(effect.Defaults);
            foreach (KeyValuePair<string, object> kv in saved) current[kv.Key] = kv.Value;
            BuildRows();
            BuildThemes();
            WireLauncher();
            var undo = Find<Button>("UndoBtn");
            undo.Visibility = Visibility.Visible;
            undo.ToolTip = "Reset all values to what they were when the program was opened";
            undo.Click += delegate { Apply(startValues); SetStatus("Values restored", dim); };
            saveTimer.Tick += delegate { Save(); };
            subtitle = MatchingTheme();
            Refresh();
            ShowState();
        }

        /// <summary>The values when the program was opened, which the button Revert restores.</summary>
        public Values StartValues { get { return startValues; } }

        /// <inheritdoc/>
        protected override EffectPage HeaderSource { get { return this; } }
        /// <inheritdoc/>
        protected override string[] HeaderLines { get { return new[] { effect.Name, subtitle }; } }

        // --- Where the effect is shown, saving ---------------------------------------------------

        /// <inheritdoc/>
        public override void Refresh()
        {
            base.Refresh();
            ShowSize();
            bool rest = false;
            try
            {
                users = Profiles.Load().Where(p => p.Look == effect.Look).ToList();
                rest = Profiles.RestLook() == effect.Look;
            }
            catch (Exception ex) { users = new List<TerminalProfile>(); SetStatus(ex.Message, error); }
            bool before = used;
            used = rest || users.Count > 0;
            Find<Grid>("UsedPanel").Visibility = users.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Find<DockPanel>("UnusedPanel").Visibility = users.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            var box = Find<ComboBox>("UsedBox");
            // Keep the selected profile if it is still there, unless the user is just choosing
            if (!box.IsDropDownOpen)
            {
                int selected = box.SelectedIndex < 0 ? 0 : box.SelectedIndex;
                string last = box.SelectedItem as string;
                List<string> names = users.Select(p => p.Name).ToList();
                box.ItemsSource = names;
                box.SelectedIndex = last != null && names.Contains(last) && !(selected < names.Count && names[selected] == last) ? names.IndexOf(last)
                    : Math.Min(selected, names.Count - 1);
            }
            if (used != before || fontHint != NeedsRestart()) ShowState();
        }

        /// <summary>True if a Terminal is running that does not know the font yet.</summary>
        private bool NeedsRestart() { return used && Fonts.IsUnknownToTerminal(effect.FontFile(current)); }

        /// <summary>Stays until Terminal was restarted.</summary>
        private bool ShowFontHint()
        {
            fontHint = NeedsRestart();
            if (fontHint) SetStatus("Close all Terminal windows once, it does not know the new font yet", amber);
            return fontHint;
        }

        /// <summary>Says in the status line what the user can do here.</summary>
        private void ShowState()
        {
            if (ShowFontHint()) return;
            SetStatus(used ? "Changes apply immediately" : "Choose on the page Profiles where to show the effect", used ? dim : amber);
        }

        /// <summary>Connects the buttons that open a profile with this effect.</summary>
        private void WireLauncher()
        {
            Action<bool> open = newWindow =>
            {
                int i = Find<ComboBox>("UsedBox").SelectedIndex;
                if (i < 0 || i >= users.Count) return;
                if (saveTimer.IsEnabled) Save();
                OpenTerminal(users[i].Id, users[i].Name, newWindow);
            };
            var tab = Find<Button>("TabBtn");
            tab.ToolTip = "Open in a new tab of the most recently used Terminal window";
            tab.Click += delegate { open(false); };
            var window = Find<Button>("WindowBtn");
            window.ToolTip = "Open in a new Terminal window";
            window.Click += delegate { open(true); };
            Find<Button>("ChooseBtn").Click += delegate { Main.Show(Main.Profiles); };
        }

        /// <inheritdoc/>
        public override void Leave() { if (saveTimer.IsEnabled) Save(); }

        /// <summary>
        /// Saves and gives the path in settings.json its normal spelling again. Called when the window closes.
        /// </summary>
        public void Close()
        {
            Leave();
            try { TerminalSettings.Normalize(effect.ShaderPath); } catch (Exception) { }
        }

        /// <summary>Called after each change: saves soon and draws the header.</summary>
        private void Changed()
        {
            saveTimer.Stop();
            saveTimer.Start();
            subtitle = MatchingTheme();
            RenderHeader();
        }

        /// <summary>Writes the values to the shader file and makes the Terminal load it.</summary>
        private void Save()
        {
            saveTimer.Stop();
            try
            {
                Values before = effect.Read();
                if (!effect.Write(current)) return;
                effect.Written(before, effect.Read());
                if (used) TerminalSettings.Reload(effect.ShaderPath);
                if (ShowFontHint()) return;
                string hint = effect.Hint(current);
                if (hint != null) { SetStatus(hint, amber); return; }
                SetStatus("Saved " + DateTime.Now.ToString("HH:mm:ss") + (used ? "" : " – no profile uses this effect yet"), used ? dim : amber);
            }
            catch (Exception ex) { SetStatus("Could not save: " + ex.Message, error); }
        }

        /// <summary>Name of the theme that has exactly the current values.</summary>
        private string MatchingTheme()
        {
            foreach (Theme t in effect.Builtin.Concat(userThemes))
                if (t.Values.Count > 0 && t.Values.All(kv => current.ContainsKey(kv.Key) && Same(kv.Key, kv.Value, current[kv.Key]))) return t.Name;
            return "Custom Values";
        }

        /// <summary>True if two values are shown as the same.</summary>
        private bool Same(string name, object a, object b)
        {
            if (a is double && b is double)
            {
                Param p = effect.Params.Find(x => x.Name == name);
                return p != null && p.Format((double)a) == p.Format((double)b);
            }
            return string.Equals(a as string, b as string, StringComparison.OrdinalIgnoreCase);
        }

        // --- Changing values ---------------------------------------------------------------------

        /// <summary>Sets a parameter. A value outside of the range extends the slider.</summary>
        private void SetValue(string name, double value)
        {
            Row r = rows[name];
            if (value < r.Slider.Minimum) r.Slider.Minimum = value;
            if (value > r.Slider.Maximum) r.Slider.Maximum = value;
            r.Slider.Value = value;
            Show(r);
        }

        /// <summary>Shows the current value in all controls of a parameter. Changed values are amber.</summary>
        private void Show(Row r)
        {
            bool changed = Math.Abs(r.Slider.Value - r.P.Default) > r.P.Step / 2;
            r.Box.Text = r.P.Show(r.Slider.Value);
            r.Box.Foreground = changed ? amber : accent;
            r.Reset.Visibility = changed ? Visibility.Visible : Visibility.Hidden;
            for (int i = 0; i < r.Choices.Count; i++) r.Choices[i].IsChecked = i == (int)Math.Round(r.Slider.Value);
            if (r.P.Name == effect.SizeParam || r.Choices.Count > 0) ShowSize();
        }

        /// <summary>Sets a color. Returns false if the text is not a color.</summary>
        private bool SetColor(string name, string hex)
        {
            double[] rgb = Hex.ToRgb(hex);
            if (rgb == null) return false;
            current[name] = Hex.FromRgb(rgb);
            Show(colorRows[name]);
            return true;
        }

        /// <summary>Shows the current value in all controls of a color.</summary>
        private void Show(ColorRow r)
        {
            string hex = current.Hex(r.C.Name);
            Brush b = MakeBrush(hex);
            r.Box.Text = hex;
            r.Box.Foreground = Hex.ToRgb(hex).Max() < 0.4 ? main : b;     // dark colors would be unreadable here
            r.Preview.Background = b;
            ((DropShadowEffect)r.Preview.Effect).Color = ((SolidColorBrush)b).Color;
            foreach (Border s in r.Swatches) s.BorderBrush = (string)s.Tag == hex ? white : edge;
            r.Reset.Visibility = hex != r.C.Default ? Visibility.Visible : Visibility.Hidden;
        }

        /// <summary>Sets several values, for example those of a theme.</summary>
        private void Apply(Values values)
        {
            foreach (KeyValuePair<string, object> kv in values)
            {
                if (kv.Key == effect.FontParam) { current[kv.Key] = kv.Value; ShowFont(); }
                else if (rows.ContainsKey(kv.Key)) SetValue(kv.Key, (double)kv.Value);
                else if (colorRows.ContainsKey(kv.Key)) SetColor(kv.Key, (string)kv.Value);
            }
            Changed();
        }

        // --- Parameter rows ----------------------------------------------------------------------

        /// <summary>Creates a card for each group and a row for each value.</summary>
        private void BuildRows()
        {
            var panel = Find<StackPanel>("ParamPanel");
            StackPanel group = null;
            string groupName = null;
            foreach (Param p in effect.Params)
            {
                if (p.Group != groupName)
                {
                    groupName = p.Group;
                    group = new StackPanel();
                    TextBlock title = Text(groupName.ToUpper(), 10.5, accent);
                    title.FontWeight = FontWeights.SemiBold;
                    title.Margin = new Thickness(0, 0, 0, 6);
                    group.Children.Add(title);
                    panel.Children.Add(new Border
                    {
                        Background = card, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(16, 12, 10, 8), Margin = new Thickness(6, 0, 0, 10), Child = group
                    });
                }
                if (p.Name == effect.SizeParam)
                {
                    if (effect.FontParam != null) group.Children.Add(FontRow());
                    group.Children.Add(SizeRow());
                }
                group.Children.Add(ParamRow(p));
                foreach (ColorParam c in effect.Colors.Where(c => c.After == p.Name)) group.Children.Add(ColorRowFor(c));
            }
        }

        /// <summary>Creates the columns of a row with its label: label, control, number, reset.</summary>
        private Grid RowGrid(string label, string name, string help)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3), ToolTip = help };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(Text(label, 13, main));
            TextBlock sub = Text(name, 9.5, dim);
            sub.FontFamily = new FontFamily("Cascadia Mono, Consolas");
            if (name.Length > 0) sp.Children.Add(sub);
            g.Children.Add(sp);
            return g;
        }

        /// <summary>Creates the button that sets a value back to its default.</summary>
        private Button ResetButton(string tooltip)
        {
            return new Button { Style = (Style)Root.FindResource("IconBtn"), Content = "↺", ToolTip = tooltip, Margin = new Thickness(4, 0, 0, 0) };
        }

        /// <summary>Enter or leaving the field commits, Esc reverts.</summary>
        private static void WireBox(TextBox box, Action commit, Action revert)
        {
            box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Return && e.Key != Key.Escape) return;
                if (e.Key == Key.Return) commit(); else revert();
                box.SelectAll();
                e.Handled = true;
            };
            box.LostKeyboardFocus += delegate { commit(); };
            box.GotKeyboardFocus += delegate { box.Dispatcher.BeginInvoke(new Action(box.SelectAll)); };
        }

        /// <summary>
        /// Creates the row of a parameter: a slider with a number, or buttons if there are only a few choices.
        /// </summary>
        private Grid ParamRow(Param p)
        {
            double start = current.Num(p.Name);
            Grid g = RowGrid(p.Label, p.Name, p.Help);
            var r = new Row
            {
                P = p,
                Slider = new Slider
                {
                    Minimum = Math.Min(p.Min, start), Maximum = Math.Max(p.Max, start), TickFrequency = p.Step, SmallChange = p.Step, LargeChange = p.Step * 10,
                    Value = start, Margin = new Thickness(6, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
                },
                Box = new TextBox { VerticalAlignment = VerticalAlignment.Center },
                Reset = ResetButton("Default: " + p.Show(p.Default))
            };
            if (p.Choices != null)
            {
                StackPanel sp = SegmentPanel(g);
                for (int i = 0; i < p.Choices.Length; i++)
                {
                    int value = i;
                    ToggleButton b = Segment(sp, p.Choices[i], p.Default == i ? main : accent, () =>
                    {
                        // Another display has other font sizes, so keep small, medium or large
                        int size = SizeIndex();
                        double[] before = effect.Sizes(current, Scale);
                        SetValue(p.Name, value);        // also restores IsChecked
                        if (size >= 0 && !before.SequenceEqual(effect.Sizes(current, Scale))) SetValue(effect.SizeParam, effect.Sizes(current, Scale)[size]);
                    });
                    if (p.ChoiceHelp != null) b.ToolTip = p.ChoiceHelp[i];
                    r.Choices.Add(b);
                }
            }
            else { Put(g, r.Slider, 1); Put(g, r.Box, 2); Put(g, r.Reset, 3); }
            rows[p.Name] = r;
            Show(r);

            r.Slider.ValueChanged += delegate
            {
                // Nothing between 0 and the smallest value
                if (p.Zero != null && r.Slider.Value > 0 && r.Slider.Value < p.Least)
                {
                    r.Slider.Value = r.Slider.Value < p.Least / 2 ? 0 : p.Least;
                    return;
                }
                current[p.Name] = r.Slider.Value; Show(r); Changed();
            };
            r.Reset.Click += delegate { SetValue(p.Name, p.Default); };
            WireBox(r.Box, () =>
            {
                double v;
                if (r.Box.Text == p.Show(r.Slider.Value)) return;
                if (double.TryParse(r.Box.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                    && !double.IsNaN(v) && !double.IsInfinity(v)) SetValue(p.Name, v);
                else { Show(r); SetStatus("Invalid number for " + p.Label, error); }
            }, () => Show(r));
            r.Box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Up && e.Key != Key.Down) return;
                double v = r.Slider.Value + (e.Key == Key.Up ? p.Step : -p.Step);
                SetValue(p.Name, Math.Min(r.Slider.Maximum, Math.Max(r.Slider.Minimum, v)));
                e.Handled = true;
            };
            return g;
        }

        /// <summary>Creates the place for a row of buttons in a row.</summary>
        private static StackPanel SegmentPanel(Grid row)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            Put(row, sp, 1);
            Grid.SetColumnSpan(sp, 3);
            return sp;
        }

        /// <summary>Creates one of several buttons of which one is chosen.</summary>
        private ToggleButton Segment(StackPanel panel, string label, Brush color, Action click)
        {
            var b = new ToggleButton { Content = label, Style = (Style)Root.FindResource("Segment"), Tag = color, Width = double.NaN, MinWidth = 42, Padding = new Thickness(9, 4, 9, 4) };
            b.Click += delegate { click(); };
            panel.Children.Add(b);
            return b;
        }

        // --- Font --------------------------------------------------------------------------------

        /// <summary>Creates the row with the list of fonts.</summary>
        private Grid FontRow()
        {
            Grid g = RowGrid("Font", effect.FontParam, "Font of all profiles with this effect: DOS fonts and the installed monospaced fonts");
            fontBox = new ComboBox { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Put(g, fontBox, 1);
            Grid.SetColumnSpan(fontBox, 2);
            fontReset = ResetButton("Default: font of each profile");
            fontReset.Click += delegate { ChooseFont(""); };
            Put(g, fontReset, 3);
            fontBox.SelectionChanged += delegate
            {
                var item = fontBox.SelectedItem as ComboBoxItem;
                if (!fillingFonts && item != null && (string)item.Tag != current.Text(effect.FontParam)) ChooseFont((string)item.Tag);
            };
            fontBox.DropDownOpened += delegate { ShowFont(); };
            ShowFont();
            if (fontBox.Tag == null)
                CrtFont.Installed.ContinueWith(t => Root.Dispatcher.BeginInvoke(new Action(ShowFont)));
            return g;
        }

        /// <summary>Fills the list if necessary and selects the current font.</summary>
        private void ShowFont()
        {
            string font = current.Text(effect.FontParam);
            bool complete = CrtFont.Installed.Status == TaskStatus.RanToCompletion;
            fillingFonts = true;
            if (fontBox.Items.Count == 0 || complete && fontBox.Tag == null)
            {
                fontBox.Items.Clear();
                AddFont("As set in each profile", "", null);
                AddFont("DOS", null, null);
                foreach (DosFont f in DosFont.All) AddFont(f.Name, f.Font, f.Help);
                AddFont("INSTALLED", null, null);
                if (complete)
                {
                    foreach (string name in CrtFont.Installed.Result) AddFont(name, name, null);
                    fontBox.Tag = "complete";
                }
            }
            Func<ComboBoxItem> find = () => fontBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => string.Equals((string)i.Tag, font, StringComparison.OrdinalIgnoreCase));
            if (find() == null) AddFont(font, font, complete ? "Not installed" : null);
            fontBox.SelectedItem = find();
            fillingFonts = false;
            fontReset.Visibility = font.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        }

        /// <summary>Font = null: a heading.</summary>
        private void AddFont(string label, string font, string help)
        {
            var item = new ComboBoxItem { Content = label, Tag = font, ToolTip = help };
            if (font == null) { item.IsEnabled = false; item.Foreground = dim; item.FontSize = 10.5; item.FontWeight = FontWeights.SemiBold; }
            else if (font.Length > 0 && DosFont.All.All(f => f.Font != font)) item.FontFamily = new FontFamily(font);
            fontBox.Items.Add(item);
        }

        /// <summary>Sets the font, and a size that suits it.</summary>
        private void ChooseFont(string font)
        {
            bool dos = DosFont.Of(current) != null;
            int size = SizeIndex();
            current[effect.FontParam] = font;
            ShowFont();
            double[] s = effect.Sizes(current, Scale);
            // Dots only look right at certain sizes. Other fonts start with the size of the profile.
            if (s.Length > 0)
            {
                double now = current.Num(effect.SizeParam);
                SetValue(effect.SizeParam, dos && size >= 0 ? s[size] : s.OrderBy(x => Math.Abs(x - (now > 0 ? now : 14))).First());
            }
            else if (dos || font.Length == 0) SetValue(effect.SizeParam, 0);
            ShowSize();
            Changed();
        }

        // --- Font size ---------------------------------------------------------------------------

        /// <summary>Creates the row with small, medium and large.</summary>
        private Grid SizeRow()
        {
            Grid g = sizeRow = RowGrid("Size", "", "Sizes at which each dot covers whole pixels of your screen");
            StackPanel sp = SegmentPanel(g);
            foreach (string label in new[] { "Small", "Medium", "Large" })
            {
                int i = sizes.Count;
                sizes.Add(Segment(sp, label, accent, () => { SetValue(effect.SizeParam, effect.Sizes(current, Scale)[i]); ShowSize(); }));
            }
            return g;
        }

        /// <summary>The recommended size that is closest to the current one, or -1.</summary>
        private int SizeIndex()
        {
            if (effect.SizeParam == null) return -1;
            double[] s = effect.Sizes(current, Scale);
            double now = current.Num(effect.SizeParam);
            if (s.Length == 0 || now <= 0) return -1;
            return Enumerable.Range(0, s.Length).OrderBy(i => Math.Abs(s[i] - now)).First();
        }

        /// <summary>Marks small, medium or large, or hides them if the font has no recommended sizes.</summary>
        private void ShowSize()
        {
            if (sizes.Count == 0) return;
            sizeRow.Visibility = effect.Sizes(current, Scale).Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            int index = SizeIndex();
            for (int i = 0; i < sizes.Count; i++) sizes[i].IsChecked = i == index;
        }

        /// <summary>Creates the row of a color: suggestions, the current color and a field for an own one.</summary>
        private Grid ColorRowFor(ColorParam c)
        {
            Grid g = RowGrid(c.Label, c.Name, c.Help);
            var r = new ColorRow { C = c, Box = new TextBox { VerticalAlignment = VerticalAlignment.Center }, Reset = ResetButton("Default: " + c.Default) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 12, 0) };
            for (int i = 0; i < c.Swatches.GetLength(0); i++)
            {
                string hex = c.Swatches[i, 0];
                var s = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), Background = MakeBrush(hex),
                    Margin = new Thickness(0, 0, 9, 0), Cursor = Cursors.Hand, Tag = hex, ToolTip = c.Swatches[i, 1] + "  " + hex
                };
                s.MouseLeftButtonUp += delegate
                {
                    SetColor(c.Name, hex);
                    if (c.Enable != null && current.Num(c.Enable) < 0.01) SetValue(c.Enable, 1);
                    Changed();
                };
                r.Swatches.Add(s);
                sp.Children.Add(s);
            }
            sp.Children.Add(new Border { Width = 1, Height = 18, Background = edge, Margin = new Thickness(2, 0, 11, 0) });
            r.Preview = new Border
            {
                Width = 34, Height = 14, CornerRadius = new CornerRadius(3), ToolTip = "Current color",
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 0, Opacity = 0.8 }
            };
            sp.Children.Add(r.Preview);
            Put(g, sp, 1); Put(g, r.Box, 2); Put(g, r.Reset, 3);
            colorRows[c.Name] = r;
            Show(r);

            r.Reset.Click += delegate { SetColor(c.Name, c.Default); Changed(); };
            WireBox(r.Box, () =>
            {
                if (r.Box.Text == current.Hex(c.Name)) return;
                if (SetColor(c.Name, r.Box.Text)) Changed();
                else { Show(r); SetStatus("Please enter the color as #RRGGBB, e.g. #33FF66", error); }
            }, () => Show(r));
            return g;
        }

        // --- Themes ------------------------------------------------------------------------------

        /// <summary>Creates the buttons of the built-in themes and connects the area for own ones.</summary>
        private void BuildThemes()
        {
            var panel = Find<WrapPanel>("BuiltinPanel");
            foreach (Theme theme in effect.Builtin)
            {
                Theme t = theme;
                var b = new Button { Content = t.Name, Margin = new Thickness(0, 0, 6, 4) };
                b.Click += delegate { UseTheme(t); };
                panel.Children.Add(b);
            }
            RefreshUserThemes();
            Find<Button>("SaveThemeBtn").ToolTip = effect.FontParam != null ? "Saves all values including font and font size, except for the margin"
                : "Saves all values including display and font size, except for margin and inversion";
            Find<TextBlock>("ThemeHint").Text = "Name for your own theme …";
            themeName.TextChanged += delegate
            {
                Find<TextBlock>("ThemeHint").Visibility = themeName.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            };
            themeName.PreviewKeyDown += (s, e) => { if (e.Key == Key.Return) { SaveTheme(); e.Handled = true; } };
            Find<Button>("SaveThemeBtn").Click += delegate { SaveTheme(); };
            Find<Button>("ThemeDirBtn").Click += delegate
            {
                Directory.CreateDirectory(effect.ThemeDir);
                Process.Start("explorer.exe", "\"" + effect.ThemeDir + "\"");
            };
        }

        /// <summary>Applies a theme.</summary>
        private void UseTheme(Theme t)
        {
            Apply(t.Values);
            if (t.File != null) themeName.Text = t.Name;    // makes overwriting easier
            SetStatus("Applied theme “" + t.Name + "”", dim);
        }

        /// <summary>Reads the themes of the user again and creates their buttons.</summary>
        private void RefreshUserThemes()
        {
            userThemes = effect.LoadThemes();
            var panel = Find<WrapPanel>("UserPanel");
            panel.Children.Clear();
            foreach (Theme theme in userThemes)
            {
                Theme t = theme;
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 4) };
                var b = new Button { Style = (Style)Root.FindResource("UserThemeBtn"), Content = t.Name, Margin = new Thickness(0), ToolTip = t.File };
                b.Click += delegate { UseTheme(t); };
                var x = new Button { Style = (Style)Root.FindResource("IconBtn"), Content = "×", FontSize = 15, ToolTip = "Delete theme “" + t.Name + "”" };
                x.Click += delegate { DeleteTheme(t); };
                chip.Children.Add(b);
                chip.Children.Add(x);
                panel.Children.Add(chip);
            }
            panel.Visibility = userThemes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Deletes a theme of the user after asking.</summary>
        private void DeleteTheme(Theme t)
        {
            if (!Dialog.Confirm(Main.Window, Installer.AppName, "Delete the theme “" + t.Name + "”?", "Delete")) return;
            try { File.Delete(t.File); SetStatus("Deleted theme “" + t.Name + "”", dim); }
            catch (Exception ex) { SetStatus("Could not delete: " + ex.Message, error); }
            RefreshUserThemes();
            subtitle = MatchingTheme();
            RenderHeader();
        }

        /// <summary>Saves the current values as a theme with the name in the field.</summary>
        private void SaveTheme()
        {
            string name = themeName.Text.Trim();
            if (name.Length == 0) { SetStatus("Please enter a name for the theme first", amber); themeName.Focus(); return; }
            if (effect.Builtin.Any(t => string.Equals(t.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            {
                SetStatus("“" + name + "” is a built-in theme – please choose another name", amber);
                return;
            }
            try
            {
                bool existed = effect.SaveTheme(name, current);
                RefreshUserThemes();
                subtitle = MatchingTheme();
                RenderHeader();
                SetStatus((existed ? "Replaced" : "Saved") + " theme “" + name + "”", accent);
            }
            catch (Exception ex) { SetStatus("Could not save: " + ex.Message, error); }
        }
    }
}
