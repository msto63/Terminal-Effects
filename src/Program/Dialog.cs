// ============================================================================
//  Dialog.cs  -  Question with a button for the action and one to cancel
//
//  A MessageBox would label its buttons in the language of Windows, this program is in English.
//
//  Terminal Effects, https://github.com/msto63/Terminal-Effects
//  License: MIT, see LICENSE
// ============================================================================

using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace TerminalEffects
{
    /// <summary>Confirmation in English. A MessageBox would show Yes and No in the language of Windows.</summary>
    public static class Dialog
    {
        /// <summary>The window in XAML. Cancel is the default button.</summary>
        private const string Layout = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Width='420' SizeToContent='Height' ResizeMode='NoResize' ShowInTaskbar='False' WindowStartupLocation='CenterScreen'
        Background='#0B0E0D' Foreground='#D6E5DD' FontFamily='Segoe UI' FontSize='13' UseLayoutRounding='True'>
  <StackPanel Margin='24,20,24,20'>
    <TextBlock x:Name='Message' TextWrapping='Wrap'/>
    <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,22,0,0'>
      <Button x:Name='Ok' Padding='18,6' Margin='0,0,8,0'/>
      <Button x:Name='Cancel' Content='Cancel' Padding='16,6' IsCancel='True' IsDefault='True'/>
    </StackPanel>
  </StackPanel>
</Window>";

        /// <summary>
        /// Asks the user and returns true for yes. The text of action is on the button, owner may be null.
        /// </summary>
        public static bool Confirm(Window owner, string title, string message, string action)
        {
            var w = (Window)XamlReader.Parse(Appearance.Apply(Layout, null));
            w.SourceInitialized += delegate { Appearance.TitleBar(w); };
            w.Title = title;
            ((TextBlock)w.FindName("Message")).Text = message;
            if (owner == null) w.ShowInTaskbar = true;
            else { w.Owner = owner; w.Topmost = owner.Topmost; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            var ok = (Button)w.FindName("Ok");
            ok.Content = action;
            ok.Click += delegate { w.DialogResult = true; };
            return w.ShowDialog() == true;
        }
    }
}
