// ============================================================================
//  Page.cs  -  What all pages have in common
//
//  Header, tabs and footer (Page.xaml) and opening a Terminal. The content of each page is
//  inserted into this frame, and its colors are made light in the light mode. The header is
//  drawn by the effect itself and stays dark, like a screen.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TerminalEffects
{
    /// <summary>Frame shared by all pages: header, tabs, footer (Page.xaml) and opening a Terminal.</summary>
    public abstract class Page
    {
        /// <summary>The content of the window.</summary>
        public readonly Grid Root;
        /// <summary>The window that shows the page.</summary>
        protected readonly MainWindow Main;
        /// <summary>Colors from Page.xaml, and red for errors.</summary>
        protected readonly Brush accent, amber, main, dim, card, edge, error = UiBrush("#FF5C5C");
        /// <summary>The status line at the bottom.</summary>
        private readonly TextBlock status;
        /// <summary>The picture at the top.</summary>
        private readonly Image header;
        /// <summary>rendering: a header is being drawn. renderAgain: it is already out of date.</summary>
        private bool rendering, renderAgain;

        /// <summary>
        /// Loads the frame with the content of a page. accents replaces colors, tab is the name of its own tab.
        /// </summary>
        protected Page(MainWindow window, string body, IDictionary<string, string> accents, string tab)
        {
            Main = window;
            string xaml = Paths.ResourceText("Page.xaml").Replace("<!--BODY-->", Paths.ResourceText(body));
            xaml = Appearance.Apply(xaml, accents);
            Root = (Grid)XamlReader.Parse(xaml);
            accent = Res("Accent"); amber = Res("Amber"); main = Res("TextMain"); dim = Res("TextDim"); card = Res("Card"); edge = Res("CardEdge");
            status = Find<TextBlock>("StatusText"); header = Find<Image>("HeaderImage");
            Root.SizeChanged += delegate { RenderHeader(); };
            Root.Loaded += delegate { RenderHeader(); };

            WireTab("ProfilesTab", tab, () => Main.Profiles);
            WireTab("CrtTab", tab, () => Main.Crt);
            WireTab("LcdTab", tab, () => Main.Lcd);
            WireTab("SettingsTab", tab, () => Main.Settings);
            var version = Find<TextBlock>("VersionText");
            version.Text = "v" + App.Version.Substring(0, App.Version.LastIndexOf('.'));
            version.ToolTip = "Installed version. Click to read the licenses";
            version.MouseLeftButtonUp += delegate { OpenLicenses(); };
            var manual = Find<TextBlock>("ManualText");
            manual.ToolTip = "Open the manual in the browser (F1)";
            manual.MouseLeftButtonUp += delegate { OpenManual(null); };
            var top = Find<ToggleButton>("TopBtn");
            top.ToolTip = "Keep this window on top of all others";
            top.Click += delegate { Main.Window.Topmost = top.IsChecked == true; };
        }

        /// <summary>Connects a tab with its page.</summary>
        private void WireTab(string name, string selected, Func<Page> page)
        {
            var b = Find<ToggleButton>(name);
            b.IsChecked = name == selected;
            b.Click += delegate
            {
                b.IsChecked = name == selected;     // the new page has its own tabs
                if (name != selected) Main.Show(page());
            };
        }

        /// <summary>Called when the page or the window becomes active.</summary>
        public virtual void Refresh() { Find<ToggleButton>("TopBtn").IsChecked = Main.Window.Topmost; }
        /// <summary>Called before another page is shown.</summary>
        public virtual void Leave() { }

        /// <summary>A control by its name in the XAML.</summary>
        protected T Find<T>(string name) where T : class { return (T)(object)Root.FindName(name); }
        /// <summary>A color by its name in the XAML.</summary>
        protected Brush Res(string key) { return (Brush)Root.FindResource(key); }

        /// <summary>Creates a color from "#RRGGBB".</summary>
        protected static Brush MakeBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        /// <summary>Creates a color of the window from its dark "#RRGGBB", light in the light mode.</summary>
        protected static Brush UiBrush(string dark) { return MakeBrush(Appearance.Color(dark)); }

        /// <summary>Creates a text.</summary>
        protected static TextBlock Text(string text, double size, Brush brush)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = brush };
        }

        /// <summary>Puts a control into a column.</summary>
        protected static void Put(Grid g, UIElement child, int column)
        {
            Grid.SetColumn(child, column);
            g.Children.Add(child);
        }

        /// <summary>Shows a text in the status line.</summary>
        protected void SetStatus(string text, Brush brush)
        {
            status.Text = text; status.ToolTip = text; status.Foreground = brush;
        }

        /// <summary>Shows an error in the status line.</summary>
        public void ShowError(string message) { SetStatus(message, error); }

        /// <summary>
        /// Opens the manual in the browser, at the chapter with the id chapter, or at the start if it
        /// is null. A test writes the address to manual.txt instead.
        /// </summary>
        public void OpenManual(string chapter)
        {
            try
            {
                string file = Installer.ManualFile, address = new Uri(file).AbsoluteUri + (chapter == null ? "" : "#" + chapter);
                if (!string.IsNullOrEmpty(Paths.TestRoot)) File.WriteAllText(System.IO.Path.Combine(Paths.TestRoot, "manual.txt"), address);
                else if (chapter == null) System.Diagnostics.Process.Start(file);
                else
                {
                    // Windows drops the #chapter when it opens a file, but a page that forwards to it keeps it
                    string forward = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Terminal Effects manual.html");
                    File.WriteAllText(forward, "<!DOCTYPE html><meta charset=\"utf-8\"><meta http-equiv=\"refresh\" content=\"0; url=" +
                        System.Net.WebUtility.HtmlEncode(address) + "\"><title>Terminal Effects</title>");
                    System.Diagnostics.Process.Start(forward);
                }
                SetStatus("Opened the manual in the browser", dim);
            }
            catch (Exception ex) { SetStatus("Could not open the manual: " + ex.Message, error); }
        }

        /// <summary>Shows the licenses of the program and its fonts in Notepad. A test writes open.txt instead.</summary>
        protected void OpenLicenses()
        {
            try
            {
                string file = Installer.LicenseFile();
                if (!string.IsNullOrEmpty(Paths.TestRoot)) File.WriteAllText(System.IO.Path.Combine(Paths.TestRoot, "open.txt"), file);
                else System.Diagnostics.Process.Start("notepad.exe", "\"" + file + "\"");
            }
            catch (Exception ex) { SetStatus("Could not open the licenses: " + ex.Message, error); }
        }

        /// <summary>Opens a web page in the browser. A test writes open.txt instead.</summary>
        protected void OpenWebsite(string address)
        {
            try
            {
                if (!string.IsNullOrEmpty(Paths.TestRoot)) File.WriteAllText(System.IO.Path.Combine(Paths.TestRoot, "open.txt"), address);
                else System.Diagnostics.Process.Start(address);
                SetStatus("Opened " + address, dim);
            }
            catch (Exception ex) { SetStatus("Could not open the browser: " + ex.Message, error); }
        }

        /// <summary>
        /// Opens a profile. If the settings have just changed, a running Terminal first has to read them.
        /// </summary>
        protected void OpenTerminal(string id, string name, bool newWindow)
        {
            Action start = () =>
            {
                try { Launcher.Open(id, newWindow); SetStatus("Opened " + name, accent); }
                catch (Exception ex) { SetStatus("Could not open Terminal: " + ex.Message, error); }
            };
            double wait = 1500 - (DateTime.UtcNow - TerminalSettings.LastChange).TotalMilliseconds;
            if (wait <= 0 || wait > 1500) { start(); return; }
            SetStatus("Opening " + name + " …", dim);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(wait) };
            timer.Tick += delegate { timer.Stop(); start(); };
            timer.Start();
        }

        // --- Header: drawn by the effect itself, so it looks like the Terminal -------------------

        /// <summary>The page whose effect and values the header shows.</summary>
        protected abstract EffectPage HeaderSource { get; }
        /// <summary>The two lines of text in the header.</summary>
        protected abstract string[] HeaderLines { get; }

        /// <summary>Scale of the screen that shows the window, 1 = 100 %.</summary>
        protected double Scale
        {
            get
            {
                PresentationSource source = PresentationSource.FromVisual(Main.Window);
                return source == null || source.CompositionTarget == null ? 1 : source.CompositionTarget.TransformToDevice.M11;
            }
        }

        /// <summary>Runs in the background; while one image is calculated, only the latest request is kept.</summary>
        public void RenderHeader()
        {
            PresentationSource source = PresentationSource.FromVisual(Root);
            var host = Find<FrameworkElement>("Header");
            if (source == null || source.CompositionTarget == null || host.ActualWidth < 10) return;
            if (rendering) { renderAgain = true; return; }
            rendering = true;
            double scale = Scale;
            int w = (int)Math.Round(host.ActualWidth * scale), h = (int)Math.Round(host.ActualHeight * scale);
            Effect effect = HeaderSource.Effect;
            var values = new Values(HeaderSource.Current);
            string[] lines = HeaderLines;
            Task.Factory.StartNew(() => effect.RenderHeader(values, lines, w, h, scale)).ContinueWith(t => Root.Dispatcher.BeginInvoke(new Action(() =>
            {
                rendering = false;
                if (t.Exception == null)
                {
                    BitmapSource image = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, t.Result, w * 4);
                    image.Freeze();
                    header.Source = image;
                }
                if (renderAgain) { renderAgain = false; RenderHeader(); }
            })));
        }
    }
}
