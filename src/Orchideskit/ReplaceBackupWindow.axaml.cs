using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ReplaceBackupWindow : Window
{
    public ReplaceBackupWindow()
    {
        InitializeComponent();
        Opened += (_, _) => Cancel.Focus(NavigationMethod.Tab);
        Cancel.Click += (_, _) => Close(false);
    }

    public Task<bool> Confirm(Window owner, string path)
    {
        Destination.Text = path;
        return ShowDialog<bool>(owner);
    }

    public Task<bool> ConfirmRecovery(Window owner, string path)
    {
        Title = "Replace collection?";
        Prompt.Text = "Replace all orchids, including the archive and history, with this backup? " +
            "Orchideskit will save a safety backup of your current collection first.";
        ConfirmAction.Content = "Replace collection";
        return Confirm(owner, path);
    }

    public Task ShowSafetyCopy(Window owner, string path)
    {
        Title = "Collection recovered";
        Prompt.Text = "To undo this recovery, choose Recover and open this safety backup of your previous collection:";
        SafetyPath.IsVisible = true;
        SafetyPath.Text = path;
        ConfirmAction.IsVisible = false;
        Cancel.Content = "Close";
        return ShowDialog<bool>(owner);
    }

    private void Replace(object? sender, RoutedEventArgs e) => Close(true);
}
