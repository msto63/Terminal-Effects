// ============================================================================
//  Setup.cs  -  The setup program
//
//  A small window, or "/silent" with "/desktop" for a shortcut on the desktop. build.ps1 embeds
//  the program (program.exe), its version (version.txt), the licenses and the manual, and compiles
//  this file together with Installer.cs, Terminal.cs and JsonText.cs.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

[assembly: AssemblyTitle("Terminal Effects Setup")]
[assembly: AssemblyCompany("Terminal Effects")]
[assembly: AssemblyCopyright("MIT License, fonts CC BY-SA 4.0, see Licenses.txt")]
[assembly: AssemblyVersion("0.9.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace TerminalEffects
{
    /// <summary>Asks for the options and installs the program.</summary>
    public static class Setup
    {
        /// <summary>The window in XAML.</summary>
        private const string Layout = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Width='460' SizeToContent='Height' ResizeMode='NoResize' WindowStartupLocation='CenterScreen'
        Background='#0B0E0D' Foreground='#D6E5DD' FontFamily='Segoe UI' FontSize='13' UseLayoutRounding='True'>
  <StackPanel Margin='28,22,28,24'>
    <TextBlock x:Name='Title' FontSize='24' FontWeight='SemiBold'/>
    <TextBlock x:Name='Info' TextWrapping='Wrap' Foreground='#9DB0A6' Margin='0,8,0,16'/>
    <CheckBox x:Name='Desktop' Foreground='#D6E5DD' Content='Create a desktop shortcut'/>
    <CheckBox x:Name='Start' Foreground='#D6E5DD' Margin='0,8,0,0' IsChecked='True' Content='Start after installation'/>
    <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,22,0,0'>
      <Button x:Name='Cancel' Content='Cancel' Padding='16,6' Margin='0,0,8,0' IsCancel='True'/>
      <Button x:Name='Install' Content='Install' Padding='20,6' FontWeight='SemiBold' IsDefault='True'/>
    </StackPanel>
  </StackPanel>
</Window>";

        /// <summary>Returns 0 if the program was installed, otherwise 1.</summary>
        [STAThread]
        public static int Main(string[] args)
        {
            string version = Paths.ResourceText("version.txt").Trim();
            const string app = Installer.AppName;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            bool silent = Array.IndexOf(args, "/silent") >= 0;
            try
            {
                if (silent)
                {
                    Installer.Install(version, Paths.Resource("program.exe"), Array.IndexOf(args, "/desktop") >= 0);
                    return 0;
                }
                var w = (Window)XamlReader.Parse(Layout);
                w.Title = "Install " + app;
                ((TextBlock)w.FindName("Title")).Text = app + " " + version;
                ((TextBlock)w.FindName("Info")).Text = "Installs for your user account only, without administrator rights:\n" + Installer.Folder(app) +
                    (Installer.ReplacesOld ? "\n\nReplaces the programs CRT Effect and LCD Effect. Your settings and themes are kept."
                        : "\n\nWindows Terminal does not change until you choose an effect in the program.");
                int result = 1;
                ((Button)w.FindName("Install")).Click += delegate
                {
                    try
                    {
                        string exe = Installer.Install(version, Paths.Resource("program.exe"), ((CheckBox)w.FindName("Desktop")).IsChecked == true);
                        result = 0;
                        if (((CheckBox)w.FindName("Start")).IsChecked == true) Process.Start(exe);
                        else MessageBox.Show(w, app + " has been installed. You can find it in the Start menu.", app);
                        w.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(w, ex.Message, app, MessageBoxButton.OK, MessageBoxImage.Error); }
                };
                new Application().Run(w);
                return result;
            }
            catch (Exception ex)
            {
                if (!silent) MessageBox.Show(ex.Message, app, MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
