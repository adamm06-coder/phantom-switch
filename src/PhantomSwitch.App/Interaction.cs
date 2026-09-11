using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PhantomSwitch.App;
public interface IUserInteraction
{
    string? AskText(Window owner, string title, string initial);
    bool Confirm(Window owner, string text);
    void Inform(Window owner, string text);
    (Guid Id, bool Backup)? PickSaved(Window owner, IReadOnlyList<Core.SavedEntry> entries, bool deleting = false);
}
public interface IClipboardWriter { void SetText(string value); }
public sealed class SystemClipboardWriter : IClipboardWriter
{
    public void SetText(string value)
    {
        try { Clipboard.SetText(value); }
        catch (System.Runtime.InteropServices.COMException) { throw new InvalidOperationException("The Windows clipboard is busy or unavailable. Nothing was copied. Try the Copy action again."); }
    }
}
public sealed class UserInteraction : IUserInteraction
{
    public bool Confirm(Window owner, string text) => MessageBox.Show(owner, text, "Phantom Switch", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;
    public void Inform(Window owner, string text)
    {
        if (text.Length < 1200) { MessageBox.Show(owner, text, "Phantom Switch", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dialog = MakeDialog(owner, "Phantom Switch · Privacy and help", 680, 650);
        dialog.ResizeMode = ResizeMode.CanResize; dialog.MinHeight = 380; dialog.MinWidth = 450;
        var panel = new DockPanel { Margin = new Thickness(20) };
        var close = new Button { Content = "Close", IsCancel = true, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(close, Dock.Bottom); panel.Children.Add(close);
        panel.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 14, 0) } });
        dialog.Content = panel; dialog.ShowDialog();
    }
    public string? AskText(Window owner, string title, string initial)
    {
        var dialog = MakeDialog(owner, title, 460, 180);
        var stack = new StackPanel { Margin = new Thickness(20) };
        var label = new Label { Content = "Session name" };
        var input = new TextBox { Text = initial, MaxLength = 100 };
        System.Windows.Automation.AutomationProperties.SetName(input, "Session name"); label.Target = input;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "Save name", IsDefault = true }; var cancel = new Button { Content = "Cancel", IsCancel = true };
        ok.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult = true; };
        buttons.Children.Add(ok); buttons.Children.Add(cancel); stack.Children.Add(label); stack.Children.Add(input); stack.Children.Add(buttons); dialog.Content = stack;
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        return dialog.ShowDialog() == true ? input.Text : null;
    }
    public (Guid Id, bool Backup)? PickSaved(Window owner, IReadOnlyList<Core.SavedEntry> entries, bool deleting = false)
    {
        if (entries.Count == 0) { Inform(owner, "No saved dictionaries yet. Save a session to reopen it later."); return null; }
        var dialog = MakeDialog(owner, deleting ? "Delete a saved dictionary" : "Reopen a saved dictionary", 600, 390);
        var grid = new Grid { Margin = new Thickness(20) }; grid.RowDefinitions.Add(new RowDefinition()); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var list = new ListBox { ItemsSource = entries, DisplayMemberPath = "Display", SelectedIndex = 0 }; System.Windows.Automation.AutomationProperties.SetName(list, "Saved dictionaries");
        var backup = new CheckBox { Content = "Open previous-save backup (may have fewer mappings)", Margin = new Thickness(0, 12, 0, 12) };
        list.SelectionChanged += (_, _) => { backup.IsEnabled = (list.SelectedItem as Core.SavedEntry)?.HasBackup == true; backup.IsChecked = false; };
        backup.IsEnabled = entries[0].HasBackup;
        if (deleting) backup.Visibility = Visibility.Collapsed;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var open = new Button { Content = deleting ? "Choose dictionary" : "Reopen", IsDefault = true }; var cancel = new Button { Content = "Cancel", IsCancel = true };
        open.Click += (_, _) => { if (list.SelectedItem != null) dialog.DialogResult = true; };
        buttons.Children.Add(open); buttons.Children.Add(cancel); Grid.SetRow(backup, 1); Grid.SetRow(buttons, 2); grid.Children.Add(list); grid.Children.Add(backup); grid.Children.Add(buttons); dialog.Content = grid;
        return dialog.ShowDialog() == true && list.SelectedItem is Core.SavedEntry chosen ? (chosen.Id, backup.IsChecked == true) : null;
    }
    private static Window MakeDialog(Window owner, string title, double width, double height) => new() { Owner = owner, Title = title, Width = width, Height = height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Style = (Style)owner.FindResource(typeof(Window)) };
}
