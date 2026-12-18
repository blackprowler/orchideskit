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

    public Task<bool> ConfirmRecovery(Window owner, string path, bool damaged)
    {
        Title = "Replace collection?";
        Prompt.Text = damaged
            ? "Replace the damaged collection with this backup? The damaged file will be kept separately, but may be unreadable."
            : "Replace all orchids, including the archive and history, with this backup? " +
                "Orchideskit will save a safety backup of your current collection first.";
        ConfirmAction.Content = "Replace collection";
        return Confirm(owner, path);
    }

    public Task ShowSafetyCopy(Window owner, string path, bool damaged = false)
    {
        Title = "Collection recovered";
        Prompt.Text = damaged
            ? "The damaged file was kept here for possible repair. It is not a usable backup:"
            : "To undo this recovery, choose More → Recover and open this safety backup of your previous collection:";
        SafetyPath.IsVisible = true;
        SafetyPath.Text = path;
        ConfirmAction.IsVisible = false;
        Cancel.Content = "Close";
        return ShowDialog<bool>(owner);
    }

    private void Replace(object? sender, RoutedEventArgs e) => Close(true);
}
